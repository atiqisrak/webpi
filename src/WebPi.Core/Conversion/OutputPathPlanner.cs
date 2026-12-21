namespace WebPi.Core.Conversion;

/// <summary>
/// Hands out output paths for one batch. Thread-safe, so parallel conversions
/// never pick the same file name, and a source file is never overwritten.
/// </summary>
public sealed class OutputPathPlanner(ConflictMode conflict)
{
    private readonly HashSet<string> _reserved = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();

    /// <summary>
    /// Reserves <paramref name="desiredPath"/> (or a renamed variant).
    /// Returns null when the file should be skipped.
    /// </summary>
    public string? Reserve(string desiredPath, string sourcePath)
    {
        var desired = Path.GetFullPath(desiredPath);
        var source = Path.GetFullPath(sourcePath);

        lock (_lock)
        {
            var takenInBatch = _reserved.Contains(desired);
            var isSource = string.Equals(desired, source, StringComparison.OrdinalIgnoreCase);
            var existsOnDisk = File.Exists(desired);

            var mode = conflict;
            if (isSource || takenInBatch)
            {
                // Never overwrite an original, or a file another item in this batch just produced.
                mode = ConflictMode.Rename;
            }

            string? chosen = mode switch
            {
                ConflictMode.Overwrite => desired,
                ConflictMode.Skip => existsOnDisk ? null : desired,
                _ => existsOnDisk || takenInBatch || isSource ? NextFreeName(desired) : desired,
            };

            if (chosen is not null)
            {
                _reserved.Add(chosen);
            }

            return chosen;
        }
    }

    private string NextFreeName(string path)
    {
        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);

        for (var i = 2; ; i++)
        {
            var candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!_reserved.Contains(candidate) && !File.Exists(candidate))
            {
                return candidate;
            }
        }
    }
}
