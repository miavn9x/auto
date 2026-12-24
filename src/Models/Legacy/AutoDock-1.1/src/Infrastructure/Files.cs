using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using AutoDock.Models;

namespace AutoDock.Infrastructure
{
    public static class Files
    {
        public static string Root => AppDomain.CurrentDomain.BaseDirectory;
        public static string Folder => Path.Combine(Root, "Data");
        public static string SampleDir => Path.Combine(Root, "Samples");
        public static string Settings => Path.Combine(Folder, "preferences.json");
        static JavaScriptSerializer Json() => new JavaScriptSerializer { MaxJsonLength = 24000000, RecursionLimit = 16 };
        public static void Save(string path, object data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, Json().Serialize(data), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static Script Read(string path)
        {
            if (new FileInfo(path).Length > 96000000) throw new InvalidDataException("Tệp kịch bản quá lớn.");
            var script = Json().Deserialize<Script>(File.ReadAllText(path));
            if (script == null) throw new InvalidDataException("Kịch bản rỗng.");
            script.Validate();
            return script;
        }
        public static Preferences LoadPreferences()
        {
            if (File.Exists(Settings))
            {
                try
                {
                    var p = Json().Deserialize<Preferences>(File.ReadAllText(Settings));
                    if (p != null && p.OtherPorts != null && !string.IsNullOrEmpty(p.Adb)) return p;
                }
                catch (Exception) { }
            }
            return new Preferences { Adb = Bridge.FindAdb() };
        }

        public static void Export(string path, IEnumerable<Reading> readings)
        {
            using (var f = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                f.WriteLine("Thời gian,Giả lập,Chỉ số,Giá trị");
                foreach (var r in readings)
                    f.WriteLine(string.Join(",", new[] { r.Time.ToString("yyyy-MM-dd HH:mm:ss"), r.Device, r.Key, r.Value }.Select(Cell)));
            }
        }

        static string Cell(string s)
        {
            if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}
