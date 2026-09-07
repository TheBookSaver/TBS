using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Rules;

namespace TBS.Admin;

/// <summary>
/// Shows all active promotion rules as a checklist scoped to a single merchant or feed.
/// Checked = the rule is assigned to this merchant/feed.
/// Unchecked = not assigned (general rules still apply regardless).
/// Built entirely in code (no .Designer.cs/.resx).
/// </summary>
public class PromotionRulePickerForm : Form
{
    private readonly IPromotionRuleRepository _ruleRepository;
    private readonly TargetScope _scope;
    private readonly int _targetId;
    private readonly List<PromotionRule> _allRules = [];

    private CheckedListBox _rulesListBox = null!;
    private Button _saveButton = null!;
    private Button _cancelButton = null!;

    public PromotionRulePickerForm(IPromotionRuleRepository ruleRepository, TargetScope scope, int targetId, string targetLabel)
    {
        _ruleRepository = ruleRepository;
        _scope = scope;
        _targetId = targetId;
        BuildUi(targetLabel);
        Load += async (_, _) => await LoadAsync();
    }

    private void BuildUi(string targetLabel)
    {
        Text = $"Promotion Rule Assignments — {targetLabel}";
        Width = 560;
        Height = 500;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new System.Drawing.Size(400, 300);

        var hintLabel = new Label
        {
            Text = "Checked rules are assigned to this target. Unchecked rules are not assigned (general rules still apply to all).",
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = 44,
            Padding = new Padding(8, 8, 8, 0),
            ForeColor = SystemColors.GrayText,
        };

        _rulesListBox = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
        };

        _saveButton = new Button { Text = "Save", Width = 100, Height = 34 };
        _saveButton.Click += async (_, _) => await SaveAsync();
        _cancelButton = new Button { Text = "Cancel", Width = 100, Height = 34, DialogResult = DialogResult.Cancel };

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = 50,
            Padding = new Padding(8),
        };
        buttonPanel.Controls.Add(_cancelButton);
        buttonPanel.Controls.Add(_saveButton);

        Controls.Add(_rulesListBox);
        Controls.Add(buttonPanel);
        Controls.Add(hintLabel);
        AcceptButton = _saveButton;
        CancelButton = _cancelButton;
    }

    private async Task LoadAsync()
    {
        UseWaitCursor = true;
        try
        {
            var allRules = await _ruleRepository.GetAllAsync();
            var assignedIds = _scope == TargetScope.Merchant
                ? await _ruleRepository.GetByMerchantIdAssignmentsAsync(_targetId)
                : await _ruleRepository.GetByFeedIdAssignmentsAsync(_targetId);

            _allRules.Clear();
            _rulesListBox.Items.Clear();

            foreach (var rule in allRules.Where(r => r.IsActive).OrderBy(r => r.Kind.ToString()).ThenBy(r => r.Name))
            {
                _allRules.Add(rule);
                _rulesListBox.Items.Add(FormatRule(rule), assignedIds.Contains(rule.Id));
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load rules: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private async Task SaveAsync()
    {
        UseWaitCursor = true;
        _saveButton.Enabled = false;
        try
        {
            var currentIds = _scope == TargetScope.Merchant
                ? await _ruleRepository.GetByMerchantIdAssignmentsAsync(_targetId)
                : await _ruleRepository.GetByFeedIdAssignmentsAsync(_targetId);

            for (var i = 0; i < _allRules.Count; i++)
            {
                var rule = _allRules[i];
                var isChecked = _rulesListBox.GetItemChecked(i);

                if (isChecked && !currentIds.Contains(rule.Id))
                {
                    if (_scope == TargetScope.Merchant)
                        await _ruleRepository.AssignToMerchantAsync(rule.Id, _targetId);
                    else
                        await _ruleRepository.AssignToMerchantFeedAsync(rule.Id, _targetId);
                }
                else if (!isChecked && currentIds.Contains(rule.Id))
                {
                    if (_scope == TargetScope.Merchant)
                        await _ruleRepository.UnassignFromMerchantAsync(rule.Id, _targetId);
                    else
                        await _ruleRepository.UnassignFromMerchantFeedAsync(rule.Id, _targetId);
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to save rule assignments: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UseWaitCursor = false;
            _saveButton.Enabled = true;
        }
    }

    private static string FormatRule(PromotionRule rule)
    {
        var suffix = rule.Kind switch
        {
            RuleKind.MaxSellRank       => $" ≤ {rule.NumericValue}",
            RuleKind.AllowedCategory   => $": {rule.TextValue}",
            RuleKind.AllowedProductType => $": {rule.TextValue}",
            _                          => rule.Include ? " (include)" : " (exclude)",
        };
        return $"[{rule.Kind}]{suffix}  —  {rule.Name}";
    }
}
