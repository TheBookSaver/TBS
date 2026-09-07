using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Rules;

namespace TBS.Admin;

public partial class PromotionRuleListForm : Form
{
    private readonly IPromotionRuleRepository _ruleRepository;
    private readonly IMerchantRepository _merchantRepository;
    private readonly IMerchantFeedRepository _merchantFeedRepository;
    private readonly BindingSource _bindingSource = new();

    public PromotionRuleListForm(
        IPromotionRuleRepository ruleRepository,
        IMerchantRepository merchantRepository,
        IMerchantFeedRepository merchantFeedRepository)
    {
        _ruleRepository = ruleRepository;
        _merchantRepository = merchantRepository;
        _merchantFeedRepository = merchantFeedRepository;
        InitializeComponent();
        WindowState = FormWindowState.Maximized;
        rulesGridView.DataSource = _bindingSource;

        Load += async (_, _) => await LoadRulesAsync();
    }

    private async Task LoadRulesAsync()
    {
        try
        {
            UseWaitCursor = true;
            Cursor.Current = Cursors.WaitCursor;
            var rules = await _ruleRepository.GetAllAsync();
            _bindingSource.DataSource = rules.OrderBy(r => r.Id).ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load promotion rules: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            Cursor.Current = Cursors.Default;
        }
    }

    private PromotionRule? GetSelectedRule() =>
        rulesGridView.CurrentRow?.DataBoundItem as PromotionRule;

    private async void AddButton_Click(object? sender, EventArgs e)
    {
        using var editForm = new PromotionRuleEditForm();
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _ruleRepository.InsertAsync(editForm.Rule);
                await LoadRulesAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to create rule: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void EditButton_Click(object? sender, EventArgs e) => await EditSelectedRuleAsync();

    private async void RulesGridView_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0) return;
        await EditSelectedRuleAsync();
    }

    private async Task EditSelectedRuleAsync()
    {
        var rule = GetSelectedRule();
        if (rule is null)
        {
            MessageBox.Show(this, "Select a rule to edit.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var editForm = new PromotionRuleEditForm(rule);
        while (editForm.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                await _ruleRepository.UpdateAsync(editForm.Rule);
                await LoadRulesAsync();
                return;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Failed to update rule: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private async void DeleteButton_Click(object? sender, EventArgs e)
    {
        var rule = GetSelectedRule();
        if (rule is null)
        {
            MessageBox.Show(this, "Select a rule to delete.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(this,
            $"Delete rule '{rule.Name}'? This will also remove all its merchant and feed assignments.",
            "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        try
        {
            await _ruleRepository.DeleteAsync(rule.Id);
            await LoadRulesAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to delete rule: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void AssignButton_Click(object? sender, EventArgs e)
    {
        var rule = GetSelectedRule();
        if (rule is null)
        {
            MessageBox.Show(this, "Select a rule to manage its assignments.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            var merchants = await _merchantRepository.GetAllAsync();
            var feeds = await _merchantFeedRepository.GetAllFeedsAsync();
            using var assignForm = new PromotionRuleAssignForm(_ruleRepository, rule, merchants, feeds);
            assignForm.ShowDialog(this);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to open assignments: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async void RefreshButton_Click(object? sender, EventArgs e) => await LoadRulesAsync();
}
