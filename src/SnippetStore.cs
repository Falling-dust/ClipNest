using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace ClipNest
{
    [DataContract]
    public sealed class Snippet
    {
        [DataMember(Order = 1)] public Guid Id { get; private set; }
        [DataMember(Order = 2)] public string Title { get; private set; }
        [DataMember(Order = 3)] public string Content { get; private set; }
        [DataMember(Order = 4)] public DateTime UpdatedUtc { get; private set; }

        internal Snippet(Guid id, string title, string content)
        { Id = id; Title = title; Content = content; UpdatedUtc = DateTime.UtcNow; }

        public string Preview
        {
            get
            {
                StringBuilder text = new StringBuilder(112);
                bool space = false;
                foreach (char c in Content)
                {
                    if (Char.IsWhiteSpace(c)) { space = text.Length > 0; continue; }
                    if (space) { text.Append(' '); space = false; }
                    text.Append(c);
                    if (text.Length >= 110) break;
                }
                if (text.Length > 0 && Char.IsHighSurrogate(text[text.Length - 1])) text.Length--;
                return text.ToString();
            }
        }
    }

    /// <summary>Only explicitly saved snippets are persisted. Clipboard history never enters this store.</summary>
    public sealed class SnippetStore
    {
        public const int Capacity = 500;
        public const int MaxTitleLength = 120;
        public const int MaxContentLength = 100000;
        public const int MaxFileBytes = 8 * 1024 * 1024;
        private readonly string path;
        private List<Snippet> entries = new List<Snippet>();
        private string fingerprint;
        public string LoadError { get; private set; }
        public bool CanEdit { get { return LoadError == null; } }
        public bool IsPersistent { get { return path != null; } }
        public IList<Snippet> Entries { get { return entries.AsReadOnly(); } }
        public static string DefaultPath
        { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClipNest", "snippets.json"); } }

        [DataContract]
        private sealed class Document
        {
            [DataMember(Order = 1)] public int Version;
            [DataMember(Order = 2)] public List<Snippet> Snippets;
        }

        // A null path is deliberately memory-only, used by the demo and UI tests.
        public SnippetStore(string filePath)
        {
            path = filePath == null ? null : Path.GetFullPath(filePath);
            if (path == null) return;
            try
            {
                byte[] bytes = ReadFile();
                if (bytes == null) return;
                Document document;
                using (MemoryStream stream = new MemoryStream(bytes, false))
                    document = (Document)new DataContractJsonSerializer(typeof(Document)).ReadObject(stream);
                if (document == null || document.Version != 1 || document.Snippets == null || document.Snippets.Count > Capacity)
                    throw new SerializationException();
                HashSet<Guid> ids = new HashSet<Guid>();
                foreach (Snippet entry in document.Snippets)
                {
                    if (entry == null || entry.Id == Guid.Empty || !ids.Add(entry.Id) || Validate(entry.Title, entry.Content) != null)
                        throw new SerializationException();
                }
                entries = document.Snippets;
                fingerprint = Fingerprint(bytes);
            }
            catch (Exception error)
            {
                if (!IsStorageError(error)) throw;
                LoadError = "Snippet library could not be loaded. The existing file has been left untouched. Check snippets.json and restart ClipNest.";
            }
        }

        public bool TrySave(Guid? id, string title, string content, out Snippet saved, out string error)
        {
            saved = null;
            if (!CanEdit) { error = LoadError; return false; }
            title = title == null ? null : title.Trim();
            error = Validate(title, content);
            if (error != null) return false;
            int index = id.HasValue ? entries.FindIndex(s => s.Id == id.Value) : -1;
            if (id.HasValue && index < 0) { error = "This snippet no longer exists."; return false; }
            if (!id.HasValue && entries.Count >= Capacity) { error = "The library is full (500 snippets). Delete an unused snippet first."; return false; }
            Snippet entry = new Snippet(id ?? Guid.NewGuid(), title, content);
            List<Snippet> candidate = new List<Snippet>(entries);
            if (index >= 0) candidate[index] = entry;
            else candidate.Insert(0, entry);
            if (!Commit(candidate, out error)) return false;
            saved = entry;
            return true;
        }

        public bool TryDelete(Guid id, out string error)
        {
            if (!CanEdit) { error = LoadError; return false; }
            List<Snippet> candidate = entries.Where(s => s.Id != id).ToList();
            if (candidate.Count == entries.Count) { error = "This snippet no longer exists."; return false; }
            return Commit(candidate, out error);
        }

        private static string Validate(string title, string content)
        {
            if (String.IsNullOrWhiteSpace(title) || title.Length > MaxTitleLength)
                return "Enter a title of 1–120 characters.";
            if (String.IsNullOrWhiteSpace(content) || content.Length > MaxContentLength)
                return "Enter snippet text of 1–100,000 characters.";
            return null;
        }

        private bool Commit(List<Snippet> candidate, out string error)
        {
            error = null;
            string temporary = null;
            try
            {
                byte[] bytes;
                using (MemoryStream stream = new MemoryStream())
                {
                    new DataContractJsonSerializer(typeof(Document)).WriteObject(stream, new Document { Version = 1, Snippets = candidate });
                    if (stream.Length > MaxFileBytes) { error = "The snippet library exceeds its 8 MiB storage limit."; return false; }
                    bytes = stream.ToArray();
                }
                if (path != null)
                {
                    // Reject stale writes if another instance or an external editor changed the file.
                    if (Fingerprint(ReadFile()) != fingerprint)
                    { error = "The library changed on disk. Restart ClipNest before saving more changes."; return false; }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    temporary = Path.Combine(Path.GetDirectoryName(path), ".snippets-" + Guid.NewGuid().ToString("N") + ".tmp");
                    using (FileStream file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    { file.Write(bytes, 0, bytes.Length); file.Flush(true); }
                    if (fingerprint == null) File.Move(temporary, path);
                    else File.Replace(temporary, path, null);
                    temporary = null;
                    fingerprint = Fingerprint(bytes);
                }
                entries = candidate;
                return true;
            }
            catch (Exception exception)
            {
                if (!IsStorageError(exception)) throw;
                error = "Could not save the snippet library. Check storage permissions and free space, then try again. Your saved library is unchanged.";
                return false;
            }
            finally
            {
                if (temporary != null)
                {
                    try { File.Delete(temporary); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        private byte[] ReadFile()
        {
            try
            {
                using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (file.Length > MaxFileBytes) throw new SerializationException("Library is too large.");
                    using (MemoryStream buffer = new MemoryStream()) { file.CopyTo(buffer); return buffer.ToArray(); }
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private static string Fingerprint(byte[] bytes)
        { if (bytes == null) return null; using (SHA256 hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(bytes)); }

        private static bool IsStorageError(Exception error)
        { return error is IOException || error is UnauthorizedAccessException || error is SerializationException || error is System.Xml.XmlException || error is ArgumentException || error is System.Security.SecurityException; }
    }
}
