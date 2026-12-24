using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using AutoDock.Models;

namespace AutoDock.Services
{
    public sealed class Runner
    {
        readonly IBridge adb;
        readonly Action<string> log;
        readonly Action<List<Reading>> readings;
        readonly Action<Rectangle> mark;
        public Runner(IBridge bridge, Action<string> log, Action<List<Reading>> readings, Action<Rectangle> mark)
        {
            adb = bridge;
            this.log = log;
            this.readings = readings;
            this.mark = mark;
        }

        static void Wait(int ms, CancellationToken ct)
        {
            if (ms > 0 && ct.WaitHandle.WaitOne(ms)) ct.ThrowIfCancellationRequested();
            ct.ThrowIfCancellationRequested();
        }

        public static bool Compare(string actual, string op, string expected)
        {
            if (!GameReader.Number(expected, out decimal target)) throw new ArgumentException("Số cần so sánh không hợp lệ.");
            if (!GameReader.Number(actual, out decimal current)) return false;
            switch (op)
            {
                case ">=": return current >= target;
                case "<=": return current <= target;
                case "=": return current == target;
                case ">": return current > target;
                case "<": return current < target;
            }
            return false;
        }

        static Point Middle(Rectangle r) => new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);

        bool Inspect(Bitmap frame, Step step, Bitmap sample, Instance device, CancellationToken ct, out Rectangle found)
        {
            found = Rectangle.Empty;
            if (step.Kind == ActionKind.Resources)
            {
                var rows = GameReader.ReadStats(frame, device.Label, ct);
                readings(rows);
                log(string.Join("   •   ", rows.Take(4).Select(r => r.Key + " " + r.Value)));
                return true;
            }
            if (step.IsImage)
            {
                var area = step.WholeScreen ? Script.Screen : Rectangle.Inflate(step.Area, 36, 36);
                var result = Matcher.Search(frame, sample, area, step.Score, ct, out double quality);
                if (!result.HasValue) return false;
                found = result.Value;
                log($"Khớp {quality:0.0}%  ·  ({Middle(found).X}, {Middle(found).Y})");
                return true;
            }
            var lines = Vision.Read(frame, step.Area, step.White, ct);
            string all = string.Join(" ", lines.Select(l => l.Text));
            if (step.Kind == ActionKind.Read || step.Kind == ActionKind.Compare)
            {
                string value = all == "" ? "—" : all;
                readings(new List<Reading> { new Reading { Device = device.Label, Key = step.Caption, Value = value } });
                log(step.Caption + " = " + value);
                found = step.Area;
                return step.Kind == ActionKind.Read || Compare(all, step.Operator, step.Text);
            }
            string target = Vision.Fold(step.Text);
            if (target.Length == 0) throw new ArgumentException("Cần ít nhất một chữ cái hoặc số để đối chiếu.");
            var matches = lines.Where(l => Vision.Fold(l.Text) == target).ToList();
            if (matches.Count > 1 && step.Kind == ActionKind.TapText)
                throw new InvalidOperationException("Có nhiều dòng trùng nhau. Hãy thu hẹp vùng OCR.");
            if (matches.Count == 0) return false;
            found = Rectangle.Intersect(step.Area, matches[0].Bounds);
            if (found.Width < 1 || found.Height < 1) return false;
            log("Đã thấy “" + matches[0].Text + "”");
            return true;
        }

        public void Run(Instance device, Script script, bool simulate, CancellationToken ct, SemaphoreSlim slots = null)
        {
            script.Validate();
            if (script.Steps.Count == 0) throw new InvalidOperationException("Chưa có bước nào.");
            for (long loop = 1; simulate ? loop == 1 : (script.Loops == 0 || loop <= script.Loops); loop++)
            {
                ct.ThrowIfCancellationRequested();
                log(simulate ? "Chạy thử • không gửi thao tác" : "Lượt " + loop);
                for (int i = 0; i < script.Steps.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var s = script.Steps[i];
                    log($"{i + 1}. {s.Caption}   ·   {s.Detail}");
                    if (s.Kind == ActionKind.Delay)
                    {
                        if (!simulate) Wait(s.Duration, ct);
                        continue;
                    }
                    // Fixed coordinates only need display geometry. Image and OCR actions always read a fresh frame.
                    if (s.Kind == ActionKind.Tap || s.Kind == ActionKind.Swipe || s.Kind == ActionKind.Back)
                    {
                        Size display = adb.DisplaySize(device, ct);
                        GameReader.CheckSize(display);
                        if (s.Kind != ActionKind.Back) mark(new Rectangle(s.X - 14, s.Y - 14, 29, 29));
                        if (simulate) adb.EnsureGame(device, ct);
                        else
                        {
                            Point? end = s.Kind == ActionKind.Swipe ? GameReader.Map(s.End, display) : (Point?)null;
                            ct.ThrowIfCancellationRequested();
                            adb.Send(device, GameReader.Map(s.Start, display), end, end.HasValue ? s.Duration : 0, s.Kind == ActionKind.Back, ct);
                            Wait(script.Interval, ct);
                        }
                        continue;
                    }
                    bool success = false;
                    var watch = Stopwatch.StartNew();
                    using (var sample = s.IsImage ? Vision.Decode(Convert.FromBase64String(s.Picture)) : null)
                    {
                        if (sample != null && sample.Size != s.Area.Size) throw new ArgumentException("Kích thước mẫu khác với vùng đã lưu.");
                        do
                        {
                            slots?.Wait(ct);
                            try
                            {
                                using (var raw = adb.Capture(device, ct))
                                using (var frame = GameReader.Normalize(raw))
                                {
                                    success = Inspect(frame, s, sample, device, ct, out Rectangle hit);

                                    if (success)
                                    {
                                        if (!hit.IsEmpty) mark(hit);
                                        if (s.IsInput && !simulate)
                                        {
                                            ct.ThrowIfCancellationRequested();
                                            adb.Send(device, GameReader.Map(Middle(hit), raw.Size), null, 0, false, ct);
                                        }
                                        break;
                                    }
                                }
                            }
                            finally { slots?.Release(); }
                            if (simulate || watch.ElapsedMilliseconds >= s.Timeout) break;
                            Wait(Math.Min(400, (int)Math.Max(0, s.Timeout - watch.ElapsedMilliseconds)), ct);
                        } while (watch.ElapsedMilliseconds < s.Timeout);
                    }
                    if (!success)
                    {
                        if (s.OnMiss < 0)
                        {
                            string msg = "Không khớp ở bước " + (i + 1) + " (" + s.Caption + ").";
                            if (!simulate) throw new InvalidOperationException(msg);
                            log(msg + " Dừng kiểm tra những bước phụ thuộc.");
                            return;
                        }
                        log("Không khớp, bỏ qua " + s.OnMiss + " bước tiếp.");
                        i += s.OnMiss;
                    }
                    if (!simulate && s.IsInput && success) Wait(script.Interval, ct);
                }
                if (!simulate && (script.Loops == 0 || loop < script.Loops)) Wait(Math.Max(250, script.Interval), ct);
            }
        }
    }
}

