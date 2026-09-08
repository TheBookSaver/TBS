import type { components } from "./schema";

/**
 * Named aliases for the generated schema types.
 *
 * Everything here is derived from the OpenAPI document produced by
 * TBS.Web.Api, which is generated in turn from TBS.Web.Contracts. Nothing in this
 * file is hand-written, so a change to a C# DTO that is not reflected here
 * becomes a TypeScript compile error rather than a runtime surprise in
 * production.
 *
 * Regenerate with `npm run generate:api` after changing the contracts.
 */
type Schemas = components["schemas"];

export type PriceDto = Schemas["PriceDto"];
export type SearchResponse = Schemas["SearchResponse"];
export type SearchResultItem = Schemas["SearchResultItem"];
export type FacetGroup = Schemas["FacetGroup"];
export type FacetValue = Schemas["FacetValue"];
export type PageInfo = Schemas["PageInfo"];
export type ProductDetailResponse = Schemas["ProductDetailResponse"];
export type OfferDto = Schemas["OfferDto"];
export type AggregateOfferDto = Schemas["AggregateOfferDto"];
export type SuggestionDto = Schemas["SuggestionDto"];
export type FxRatesDto = Schemas["FxRatesDto"];
export type RegionStateDto = Schemas["RegionStateDto"];
export type SitemapEntryDto = Schemas["SitemapEntryDto"];
export type SitemapIndexDto = Schemas["SitemapIndexDto"];

/**
 * Sort values as they appear in the URL.
 *
 * Now derived from the generated schema rather than hand-written. The API
 * originally emitted this as an integer, which would have meant the response
 * said `2` while the URL said `PriceAsc`; a JsonStringEnumConverter on the C#
 * enum fixed that at source, so the contract and the URLs finally agree.
 */
export type SearchSort = Schemas["SearchSort"];
