using System;
using System.Collections.Generic;
using System.Text;

namespace TBS.DataModel.Models.Merchant;

public class SubMerchant
{
    public int      Id               { get; set; }
    public int      MerchantId       { get; set; }
    public string   Name             { get; set; } = string.Empty;
    public string?  ExternalId       { get; set; }
    public bool     PublishingActive { get; set; } = true;
    public string?  Notes            { get; set; }
    public string[] Tags             { get; set; } = [];
    public DateTime CreatedAt        { get; set; }
    public DateTime UpdatedAt        { get; set; }
}
