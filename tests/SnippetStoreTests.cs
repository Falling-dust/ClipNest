using System;
using System.IO;
using System.Linq;
using ClipNest;

internal static class SnippetStoreTests
{
    private static string root;
    private static int passed;
    public static int Main(string[] args)
    {
        string artifacts = Path.GetFullPath(args.Length == 0 ? AppDomain.CurrentDomain.BaseDirectory : args[0]);
        root = Path.Combine(artifacts, "snippet-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Test("new library creates no file until the user saves", delegate
            {
                string file = Path.Combine(root, "new", "snippets.json");
                SnippetStore store = new SnippetStore(file);
                Assert(store.CanEdit && store.Entries.Count == 0 && !File.Exists(file), "Startup wrote a library");
                Save(store, null, "First", "First snippet");
                Assert(File.Exists(file) && new SnippetStore(file).Entries.Count == 1, "First save did not persist");
            });
            Test("Unicode, multiline content and identity survive restart and edit", delegate
            {
                string file = Path.Combine(root, "unicode.json");
                Snippet first = Save(new SnippetStore(file), null, "  常用回复 🚀  ", "你好\r\nGreek: αβ\temoji: 👋\n\"quoted\" \\ path");
                SnippetStore reloaded = new SnippetStore(file);
                Assert(reloaded.CanEdit && reloaded.Entries[0].Title == "常用回复 🚀" && reloaded.Entries[0].Content == first.Content && reloaded.Entries[0].Id == first.Id, "Round trip changed data");
                Save(reloaded, first.Id, "New title", "Changed content");
                Snippet after = new SnippetStore(file).Entries.Single();
                Assert(after.Id == first.Id && after.Content == "Changed content", "Edit created a duplicate or did not persist");
            });
            Test("deletion persists independently of clipboard history", delegate
            {
                string file = Path.Combine(root, "delete.json");
                SnippetStore store = new SnippetStore(file);
                Snippet keep = Save(store, null, "Keep", "Saved text");
                Snippet remove = Save(store, null, "Remove", "Old text");
                string error;
                Assert(store.TryDelete(remove.Id, out error), error);
                Assert(new SnippetStore(file).Entries.Single().Id == keep.Id, "Delete removed wrong snippet");
                HistoryStore history = new HistoryStore(); history.Add(ClipEntry.FromText("Temporary")); history.Clear();
                Assert(new SnippetStore(file).Entries.Count == 1, "History clear removed the library");
            });
            Test("invalid and oversized drafts leave saved data unchanged", delegate
            {
                string file = Path.Combine(root, "validation.json");
                SnippetStore store = new SnippetStore(file);
                Snippet entry = Save(store, null, "Original", "Keep me");
                string original = File.ReadAllText(file), error; Snippet result;
                Assert(!store.TrySave(entry.Id, " ", "x", out result, out error), "Blank title accepted");
                Assert(!store.TrySave(entry.Id, "x", " \n", out result, out error), "Blank text accepted");
                Assert(!store.TrySave(entry.Id, new string('x', 121), "x", out result, out error), "Long title accepted");
                Assert(!store.TrySave(entry.Id, "x", new string('x', 100001), out result, out error), "Long text accepted");
                Assert(!store.TrySave(Guid.NewGuid(), "x", "x", out result, out error), "Missing ID accepted");
                Assert(File.ReadAllText(file) == original && store.Entries.Single().Content == "Keep me", "Rejected drafts changed saved content");
            });
            Test("corrupt and unsupported libraries are protected from overwrite", delegate
            {
                foreach (string data in new[] { "{broken", "{\"Version\":99,\"Snippets\":[]}", "{\"Version\":1,\"Snippets\":[null]}" })
                {
                    string file = Path.Combine(root, Guid.NewGuid() + ".json"); File.WriteAllText(file, data);
                    SnippetStore store = new SnippetStore(file); Snippet saved; string error;
                    Assert(!store.CanEdit && store.LoadError != null, "Invalid library was accepted");
                    Assert(!store.TrySave(null, "New", "Text", out saved, out error) && File.ReadAllText(file) == data, "Invalid library was overwritten");
                }
            });
            Test("unwritable destination preserves in-memory state", delegate
            {
                string parent = Path.Combine(root, "not-a-directory"); File.WriteAllText(parent, "keep");
                SnippetStore store = new SnippetStore(Path.Combine(parent, "snippets.json")); Snippet saved; string error;
                Assert(!store.TrySave(null, "Title", "Content", out saved, out error) && store.Entries.Count == 0 && File.ReadAllText(parent) == "keep", "Failed save modified state");
            });
            Test("stale writes cannot overwrite another library update", delegate
            {
                string file = Path.Combine(root, "conflict.json");
                Save(new SnippetStore(file), null, "Original", "Original content");
                SnippetStore first = new SnippetStore(file), stale = new SnippetStore(file);
                Save(first, null, "External", "Newer content");
                string current = File.ReadAllText(file), error; Snippet saved;
                Assert(!stale.TrySave(null, "Stale", "Old view", out saved, out error), "Stale write was accepted");
                Assert(File.ReadAllText(file) == current && stale.Entries.Count == 1, "Stale save modified data");
            });
            Test("500-entry capacity never evicts saved snippets", delegate
            {
                SnippetStore store = new SnippetStore(null);
                for (int i = 0; i < SnippetStore.Capacity; i++) Save(store, null, "Item " + i, "Content");
                Snippet extra; string error;
                Assert(!store.TrySave(null, "Extra", "Content", out extra, out error) && store.Entries.Count == 500, "Library evicted an entry");
                Save(store, store.Entries[0].Id, "Edited", "Still editable at capacity");
            });
            Test("serialized storage budget rejects atomically", delegate
            {
                SnippetStore store = new SnippetStore(null); Snippet result; string error;
                string content = new string('汉', SnippetStore.MaxContentLength);
                bool rejected = false;
                for (int i = 0; i < 100; i++)
                {
                    int before = store.Entries.Count;
                    if (!store.TrySave(null, "Large " + i, content, out result, out error))
                    { Assert(store.Entries.Count == before && error.Contains("8 MiB"), "Budget rejection changed data"); rejected = true; break; }
                }
                Assert(rejected, "Storage budget was not applied");
            });
            Test("atomic replacements leave no temporary files", delegate
            {
                Assert(Directory.GetFiles(root, ".snippets-*.tmp", SearchOption.AllDirectories).Length == 0, "Save left temporary plaintext files");
            });
            Console.WriteLine("PASS: " + passed + " snippet storage tests.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL " + error); return 1; }
        finally
        {
            // Only delete this test's fresh, fully resolved child directory.
            string target = Path.GetFullPath(root);
            if (target.StartsWith(artifacts.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(target).StartsWith("snippet-tests-", StringComparison.Ordinal)) Directory.Delete(target, true);
        }
    }
    private static Snippet Save(SnippetStore store, Guid? id, string title, string content)
    { Snippet saved; string error; Assert(store.TrySave(id, title, content, out saved, out error), error); return saved; }
    private static void Assert(bool ok, string error) { if (!ok) throw new Exception(error); }
    private static void Test(string name, Action action) { action(); passed++; Console.WriteLine("PASS " + name); }
}
