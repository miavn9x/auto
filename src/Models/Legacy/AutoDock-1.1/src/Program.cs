using System;
using System.Threading;
using System.Windows.Forms;
using AutoDock.Views;
using AutoDock.Infrastructure;

[assembly: System.Reflection.AssemblyTitle("AutoDock")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]

namespace AutoDock
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => Report(e.Exception);
            ThreadPool.GetMinThreads(out int workers, out int io);
            ThreadPool.SetMinThreads(Math.Max(24, workers), io);
            try { Application.Run(new MainWindow()); }
            catch (Exception ex) { Report(ex); }
        }

        static void Report(Exception e)
        {
            RunLog.Write(DateTime.Now + "    " + e);
            MessageBox.Show(e.Message, "AutoDock", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
