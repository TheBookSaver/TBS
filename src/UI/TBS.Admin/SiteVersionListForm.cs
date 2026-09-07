using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Site;

namespace TBS.Admin;

public partial class SiteVersionListForm : Form
{
    private readonly ISiteVersionRepository _siteVersionRepository;
    private readonly BindingSource _bindingSource = new();

    public SiteVersionListForm(ISiteVersionRepository siteVersionRepository)
    {
        _siteVersionRepository = siteVersionRepository;
        InitializeComponent();
        WindowState = FormWindowState.Maximized;
        siteVersionsGridView.DataSource = _bindingSource;

        Load += async (_, _) => await LoadSiteVersionsAsync();
    }

    private async Task LoadSiteVersionsAsync()
    {
        try
        {
            UseWaitCursor = true;
            Cursor.Current = Cursors.WaitCursor;
            var siteVersions = await _siteVersionRepository.GetAllAsync();
            _bindingSource.DataSource = siteVersions.OrderBy(v => v.Code).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load markets: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            Cursor.Current = Cursors.Default;
        }
    }

    private SiteVersion? GetSelectedSiteVersion() =>
        siteVersionsGridView.CurrentRow?.DataBoundItem as SiteVersion;

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var editForm = new SiteVersionEditForm();
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _siteVersionRepository.InsertAsync(editForm.SiteVersion);
                await LoadSiteVersionsAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to create market: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void EditButton_Click(object? sender, EventArgs e) => await EditSelectedSiteVersionAsync();

    private async void SiteVersionsGridView_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0)
            return;

        await EditSelectedSiteVersionAsync();
    }

    private async Task EditSelectedSiteVersionAsync()
    {
        var siteVersion = GetSelectedSiteVersion();
        if (siteVersion is null)
        {
            MessageBox.Show(this, "Select a market to edit.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var editForm = new SiteVersionEditForm(siteVersion);
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _siteVersionRepository.UpdateAsync(editForm.SiteVersion);
                await LoadSiteVersionsAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to update market: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void DeleteButton_Click(object? sender, EventArgs e)
    {
        var siteVersion = GetSelectedSiteVersion();
        if (siteVersion is null)
        {
            MessageBox.Show(this, "Select a market to delete.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(this, $"Delete market '{siteVersion.Code} - {siteVersion.Name}'? This cannot be undone.",
            "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes)
            return;

        try
        {
            await _siteVersionRepository.DeleteAsync(siteVersion.Code);
            await LoadSiteVersionsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to delete market: {ex.Message}\n\nThis market may still be referenced by one or more merchants.",
                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void RefreshButton_Click(object? sender, EventArgs e) => await LoadSiteVersionsAsync();
}
