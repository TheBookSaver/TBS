using System;
using System.Collections.Generic;
using System.Text;

namespace TBS.DataModel.Models.Site;

public class SiteVersion
{
    public string   Code      { get; set; } = string.Empty;
    public string   Name      { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
