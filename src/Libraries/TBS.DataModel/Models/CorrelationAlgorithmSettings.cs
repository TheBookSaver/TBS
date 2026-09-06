namespace TBS.DataModel.Models;

/// <summary>
/// Settings for a single correlation algorithm, loaded from correlation_algorithms.settings_json.
/// Each algorithm interprets only the keys relevant to it; unknown keys are ignored.
/// </summary>
public class CorrelationAlgorithmSettings
{
    public string Name            { get; set; } = string.Empty;
    public bool   IsEnabled       { get; set; } = true;
    public int    ExecutionOrder  { get; set; }

    // BarcodeExact settings
    public int    BatchSize            { get; set; } = 500;
    public double MinNameConfidence    { get; set; } = 0.35;
    public string BarcodeConflictAction { get; set; } = "Queue"; // Queue | FuzzyFallback | TrustBarcode

    // FuzzyMatch settings
    public int    MaxCandidates   { get; set; } = 200;
    public int    Concurrency     { get; set; } = 10;
    public double NameWeight      { get; set; } = 0.50;
    public double BrandWeight     { get; set; } = 0.30;
    public double CategoryWeight  { get; set; } = 0.20;

    /// <summary>
    /// If the second-best candidate also scores above (CorrelationAutoThreshold - AmbiguityDelta),
    /// the match is considered ambiguous and the listing is Queued for operator review instead of
    /// auto-correlated. Prevents silent wrong correlations when two CoreProducts look equally valid.
    /// </summary>
    public double AmbiguityDelta  { get; set; } = 0.05;
}
