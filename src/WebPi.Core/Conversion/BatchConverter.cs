namespace WebPi.Core.Conversion;

public sealed record BatchItemUpdate(int Index, bool Started, ConversionResult? Result);

/// <summary>Converts many files in parallel, one per CPU core.</summary>
public sealed class BatchConverter
{
    private readonly ImageConverter _converter = new();

    public static int DefaultParallelism => Math.Max(1, Environment.ProcessorCount - 1);

    /// <summary>
    /// Converts <paramref name="files"/>. Results are returned in input order; items not
    /// reached before cancellation come back as <see cref="ConversionStatus.Cancelled"/>.
    /// </summary>
    public async Task<IReadOnlyList<ConversionResult>> RunAsync(
        IReadOnlyList<string> files,
        ConversionOptions options,
        OutputOptions output,
        IProgress<BatchItemUpdate>? progress = null,
        int? maxParallelism = null,
        CancellationToken cancellationToken = default)
    {
        var planner = new OutputPathPlanner(output.Conflict);
        var results = new ConversionResult?[files.Count];

        var parallel = new ParallelOptions
        {
            MaxDegreeOfParallelism = maxParallelism ?? DefaultParallelism,
            CancellationToken = cancellationToken,
        };

        try
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, files.Count), parallel, (i, ct) =>
            {
                progress?.Report(new BatchItemUpdate(i, Started: true, Result: null));
                var result = _converter.Convert(files[i], i + 1, options, output, planner, ct);
                results[i] = result;
                progress?.Report(new BatchItemUpdate(i, Started: false, Result: result));
                return ValueTask.CompletedTask;
            });
        }
        catch (OperationCanceledException)
        {
            // Unfinished items are marked as cancelled below.
        }

        for (var i = 0; i < results.Length; i++)
        {
            if (results[i] is null)
            {
                results[i] = new ConversionResult { SourcePath = files[i], Status = ConversionStatus.Cancelled };
                progress?.Report(new BatchItemUpdate(i, Started: false, Result: results[i]));
            }
        }

        return results!;
    }
}
