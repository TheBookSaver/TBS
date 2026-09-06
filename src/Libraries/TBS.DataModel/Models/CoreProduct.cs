namespace TBS.DataModel.Models;

public class CoreProduct
{
    public int      Id          { get; set; }
    public string   Name        { get; set; } = string.Empty;
    public string   Barcode     { get; set; } = string.Empty;
    public string   Brand       { get; set; } = string.Empty;
    public string   Category    { get; set; } = string.Empty;
    public string   ProductType { get; set; } = string.Empty;
    public bool     IsActive    { get; set; }
    public DateTime CreatedAt   { get; set; }
    public DateTime UpdatedAt   { get; set; }
}
