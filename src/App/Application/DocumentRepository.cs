using System.Text;
using FarmDoku.Generator.Documents;

namespace FarmDoku.Generator.Application;

public interface ILevelRepository
{
    IReadOnlyList<LevelDocument> ReadAll();
    LevelDocument Commit(LevelDocument document, bool overwrite, IReadOnlySet<int>? overwriteBatch = null);
}

public enum WriteBoundary { BeforeWrite, AfterFlush, BeforeReplace }

public sealed class DocumentRepository : ILevelRepository
{
    public string Workspace { get; }
    public string LevelsFolder { get; }
    private readonly Action<WriteBoundary>? fault;
    private readonly object gate = new();

    public DocumentRepository(string workspace, Action<WriteBoundary>? faultInjection = null)
    {
        if (string.IsNullOrWhiteSpace(workspace)) throw new ArgumentException("Choose a workspace.");
        Workspace = Path.GetFullPath(workspace);
        if (Workspace.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(p => p.Equals("Assets", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Choose a standalone workspace outside Unity Assets.");
        LevelsFolder = Path.Combine(Workspace, "Levels");
        Directory.CreateDirectory(LevelsFolder);
        EnsureNormalDirectory(Workspace); EnsureNormalDirectory(LevelsFolder);
        fault = faultInjection;
    }
    private static void EnsureNormalDirectory(string path)
    {
        for (var d = new DirectoryInfo(path); d != null; d = d.Parent)
            if ((d.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Workspace cannot use redirected directories: " + d.FullName);
    }
    private string PathFor(int index)
    {
        if (index < 1) throw new ArgumentOutOfRangeException(nameof(index));
        return Path.Combine(LevelsFolder, LevelDocument.FileName(index));
    }
    private FileStream Lease() => new(Path.Combine(Workspace, ".generator.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    public IReadOnlyList<LevelDocument> ReadAll()
    {
        lock (gate) { using var lease = Lease(); return Scan(); }
    }
    private List<LevelDocument> Scan()
    {
        EnsureNormalDirectory(LevelsFolder);
        var documents = new List<LevelDocument>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.EnumerateFiles(LevelsFolder, "*", SearchOption.TopDirectoryOnly)
                     .Where(p => Path.GetExtension(p).Equals(".json", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal))
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Redirected file is not supported.");
                var d = DocumentCodec.Decode(File.ReadAllText(path, Encoding.UTF8));
                if (Path.GetFileName(path) != LevelDocument.FileName(d.LevelIndex) || !ids.Add(d.LevelId))
                    throw new InvalidDataException("Identity/path collision.");
                if (!d.IsIncompleteManual && !signatures.Add(d.GetDuplicateSignature())) throw new InvalidDataException("Duplicate content in repository.");
                if (!names.Add(d.DisplayName.Trim())) throw new InvalidDataException("Duplicate display name in repository.");
                documents.Add(d);
            }
            catch (Exception ex) { throw new InvalidDataException($"Cannot index {path}: {ex.Message}", ex); }
        }
        return documents.OrderBy(d => d.LevelIndex).ToList();
    }
    public LevelDocument Commit(LevelDocument document, bool overwrite, IReadOnlySet<int>? overwriteBatch = null)
    {
        lock (gate)
        {
            using var lease = Lease();
            var all = Scan();
            var old = all.SingleOrDefault(d => d.LevelIndex == document.LevelIndex);
            var effectiveName = NormalizeLevelName(old?.DisplayName ?? document.DisplayName);
            var path = PathFor(document.LevelIndex);
            if ((File.Exists(path) || Directory.Exists(path)) && (old == null || !overwrite))
                throw new IOException("Level path already exists: " + path);
            // Do not persist duplicate documents, including against overwritten rows not committed yet.
            if (all.Any(d => d.LevelIndex != document.LevelIndex && d.GetDuplicateSignature() == document.GetDuplicateSignature()))
                throw new InvalidDataException("Duplicate content already saved in standalone repository.");
            EnsureUniqueName(all, effectiveName, document.LevelIndex);
            var copy = DocumentCodec.Decode(DocumentCodec.Encode(document));
            copy.DisplayName = effectiveName;
            if (old != null)
            {
                copy.CreatedUtc = old.CreatedUtc; copy.Revision = checked(old.Revision + 1);
                copy.DisplayName = effectiveName; copy.ModifiedUtc = DateTimeOffset.UtcNow;
            }
            Write(path, copy, old != null);
            return copy;
        }
    }
    public LevelDocument CommitManual(LevelDocument candidate, int? editLevelIndex = null)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (candidate.AuthoringSource != AuthoringSource.Manual)
            throw new ArgumentException("A Manual document candidate is required.", nameof(candidate));
        lock (gate)
        {
            using var lease = Lease(); var all = Scan();
            LevelDocument? old = null; int index;
            if (editLevelIndex.HasValue)
            {
                index = editLevelIndex.Value;
                old = all.SingleOrDefault(document => document.LevelIndex == index)
                    ?? throw new FileNotFoundException("Manual level no longer exists.", PathFor(index));
                if (old.AuthoringSource != AuthoringSource.Manual)
                    throw new InvalidOperationException("Auto levels must be edited as a new Manual copy.");
            }
            else
            {
                var used = all.Select(document => document.LevelIndex).ToHashSet(); index = 1;
                while (used.Contains(index)) index = checked(index + 1);
            }
            var name = NormalizeLevelName(candidate.DisplayName); EnsureUniqueName(all, name, old?.LevelIndex ?? -1);
            if (!candidate.IsIncompleteManual && all.Any(document => !document.IsIncompleteManual && document.LevelIndex != (old?.LevelIndex ?? -1) &&
                document.GetDuplicateSignature() == candidate.GetDuplicateSignature()))
                throw new InvalidDataException("Duplicate content already saved in standalone repository.");

            candidate.LevelIndex = index; candidate.LevelId = LevelDocument.Id(index); candidate.DisplayName = name;
            if (!candidate.IsIncompleteManual) candidate.ManualEvidence!.Data.LevelIndex = index;
            candidate.ModifiedUtc = DateTimeOffset.UtcNow;
            if (old == null)
            {
                candidate.CreatedUtc = candidate.ModifiedUtc; candidate.Revision = 1;
                candidate.ReviewStatus = ReviewStatus.Unreviewed; candidate.Tags = [];
            }
            else
            {
                candidate.CreatedUtc = old.CreatedUtc; candidate.Revision = checked(old.Revision + 1);
                candidate.ReviewStatus = old.ReviewStatus; candidate.Tags = old.Tags.ToArray();
            }
            var path = PathFor(index); Write(path, candidate, old != null);
            return ReadNamed(LevelDocument.FileName(index));
        }
    }
    private void Write(string path, LevelDocument document, bool replace)
    {
        var text = DocumentCodec.Encode(document);
        var exportPath = Path.ChangeExtension(path, ".txt");
        var exportText = document.IsIncompleteManual ? null : LevelTxtV1Serializer.Serialize(LevelTxtV1Mapper.Map(document));
        var temp = Path.Combine(LevelsFolder, "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            fault?.Invoke(WriteBoundary.BeforeWrite);
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = Encoding.UTF8.GetBytes(text); stream.Write(bytes); stream.Flush(true);
            }
            fault?.Invoke(WriteBoundary.AfterFlush);
            var verified = DocumentCodec.Decode(File.ReadAllText(temp, Encoding.UTF8));
            if (DocumentCodec.Encode(verified) != text) throw new IOException("Document readback differs from serialized data.");
            fault?.Invoke(WriteBoundary.BeforeReplace);
            if (replace) File.Replace(temp, path, null); else File.Move(temp, path, false);
            if (exportText == null) File.Delete(exportPath);
            else LevelTxtV1Exporter.Write(exportPath, document);
            // The verified bytes are now atomically visible. No fallible notification or index work follows here.
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public LevelDocument Rename(int index, string name)
    {
        var normalized = NormalizeLevelName(name);
        lock (gate)
        {
            using var lease = Lease();
            var all = Scan(); var d = all.Single(d => d.LevelIndex == index);
            EnsureUniqueName(all, normalized, index);
            if (d.DisplayName == normalized) return d;
            d.DisplayName = normalized; d.Revision = checked(d.Revision + 1); d.ModifiedUtc = DateTimeOffset.UtcNow;
            Write(PathFor(index), d, true); return d;
        }
    }
    public LevelDocument RenameFile(string fileName, string name)
    {
        var normalized = NormalizeLevelName(name);
        var requested = NormalizeFileNames([fileName]).Single();
        lock (gate)
        {
            using var lease = Lease(); var document = ReadNamed(requested);
            var all = ReadNamedDocuments();
            if (all.Any(item => !item.FileName.Equals(requested, StringComparison.OrdinalIgnoreCase) &&
                item.Document.DisplayName.Trim().Equals(normalized, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("A level with this display name already exists.");
            if (document.DisplayName == normalized) return document;
            document.DisplayName = normalized; document.Revision = checked(document.Revision + 1); document.ModifiedUtc = DateTimeOffset.UtcNow;
            Write(Path.Combine(LevelsFolder, requested), document, true); return document;
        }
    }
    public IReadOnlyList<LevelDocument> SetReviewStatus(IEnumerable<int> indices, ReviewStatus status)
    {
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        return EditMany(indices, document =>
        {
            if (document.ReviewStatus == status) return false;
            document.ReviewStatus = status; return true;
        });
    }
    public IReadOnlyList<LevelDocument> AddTag(IEnumerable<int> indices, string tag)
    {
        var normalized = LevelDocument.NormalizeTag(tag);
        return EditMany(indices, document =>
        {
            if (document.Tags.Contains(normalized, StringComparer.OrdinalIgnoreCase)) return false;
            document.Tags = document.Tags.Append(normalized).Order(StringComparer.Ordinal).ToArray(); return true;
        });
    }
    public IReadOnlyList<LevelDocument> RemoveTag(IEnumerable<int> indices, string tag)
    {
        var normalized = LevelDocument.NormalizeTag(tag);
        return EditMany(indices, document =>
        {
            var tags = document.Tags.Where(value => !value.Equals(normalized, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (tags.Length == document.Tags.Length) return false;
            document.Tags = tags; return true;
        });
    }
    public IReadOnlyList<LevelDocument> SetReviewStatusByFiles(IEnumerable<string> fileNames, ReviewStatus status)
    {
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        return EditFiles(fileNames, document =>
        {
            if (document.ReviewStatus == status) return false;
            document.ReviewStatus = status; return true;
        });
    }
    public IReadOnlyList<LevelDocument> AddTagByFiles(IEnumerable<string> fileNames, string tag)
    {
        var normalized = LevelDocument.NormalizeTag(tag);
        return EditFiles(fileNames, document =>
        {
            if (document.Tags.Contains(normalized, StringComparer.OrdinalIgnoreCase)) return false;
            document.Tags = document.Tags.Append(normalized).Order(StringComparer.Ordinal).ToArray(); return true;
        });
    }
    public IReadOnlyList<LevelDocument> RemoveTagByFiles(IEnumerable<string> fileNames, string tag)
    {
        var normalized = LevelDocument.NormalizeTag(tag);
        return EditFiles(fileNames, document =>
        {
            var tags = document.Tags.Where(value => !value.Equals(normalized, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (tags.Length == document.Tags.Length) return false;
            document.Tags = tags; return true;
        });
    }
    private IReadOnlyList<LevelDocument> EditFiles(IEnumerable<string> fileNames, Func<LevelDocument, bool> edit)
    {
        var requested = NormalizeFileNames(fileNames);
        if (requested.Length == 0) return [];
        lock (gate)
        {
            using var lease = Lease();
            var documents = requested.Select(name => (Name: name, Document: ReadNamed(name))).ToArray();
            var changed = new List<LevelDocument>();
            foreach (var item in documents)
            {
                if (!edit(item.Document)) continue;
                item.Document.Revision = checked(item.Document.Revision + 1);
                item.Document.ModifiedUtc = DateTimeOffset.UtcNow;
                Write(Path.Combine(LevelsFolder, item.Name), item.Document, true); changed.Add(item.Document);
            }
            return changed;
        }
    }
    private IReadOnlyList<LevelDocument> EditMany(IEnumerable<int> indices, Func<LevelDocument, bool> edit)
    {
        var requested = (indices ?? throw new ArgumentNullException(nameof(indices))).Distinct().Order().ToArray();
        if (requested.Length == 0) return [];
        lock (gate)
        {
            using var lease = Lease(); var all = Scan(); var byIndex = all.ToDictionary(d => d.LevelIndex);
            foreach (var index in requested) if (!byIndex.ContainsKey(index)) throw new IOException("Level no longer exists: " + index);
            var changed = new List<LevelDocument>();
            foreach (var index in requested)
            {
                var document = byIndex[index];
                if (!edit(document)) continue;
                document.Revision = checked(document.Revision + 1); document.ModifiedUtc = DateTimeOffset.UtcNow;
                Write(PathFor(index), document, true); changed.Add(document);
            }
            return changed;
        }
    }
    public void Delete(IEnumerable<int> indices)
    {
        lock (gate)
        {
            using var lease = Lease(); var all = Scan().Select(d => d.LevelIndex).ToHashSet();
            foreach (var index in indices.Distinct().Order())
            {
                if (!all.Contains(index)) throw new IOException("Level no longer exists: " + index);
                File.Delete(PathFor(index));
                File.Delete(Path.ChangeExtension(PathFor(index), ".txt"));
            }
        }
    }
    public void DeleteFiles(IEnumerable<string> fileNames)
    {
        var requested = NormalizeFileNames(fileNames);
        if (requested.Length == 0) return;
        lock (gate)
        {
            using var lease = Lease();
            foreach (var name in requested) _ = ReadNamed(name);
            foreach (var name in requested)
            {
                File.Delete(Path.Combine(LevelsFolder, name));
                File.Delete(Path.Combine(LevelsFolder, Path.ChangeExtension(name, ".txt")));
            }
        }
    }
    private string[] NormalizeFileNames(IEnumerable<string> fileNames)
    {
        var requested = (fileNames ?? throw new ArgumentNullException(nameof(fileNames)))
            .Select(name => name?.Trim() ?? "").Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase).ToArray();
        if (requested.Any(name => name.Length == 0 || Path.GetFileName(name) != name ||
            !Path.GetExtension(name).Equals(".json", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Invalid level document file name.");
        return requested;
    }
    private LevelDocument ReadNamed(string fileName)
    {
        var path = Path.Combine(LevelsFolder, fileName);
        if (!File.Exists(path)) throw new FileNotFoundException("Level no longer exists.", path);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Redirected file is not supported: " + path);
        return DocumentCodec.Decode(File.ReadAllText(path, Encoding.UTF8));
    }
    private List<(string FileName, LevelDocument Document)> ReadNamedDocuments()
    {
        var result = new List<(string, LevelDocument)>();
        foreach (var path in Directory.EnumerateFiles(LevelsFolder, "*.json", SearchOption.TopDirectoryOnly))
            result.Add((Path.GetFileName(path), DocumentCodec.Decode(File.ReadAllText(path, Encoding.UTF8))));
        return result;
    }
    public static string NormalizeLevelName(string name)
    {
        var normalized = (name ?? "").Trim();
        if (normalized.Length == 0) throw new ArgumentException("Display name cannot be blank.", nameof(name));
        if (normalized.Length > 120) throw new ArgumentException("Display name cannot exceed 120 characters.", nameof(name));
        return normalized;
    }
    private static void EnsureUniqueName(IEnumerable<LevelDocument> documents, string name, int exceptIndex)
    {
        if (documents.Any(document => document.LevelIndex != exceptIndex &&
            document.DisplayName.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("A level with this display name already exists.");
    }
}
