using TBS.DataModel.Models.Rules;

namespace TBS.Admin;

public partial class PromotionRuleEditForm : Form
{
    private readonly bool _isEdit;

    public PromotionRule Rule { get; private set; }

    public PromotionRuleEditForm(PromotionRule? rule = null)
    {
        InitializeComponent();

        _isEdit = rule is not null;
        Rule = rule is null
            ? new PromotionRule { Kind = RuleKind.HasBarcode, Include = true, IsActive = true }
            : new PromotionRule
            {
                Id = rule.Id,
                Name = rule.Name,
                Kind = rule.Kind,
                Include = rule.Include,
                TextValue = rule.TextValue,
                NumericValue = rule.NumericValue,
                IsActive = rule.IsActive,
                CreatedAt = rule.CreatedAt,
                UpdatedAt = rule.UpdatedAt,
            };

        Text = _isEdit ? "Edit Promotion Rule" : "Add Promotion Rule";

        nameTextBox.Text = Rule.Name;
        kindComboBox.DataSource = Enum.GetValues<RuleKind>();
        kindComboBox.SelectedItem = Rule.Kind;
        includeCheckBox.Checked = Rule.Include;
        textValueTextBox.Text = Rule.TextValue ?? string.Empty;
        numericValueNumericUpDown.Value = Rule.NumericValue ?? 0;
        isActiveCheckBox.Checked = Rule.IsActive;

        UpdateValueFieldVisibility((RuleKind)kindComboBox.SelectedItem!);
        kindComboBox.SelectedIndexChanged += (_, _) => UpdateValueFieldVisibility((RuleKind)kindComboBox.SelectedItem!);
    }

    /// <summary>
    /// Shows the relevant value field for the selected kind and hides the others.
    /// MaxSellRank -> numeric only (include not applicable).
    /// AllowedCategory/AllowedProductType -> text only.
    /// HasBarcode/HasBookBarcode -> neither (no value needed).
    /// </summary>
    private void UpdateValueFieldVisibility(RuleKind kind)
    {
        var needsText    = kind is RuleKind.AllowedCategory or RuleKind.AllowedProductType;
        var needsNumeric = kind is RuleKind.MaxSellRank;
        var needsInclude = kind is not RuleKind.MaxSellRank;

        textValueLabel.Visible    = needsText;
        textValueTextBox.Visible  = needsText;
        numericValueLabel.Visible = needsNumeric;
        numericValueNumericUpDown.Visible = needsNumeric;
        includeLabel.Visible      = needsInclude;
        includeCheckBox.Visible   = needsInclude;
    }

    private void OkButton_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(nameTextBox.Text))
        {
            MessageBox.Show(this, "Name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        var kind = (RuleKind)kindComboBox.SelectedItem!;

        if (kind is RuleKind.AllowedCategory or RuleKind.AllowedProductType
            && string.IsNullOrWhiteSpace(textValueTextBox.Text))
        {
            MessageBox.Show(this, "Text value is required for this rule kind.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        Rule.Name        = nameTextBox.Text.Trim();
        Rule.Kind        = kind;
        Rule.Include     = kind is not RuleKind.MaxSellRank && includeCheckBox.Checked;
        Rule.TextValue   = kind is RuleKind.AllowedCategory or RuleKind.AllowedProductType
                               ? textValueTextBox.Text.Trim()
                               : null;
        Rule.NumericValue = kind is RuleKind.MaxSellRank
                               ? (int)numericValueNumericUpDown.Value
                               : null;
        Rule.IsActive    = isActiveCheckBox.Checked;
    }
}
