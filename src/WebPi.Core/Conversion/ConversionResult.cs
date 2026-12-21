namespace WebPi.Core.Conversion;

public enum ConversionStatus
{
    Succeeded,
    Skipped,
    Failed,
    Cancelled,
}

/// <summary>An in-memory encode of one image, used for estimates and before/after previews.</summary>
public sealed record PreviewResult
{
    public required byte[] Data { get; init; }
    public uint Width { get; init; }
    public uint Height { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>True when the real output has more frames/pages than were encoded here.</summary>
    public bool IsApproximate { get; init; }

    public int FrameCount { get; init; } = 1;

    public long Bytes => Data.LongLength;
}

public sealed record ConversionResult
{
    public required string SourcePath { get; init; }
    public required ConversionStatus Status { get; init; }
    public IReadOnlyList<string> OutputPaths { get; init; } = [];
    public long InputBytes { get; init; }
    public long OutputBytes { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public TimeSpan Elapsed { get; init; }

    public long BytesSaved => Status == ConversionStatus.Succeeded ? InputBytes - OutputBytes : 0;
}
