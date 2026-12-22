using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

// Launch actual executables so the mutex and entry point are covered too.
// Every child uses --demo: no clipboard, tray, hotkey or persistent snippets.
internal static class StartupTests
{
    private const string DemoMutex = "Local\\ClipNest.1.Demo";
    private static readonly List<Process> children = new List<Process>();
    private static int passed;

    public static int Main(string[] args)
    {
        try
        {
            Assert(args.Length == 2, "Supply the new executable and a previous-version executable.");
            string currentPath = Path.GetFullPath(args[0]);
            string previousPath = Path.GetFullPath(args[1]);
            string currentVersion = VersionOf(currentPath);
            string previousVersion = VersionOf(previousPath);
            Assert(currentVersion != previousVersion, "The fixture must be an older version.");
            Mutex existing;
            if (Mutex.TryOpenExisting(DemoMutex, out existing))
            {
                existing.Dispose();
                throw new Exception("An existing demo preview is open. Close it before running startup tests; it was left untouched.");
            }

            Process current = Launch(currentPath);
            IntPtr handle = WaitWindow(current, false);
            Test("actual executable starts with its version in the window title and header", delegate
            {
                Assert(Caption(handle) == "ClipNest " + currentVersion + " — Preview", "Wrong running version in title.");
                Assert(Control(handle, "VersionText").Current.Name == "v" + currentVersion, "Version label is missing.");
            });
            Test("pinning in the launched executable moves an older clip above unpinned clips", delegate
            {
                AutomationElement list = Control(handle, "ClipList");
                AutomationElementCollection items = Items(list);
                Assert(items.Count == 4, "Demo history is missing.");
                Select(items[3]);
                Invoke(Control(handle, "PinButton"));
                Wait(delegate { AutomationElementCollection rows = Items(list); return rows.Count == 4 && IsSelected(rows[1]); }, "Pinned clip did not move up.");
                Assert(Control(handle, "PinButton").Current.Name == "Unpin", "Pin state did not change.");
                Invoke(Control(handle, "PinButton"));
                // ScrollIntoView can virtualize the first offscreen row. The oldest
                // clip must be last among the realized rows after it is unpinned.
                Wait(delegate { AutomationElementCollection rows = Items(list); return rows.Count >= 2 && IsSelected(rows[rows.Count - 1]); }, "Unpin did not restore recency.");
                Assert(Control(handle, "PinButton").Current.Name == "Pin" && Control(handle, "CountText").Current.Name == "4 / 20", "Unpin changed the history count or pin state.");
            });
            Test("opening the same version reuses its window and leaves history intact", delegate
            {
                Invoke(Control(handle, "HideButton"));
                Wait(delegate { return !IsWindowVisible(handle); }, "Demo window did not hide.");
                Process second = Launch(currentPath);
                Assert(second.WaitForExit(10000) && second.ExitCode == 0, "Same-version launch did not exit normally.");
                Wait(delegate { return IsWindowVisible(handle); }, "Existing window was not shown.");
                Assert(!current.HasExited && Control(handle, "CountText").Current.Name == "4 / 20", "Existing session was replaced.");
            });
            ExitDemo(current, handle);

            Process previous = Launch(previousPath);
            IntPtr previousHandle = WaitWindow(previous, false);
            Test("an older running version produces an explicit version conflict", delegate
            {
                CheckConflict(currentPath, previous, previousHandle, previousVersion, currentVersion);
            });
            Test("a hidden older version is identified and shown without closing its session", delegate
            {
                Invoke(Control(previousHandle, "HideButton"));
                Wait(delegate { return !IsWindowVisible(previousHandle); }, "Old demo did not hide.");
                CheckConflict(currentPath, previous, previousHandle, previousVersion, currentVersion);
                Wait(delegate { return IsWindowVisible(previousHandle); }, "Hidden old demo was not shown.");
                Assert(Items(Control(previousHandle, "ClipList")).Count == 4, "Old sample history was lost.");
            });
            ExitDemo(previous, previousHandle);

            Test("an unidentifiable mutex owner does not silently report a successful update", delegate
            {
                bool created;
                using (Mutex owner = new Mutex(true, DemoMutex, out created))
                {
                    Assert(created, "A demo unexpectedly started during the test.");
                    try
                    {
                        Process blocked = Launch(currentPath);
                        IntPtr dialog = WaitWindow(blocked, true);
                        string text = DialogText(dialog);
                        Assert(text.Contains("another version of ClipNest") && text.Contains("has not started"), "Unknown-version explanation missing.");
                        DismissConflict(blocked, dialog);
                    }
                    finally { owner.ReleaseMutex(); }
                }
            });
            Test("the new version starts normally after the previous version exits", delegate
            {
                Process restarted = Launch(currentPath);
                IntPtr restartedHandle = WaitWindow(restarted, false);
                Assert(Caption(restartedHandle).Contains(currentVersion), "New version did not start after exit.");
                ExitDemo(restarted, restartedHandle);
            });
            Console.WriteLine("PASS: " + passed + " executable startup tests.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error);
            return 1;
        }
        finally
        {
            // Only demo children created above are ever terminated on test failure.
            foreach (Process child in children)
            {
                try { if (!child.HasExited) { child.Kill(); child.WaitForExit(5000); } }
                catch (InvalidOperationException) { }
                child.Dispose();
            }
        }
    }

    private static string VersionOf(string path)
    {
        FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
        Assert(info.ProductName == "ClipNest", "Not a ClipNest executable: " + path);
        return new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart).ToString(3);
    }

    private static Process Launch(string path)
    {
        Process process = Process.Start(new ProcessStartInfo(path, "--demo")
        {
            UseShellExecute = false, CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Path.GetDirectoryName(path)
        });
        children.Add(process);
        return process;
    }

    private static void CheckConflict(string path, Process previous, IntPtr previousHandle, string oldVersion, string newVersion)
    {
        Process attempted = Launch(path);
        IntPtr dialog = WaitWindow(attempted, true);
        string text = DialogText(dialog);
        Assert(text.Contains("ClipNest " + oldVersion) && text.Contains("ClipNest " + newVersion)
            && text.Contains("has not started") && text.Contains("temporary history"), "Conflict did not explain versions and session lifetime.");
        DismissConflict(attempted, dialog);
        Assert(!previous.HasExited && IsWindowVisible(previousHandle), "Previous version's session was closed or left hidden.");
    }

    private static IntPtr WaitWindow(Process process, bool dialog)
    {
        IntPtr result = IntPtr.Zero;
        Wait(delegate
        {
            Assert(!process.HasExited, "Process exited before showing its " + (dialog ? "conflict dialog" : "window") + ".");
            EnumWindows(delegate(IntPtr handle, IntPtr data)
            {
                uint processId;
                GetWindowThreadProcessId(handle, out processId);
                if (processId != process.Id || !IsWindowVisible(handle)) return true;
                string caption = Caption(handle);
                StringBuilder name = new StringBuilder(256);
                GetClassName(handle, name, name.Capacity);
                if (dialog ? caption == "ClipNest version conflict" : caption.StartsWith("ClipNest", StringComparison.Ordinal) && name.ToString().StartsWith("HwndWrapper[", StringComparison.Ordinal))
                    result = handle;
                return result == IntPtr.Zero;
            }, IntPtr.Zero);
            return result != IntPtr.Zero;
        }, "Timed out waiting for " + (dialog ? "conflict dialog" : "main window") + ".");
        return result;
    }

    private static AutomationElement Control(IntPtr handle, string id)
    {
        AutomationElement control = null;
        Wait(delegate
        {
            control = AutomationElement.FromHandle(handle).FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.AutomationIdProperty, id));
            return control != null;
        }, "Missing control: " + id);
        return control;
    }

    private static AutomationElementCollection Items(AutomationElement list)
    { return list.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem)); }
    private static void Select(AutomationElement element)
    { ((SelectionItemPattern)element.GetCurrentPattern(SelectionItemPattern.Pattern)).Select(); }
    private static bool IsSelected(AutomationElement element)
    { return ((SelectionItemPattern)element.GetCurrentPattern(SelectionItemPattern.Pattern)).Current.IsSelected; }
    private static void Invoke(AutomationElement element)
    { ((InvokePattern)element.GetCurrentPattern(InvokePattern.Pattern)).Invoke(); }

    private static void ExitDemo(Process process, IntPtr handle)
    {
        Invoke(Control(handle, "MenuButton"));
        AutomationElement exit = null;
        Wait(delegate
        {
            // WPF context-menu popups are separate desktop children of this test process.
            foreach (AutomationElement top in AutomationElement.RootElement.FindAll(TreeScope.Children,
                new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id)))
            {
                exit = top.FindFirst(TreeScope.Descendants, new AndCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem),
                    new PropertyCondition(AutomationElement.NameProperty, "Exit and forget history")));
                if (exit != null) return true;
            }
            return false;
        }, "Exit menu not found for test-owned demo.");
        Invoke(exit);
        Assert(process.WaitForExit(10000) && process.ExitCode == 0, "Test-owned demo did not exit cleanly.");
    }

    private static string Caption(IntPtr handle)
    {
        StringBuilder text = new StringBuilder(1024);
        GetWindowText(handle, text, text.Capacity);
        return text.ToString();
    }
    private static string DialogText(IntPtr handle)
    {
        StringBuilder text = new StringBuilder();
        EnumChildWindows(handle, delegate(IntPtr child, IntPtr unused) { text.AppendLine(Caption(child)); return true; }, IntPtr.Zero);
        return text.ToString();
    }
    private static void DismissConflict(Process process, IntPtr dialog)
    {
        uint owner;
        GetWindowThreadProcessId(dialog, out owner);
        Assert(owner == process.Id && Caption(dialog) == "ClipNest version conflict", "Unexpected conflict dialog owner or title");
        AutomationElement ok = AutomationElement.FromHandle(dialog).FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
        Assert(ok != null, "Conflict dialog OK button is missing");
        Console.WriteLine("Acknowledging demo conflict via " + ok.Current.Name + " / " + ok.Current.AutomationId);
        Invoke(ok);
        if (!process.WaitForExit(10000))
        {
            EnumWindows(delegate(IntPtr handle, IntPtr data)
            {
                uint pid;
                GetWindowThreadProcessId(handle, out pid);
                if (pid == process.Id) Console.WriteLine("Remaining demo window: " + Caption(handle) + " visible=" + IsWindowVisible(handle));
                return true;
            }, IntPtr.Zero);
            throw new Exception("The demo did not exit after its conflict dialog was acknowledged.");
        }
        Assert(process.ExitCode == 2, "Expected conflict exit code 2, got " + process.ExitCode);
    }
    private static void Wait(Func<bool> condition, string failure)
    {
        Stopwatch watch = Stopwatch.StartNew();
        do
        {
            try { if (condition()) return; }
            catch (ElementNotAvailableException) { } // A list refresh replaces the row automation peers.
            Thread.Sleep(50);
        } while (watch.ElapsedMilliseconds < 10000);
        throw new Exception(failure);
    }
    private static void Test(string name, Action action)
    { action(); passed++; Console.WriteLine("PASS " + name); }
    private static void Assert(bool condition, string message)
    { if (!condition) throw new Exception(message); }

    private delegate bool WindowCallback(IntPtr handle, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, WindowCallback callback, IntPtr data);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr handle, StringBuilder text, int length);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr handle, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr handle);
}
