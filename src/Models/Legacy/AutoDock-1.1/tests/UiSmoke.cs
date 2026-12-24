using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using AutoDock.Models;
using AutoDock.Services;
using AutoDock.Views;
using AutoDock.Infrastructure;

namespace AutoDock.Tests
{
    internal sealed class FixtureBridge : IBridge
    {
        readonly string path;
        internal FixtureBridge(string file) { path = file; }
        public List<Instance> Scan(IEnumerable<int> ports, CancellationToken ct)
        {
            return Enumerable.Range(0, 11).Select(i => new Instance { Name = "BlueStacks" + (i == 0 ? "" : " " + i), Port = 5555 + i * 10, Online = i == 0 }).ToList();
        }
        public int Captures;
        public Bitmap Capture(Instance d, CancellationToken ct)
        {
            Interlocked.Increment(ref Captures);
            return new Bitmap(path);
        }
        public Size DisplaySize(Instance d, CancellationToken ct) => new Size(1080, 1920);
        public void Send(Instance d, Point a, Point? b, int ms, bool back, CancellationToken ct) => throw new Exception("Unexpected input");
        public void EnsureGame(Instance d, CancellationToken ct) { }
        public string Info(Instance d, CancellationToken ct) => "Fixture";
    }
    static class UiSmoke
    {
        static void Draw(Form win, string path)
        {
            using (var bitmap = new Bitmap(win.Width, win.Height))
            {
                win.DrawToBitmap(bitmap, new Rectangle(Point.Empty, win.Size));
                bitmap.Save(path, ImageFormat.Png);
            }
        }
        static IEnumerable<Control> AllControls(Control root)
        {
            foreach (Control child in root.Controls)
            {
                yield return child;
                foreach (var c in AllControls(child)) yield return c;
            }
        }
        public static int Run(string fixture, string output)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            var fake = new FixtureBridge(fixture);
            var d = fake.Scan(null, CancellationToken.None).First();
            bool direct = fixture == "--direct";
            if (!direct)
                foreach (var file in Directory.GetFiles(Files.SampleDir, "*.json"))
                    new Runner(fake, Console.WriteLine, _ => { }, _ => { }).Run(d, Files.Read(file), true, CancellationToken.None);
            fake.Captures = 0;
            using (var win = new MainWindow(fake) { ShowInTaskbar = false, Opacity = 0 })
            {
                Exception error = null;
                win.Shown += async (s, e) =>
                {
                    try
                    {
                        await Task.Delay(500);
                        Draw(win, Path.Combine(output, "ui.png"));
                        win.ClientSize = new Size(1114, 651);
                        await Task.Delay(150);
                        Draw(win, Path.Combine(output, "small.png"));
                        if (fake.Captures != 0 || !AllControls(win).OfType<Button>().Single(c => c.Text == "Nhập macro").Enabled)
                            throw new Exception("Direct mode not available on startup");
                        Console.WriteLine("OK   UI starts without a screenshot");
                        if (direct) return;
                        AllControls(win).OfType<Button>().Single(c => c.Text == "Tài nguyên").PerformClick();
                        AllControls(win).OfType<Button>().Single(c => c.Text == "Đọc ngay").PerformClick();
                        int limit = 80;
                        while (limit-- > 0 && !AllControls(win).OfType<Button>().Single(c => c.Text == "▶   Chạy").Enabled) await Task.Delay(100);
                        await Task.Delay(120);
                        var rows = AllControls(win).OfType<DataGridView>().Single().Rows;
                        Draw(win, Path.Combine(output, "data.png"));
                        if (rows.Count != 11) throw new Exception("Unexpected results " + rows.Count);
                        Console.WriteLine("OK   UI data grid and 11 readings");
                    }
                    catch (Exception ex) { error = ex; }
                    finally { win.Close(); }
                };
                Application.Run(win);
                if (error != null) throw error;
            }
            return 0;
        }
    }
}
