using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using AutoDock.Infrastructure;
using AutoDock.Models;
using AutoDock.Services;

namespace AutoDock.Tests
{
    sealed class FakeBridge : IBridge
    {
        public int Count;
        public int Captures;
        public bool Fail;
        public Point Last;
        public Point? End;
        public readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> Counts = new System.Collections.Concurrent.ConcurrentDictionary<int, int>();
        public List<Instance> Scan(IEnumerable<int> ports, CancellationToken ct) => throw new NotSupportedException();
        public string Info(Instance d, CancellationToken ct) => "";
        public Size DisplaySize(Instance d, CancellationToken ct) => new Size(720, 1280);
        public Bitmap Fixture;
        public void EnsureGame(Instance d, CancellationToken ct)
        {
            if (Fail) throw new IOException("offline");
        }
        public Bitmap Capture(Instance d, CancellationToken ct)
        {
            Interlocked.Increment(ref Captures);
            EnsureGame(d, ct);
            if (Fixture == null) return new Bitmap(720, 1280);
            lock (Fixture) return new Bitmap(Fixture);
        }
        public void Send(Instance d, Point a, Point? b, int ms, bool back, CancellationToken ct)
        {
            EnsureGame(d, ct);
            Last = a;
            End = b;
            Counts.AddOrUpdate(d.Port, 1, (k, v) => v + 1);
            Interlocked.Increment(ref Count);
        }
    }

    class Tests
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
            Console.WriteLine("OK   " + name);
        }
        [STAThread]
        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            try
            {
                if (args.Length == 3 && args[0] == "--ui") return UiSmoke.Run(args[1], args[2]);
                var ct = CancellationToken.None;
                if (args.Length == 1 && args[0] == "--adb-direct")
                {
                    var bridge = new Bridge(Bridge.FindAdb());
                    var target = bridge.Scan(Array.Empty<int>(), ct).First(d => d.Online);
                    var direct = new Script { Steps = {
                        new Step { Kind = ActionKind.Tap }, new Step { Kind = ActionKind.Swipe },
                        new Step { Kind = ActionKind.Delay }, new Step { Kind = ActionKind.Back }
                    }};
                    new Runner(bridge, Console.WriteLine, _ => { }, _ => { }).Run(target, direct, true, ct);
                    Check(!direct.RequiresImage, "ADB direct dry run on " + target.Serial);
                    return 0;
                }
                var device = new Instance { Name = "Demo", Port = 5555 };
                using (var frame = new Bitmap(250, 360))
                {
                    using (var g = Graphics.FromImage(frame))
                    {
                        g.Clear(Color.White);
                        g.FillEllipse(Brushes.Teal, 115, 125, 40, 40);
                        g.FillRectangle(Brushes.Black, 128, 137, 16, 23);
                    }
                    using (var sample = Vision.Crop(frame, new Rectangle(110, 120, 48, 48)))
                    {
                        Check(Matcher.Search(frame, sample, Script.Screen, 95, ct, out double score) == new Rectangle(110, 120, 48, 48) && score == 100, "find moved template");
                        Check(!Matcher.Search(frame, sample, new Rectangle(0, 0, 100, 100), 90, ct, out _).HasValue, "reject absent template");
                        var miss = new Step { Kind = ActionKind.FindTap, Width = 48, Height = 48, X = 110, Y = 120, Picture = Vision.Encode(sample), Timeout = 0, OnMiss = 1, WholeScreen = false };
                        var f = new FakeBridge();
                        var r = new Runner(f, _ => { }, _ => { }, _ => { });
                        r.Run(device, new Script { Steps = { miss, new Step { Kind = ActionKind.Tap } } }, false, ct);
                        Check(f.Count == 0, "skip on miss");
                    }
                }

                Check(Vision.Fold("NHẬN  tất cả!") == "nhan tat ca", "fold accents");
                using (var fixture = new Bitmap(1080, 1920))
                using (var font = new Font("Segoe UI", 32, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    using (var graphics = Graphics.FromImage(fixture))
                    {
                        graphics.Clear(Color.White);
                        graphics.DrawString("NHAN", font, Brushes.Black, 441, 1110);
                    }
                    var tap = new FakeBridge { Fixture = fixture };
                    var engine = new Runner(tap, _ => { }, _ => { }, _ => { });
                    var claim = Files.Read(Path.Combine(Files.SampleDir, "04-NhanThuong.json"));
                    claim.Interval = 0;
                    claim.Steps[0].Timeout = 0;
                    engine.Run(device, claim, false, ct);
                    Check(tap.Count == 1 && new Rectangle(440, 1108, 110, 50).Contains(tap.Last), "OCR taps single mock button");
                    using (var graphics = Graphics.FromImage(fixture))
                        graphics.DrawString("NHAN", font, Brushes.Black, 441, 1290);
                    try { engine.Run(device, claim, false, ct); throw new Exception("ambiguous OCR accepted"); }
                    catch (InvalidOperationException e) when (e.Message.Contains("nhiều dòng")) { }
                    Check(tap.Count == 1, "refuse ambiguous OCR buttons");
                }
                Check(Runner.Compare("4.41M", ">", "26,29K") && !Runner.Compare("OOPS", "<", "10"), "numeric units and unreadable value");
                var fake = new FakeBridge();
                var runner = new Runner(fake, _ => { }, _ => { }, _ => { });
                var script = new Script { Steps = { new Step { Kind = ActionKind.Tap }, new Step { Kind = ActionKind.Swipe, EndX = 108, EndY = 192 } }, Interval = 0 };
                runner.Run(device, script, true, ct);
                Check(fake.Count == 0, "dry run sends nothing");
                runner.Run(device, script, false, ct);
                Check(fake.Count == 2 && fake.Last == new Point(360, 640) && fake.End == new Point(72, 128), "scaled taps and swipes");
                fake.Fail = true;
                try { runner.Run(device, script, false, ct); throw new Exception("unexpected success"); } catch (IOException) { }
                Check(fake.Count == 2, "no input after disconnect");
                fake.Fail = false;
                Parallel.For(0, 11, i => runner.Run(new Instance { Port = 5555 + 10 * i }, script.Copy(), false, ct));
                Check(fake.Count == 24, "11 simulated devices");
                using (var fixture = new Bitmap(1080, 1920))
                using (var stopAll = new CancellationTokenSource(10000))
                using (var gate = new SemaphoreSlim(4))
                {
                    using (var g = Graphics.FromImage(fixture))
                    {
                        g.Clear(Color.White);
                        g.FillEllipse(Brushes.Teal, 28, 41, 40, 32);
                    }
                    var multi = new FakeBridge { Fixture = fixture };
                    var engine = new Runner(multi, _ => { }, _ => { }, _ => { });
                    var image = new Step { Kind = ActionKind.FindTap, X = 25, Y = 37, Width = 46, Height = 40, WholeScreen = false };
                    using (var crop = Vision.Crop(fixture, image.Area)) image.Picture = Vision.Encode(crop);
                    var continuous = new Script { Loops = 0, Interval = 50, Steps = { image } };
                    var tasks = Enumerable.Range(0, 11).Select(i => Task.Run(() =>
                    {
                        try { engine.Run(new Instance { Port = 5555 + 10 * i }, continuous, false, stopAll.Token, gate); }
                        catch (OperationCanceledException) { }
                    })).ToArray();
                    bool ready = SpinWait.SpinUntil(() => multi.Counts.Count == 11 && multi.Counts.Values.All(v => v >= 2), 9000);
                    stopAll.Cancel();
                    Check(Task.WaitAll(tasks, 3000) && ready, "all 11 continuous workers progress with 4 capture slots");
                    Check(multi.Last == new Point(48, 57), "template center sent to mock bridge");
                }
                using (var stop = new CancellationTokenSource(60))
                {
                    try { runner.Run(device, new Script { Steps = { new Step { Kind = ActionKind.Delay, Duration = 30000 }, new Step { Kind = ActionKind.Tap } } }, false, stop.Token); }
                    catch (OperationCanceledException) { }
                    Check(fake.Count == 24, "cancel before tap");
                }
                string temp = Path.GetTempFileName();
                try
                {
                    Files.Save(temp, script);
                    Check(Files.Read(temp).Steps[1].Kind == ActionKind.Swipe, "JSON round trip");
                    File.WriteAllText(temp, "{\"Steps\":[{\"Kind\":0,\"X\":99999}]}");
                    try { Files.Read(temp); throw new Exception("invalid accepted"); } catch (InvalidDataException) { }
                    Check(true, "reject invalid script");
                    File.WriteAllText(temp, @"{""Events"":[
                        {""Timestamp"":0,""X"":25,""Y"":75,""EventType"":""MouseDown""},
                        {""Timestamp"":85,""X"":25,""Y"":75,""EventType"":""MouseUp""},
                        {""Timestamp"":155,""X"":50,""Y"":75,""EventType"":""MouseDown""},
                        {""Timestamp"":327,""X"":50,""Y"":50,""EventType"":""MouseMove""},
                        {""Timestamp"":455,""X"":50,""Y"":25,""EventType"":""MouseUp""}]}");
                    var macro = BlueStacksMacro.Read(temp);
                    Check(!macro.RequiresImage && macro.Steps.Count == 3 && macro.Steps[0].Kind == ActionKind.Tap &&
                        macro.Steps[0].Start == new Point(270, 1440) && macro.Interval == 0 && macro.Steps[1].Duration == 70 &&
                        macro.Steps[2].Kind == ActionKind.Swipe && macro.Steps[2].Duration == 300, "macro coordinates, delay and swipe");
                    var noImage = new FakeBridge();
                    var replay = new Runner(noImage, _ => { }, _ => { }, _ => { });
                    replay.Run(device, macro, true, ct);
                    Check(noImage.Captures == 0 && noImage.Count == 0, "no captures or input in macro dry run");
                    replay.Run(device, macro, false, ct);
                    Check(noImage.Captures == 0 && noImage.Count == 2 && noImage.End == new Point(360, 320),
                        "zero captures during macro playback");
                    File.WriteAllText(temp, @"{""Events"":[{""Timestamp"":0,""EventType"":""KeyDown""}]}");
                    try { BlueStacksMacro.Read(temp); throw new Exception("unsupported action accepted"); }
                    catch (InvalidDataException) { }
                    Check(true, "reject unsupported macro actions");
                    File.WriteAllText(temp, @"{""Events"":[{""Timestamp"":0,""EventType"":""MouseDown"",""X"":99,""Y"":80}]}");
                    try { BlueStacksMacro.Read(temp); throw new Exception("incomplete macro accepted"); }
                    catch (InvalidDataException) { }
                    Check(true, "reject incomplete macro");
                }
                finally { File.Delete(temp); }
                if (args.Length == 2 && args[0] == "--samples")
                {
                    using (var screen = new Bitmap(args[1]))
                    {
                        SampleBuilder.Build(screen, @"src\AutoDock\Samples");
                        Console.WriteLine(string.Join("   ", GameReader.ReadStats(screen, "sample", ct).Select(r => r.Key + " " + r.Value)));
                    }
                }
                if (args.Length > 0 && args[0] == "--live")
                {
                    var adb = new Bridge(Bridge.FindAdb());
                    var devices = adb.Scan(Array.Empty<int>(), ct);
                    var d = devices.First(v => v.Online);
                    GameReader.CheckSize(adb.DisplaySize(d, ct));
                    Console.WriteLine(adb.Info(d, ct));
                    Console.WriteLine("Online " + devices.Count(x => x.Online) + "/" + devices.Count);
                    foreach (var sample in Directory.GetFiles(@"src\AutoDock\Samples", "*.json"))
                        new Runner(adb, Console.WriteLine, rows => Console.WriteLine(string.Join("   ", rows.Select(v => v.Value))), _ => { }).Run(d, Files.Read(sample), true, ct);
                }
                return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
    }
}



