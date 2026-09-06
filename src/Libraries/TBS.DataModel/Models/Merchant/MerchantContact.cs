using System;
using System.Collections.Generic;
using System.Text;

namespace TBS.DataModel.Models.Merchant;

public class MerchantContact
{
    public int      Id         { get; set; }
    public int      MerchantId { get; set; }
    public string   Type       { get; set; } = string.Empty;
    public string   Value      { get; set; } = string.Empty;
    public bool     IsPrimary  { get; set; } = false;

    /// <summary>References ContactRole.Id; the contact's role at the merchant (e.g. Sales, Support).</summary>
    public int?     RoleId     { get; set; }

    /// <summary>Populated via a join for display purposes; not persisted directly.</summary>
    public string?  RoleName   { get; set; }

    public string?  Department { get; set; }

    /// <summary>Name of the person associated with this contact record.</summary>
    public string?  PersonName { get; set; }

    public string?  Notes      { get; set; }

    public DateTime CreatedAt  { get; set; }
}
