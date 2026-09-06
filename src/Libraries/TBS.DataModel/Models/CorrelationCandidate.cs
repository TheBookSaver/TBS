namespace TBS.DataModel.Models;

public class CorrelationCandidate
{
    public long      Id                { get; set; }
    public long?     CoreProductId     { get; set; }
    public long      MerchantProductId { get; set; }
    public string    MerchantId        { get; set; } = string.Empty;
    public double    ConfidenceScore   { get; set; }
    /// <summary>Pending | AutoCorrelated | ApprovedByOperator | RejectedByOperator</summary>
    public string    Status            { get; set; } = "Pending";
    public DateTime  CreatedAt         { get; set; }
    public DateTime? DecidedAt         { get; set; }
    public string?   OperatorNote      { get; set; }
}