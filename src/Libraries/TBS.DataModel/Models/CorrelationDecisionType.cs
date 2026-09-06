namespace TBS.DataModel.Models;

/// <summary>
/// The outcome type of a correlation decision.
/// Used by both ICorrelationAlgorithm implementations and TBS.Services.Correlation.Worker.
/// </summary>
public enum CorrelationDecisionType
{
    /// <summary>Confidence >= CorrelationAutoThreshold: correlated to an existing CoreProduct.</summary>
    AutoCorrelate,

    /// <summary>Confidence between NewCoreProductThreshold and CorrelationAutoThreshold: left Pending for operator review.</summary>
    Queue,

    /// <summary>No candidates at all, or best confidence < NewCoreProductThreshold: a new CoreProduct is created and correlated.</summary>
    CreateNew,
}
