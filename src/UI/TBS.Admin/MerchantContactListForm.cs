using System.Collections.Generic;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;

namespace TBS.Admin;

public partial class MerchantContactListForm : Form
{
    private readonly IMerchantContactRepository _merchantContactRepository;
    private readonly IContactRoleRepository _contactRoleRepository;
    private readonly int _merchantId;
    private readonly BindingSource _bindingSource = new();
    private IReadOnlyList<ContactRole> _roles = [];

    public MerchantContactListForm(IMerchantContactRepository merchantContactRepository, IContactRoleRepository contactRoleRepository, int merchantId, string merchantName)
    {
        _merchantContactRepository = merchantContactRepository;
        _contactRoleRepository = contactRoleRepository;
        _merchantId = merchantId;
        InitializeComponent();
        WindowState = FormWindowState.Maximized;
        Text = $"Contacts - {merchantName}";
        contactsGridView.DataSource = _bindingSource;

        Load += async (_, _) => await LoadContactsAsync();
    }

    private async Task LoadContactsAsync()
    {
        try
        {
            UseWaitCursor = true;
            Cursor.Current = Cursors.WaitCursor;
            _roles = await _contactRoleRepository.GetAllAsync();
            var contacts = await _merchantContactRepository.GetByMerchantIdAsync(_merchantId);
            _bindingSource.DataSource = contacts.OrderByDescending(c => c.IsPrimary).ThenBy(c => c.Id).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load contacts: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            Cursor.Current = Cursors.Default;
        }
    }

    private MerchantContact? GetSelectedContact() =>
        contactsGridView.CurrentRow?.DataBoundItem as MerchantContact;

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var editForm = new MerchantContactEditForm(_merchantId, _roles);
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _merchantContactRepository.InsertAsync(editForm.Contact);
                await LoadContactsAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to create contact: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void EditButton_Click(object? sender, EventArgs e) => await EditSelectedContactAsync();

    private async void ContactsGridView_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0)
            return;

        await EditSelectedContactAsync();
    }

    private async Task EditSelectedContactAsync()
    {
        var contact = GetSelectedContact();
        if (contact is null)
        {
            MessageBox.Show(this, "Select a contact to edit.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var editForm = new MerchantContactEditForm(_merchantId, _roles, contact);
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _merchantContactRepository.UpdateAsync(editForm.Contact);
                await LoadContactsAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to update contact: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void DeleteButton_Click(object? sender, EventArgs e)
    {
        var contact = GetSelectedContact();
        if (contact is null)
        {
            MessageBox.Show(this, "Select a contact to delete.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(this, $"Delete contact '{contact.Value}'? This cannot be undone.",
            "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes)
            return;

        try
        {
            await _merchantContactRepository.DeleteAsync(contact.Id);
            await LoadContactsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to delete contact: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void RefreshButton_Click(object? sender, EventArgs e) => await LoadContactsAsync();
}
