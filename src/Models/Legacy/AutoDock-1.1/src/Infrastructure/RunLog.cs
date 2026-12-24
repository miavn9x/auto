using System;
using System.IO;
using System.Text;

namespace AutoDock.Infrastructure
{
    public static class RunLog
    {
        public static string DirectoryPath
        {
            get
            {
                var path = Path.GetFullPath(Path.Combine(Files.Root, @"..\.."));
                return File.Exists(Path.Combine(path, "AutoDock.sln")) ?
                    Path.Combine(path, "doc", "logs") : Path.Combine(Files.Folder, "logs");
            }
        }
        static readonly object gate = new object();
        public static string Write(string message)
        {
            lock (gate)
            {
                try
                {
                    Directory.CreateDirectory(DirectoryPath);
                    var path = Path.Combine(DirectoryPath, DateTime.Now.ToString("yyyy-MM-dd") + ".log");
                    File.AppendAllText(path, message + Environment.NewLine, new UTF8Encoding(true));
                    return null;
                }
                catch (Exception e) { return e.Message; }
            }
        }
    }
}
