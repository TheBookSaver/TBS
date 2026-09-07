using System.Collections.Generic;
using System.Linq;
using TBS.DataModel.Models.Merchant;

namespace TBS.Admin;

public partial class MerchantContactEditForm : Form
{
    public MerchantContact Contact { get; private set; }

    public MerchantContactEditForm(int merchantId, IReadOnlyList<ContactRole> roles, MerchantContact? contact = null)
    {
        InitializeComponent();

        Contact = contact is null
            ? new MerchantContact { MerchantId = merchantId }
            : new MerchantContact
            {
                Id = contact.Id,
                MerchantId = contact.MerchantId,
                Type = contact.Type,
                Value = contact.Value,
                IsPrimary = contact.IsPrimary,
                RoleId = contact.RoleId,
                RoleName = contact.RoleName,
                Department = contact.Department,
                PersonName = contact.PersonName,
                Notes = contact.Notes,
                CreatedAt = contact.CreatedAt,
            };

        Text = contact is null ? "Add Contact" : "Edit Contact";

        if (!string.IsNullOrEmpty(Contact.Type) && typeComboBox.FindStringExact(Contact.Type) < 0)
            typeComboBox.Items.Add(Contact.Type);

        typeComboBox.Text = Contact.Type;
        valueTextBox.Text = Contact.Value;
        isPrimaryCheckBox.Checked = Contact.IsPrimary;
        personNameTextBox.Text = Contact.PersonName;
        departmentTextBox.Text = Contact.Department;
        notesTextBox.Text = Contact.Notes;

        roleComboBox.DisplayMember = "Name";
        roleComboBox.ValueMember = "Id";
        roleComboBox.DataSource = roles.ToList();
        roleComboBox.SelectedIndex = -1;
        if (Contact.RoleId.HasValue)
            roleComboBox.SelectedValue = Contact.RoleId.Value;
    }

    private void OkButton_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(typeComboBox.Text))
        {
            MessageBox.Show(this, "Type is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        if (string.IsNullOrWhiteSpace(valueTextBox.Text))
        {
            MessageBox.Show(this, "Value is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        Contact.Type = typeComboBox.Text.Trim();
        Contact.Value = valueTextBox.Text.Trim();
        Contact.IsPrimary = isPrimaryCheckBox.Checked;
        Contact.RoleId = roleComboBox.SelectedValue as int?;
        Contact.RoleName = (roleComboBox.SelectedItem as ContactRole)?.Name;
        Contact.Department = string.IsNullOrWhiteSpace(departmentTextBox.Text) ? null : departmentTextBox.Text.Trim();
        Contact.PersonName = string.IsNullOrWhiteSpace(personNameTextBox.Text) ? null : personNameTextBox.Text.Trim();
        Contact.Notes = string.IsNullOrWhiteSpace(notesTextBox.Text) ? null : notesTextBox.Text.Trim();
    }
}
