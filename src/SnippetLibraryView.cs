using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace ClipNest
{
    public sealed class SnippetLibraryView : UserControl
    {
        private readonly SnippetStore store;
        private readonly FrameworkElement root;
        private readonly ListBox list;
        private readonly TextBox title;
        private readonly TextBox content;
        private readonly Action<string> copy;
        private readonly Action<string> notify;
        private Snippet selected;
        private bool changing;
        private string query = "";
        public event Action Changed;
        public int Count { get { return store.Entries.Count; } }
        public bool CanEdit { get { return store.CanEdit; } }

        public SnippetLibraryView(SnippetStore library, Action<string> copyText, Action<string> showStatus)
        {
            store = library; copy = copyText; notify = showStatus;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ClipNest.SnippetLibrary.xaml"))
                root = (FrameworkElement)XamlReader.Load(stream);
            Content = root;
            Find<TextBlock>("LibrarySummary").Text = store.IsPersistent ? "Saved locally · available next time" : "Preview snippets · not saved to disk";
            list = Find<ListBox>("SnippetList"); title = Find<TextBox>("SnippetTitleBox"); content = Find<TextBox>("SnippetContentBox");
            Find<Button>("NewSnippetButton").Click += delegate { if (ConfirmLeave()) { Select(null); title.Focus(); } };
            Find<Button>("SaveSnippetButton").Click += delegate { SaveCurrent(); };
            Find<Button>("CopySnippetButton").Click += delegate { CopyCurrent(); };
            Find<Button>("DeleteSnippetButton").Click += delegate { DeleteCurrent(); };
            title.TextChanged += delegate { if (!changing) UpdateActions(); };
            content.TextChanged += delegate { if (!changing) UpdateActions(); };
            list.SelectionChanged += delegate
            {
                if (changing) return;
                Snippet next = list.SelectedItem as Snippet;
                if (next == null || (selected != null && next.Id == selected.Id)) return;
                if (!ConfirmLeave()) { Refresh(); return; }
                Select(next);
            };
            list.AddHandler(Button.ClickEvent, new RoutedEventHandler(delegate(object sender, RoutedEventArgs e)
            {
                // ItemsControl retargets Source to its item container; OriginalSource keeps the button.
                Button button = e.OriginalSource as Button;
                if (button == null || (string)button.Tag != "QuickCopy") return;
                Snippet snippet = button.DataContext as Snippet;
                if (snippet == null) return;
                if (selected != null && snippet.Id == selected.Id) CopyCurrent();
                else copy(snippet.Content);
                e.Handled = true;
            }));
            list.MouseDoubleClick += delegate(object sender, MouseButtonEventArgs e)
            {
                DependencyObject control = e.OriginalSource as DependencyObject;
                while (control != null && control != list)
                { if (control is Button) return; control = VisualTreeHelper.GetParent(control); }
                if (ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) is ListBoxItem) CopyCurrent();
            };
            if (!store.CanEdit)
            {
                Find<Border>("LibraryErrorPanel").Visibility = Visibility.Visible;
                Find<TextBlock>("LibraryErrorText").Text = store.LoadError;
            }
            Select(store.Entries.FirstOrDefault());
        }

        private T Find<T>(string name) where T : FrameworkElement { return (T)root.FindName(name); }
        private bool IsDirty
        {
            get { return title.Text != (selected == null ? "" : selected.Title) || content.Text != (selected == null ? "" : selected.Content); }
        }

        private void Select(Snippet snippet)
        {
            changing = true;
            selected = snippet;
            title.IsUndoEnabled = false; content.IsUndoEnabled = false;
            title.Text = snippet == null ? "" : snippet.Title;
            content.Text = snippet == null ? "" : snippet.Content;
            title.IsUndoEnabled = true; content.IsUndoEnabled = true;
            changing = false;
            Refresh(); UpdateActions();
        }

        public void SetQuery(string text) { query = text.Trim(); Refresh(); }

        private void Refresh()
        {
            var entries = store.Entries.Where(s => query.Length == 0 || s.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || s.Content.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            changing = true;
            list.ItemsSource = entries;
            list.SelectedItem = selected == null ? null : entries.FirstOrDefault(s => s.Id == selected.Id);
            changing = false;
            Find<TextBlock>("SnippetEmptyText").Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Find<TextBlock>("SnippetEmptyText").Text = query.Length > 0 ? "No snippets match your search." : "Keep the text you use often.\nChoose New snippet or save a text clip from history.";
        }

        private void UpdateActions()
        {
            title.IsReadOnly = !CanEdit; content.IsReadOnly = !CanEdit;
            Find<Button>("NewSnippetButton").IsEnabled = CanEdit;
            Find<Button>("SaveSnippetButton").IsEnabled = CanEdit && IsDirty;
            Find<Button>("DeleteSnippetButton").IsEnabled = CanEdit && selected != null;
            Find<Button>("CopySnippetButton").IsEnabled = !String.IsNullOrWhiteSpace(content.Text);
            Find<TextBlock>("SnippetEditorState").Text = IsDirty ? "Unsaved changes" : selected == null ? "Add a title and some text" : "Saved snippet";
        }

        public bool SaveCurrent()
        {
            if (!IsDirty && selected != null) return true;
            Snippet saved;
            string error;
            if (!store.TrySave(selected == null ? (Guid?)null : selected.Id, title.Text, content.Text, out saved, out error))
            { Find<TextBlock>("SnippetEditorState").Text = error; notify(error); return false; }
            Select(saved);
            if (Changed != null) Changed();
            notify(store.IsPersistent ? "Snippet saved. It will be available next time." : "Sample snippet saved in preview memory only.");
            return true;
        }

        public void CopyCurrent()
        {
            if (String.IsNullOrWhiteSpace(content.Text)) return;
            if (IsDirty && !SaveCurrent()) return;
            copy(content.Text);
        }

        public bool ConfirmLeave()
        {
            if (!IsDirty) return true;
            MessageBoxResult choice = MessageBox.Show(Window.GetWindow(this), "Save your changes to this snippet?", "Unsaved snippet", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
            if (choice == MessageBoxResult.Cancel) return false;
            if (choice == MessageBoxResult.Yes) return SaveCurrent();
            Select(selected);
            return true;
        }

        public bool AddFromHistory(string text)
        {
            if (!ConfirmLeave()) return false;
            Snippet saved = store.Entries.FirstOrDefault(s => s.Content == text);
            if (saved == null)
            {
                string name = text.Split(new[] { '\r', '\n' }, 2)[0].Trim();
                if (name.Length == 0) name = "Saved clip";
                if (name.Length > 80) name = name.Substring(0, 80);
                if (Char.IsHighSurrogate(name[name.Length - 1])) name = name.Substring(0, name.Length - 1);
                string error;
                if (!store.TrySave(null, name, text, out saved, out error)) { notify(error); return false; }
            }
            Select(saved);
            if (Changed != null) Changed();
            notify(store.IsPersistent ? "Text saved to your snippet library." : "Text added to the sample library in preview memory.");
            return true;
        }

        private void DeleteCurrent()
        {
            if (selected == null) return;
            if (MessageBox.Show(Window.GetWindow(this), "Delete this saved snippet? This cannot be undone.", "Delete snippet", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            string error;
            if (!store.TryDelete(selected.Id, out error)) { notify(error); return; }
            Select(store.Entries.FirstOrDefault());
            if (Changed != null) Changed();
            notify("Snippet deleted from the library.");
        }
    }
}
