using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClipNest;

internal static class UiSmokeTests
{
    private static MainWindow window;
    private static FrameworkElement root;
    private static ListBox list;
    private static TextBox editor;
    private static TextBox search;
    private static int passed;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wparam, IntPtr lparam);

    [STAThread]
    public static int Main(string[] args)
    {
        Application application = null;
        try
        {
            // Demo mode never reads or writes the Windows clipboard and creates no tray icon.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
            application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            window = new MainWindow(true);
            window.Left = 60;
            window.Top = 40;
            window.Show();
            Pump();
            root = (FrameworkElement)window.Content;
            list = Find<ListBox>("ClipList");
            editor = Find<TextBox>("Editor");
            search = Find<TextBox>("SearchBox");

            Test("demo opens with four sample clips and editable selection", delegate
            {
                Assert(window.IsVisible && list.Items.Count == 4, "Initial window or sample history missing");
                string version = typeof(MainWindow).Assembly.GetName().Version.ToString(3);
                Assert(window.Title == "ClipNest " + version + " — Preview" && Find<TextBlock>("VersionText").Text == "v" + version,
                    "The running build version is not visible");
                Assert(Find<TextBlock>("CountText").Text == "4 / 20", "Count label incorrect");
                Assert(Selected().Kind == ClipKind.Text && Selected().IsPinned, "Initial sample selection missing");
                Assert(!editor.IsReadOnly && editor.Text.Contains("next big idea"), "Text editor not initialized");
            });

            string screenshot = args.Length > 0 ? args[0] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ClipNest-preview.png");
            Capture(screenshot);
            Console.WriteLine("SCREENSHOT " + Path.GetFullPath(screenshot));

            Test("transparency fades rendered window, preserves resizing and history, and resets", delegate
            {
                Slider slider = Find<Slider>("TransparencySlider");
                Assert(slider.Value == 0 && !Find<Button>("ResetTransparencyButton").IsEnabled, "Window did not start fully opaque");
                Guid selectedId = Selected().Id;
                slider.Value = 50;
                Pump();
                IntPtr handle = new WindowInteropHelper(window).Handle;
                Assert(window.AllowsTransparency && window.Opacity == 0.5 && RenderedAlpha() == 128,
                    "The window content did not render with 50% alpha");
                Assert(Find<TextBlock>("TransparencyValue").Text == "50%", "Transparency percentage is incorrect");
                Point edge = window.PointToScreen(new Point(2, window.ActualHeight / 2));
                int position = ((int)edge.Y << 16) | ((int)edge.X & 0xffff);
                int hit = SendMessage(handle, 0x0084, IntPtr.Zero, new IntPtr(position)).ToInt32();
                Assert(hit == 10, "The transparent window lost its left resize handle: hit=" + hit);
                window.Hide(); window.Show(); Pump();
                Assert(window.Opacity == 0.5 && RenderedAlpha() == 128,
                    "Transparency was lost when reopening the window");
                slider.Value = 100;
                Pump();
                Assert(slider.Value == 70 && window.Opacity >= 0.29 && RenderedAlpha() > 0,
                    "Transparency allowed an invisible window");
                Click("ResetTransparencyButton");
                Assert(slider.Value == 0 && window.Opacity == 1 && RenderedAlpha() == 255,
                    "Reset did not restore a fully opaque window");
                Assert(Selected().Id == selectedId && list.Items.Count == 4, "Changing transparency disturbed clipboard history");
            });

            Test("image filter renders the selected image", delegate
            {
                Click("ImageFilter");
                Assert(list.Items.Count == 1 && Selected().Kind == ClipKind.Image, "Image filtering failed");
                Image image = Find<Image>("ImagePreview");
                Assert(image.Visibility == Visibility.Visible && image.Source != null, "Image preview missing");
                Assert(editor.Visibility == Visibility.Collapsed, "Text editor remained visible for image");
            });

            Test("file filter shows readonly original paths", delegate
            {
                Click("FilesFilter");
                Assert(list.Items.Count == 1 && Selected().Kind == ClipKind.Files, "File filtering failed");
                Assert(editor.IsReadOnly && editor.Text.Contains(@"C:\Projects\Brand refresh\Moodboard.pdf") && editor.Text.Contains("Palette.png"), "File references not displayed");
            });

            Test("text filter and empty search results update controls", delegate
            {
                Click("TextFilter");
                Assert(list.Items.Count == 2, "Text filtering failed");
                search.Text = "no-clip-matches-this-phrase";
                Pump();
                Assert(list.Items.Count == 0 && Find<StackPanel>("EmptyPanel").Visibility == Visibility.Visible, "No-results state missing");
                Assert(!Find<Button>("CopyButton").IsEnabled && !Find<Button>("DeleteButton").IsEnabled, "Selection actions remained enabled");
                search.Clear();
                Click("AllFilter");
                Assert(list.Items.Count == 4, "Search clear did not restore history");
            });

            Test("Unicode text edits save without changing identity or order", delegate
            {
                Guid id = Selected().Id;
                editor.Text = "Edited text \u4e2d\u6587 \ud83d\udc4b\nA second line.";
                Pump();
                Assert(Selected().Text == editor.Text && Selected().Id == id && list.SelectedIndex == 0, "Edit did not save in place");
                Assert(((ClipRow)list.SelectedItem).Preview.Contains("Edited text"), "Card preview did not update");
            });

            Test("empty edits stay in history and cannot be copied", delegate
            {
                Guid id = Selected().Id;
                editor.Clear();
                Pump();
                Assert(Selected().Id == id && Selected().Text.Length == 0 && list.Items.Count == 4, "Empty edit was not saved");
                Assert(!Find<Button>("CopyButton").IsEnabled, "Empty-text copy remained enabled");
                editor.Text = "Restored sample text";
                Assert(Find<Button>("CopyButton").IsEnabled, "Copy did not re-enable after typing");
            });

            Test("pins move above recent clips and unpin restores recency without disturbing edits", delegate
            {
                bool before = Selected().IsPinned;
                Click("PinButton");
                Assert(Selected().IsPinned != before && list.Items.Count == 4, "Pin did not toggle");
                Assert((string)Find<Button>("PinButton").Content == (Selected().IsPinned ? "Unpin" : "Pin"), "Pin action label incorrect");
                Click("PinButton");
                Assert(Selected().IsPinned == before, "Pin restore failed");

                list.SelectedIndex = 3; Pump();
                Guid olderId = Selected().Id;
                string olderText = editor.Text;
                editor.CaretIndex = 4;
                Click("PinButton");
                Assert(Selected().Id == olderId && list.SelectedIndex == 1, "Older pin did not move above newer unpinned clips");
                Assert(((ClipRow)list.Items[0]).Entry.IsPinned && ((ClipRow)list.Items[1]).Entry.IsPinned
                    && !((ClipRow)list.Items[2]).Entry.IsPinned && !((ClipRow)list.Items[3]).Entry.IsPinned, "Pinned grouping is incorrect");
                Assert(editor.Text == olderText && editor.CaretIndex == 4 && list.Items.Count == 4, "Pinning disturbed the editor or history count");
                Click("TextFilter");
                Assert(list.Items.Count == 2 && ((ClipRow)list.Items[0]).Entry.IsPinned && Selected().Id == olderId, "Type filter lost pin order or selection");
                search.Text = "Meeting notes"; Pump();
                Assert(list.Items.Count == 1 && Selected().Id == olderId, "Search did not respect the pinned result");
                search.Clear(); Click("AllFilter");
                Click("PinButton");
                Assert(Selected().Id == olderId && list.SelectedIndex == 3 && editor.CaretIndex == 4, "Unpin did not restore the original recency or caret");
                list.SelectedIndex = 0; Pump();
            });

            Test("pin menu moves the selected clip and disables moves past either end", delegate
            {
                list.SelectedIndex = 3; Pump(); Click("PinButton");
                Guid id = Selected().Id;
                MethodInfo menuFactory = typeof(MainWindow).GetMethod("CreateClipMenu", BindingFlags.Instance | BindingFlags.NonPublic);
                ContextMenu menu = (ContextMenu)menuFactory.Invoke(window, null);
                MenuItem up = PinMenuItem(menu, "Move pin up");
                Assert(up.IsEnabled && !PinMenuItem(menu, "Move pin down").IsEnabled, "Bottom pin offered a move past the end");
                up.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
                Assert(list.SelectedIndex == 0 && Selected().Id == id, "Menu move lost selection");
                menu = (ContextMenu)menuFactory.Invoke(window, null);
                Assert(!PinMenuItem(menu, "Move pin up").IsEnabled, "First pin can move past the start");
                PinMenuItem(menu, "Move pin down").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
                Assert(list.SelectedIndex == 1 && Selected().Id == id, "Menu did not move pin down");
                Click("PinButton"); list.SelectedIndex = 0; Pump();
            });

            Test("switching clips clears text undo from the previous clip", delegate
            {
                editor.AppendText(" changed");
                list.SelectedIndex = 3;
                Pump();
                Assert(Selected().Kind == ClipKind.Text && editor.Text.StartsWith("Meeting notes"), "Other text clip was not selected");
                Assert(!editor.CanUndo, "Undo stack leaked between clips");
                editor.Undo();
                Assert(editor.Text.StartsWith("Meeting notes"), "Undo restored another clip's text");
            });

            Test("new and repeated captures stay below pins and preserve active editing", delegate
            {
                editor.Text = "Keep my current selection";
                editor.CaretIndex = 7;
                Guid id = Selected().Id;
                MethodInfo capture = typeof(MainWindow).GetMethod("OnCaptured", BindingFlags.Instance | BindingFlags.NonPublic);
                capture.Invoke(window, new object[] { ClipEntry.FromText("Synthetic incoming clip") });
                Pump();
                Assert(list.Items.Count == 5 && Selected().Id == id, "Incoming clip stole selection");
                Assert(editor.Text == "Keep my current selection" && editor.CaretIndex == 7, "Incoming clip reset editor");
                Assert(((ClipRow)list.Items[0]).Entry.IsPinned && ((ClipRow)list.Items[1]).Entry.Text == "Synthetic incoming clip", "New capture displaced the pinned clip");
                capture.Invoke(window, new object[] { ClipEntry.FromText("Synthetic incoming clip") }); Pump();
                Assert(list.Items.Count == 5 && ((ClipRow)list.Items[0]).Entry.IsPinned && ((ClipRow)list.Items[1]).Entry.Text == "Synthetic incoming clip", "Repeated capture escaped its unpinned group");
                Assert(Selected().Id == id && editor.CaretIndex == 7, "Repeated capture disturbed the active edit");
            });

            Test("copy in demo mode does not create a clipboard bridge", delegate
            {
                Click("CopyButton");
                Assert(Find<TextBlock>("StatusText").Text.Contains("untouched"), "Demo copy was not suppressed");
                Assert(typeof(MainWindow).GetField("bridge", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window) == null, "Demo created a clipboard bridge");
                Assert(typeof(MainWindow).GetField("tray", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window) == null, "Demo created a tray icon");
            });

            Test("delete updates selection and total count", delegate
            {
                Guid removed = Selected().Id;
                Click("DeleteButton");
                Assert(list.Items.Count == 4 && Selected().Id != removed, "Delete did not remove selected clip");
                Assert(Find<TextBlock>("CountText").Text == "4 / 20", "Delete count label incorrect");
            });

            Test("always-on-top and pause controls toggle", delegate
            {
                bool original = window.Topmost;
                Click("FloatButton");
                Assert(window.Topmost != original, "Float control did not toggle");
                Click("FloatButton");
                Click("PauseButton");
                Assert((string)Find<Button>("PauseButton").Content == "Resume", "Pause action label incorrect");
                Click("PauseButton");
                Assert((string)Find<Button>("PauseButton").Content == "Pause", "Resume action label incorrect");
            });

            Test("minimum size keeps primary controls inside the window", delegate
            {
                window.Width = window.MinWidth;
                window.Height = window.MinHeight;
                Pump();
                foreach (string name in new[] { "VersionText", "FloatButton", "HideButton", "SearchBox", "ClipList", "CopyButton", "ClearButton", "Editor", "TransparencySlider", "ResetTransparencyButton", "SnippetsButton", "SaveToLibraryButton" })
                    AssertWithin(Find<FrameworkElement>(name), name);
                Point versionRight = Find<TextBlock>("VersionText").TranslatePoint(new Point(Find<TextBlock>("VersionText").ActualWidth, 0), root);
                Point controlsLeft = Find<Button>("FloatButton").TranslatePoint(new Point(0, 0), root);
                Assert(versionRight.X + 5 <= controlsLeft.X, "Version label overlaps title bar controls");
                Assert(list.ActualHeight >= 70, "History list collapsed at minimum size");
            });

            Test("snippet library opens separately from temporary history", delegate
            {
                Click("SnippetsButton");
                Assert(Find<TextBlock>("ViewTitle").Text == "Snippet library", "Library heading missing");
                Assert(Library<ListBox>("SnippetList").Items.Count == 2, "Demo snippets not loaded");
                Assert(Find<Grid>("HistoryListPanel").Visibility == Visibility.Collapsed && Find<Button>("ClearButton").Visibility == Visibility.Collapsed, "History actions leaked into library");
                Assert(list.Items.Count == 4, "Library switch changed history");
                window.Width = 490; window.Height = 820; Pump();
                Capture(Path.Combine(Path.GetDirectoryName(screenshot), "ClipNest-snippets.png"));
                window.Width = window.MinWidth; window.Height = window.MinHeight; Pump();
            });

            Test("snippet create, edit and validation use explicit Save", delegate
            {
                LibraryClick("NewSnippetButton");
                Library<TextBox>("SnippetTitleBox").Text = "Reusable greeting";
                Library<TextBox>("SnippetContentBox").Text = "Hello 你好 👋\nSecond line";
                Assert(Library<ListBox>("SnippetList").Items.Count == 2, "Draft was saved before Save");
                LibraryClick("SaveSnippetButton");
                ListBox snippets = Library<ListBox>("SnippetList");
                Guid id = ((Snippet)snippets.SelectedItem).Id;
                Assert(snippets.Items.Count == 3 && ((Snippet)snippets.SelectedItem).Content.Contains("你好"), "New snippet did not save");
                Library<TextBox>("SnippetTitleBox").Text = " ";
                LibraryClick("SaveSnippetButton");
                Assert(((Snippet)snippets.SelectedItem).Title == "Reusable greeting", "Invalid title overwrote saved snippet");
                Library<TextBox>("SnippetTitleBox").Text = "Edited greeting";
                LibraryClick("SaveSnippetButton");
                Assert(((Snippet)snippets.SelectedItem).Id == id && snippets.Items.Count == 3, "Edit created a duplicate");
            });

            Test("snippet search matches titles and full content without deleting entries", delegate
            {
                search.Text = "Edited greeting"; Pump();
                Assert(Library<ListBox>("SnippetList").Items.Count == 1, "Title search failed");
                search.Text = "second line"; Pump();
                Assert(Library<ListBox>("SnippetList").Items.Count == 1, "Full-text search failed");
                search.Text = "no-snippet-has-this"; Pump();
                Assert(Library<ListBox>("SnippetList").Items.Count == 0, "Empty snippet search failed");
                search.Clear(); Pump();
                Assert(Library<ListBox>("SnippetList").Items.Count == 3, "Search lost snippets");
            });

            Test("snippet quick-copy button uses demo clipboard protection", delegate
            {
                ListBox snippets = Library<ListBox>("SnippetList");
                snippets.ScrollIntoView(snippets.Items[0]); Pump();
                ListBoxItem item = (ListBoxItem)snippets.ItemContainerGenerator.ContainerFromIndex(0);
                Button quickCopy = VisualChild<Button>(item);
                Assert(quickCopy != null && (string)quickCopy.Tag == "QuickCopy", "Quick-copy button missing");
                quickCopy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
                Assert(Find<TextBlock>("StatusText").Text.Contains("untouched"), "Quick copy did not reach the guarded clipboard action");
                Assert(snippets.Items.Count == 3, "Copy changed library entries");
            });

            Test("save from history deduplicates and incoming clips preserve a snippet draft", delegate
            {
                Click("AllFilter");
                string clip = Selected().Text;
                Click("SaveToLibraryButton");
                Assert(Library<ListBox>("SnippetList").Items.Count == 4 && Library<TextBox>("SnippetContentBox").Text == clip, "History text was not saved as a snippet");
                Click("AllFilter"); Click("SaveToLibraryButton");
                Assert(Library<ListBox>("SnippetList").Items.Count == 4, "Repeated save duplicated the snippet");
                Library<TextBox>("SnippetContentBox").AppendText("\nDraft survives capture");
                string draft = Library<TextBox>("SnippetContentBox").Text;
                typeof(MainWindow).GetMethod("OnCaptured", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { ClipEntry.FromText("Incoming while snippets are open") });
                Pump();
                Assert(Library<TextBox>("SnippetContentBox").Text == draft && Find<TextBlock>("CountText").Text == "4 / 500", "Capture disturbed snippet editing");
                LibraryClick("SaveSnippetButton");
            });

            Test("snippet controls fit minimum window size", delegate
            {
                foreach (string name in new[] { "NewSnippetButton", "SnippetList", "SnippetTitleBox", "SnippetContentBox", "SaveSnippetButton", "CopySnippetButton" })
                    AssertWithin(Library<FrameworkElement>(name), name);
                window.Width = 490; window.Height = 820; Pump();
                Click("AllFilter");
            });

            Test("close control hides the window and it can reopen", delegate
            {
                int before = list.Items.Count;
                Click("HideButton");
                Assert(!window.IsVisible, "Close control did not hide window");
                window.Show();
                Pump();
                Assert(window.IsVisible && list.Items.Count == before, "Hidden window could not reopen with history");
            });

            Test("exit clears visible history and image references", delegate
            {
                window.ExitApp();
                Pump();
                Assert(!window.IsVisible && list.Items.Count == 0 && editor.Text.Length == 0, "Exit retained visible history");
                Assert(Find<Image>("ImagePreview").Source == null, "Exit retained image preview");
                window = null;
            });

            TestPinDragging(screenshot);

            Test("production startup registers native listener and creates tray without importing clipboard", delegate
            {
                window = new MainWindow(false, null);
                window.Show();
                ClipboardBridge bridge = (ClipboardBridge)typeof(MainWindow).GetField("bridge", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                // Pause before pumping any clipboard events; never read or change clipboard content.
                bridge.IsPaused = true;
                Assert(bridge.IsListening, "Production native listener failed to register");
                Assert(typeof(MainWindow).GetField("tray", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window) != null, "Production tray was not created");
                root = (FrameworkElement)window.Content;
                Assert(Find<ListBox>("ClipList").Items.Count == 0, "Startup imported pre-existing clipboard");
                Console.WriteLine("Native hotkey registration: " + bridge.HotkeyRegistered + " " + bridge.HotkeyText);
                window.ExitApp();
                Assert(!bridge.IsListening && !bridge.HotkeyRegistered, "Native resources not released on exit");
                window = null;
            });

            Console.WriteLine("PASS: " + passed + " UI smoke tests.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error);
            return 1;
        }
        finally
        {
            if (window != null) window.ExitApp();
            if (application != null) application.Shutdown();
        }
    }

    private static MenuItem PinMenuItem(ContextMenu menu, string title)
    {
        foreach (object entry in menu.Items)
        {
            MenuItem item = entry as MenuItem;
            if (item != null && (string)item.Header == title) return item;
        }
        throw new Exception("Missing context menu command " + title);
    }

    private static Point pointer;

    // Hit-test real cards and route WPF mouse events without moving the desktop pointer.
    private static void Pointer(RoutedEvent action, Point point)
    {
        pointer = point;
        UIElement target = Mouse.Captured as UIElement ?? list.InputHitTest(point) as UIElement ?? list;
        MouseEventArgs args = action == Mouse.PreviewMouseMoveEvent
            ? new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
            : new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left);
        args.RoutedEvent = action;
        target.RaiseEvent(args);
        Pump();
    }

    private static Point CardPoint(int index, double fraction)
    {
        ListBoxItem item = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(index);
        return item.TranslatePoint(new Point(item.ActualWidth * fraction, 21), list);
    }

    private static Guid RowId(int index) { return ((ClipRow)list.Items[index]).Entry.Id; }

    private static void TestPinDragging(string screenshot)
    {
        window = new MainWindow(true) { Left = 60, Top = 40 };
        window.Show(); window.Activate(); Pump();
        root = (FrameworkElement)window.Content;
        list = Find<ListBox>("ClipList");
        editor = Find<TextBox>("Editor");
        search = Find<TextBox>("SearchBox");
        Border marker = Find<Border>("PinDropIndicator");
        object gesture = typeof(MainWindow).GetField("pinDrag", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
        gesture.GetType().GetProperty("PointerPosition", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(gesture, new Func<Point>(delegate { return pointer; }), null);
        ScrollViewer scroll = VisualChild<ScrollViewer>(list);
        Guid first = RowId(0), last = RowId(3);
        list.SelectedIndex = 3; Pump(); Click("PinButton");
        scroll.ScrollToTop(); Pump();
        editor.CaretIndex = 4;
        Test("mouse drag moves a pinned card up with a visible insertion line and keeps the caret", delegate
        {
            Assert(((ClipRow)list.Items[0]).CanReorder && ((ClipRow)list.Items[1]).CanReorder &&
                !((ClipRow)list.Items[2]).CanReorder, "Grip availability does not match pinned rows");
            Capture(Path.Combine(Path.GetDirectoryName(screenshot), "ClipNest-pins.png"));
            Point from = CardPoint(1, 0.96), to = CardPoint(0, 0.96);
            Pointer(Mouse.PreviewMouseDownEvent, from);
            Assert(list.IsMouseCaptureWithin, "Pinned card press did not start tracking");
            Pointer(Mouse.PreviewMouseMoveEvent, to);
            Assert(marker.IsVisible && RowId(0) == first, "Insertion preview missing or order changed too soon");
            Capture(Path.Combine(Path.GetDirectoryName(screenshot), "ClipNest-drag.png"));
            Pointer(Mouse.PreviewMouseUpEvent, to);
            Assert(RowId(0) == last && RowId(1) == first && Selected().Id == last, "Upward drop failed");
            Assert(!list.IsMouseCaptureWithin && !marker.IsVisible && editor.CaretIndex == 4, "Drop left drag state or lost the caret");
        });
        Test("a drag down changes only the pins and survives filtering, edits and new captures", delegate
        {
            Point from = CardPoint(0, 0.40), to = CardPoint(1, 0.40);
            Pointer(Mouse.PreviewMouseDownEvent, from); Pointer(Mouse.PreviewMouseMoveEvent, to); Pointer(Mouse.PreviewMouseUpEvent, to);
            Assert(RowId(0) == first && RowId(1) == last && Selected().Id == last, "Downward drop failed");
            editor.Text = "Updated bottom pin"; Pump();
            search.Text = "updated bottom"; Pump();
            Assert(list.Items.Count == 1 && !((ClipRow)list.Items[0]).CanReorder, "A lone pin offered a drag grip");
            search.Clear(); Click("TextFilter"); Click("AllFilter");
            MethodInfo capture = typeof(MainWindow).GetMethod("OnCaptured", BindingFlags.Instance | BindingFlags.NonPublic);
            capture.Invoke(window, new object[] { ClipEntry.FromText("Incoming during test") });
            capture.Invoke(window, new object[] { ClipEntry.FromText("Updated bottom pin") });
            Pump();
            Assert(RowId(0) == first && RowId(1) == last && Selected().Id == last && list.Items.Count == 5,
                "Refresh or repeated capture overrode manual pin order");
        });
        Test("small movements, Escape, unpinned targets and dropping outside the list cancel safely", delegate
        {
            scroll.ScrollToTop(); Pump();
            Point from = CardPoint(0, 0.20);
            Point jitter = new Point(from.X, from.Y + 1);
            Pointer(Mouse.PreviewMouseDownEvent, from); Pointer(Mouse.PreviewMouseMoveEvent, jitter); Pointer(Mouse.PreviewMouseUpEvent, jitter);
            Assert(!marker.IsVisible && RowId(0) == first, "A click reordered pins");
            from = CardPoint(1, 0.72);
            Point to = CardPoint(0, 0.72);
            Pointer(Mouse.PreviewMouseDownEvent, from); Pointer(Mouse.PreviewMouseMoveEvent, to);
            Assert(marker.IsVisible, "No drag to cancel");
            window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), Environment.TickCount, Key.Escape)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Pointer(Mouse.PreviewMouseUpEvent, to);
            Assert(window.IsVisible && !list.IsMouseCaptureWithin && !marker.IsVisible && RowId(0) == first, "Escape did not cancel cleanly");
            from = CardPoint(0, 0.30); to = CardPoint(2, 0.30);
            Pointer(Mouse.PreviewMouseDownEvent, from); Pointer(Mouse.PreviewMouseMoveEvent, to); Pointer(Mouse.PreviewMouseUpEvent, to);
            Assert(RowId(0) == first && RowId(1) == last, "Drop on an unpinned clip changed the list");
            from = CardPoint(1, 0.50); to = new Point(-8, 15);
            Pointer(Mouse.PreviewMouseDownEvent, from); Pointer(Mouse.PreviewMouseMoveEvent, CardPoint(0, 0.50));
            Assert(marker.IsVisible && list.IsMouseCaptureWithin, "Outside drop scenario did not start dragging");
            Pointer(Mouse.PreviewMouseMoveEvent, to);
            Assert(!marker.IsVisible, "The insertion line remained visible outside the list");
            Pointer(Mouse.PreviewMouseUpEvent, to);
            Assert(RowId(0) == first && RowId(1) == last, "Dropping outside moved a pin");
            Assert(!list.IsMouseCaptureWithin && !marker.IsVisible, "Outside drop left drag state");
        });
        Test("dragging near either edge scrolls through a full list of pins", delegate
        {
            MethodInfo capture = typeof(MainWindow).GetMethod("OnCaptured", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < 15; i++) capture.Invoke(window, new object[] { ClipEntry.FromText("Scroll test " + i) });
            for (int i = 2; i < 20; i++) { list.SelectedIndex = i; Pump(); Click("PinButton"); }
            scroll.ScrollToTop(); Pump();
            Point from = CardPoint(0, 0.55), edge = new Point(90, list.ActualHeight - 8);
            Pointer(Mouse.PreviewMouseDownEvent, from); Pointer(Mouse.PreviewMouseMoveEvent, edge);
            DateTime limit = DateTime.UtcNow.AddSeconds(3);
            while (scroll.VerticalOffset < 120 && DateTime.UtcNow < limit) { Pump(); System.Threading.Thread.Sleep(15); }
            Assert(scroll.VerticalOffset >= 120, "Holding a drag at the bottom did not scroll");
            Pointer(Mouse.PreviewMouseUpEvent, edge);
            Assert(list.SelectedIndex >= 3 && Selected().Id == first && list.Items.Count == 20 && !marker.IsVisible,
                "Drop after scrolling did not reach a later slot");
            scroll.ScrollToBottom(); Pump();
            Guid bottom = RowId(19);
            from = CardPoint(19, 0.60); edge = new Point(90, 8);
            double initialOffset = scroll.VerticalOffset;
            Pointer(Mouse.PreviewMouseDownEvent, from); Pointer(Mouse.PreviewMouseMoveEvent, edge);
            limit = DateTime.UtcNow.AddSeconds(3);
            while (initialOffset - scroll.VerticalOffset < 120 && DateTime.UtcNow < limit) { Pump(); System.Threading.Thread.Sleep(15); }
            Assert(initialOffset - scroll.VerticalOffset >= 120, "Holding a drag at the top did not scroll");
            Pointer(Mouse.PreviewMouseUpEvent, edge);
            Assert(list.SelectedIndex <= 16 && Selected().Id == bottom && !marker.IsVisible, "Upward scroll drop lost its source");
        });
        window.ExitApp(); Pump(); window = null;
    }

    private static T Find<T>(string name) where T : FrameworkElement
    {
        T control = root.FindName(name) as T;
        if (control == null) throw new Exception("Control not found: " + name);
        return control;
    }

    private static ClipEntry Selected()
    {
        ClipRow row = list.SelectedItem as ClipRow;
        if (row == null) throw new Exception("No selected clip");
        return row.Entry;
    }

    private static T Library<T>(string name) where T : FrameworkElement
    {
        SnippetLibraryView view = (SnippetLibraryView)Find<ContentControl>("SnippetHost").Content;
        T control = ((FrameworkElement)view.Content).FindName(name) as T;
        if (control == null) throw new Exception("Snippet control missing: " + name);
        return control;
    }

    private static void LibraryClick(string name)
    {
        Button button = Library<Button>(name);
        Assert(button.IsEnabled, name + " was disabled");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
    }

    private static T VisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent == null) return null;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            T found = child as T ?? VisualChild<T>(child);
            if (found != null) return found;
        }
        return null;
    }

    private static void Click(string name)
    {
        Button button = Find<Button>(name);
        Assert(button.IsEnabled, name + " was disabled");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump();
    }

    private static void Pump()
    {
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(delegate { }));
        if (window != null && window.IsVisible) window.UpdateLayout();
    }

    private static void AssertWithin(FrameworkElement element, string name)
    {
        Point origin = element.TransformToAncestor(root).Transform(new Point(0, 0));
        Assert(element.ActualWidth > 0 && element.ActualHeight > 0, name + " has no area");
        Assert(origin.X >= -1 && origin.Y >= -1 && origin.X + element.ActualWidth <= root.ActualWidth + 1 && origin.Y + element.ActualHeight <= root.ActualHeight + 1, name + " extends outside the window");
    }

    private static void Capture(string path)
    {
        Pump();
        RenderTargetBitmap screenshot = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * 2), (int)Math.Ceiling(root.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        screenshot.Render(root);
        PngBitmapEncoder encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(screenshot));
        using (FileStream output = File.Create(path)) encoder.Save(output);
    }

    private static byte RenderedAlpha()
    {
        RenderTargetBitmap bitmap = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth), (int)Math.Ceiling(window.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);
        byte[] pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect(20, 20, 1, 1), pixel, 4, 0);
        return pixel[3];
    }

    private static void Test(string name, Action test)
    {
        test();
        passed++;
        Console.WriteLine("PASS " + name);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
