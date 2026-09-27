using System.Net.Http;
using TBS.DataAccess.PostgreSQL;

namespace TBS.Admin;

public partial class MainForm : Form
{
    private readonly IMerchantRepository _merchantRepository;
    private readonly ISiteVersionRepository _siteVersionRepository;
    private readonly IMerchantFeedRepository _merchantFeedRepository;
    private readonly IMerchantContactRepository _merchantContactRepository;
    private readonly IContactRoleRepository _contactRoleRepository;
    private readonly ICorrelationSettingsRepository _correlationSettingsRepository;
    private readonly IPromotionRuleRepository _promotionRuleRepository;
    private readonly IFeedSchemaRepository _schemaRepository;
    private readonly ICoverCandidateRepository _coverCandidateRepository;
    private readonly IHttpClientFactory _httpClientFactory;

    public MainForm(
        IMerchantRepository merchantRepository,
        ISiteVersionRepository siteVersionRepository,
        IMerchantFeedRepository merchantFeedRepository,
        IMerchantContactRepository merchantContactRepository,
        IContactRoleRepository contactRoleRepository,
        ICorrelationSettingsRepository correlationSettingsRepository,
        IPromotionRuleRepository promotionRuleRepository,
        IFeedSchemaRepository schemaRepository,
        ICoverCandidateRepository coverCandidateRepository,
        IHttpClientFactory httpClientFactory)
    {
        _merchantRepository = merchantRepository;
        _siteVersionRepository = siteVersionRepository;
        _merchantFeedRepository = merchantFeedRepository;
        _merchantContactRepository = merchantContactRepository;
        _contactRoleRepository = contactRoleRepository;
        _correlationSettingsRepository = correlationSettingsRepository;
        _promotionRuleRepository = promotionRuleRepository;
        _schemaRepository = schemaRepository;
        _coverCandidateRepository = coverCandidateRepository;
        _httpClientFactory = httpClientFactory;
        InitializeComponent();
        Text = "The Book Saver Core Admin";
        Size = new System.Drawing.Size(1600, 960);
        WindowState = FormWindowState.Maximized;

        var globalFilterSettingsButton = new Button
        {
            AutoSize = true,
            Location = new System.Drawing.Point(24, 160),
            Size = new System.Drawing.Size(200, 50),
            Text = "Correlation Settings",
        };
        globalFilterSettingsButton.Click += GlobalFilterSettingsButton_Click;
        Controls.Add(globalFilterSettingsButton);

        var promotionRulesButton = new Button
        {
            AutoSize = true,
            Location = new System.Drawing.Point(24, 220),
            Size = new System.Drawing.Size(200, 50),
            Text = "Promotion Rules",
        };
        promotionRulesButton.Click += PromotionRulesButton_Click;
        Controls.Add(promotionRulesButton);

        var coverImagesButton = new Button
        {
            AutoSize = true,
            Location = new System.Drawing.Point(24, 280),
            Size = new System.Drawing.Size(200, 50),
            Text = "Cover Images",
        };
        coverImagesButton.Click += CoverImagesButton_Click;
        Controls.Add(coverImagesButton);
    }

    private void CoverImagesButton_Click(object? sender, EventArgs e)
    {
        using var form = new CoverImageManagementForm(_coverCandidateRepository);
        form.ShowDialog(this);
    }

    private void MerchantManagementButton_Click(object? sender, EventArgs e)
    {
        using var form = new MerchantListForm(_merchantRepository, _siteVersionRepository, _merchantFeedRepository, _merchantContactRepository, _contactRoleRepository, _correlationSettingsRepository, _promotionRuleRepository, _schemaRepository, _httpClientFactory);
        form.ShowDialog(this);
    }

    private void GlobalFilterSettingsButton_Click(object? sender, EventArgs e)
    {
        using var form = new GlobalFilterSettingsForm(_correlationSettingsRepository);
        form.ShowDialog(this);
    }

    private void PromotionRulesButton_Click(object? sender, EventArgs e)
    {
        using var form = new PromotionRuleListForm(_promotionRuleRepository, _merchantRepository, _merchantFeedRepository);
        form.ShowDialog(this);
    }

    private void ManageMarketsButton_Click(object? sender, EventArgs e)
    {
        using var form = new SiteVersionListForm(_siteVersionRepository);
        form.ShowDialog(this);
    }
}
