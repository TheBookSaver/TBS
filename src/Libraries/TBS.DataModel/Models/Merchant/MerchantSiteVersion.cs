using System;
using System.Collections.Generic;
using System.Text;

namespace TBS.DataModel.Models.Merchant;

public class MerchantSiteVersion
{
    public int    MerchantId { get; set; }
    public string SiteCode   { get; set; } = string.Empty;
    public bool   IsListed   { get; set; } = false;
}
