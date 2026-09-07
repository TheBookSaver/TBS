using TBS.DataModel.Models.Site;

namespace TBS.Admin;

public partial class SiteVersionEditForm : Form
{
    private readonly bool _isEdit;

    public SiteVersion SiteVersion { get; private set; }

    public SiteVersionEditForm(SiteVersion? siteVersion = null)
    {
        InitializeComponent();

        _isEdit = siteVersion is not null;
        SiteVersion = siteVersion is null
            ? new SiteVersion()
            : new SiteVersion { Code = siteVersion.Code, Name = siteVersion.Name, CreatedAt = siteVersion.CreatedAt };

        Text = _isEdit ? "Edit Market" : "Add Market";

        codeTextBox.Text = SiteVersion.Code;
        codeTextBox.Enabled = !_isEdit;
        nameTextBox.Text = SiteVersion.Name;
    }

    private void OkButton_Click(object? sender, EventArgs e)
    {
        var code = codeTextBox.Text.Trim().ToUpperInvariant();
        if (code.Length != 2)
        {
            MessageBox.Show(this, "Code must be exactly 2 letters (e.g. TR, DE).", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        if (string.IsNullOrWhiteSpace(nameTextBox.Text))
        {
            MessageBox.Show(this, "Name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        SiteVersion.Code = code;
        SiteVersion.Name = nameTextBox.Text.Trim();
    }
}
