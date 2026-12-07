using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("ClipNest")]
[assembly: AssemblyDescription("A temporary, private clipboard shelf for Windows")]
[assembly: AssemblyCompany("ClipNest")]
[assembly: AssemblyProduct("ClipNest")]
[assembly: AssemblyVersion("1.2.2.0")]
[assembly: AssemblyFileVersion("1.2.2.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace ClipNest
{
    internal static class App
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string value);
        internal static readonly uint ShowMessage = RegisterWindowMessage("ClipNest.Show.1");
        internal static readonly Version CurrentVersion = Assembly.GetExecutingAssembly().GetName().Version;
        internal static string VersionText { get { return CurrentVersion.ToString(3); } }

        [STAThread]
        public static int Main(string[] args)
        {
            bool demo = Array.IndexOf(args, "--demo") >= 0;
            bool created;
            using (Mutex mutex = new Mutex(true, "Local\\ClipNest.1" + (demo ? ".Demo" : ""), out created))
            {
                if (!created)
                {
                    RunningInstance running = RunningInstance.Find(demo);
                    if (running != null) running.Show(ShowMessage, demo);
                    else RunningInstance.ShowUnknown(ShowMessage, demo);
                    if (running != null && running.Version != null && running.Version.Equals(CurrentVersion)) return 0;
                    string runningText = running == null || running.Version == null ? "another version of ClipNest" : "ClipNest " + running.Version.ToString(3);
                    MessageBox.Show("You opened ClipNest " + VersionText + ", but " + runningText + " is already running.\n\nThe newly opened version has not started.\n\nChoose Exit and forget history from the running app's tray menu, then open this version again. Exiting clears that app's temporary history; saved snippets and the current Windows clipboard remain.\n\nNo running app has been closed automatically.", "ClipNest version conflict", MessageBoxButton.OK, MessageBoxImage.Information);
                    return 2;
                }
                try
                {
                    Application application = new Application();
                    application.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    MainWindow window = new MainWindow(demo);
                    application.Run(window);
                    return 0;
                }
                catch (Exception)
                {
                    MessageBox.Show("ClipNest could not start. It requires Windows 10 or 11 with .NET Framework 4.8. No clipboard history was saved.", "ClipNest", MessageBoxButton.OK, MessageBoxImage.Error);
                    return 1;
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }
}
