using TBS.DataModel.Models.Merchant;

namespace TBS.Admin;

public partial class ContactRoleEditForm : Form
{
    private readonly bool _isEdit;

    public ContactRole Role { get; private set; }

    public ContactRoleEditForm(ContactRole? role = null)
    {
        InitializeComponent();

        _isEdit = role is not null;
        Role = role is null
            ? new ContactRole()
            : new ContactRole { Id = role.Id, Name = role.Name, CreatedAt = role.CreatedAt };

        Text = _isEdit ? "Edit Role" : "Add Role";

        nameTextBox.Text = Role.Name;
    }

    private void OkButton_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(nameTextBox.Text))
        {
            MessageBox.Show(this, "Name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        Role.Name = nameTextBox.Text.Trim();
    }
}
