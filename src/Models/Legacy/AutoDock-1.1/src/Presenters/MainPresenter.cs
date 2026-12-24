using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using AutoDock.Infrastructure;
using AutoDock.Services;
using AutoDock.Models;

namespace AutoDock.Presenters
{
    public sealed class MainPresenter : IDisposable
    {
        readonly IWorkspace view;
        IBridge bridge;
        readonly CancellationTokenSource life = new CancellationTokenSource();
        CancellationTokenSource run;
        readonly HashSet<int> selected = new HashSet<int>();
        readonly List<Reading> history = new List<Reading>();
        List<Instance> devices = new List<Instance>();
        int frameRevision;
        bool busy, capturing, disposed, logWarning;
        public Preferences Options { get; private set; }
        public Instance Active { get; private set; }
        public Script Current { get; private set; } = new Script();
        public bool Dirty { get; private set; }
        public bool Running => run != null;
        public bool Locked => busy || Running;
        public string CurrentFile { get; private set; }
        public IEnumerable<string> Samples => Directory.Exists(Files.SampleDir) ?
            Directory.GetFiles(Files.SampleDir, "*.json").OrderBy(x => x) : Enumerable.Empty<string>();

        public MainPresenter(IWorkspace workspace, IBridge adb = null)
        {
            view = workspace;
            Options = Files.LoadPreferences();
            bridge = adb ?? new Bridge(Options.Adb);
        }

        public void Init()
        {
            view.ShowProgram(Current, -1, false);
            Refresh();
        }

        void Write(string message, bool error = false)
        {
            if (disposed) return;
            string line = DateTime.Now.ToString("HH:mm:ss") + "    " + message.Replace("\r", " ").Replace("\n", " ");
            view.Message(line, error);
            string warning = RunLog.Write(line);
            if (warning != null && !logWarning)
            {
                logWarning = true;
                view.Message("Không ghi được nhật ký. " + warning, true);
            }
        }
        void Post(Action a)
        {
            if (!disposed) view.Dispatch(() => { if (!disposed) a(); });
        }
        public void Configure(Preferences prefs)
        {
            if (Locked) return;
            try
            {
                Files.Save(Files.Settings, prefs);
                Options = prefs;
                bridge = new Bridge(prefs.Adb);
                Refresh();
            }
            catch (Exception e) { view.Alert(e.Message); }
        }
        public async void Refresh()
        {
            if (Locked || disposed) return;
            busy = true;
            frameRevision++;
            view.SetBusy(true, false);
            try
            {
                var previous = Active;
                var list = await Task.Run(() => bridge.Scan(Options.OtherPorts, life.Token));
                if (disposed) return;
                devices = list;
                var online = list.Where(v => v.Online).ToList();
                Active = online.FirstOrDefault(d => d.Port == previous?.Port) ?? online.FirstOrDefault();
                selected.IntersectWith(online.Select(i => i.Port));
                if (Active != null && selected.Count == 0) selected.Add(Active.Port);
                view.ShowDevices(list, selected, Active);
                view.ShowScreen(null, Active);
                if (Active == null) Write("Chưa có kết nối. Mở BlueStacks, bật ADB rồi chọn Quét lại.", true);
                else Write($"Đã kết nối {online.Count}/{list.Count} giả lập.");
            }
            catch (Exception ex)
            {
                Active = null;
                devices.Clear();
                selected.Clear();
                if (!disposed)
                {
                    view.ShowDevices(devices, selected, null);
                    view.ShowScreen(null, null);
                    Write(ex.Message, true);
                }
            }
            finally
            {
                busy = false;
                if (!disposed) view.SetBusy(false, false);
            }
            if (!disposed && view.Live) await Capture();
        }
        public void Choose(Instance item, bool toggle)
        {
            if (!item.Online || busy) return;
            if (toggle && !Running)
            {
                if (!selected.Add(item.Port)) selected.Remove(item.Port);
            }
            bool change = Active != item;
            if (change && !toggle)
            {
                Active = item;
                frameRevision++;
                view.ShowScreen(null, item);
                if (view.Live) _ = Capture();
            }
            view.ShowDevices(devices, selected, Active);
        }
        public void ToggleAll()
        {
            if (Locked) return;
            if (selected.Count == devices.Count(d => d.Online)) selected.Clear();
            else selected.UnionWith(devices.Where(d => d.Online).Select(d => d.Port));
            view.ShowDevices(devices, selected, Active);
        }

        public async Task Capture()
        {
            if (disposed || Active == null || Locked || capturing) return;
            int revision = frameRevision;
            var item = Active;
            var adb = bridge;
            capturing = true;
            try
            {
                var image = await Task.Run(() =>
                {
                    using (var bitmap = adb.Capture(item, life.Token)) return GameReader.Normalize(bitmap);
                });
                if (disposed || revision != frameRevision) image.Dispose();
                else view.ShowScreen(image, item);
            }
            catch (Exception ex)
            {
                if (!disposed && revision == frameRevision)
                {
                    view.Live = false;
                    view.ShowScreen(null, item);
                    Write(ex.Message, true);
                }
            }
            finally
            {
                capturing = false;
                if (!disposed && revision != frameRevision && !Locked && view.Live) _ = Capture();
            }
        }
        public async void Info()
        {
            if (Active == null) { view.Alert("Chọn giả lập đang kết nối."); return; }
            var device = Active;
            try
            {
                var text = await Task.Run(() => bridge.Info(device, life.Token));
                if (!disposed) view.Information(text);
            }
            catch (Exception e) { if (!disposed) view.Alert(e.Message); }
        }

        public bool MayDiscard() => !Dirty || view.Confirm("Kịch bản có thay đổi chưa lưu. Bỏ những thay đổi này?");
        public void ImportMacro(string path)
        {
            if (Locked) return;
            try
            {
                var converted = BlueStacksMacro.Read(path);
                if (!MayDiscard()) return;
                view.Live = false;
                Current = converted;
                CurrentFile = null;
                Dirty = true;
                view.ShowProgram(Current, -1, true);
                Write("Đã nhập " + Current.Steps.Count + " bước ADB. Kiểm tra vị trí và thời gian chờ trước khi chạy.");
            }
            catch (Exception ex) { view.Alert(ex.Message); }
        }
        public void Load(string path, bool sample = false)
        {
            if (Locked || !MayDiscard()) return;
            try
            {
                Current = path == null ? new Script() : Files.Read(path);
                CurrentFile = sample ? null : path;
                Dirty = false;
                view.ShowProgram(Current, -1, false);
                Write("Đã mở " + Current.Name);
            }
            catch (Exception e) { view.Alert(e.Message); }
        }
        public void Save(string path)
        {
            try
            {
                var copy = Current.Copy();
                copy.Name = Path.GetFileNameWithoutExtension(path);
                copy.Validate();
                Files.Save(path, copy);
                Current = copy;
                CurrentFile = path;
                Dirty = false;
                view.ShowProgram(Current, -1, false);
                Write("Đã lưu " + path);
            }
            catch (Exception e) { view.Alert(e.Message); }
        }
        public void Change(int index, Step step)
        {
            if (Locked) return;
            if (index < 0)
            {
                if (Current.Steps.Count >= 500) { view.Alert("Tối đa 500 bước."); return; }
                Current.Steps.Add(step);
                index = Current.Steps.Count - 1;
            }
            else if (step == null) Current.Steps.RemoveAt(index);
            else Current.Steps[index] = step;
            Dirty = true;
            view.ShowProgram(Current, Math.Min(index, Current.Steps.Count - 1), true);
        }
        public void Timing(int loops, int interval)
        {
            if (Locked || (Current.Loops == loops && Current.Interval == interval)) return;
            Current.Loops = loops;
            Current.Interval = interval;
            Dirty = true;
        }
        public void Move(int index, int shift)
        {
            int to = index + shift;
            if (Locked || index < 0 || to < 0 || to >= Current.Steps.Count) return;
            var step = Current.Steps[index];
            Current.Steps.RemoveAt(index);
            Current.Steps.Insert(to, step);
            Dirty = true;
            view.ShowProgram(Current, to, true);
        }
        public void Export(string path)
        {
            try { Files.Export(path, history); Write("Đã xuất " + history.Count + " dòng."); }
            catch (Exception e) { view.Alert(e.Message); }
        }
        public void ClearData() { history.Clear(); }
        void Read(List<Reading> rows)
        {
            history.AddRange(rows);
            if (history.Count > 10000) history.RemoveRange(0, history.Count - 10000);
            view.Receive(rows);
        }
        public void Stop()
        {
            if (run == null || run.IsCancellationRequested) return;
            run.Cancel();
            Write("Đang dừng các giả lập…");
        }

        public async Task Start(bool simulate, Step single = null)
        {
            if (Locked || disposed) return;
            var targets = devices.Where(d => selected.Contains(d.Port) && d.Online).ToList();
            var script = single == null ? Current.Copy() : new Script { Steps = { single.Copy() } };
            if (targets.Count == 0) { view.Alert("Tích chọn ít nhất một giả lập đang kết nối."); return; }
            if (script.Steps.Count == 0) { view.Alert("Thêm bước vào kịch bản trước khi chạy."); return; }
            try { script.Validate(); } catch (Exception e) { view.Alert(e.Message); return; }
            view.Live = false;
            if (!simulate && script.Steps.Any(s => s.IsInput) && !view.Confirm(
                "Gửi thao tác vào game trên " + targets.Count + " giả lập?\r\n\r\n" +
                string.Join("\r\n", targets.Select(t => t.Label)) + "\r\n\r\nSố lượt    " + (script.Loops == 0 ? "Liên tục" : script.Loops.ToString()) +
                "\r\nNếu chưa kiểm tra vị trí, hãy chọn No và dùng Chạy thử trước.")) return;
            run = new CancellationTokenSource();
            var ct = run.Token;
            view.SetBusy(false, true);
            int errors = 0;
            // Bound concurrent screenshots and OCR to limit memory usage when many emulators are selected.
            using (var slots = new SemaphoreSlim(4))
            {
                try
                {
                    // Finish any preview already in flight before starting the script.
                    while (capturing && !ct.IsCancellationRequested) await Task.Delay(25);
                    if (ct.IsCancellationRequested) return;
                    await Task.WhenAll(targets.Select(d => Task.Run(() =>
                    {

                        try
                        {
                            ct.ThrowIfCancellationRequested();

                            Post(() => view.SetState(d.Port, "Chạy"));
                            var runner = new Runner(bridge,
                                msg => Post(() => Write(d.Port + "   " + msg)),
                                rows => Post(() => Read(rows)),
                                rect => Post(() => { if (Active == d) view.Mark(rect); }));
                            runner.Run(d, script, simulate, ct, slots);
                            Post(() => view.SetState(d.Port, "Xong"));
                        }
                        catch (OperationCanceledException) { Post(() => view.SetState(d.Port, "Dừng")); }
                        catch (Exception e)
                        {
                            Interlocked.Increment(ref errors);
                            Post(() => { view.SetState(d.Port, "Lỗi"); Write(d.Port + "   " + e.Message, true); });
                        }

                    })));
                }
                finally
                {
                    run.Dispose();
                    run = null;
                    if (!disposed)
                    {
                        view.SetBusy(false, false);
                        Write(ct.IsCancellationRequested ? "Đã dừng." : errors > 0 ? $"Có {errors} giả lập gặp lỗi. Xem Nhật ký để biết chi tiết." :
                            (simulate ? "Đã kiểm tra. Không gửi thao tác." : "Đã chạy xong trên " + targets.Count + " giả lập."), errors > 0);
                    }
                }
            }
        }
        public void Dispose()
        {
            disposed = true;
            life.Cancel();
            run?.Cancel();
        }
    }
}


