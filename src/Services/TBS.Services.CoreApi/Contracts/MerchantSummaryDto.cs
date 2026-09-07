namespace TBS.Services.CoreApi.Contracts;

/// <summary>
/// Public-facing merchant metadata for the Web GUI's merchant_id -> display lookup.
///
/// This is deliberately a separate type from <c>TBS.DataModel.Models.Merchant.Merchant</c>
/// rather than returning the domain model directly. The domain model carries internal
/// operational data — Contacts, Notes, SubMerchants, ScrapingActive, Tags — that must
/// never be exposed on a public endpoint. Mapping through this DTO makes that boundary
/// explicit and means a new column on the merchants table can't accidentally leak.
///
/// To surface an additional public field later (rating, badge, shipping policy, ...):
///   1. add the property here,
///   2. map it in MerchantsController.ToSummary.
///
/// Null-valued optional fields are normalised to empty strings so the GUI never has to
/// null-check.
/// </summary>
public sealed record MerchantSummaryDto
{
    public required int    Id         { get; init; }
    public required string Name       { get; init; }
    public required string Slogan     { get; init; }
    public required string WebsiteUrl { get; init; }
    public required string LogoUrl    { get; init; }
    public required string[] Countries { get; init; }
}
