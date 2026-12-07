using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ClipNest
{
    /// <summary>Identifies the actual window behind the legacy single-instance mutex.</summary>
    internal sealed class RunningInstance
    {
        internal IntPtr Handle;
        internal int ProcessId;
        internal Version Version;

        internal static RunningInstance Find(bool demo)
        {
            int ownId = Process.GetCurrentProcess().Id;
            RunningInstance found = null;
            // A concurrently starting instance can own the mutex before its window exists.
            for (int attempt = 0; attempt < 20 && found == null; attempt++)
            {
                Native.EnumWindows(delegate(IntPtr handle, IntPtr unused)
                {
                    uint processId;
                    Native.GetWindowThreadProcessId(handle, out processId);
                    if (processId == ownId) return true;
                    StringBuilder className = new StringBuilder(256);
                    Native.GetClassName(handle, className, className.Capacity);
                    if (!className.ToString().StartsWith("HwndWrapper[", StringComparison.Ordinal)) return true;
                    StringBuilder title = new StringBuilder(256);
                    Native.GetWindowText(handle, title, title.Capacity);
                    string caption = title.ToString();
                    if (!caption.StartsWith("ClipNest", StringComparison.Ordinal)
                        || caption.Contains("Preview") != demo) return true;
                    found = new RunningInstance { Handle = handle, ProcessId = (int)processId, Version = ReadVersion(processId) };
                    return false;
                }, IntPtr.Zero);
                if (found == null && attempt < 19) Thread.Sleep(100);
            }
            return found;
        }

        internal void Show(uint message, bool demo)
        {
            Native.AllowSetForegroundWindow((uint)ProcessId);
            Native.PostMessage(Handle, message, new IntPtr(demo ? 1 : 0), IntPtr.Zero);
        }

        internal static void ShowUnknown(uint message, bool demo)
        { Native.PostMessage(new IntPtr(0xffff), message, new IntPtr(demo ? 1 : 0), IntPtr.Zero); }

        private static Version ReadVersion(uint processId)
        {
            // Query only the image path, including for hidden tray windows.
            IntPtr process = Native.OpenProcess(0x1000, false, processId);
            if (process == IntPtr.Zero) return null;
            try
            {
                StringBuilder path = new StringBuilder(32768);
                int length = path.Capacity;
                if (!Native.QueryFullProcessImageName(process, 0, path, ref length)) return null;
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(path.ToString());
                if (!String.Equals(info.ProductName, "ClipNest", StringComparison.Ordinal)) return null;
                return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart);
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is System.ComponentModel.Win32Exception
                    || error is UnauthorizedAccessException || error is ArgumentException)) throw;
                return null;
            }
            finally { Native.CloseHandle(process); }
        }

        private static class Native
        {
            internal delegate bool WindowCallback(IntPtr handle, IntPtr data);
            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool EnumWindows(WindowCallback callback, IntPtr data);
            [DllImport("user32.dll")]
            internal static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            internal static extern int GetWindowText(IntPtr handle, StringBuilder text, int length);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)]
            internal static extern int GetClassName(IntPtr handle, StringBuilder text, int length);
            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool AllowSetForegroundWindow(uint processId);
            [DllImport("user32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool PostMessage(IntPtr handle, uint message, IntPtr wparam, IntPtr lparam);
            [DllImport("kernel32.dll")]
            internal static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int length);
            [DllImport("kernel32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool CloseHandle(IntPtr handle);
        }
    }
}
