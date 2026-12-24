using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

using AutoDock.Models;
using AutoDock.Services;
namespace AutoDock.Infrastructure
{
    public sealed class Bridge : IBridge
    {
        public const string Game = GameReader.Package;
        public readonly string PathAdb;
        public Bridge(string path) { PathAdb = path; }

        static string RegistryValue(string key)
        {
            return Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\BlueStacks_nxt", key, null) as string;
        }

        public static string FindAdb()
        {
            string exe = Path.Combine(RegistryValue("InstallDir") ?? @"C:\Program Files\BlueStacks_nxt", "HD-Adb.exe");
            if (File.Exists(exe)) return exe;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                @"Android\Sdk\platform-tools\adb.exe");
        }

        public static List<Instance> Configured(IEnumerable<int> manual)
        {
            var map = new Dictionary<int, Instance>();
            var cfg = Path.Combine(RegistryValue("UserDefinedDir") ?? @"C:\ProgramData\BlueStacks_nxt", "bluestacks.conf");
            if (File.Exists(cfg))
            {
                var props = new Dictionary<string, string>();
                using (var fs = new FileStream(cfg, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fs))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        int i = line.IndexOf('=');
                        if (i > 0) props[line.Substring(0, i)] = line.Substring(i + 1).Trim('"');
                    }
                }
                foreach (var pair in props)
                {
                    var m = Regex.Match(pair.Key, @"^bst\.instance\.([^.]+)\.adb_port$");
                    if (!m.Success) continue;
                    string prefix = "bst.instance." + m.Groups[1].Value + ".";
                    props.TryGetValue(prefix + "status.adb_port", out string current);
                    props.TryGetValue(prefix + "display_name", out string name);
                    if (!int.TryParse(current, out int port) || port < 1 || port > 65535)
                        if (!int.TryParse(pair.Value, out port) || port < 1 || port > 65535) continue;
                    name = (name ?? m.Groups[1].Value).Replace("BlueStacks App Player", "BlueStacks");
                    map[port] = new Instance { Port = port, Name = name };
                }
            }
            if (map.Count == 0) map[5555] = new Instance { Port = 5555, Name = "BlueStacks" };
            foreach (int port in manual)
                if (!map.ContainsKey(port) && port > 0 && port <= 65535)
                    map[port] = new Instance { Port = port, Name = "Android" };
            return map.Values.OrderBy(d => d.Port).ToList();
        }

        public List<Instance> Scan(IEnumerable<int> ports, CancellationToken ct)
        {
            var list = Configured(ports);
            if (!File.Exists(PathAdb)) throw new IOException("Chưa tìm thấy ADB. Hãy chọn tệp HD-Adb.exe hoặc adb.exe.");
            var active = new HashSet<int>(IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(x => x.Port));
            foreach (var device in list.Where(d => active.Contains(d.Port)))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    Text("connect " + device.Serial, ct, 6500);
                    device.Online = Text("-s " + device.Serial + " get-state", ct) == "device";
                }
                catch (IOException) { device.Online = false; }
            }
            return list;
        }

        byte[] Execute(string arguments, CancellationToken ct, int timeout)
        {
            ct.ThrowIfCancellationRequested();
            var start = new ProcessStartInfo(PathAdb, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                StandardErrorEncoding = Encoding.UTF8
            };
            using (var p = new Process { StartInfo = start })
            using (var data = new MemoryStream())
            {
                p.Start();
                var error = p.StandardError.ReadToEndAsync();
                var copy = p.StandardOutput.BaseStream.CopyToAsync(data);
                var clock = Stopwatch.StartNew();
                try
                {
                    while (!p.WaitForExit(50))
                    {
                        ct.ThrowIfCancellationRequested();
                        if (clock.ElapsedMilliseconds > timeout) throw new IOException("ADB phản hồi quá chậm.");
                    }
                    ct.ThrowIfCancellationRequested();
                    if (!Task.WaitAll(new Task[] { copy, error }, 2500, ct)) throw new IOException("Chưa nhận đủ dữ liệu ADB.");
                    if (p.ExitCode != 0) throw new IOException("ADB: " + error.Result.Trim());
                    return data.ToArray();
                }
                finally
                {
                    try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { }
                }
            }
        }

        string Text(string args, CancellationToken ct, int timeout = 9000)
        {
            return Encoding.UTF8.GetString(Execute(args, ct, timeout)).Trim();
        }

        public string Focus(Instance device, CancellationToken ct)
        {
            string dumpsys = Text("-s " + device.Serial + " shell dumpsys window windows", ct);
            return Regex.Match(dumpsys, @"mCurrentFocus=[^\r\n]*?\s([a-zA-Z0-9_.]+)/").Groups[1].Value;
        }

        public void EnsureGame(Instance device, CancellationToken ct)
        {
            string current = Focus(device, ct);
            if (current != Game)
                throw new InvalidOperationException("Hãy mở game " + Game + ". Đang ở " + (current == "" ? "màn hình khác" : current) + ".");
        }

        public Size DisplaySize(Instance device, CancellationToken ct)
        {
            string info = Text("-s " + device.Serial + " shell dumpsys window displays", ct);
            var match = Regex.Match(info, @"\bcur=(\d+)x(\d+)");
            if (match.Success) return new Size(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value));
            match = Regex.Match(info, @"\breal (\d+) x (\d+)");
            if (match.Success) return new Size(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value));
            throw new IOException("Không xác định được kích thước màn hình từ Android. Đã dừng trước khi gửi thao tác.");
        }

        public Bitmap Capture(Instance device, CancellationToken ct)
        {
            EnsureGame(device, ct);
            byte[] bytes = Execute("-s " + device.Serial + " exec-out screencap -p", ct, 16000);
            if (bytes.Length < 24 || bytes[0] != 137 || bytes[1] != 80) throw new IOException("Không lấy được ảnh từ giả lập.");
            return Vision.Decode(bytes);
        }

        public string Info(Instance device, CancellationToken ct)
        {
            string start = "-s " + device.Serial + " shell ";
            string current = Focus(device, ct);
            string version = Regex.Match(Text(start + "dumpsys package " + Game, ct), @"versionName=([^\s]+)").Groups[1].Value;
            string android = Text(start + "getprop ro.build.version.release", ct);
            string model = Text(start + "getprop ro.product.model", ct);
            string size = Text(start + "wm size", ct);
            return device.Label + "\r\n\r\nAndroid " + android + "    •    " + model + "\r\n" + size + "\r\n\r\nGame    " + Game +
                "\r\nPhiên bản    " + version + "\r\nĐang mở    " + current + "\r\n\r\nWindows OCR    " + Vision.Languages();
        }

        public void Send(Instance d, Point a, Point? b, int ms, bool back, CancellationToken ct)
        {
            EnsureGame(d, ct);
            string cmd = back ? "keyevent 4" : b.HasValue ?
                $"swipe {a.X} {a.Y} {b.Value.X} {b.Value.Y} {ms}" : $"tap {a.X} {a.Y}";
            string output = Text("-s " + d.Serial + " shell input " + cmd, ct, 9000 + ms);
            if (Regex.IsMatch(output, "exception|error|denied", RegexOptions.IgnoreCase)) throw new IOException(output);
        }
    }
}


