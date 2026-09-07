using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;

namespace TBS.Admin;

public partial class ContactRoleListForm : Form
{
    private readonly IContactRoleRepository _contactRoleRepository;
    private readonly BindingSource _bindingSource = new();

    public ContactRoleListForm(IContactRoleRepository contactRoleRepository)
    {
        _contactRoleRepository = contactRoleRepository;
        InitializeComponent();
        WindowState = FormWindowState.Maximized;
        rolesGridView.DataSource = _bindingSource;

        Load += async (_, _) => await LoadRolesAsync();
    }

    private async Task LoadRolesAsync()
    {
        try
        {
            UseWaitCursor = true;
            Cursor.Current = Cursors.WaitCursor;
            var roles = await _contactRoleRepository.GetAllAsync();
            _bindingSource.DataSource = roles.OrderBy(r => r.Name).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load roles: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            Cursor.Current = Cursors.Default;
        }
    }

    private ContactRole? GetSelectedRole() =>
        rolesGridView.CurrentRow?.DataBoundItem as ContactRole;

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var editForm = new ContactRoleEditForm();
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _contactRoleRepository.InsertAsync(editForm.Role);
                await LoadRolesAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to create role: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void EditButton_Click(object? sender, EventArgs e) => await EditSelectedRoleAsync();

    private async void RolesGridView_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0)
            return;

        await EditSelectedRoleAsync();
    }

    private async Task EditSelectedRoleAsync()
    {
        var role = GetSelectedRole();
        if (role is null)
        {
            MessageBox.Show(this, "Select a role to edit.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var editForm = new ContactRoleEditForm(role);
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _contactRoleRepository.UpdateAsync(editForm.Role);
                await LoadRolesAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to update role: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void DeleteButton_Click(object? sender, EventArgs e)
    {
        var role = GetSelectedRole();
        if (role is null)
        {
            MessageBox.Show(this, "Select a role to delete.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(this, $"Delete role '{role.Name}'? This cannot be undone.",
            "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes)
            return;

        try
        {
            await _contactRoleRepository.DeleteAsync(role.Id);
            await LoadRolesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to delete role: {ex.Message}\n\nThis role may still be referenced by one or more contacts.",
                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void RefreshButton_Click(object? sender, EventArgs e) => await LoadRolesAsync();
}
