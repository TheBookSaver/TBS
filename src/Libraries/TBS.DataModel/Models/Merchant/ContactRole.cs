using System;

namespace TBS.DataModel.Models.Merchant;

/// <summary>A selectable role for a merchant contact (e.g. Sales, Support, Billing).</summary>
public class ContactRole
{
    public int      Id        { get; set; }
    public string   Name      { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public override string ToString() => Name;
}
