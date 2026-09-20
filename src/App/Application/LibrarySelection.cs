namespace FarmDoku.Generator.Application;

public sealed class LibrarySelection
{
    private readonly HashSet<string> fileNames = new(StringComparer.OrdinalIgnoreCase);
    public int Count => fileNames.Count;
    public IReadOnlyList<string> FileNames => fileNames.Order(StringComparer.OrdinalIgnoreCase).ToArray();

    public bool Contains(LibraryIndexEntry entry) => fileNames.Contains(entry.FileName);
    public void Add(LibraryIndexEntry entry) => fileNames.Add(entry.FileName);
    public void Remove(LibraryIndexEntry entry) => fileNames.Remove(entry.FileName);
    public void AddRange(IEnumerable<LibraryIndexEntry> entries)
    {
        foreach (var entry in entries) Add(entry);
    }
    public void Clear() => fileNames.Clear();
    public void Retain(IEnumerable<LibraryIndexEntry> entries)
    {
        var available = entries.Select(entry => entry.FileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        fileNames.RemoveWhere(name => !available.Contains(name));
    }
}
