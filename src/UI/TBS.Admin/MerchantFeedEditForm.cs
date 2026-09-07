using System.Net.Http;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using TBS.DataAccess.PostgreSQL;
using TBS.DataModel.Models.Merchant;

namespace TBS.Admin;

public partial class MerchantFeedEditForm : Form
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IFeedSchemaRepository _schemaRepository;
    private int _currentPreviewPage;

    /// <summary>
    /// The URL that the settings grid was last populated from. Used so that simply tabbing
    /// out of the URL box does not re-parse (and therefore discard) settings the operator
    /// has edited by hand in the grid.
    /// </summary>
    private string _lastParsedUrl = string.Empty;

    public MerchantFeed Feed { get; private set; }

    public MerchantFeedEditForm(IHttpClientFactory httpClientFactory, IFeedSchemaRepository schemaRepository, int merchantId, MerchantFeed? feed = null)
    {
        _httpClientFactory = httpClientFactory;
        _schemaRepository = schemaRepository;
        InitializeComponent();

        Feed = feed is null
            ? new MerchantFeed { MerchantId = merchantId }
            : new MerchantFeed
            {
                Id = feed.Id,
                MerchantId = feed.MerchantId,
                Name = feed.Name,
                BaseUrl = feed.BaseUrl,
                OriginalUrl = feed.OriginalUrl,
                Format = feed.Format,
                ProviderType = feed.ProviderType,
                IsActive = feed.IsActive,
                SettingsJson = feed.SettingsJson,
                PagingParamName = feed.PagingParamName,
                PagingStartValue = feed.PagingStartValue,
                PageDelayMs = feed.PageDelayMs,
                ErrorCooldownMs = feed.ErrorCooldownMs,
                MaxRetries = feed.MaxRetries,
                MaxPages = feed.MaxPages,
                SchemaId = feed.SchemaId,
                CreatedAt = feed.CreatedAt,
                UpdatedAt = feed.UpdatedAt,
            };

        Text = feed is null ? "Add Feed" : "Edit Feed";

        nameTextBox.Text = Feed.Name;
        urlTextBox.Text = Feed.OriginalUrl;
        baseUrlTextBox.Text = Feed.BaseUrl;
        formatTextBox.Text = Feed.Format;
        isActiveCheckBox.Checked = Feed.IsActive;
        providerTypeComboBox.Text = Feed.ProviderType;
        pagingParamNameTextBox.Text = Feed.PagingParamName ?? string.Empty;
        pagingStartValueNumericUpDown.Value = Feed.PagingStartValue ?? 1;
        pageDelayMsNumericUpDown.Value = Feed.PageDelayMs;
        errorCooldownMsNumericUpDown.Value = Feed.ErrorCooldownMs;
        maxRetriesNumericUpDown.Value = Feed.MaxRetries;
        maxPagesNumericUpDown.Value = Feed.MaxPages;

        PopulateSettingsGrid(Feed.GetSettings());

        // The grid was populated from saved SettingsJson, not from the URL. Record the current
        // URL so leaving the URL box without changing it won't overwrite those saved settings.
        _lastParsedUrl = urlTextBox.Text.Trim();

        Load += async (_, _) => await LoadSchemasAsync();
    }

    private async Task LoadSchemasAsync()
    {
        try
        {
            var schemas = await _schemaRepository.GetAllAsync();
            schemaComboBox.Items.Clear();
            schemaComboBox.Items.Add(new FeedSchemaItem(null, "(none)"));
            foreach (var s in schemas.OrderBy(s => s.Name))
                schemaComboBox.Items.Add(new FeedSchemaItem(s.Id, s.Name));

            // Select the current schema
            var match = schemaComboBox.Items.Cast<FeedSchemaItem>()
                .FirstOrDefault(i => i.Id == Feed.SchemaId);
            schemaComboBox.SelectedItem = match ?? schemaComboBox.Items[0];
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Failed to load schemas: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private sealed record FeedSchemaItem(int? Id, string Name)
    {
        public override string ToString() => Name;
    }

    private void PopulateSettingsGrid(Dictionary<string, string> settings)
    {
        settingsGridView.Rows.Clear();
        foreach (var (key, value) in settings)
            settingsGridView.Rows.Add(key, value);
    }

    /// <summary>Reads the current key/value pairs out of the settings grid.</summary>
    private Dictionary<string, string> ReadSettingsGrid()
    {
        var settings = new Dictionary<string, string>();
        foreach (DataGridViewRow row in settingsGridView.Rows)
        {
            if (row.IsNewRow)
                continue;

            var key = row.Cells["keyColumn"].Value as string;
            if (string.IsNullOrWhiteSpace(key))
                continue;

            settings[key.Trim()] = (row.Cells["valueColumn"].Value as string) ?? string.Empty;
        }

        return settings;
    }

    private void UrlTextBox_Leave(object? sender, EventArgs e)
    {
        // Only re-parse if the operator actually changed the URL. Otherwise merely tabbing
        // out of the box would rebuild the grid from the URL query string and silently drop
        // any settings the operator edited by hand (e.g. a changed 'limit').
        if (urlTextBox.Text.Trim().Equals(_lastParsedUrl, StringComparison.Ordinal))
            return;

        ParseUrl(replaceExistingSettings: false);
    }

    // Explicit button press means "rebuild from this URL" — replace the grid contents.
    private void ParseUrlButton_Click(object? sender, EventArgs e) => ParseUrl(replaceExistingSettings: true);

    private void ParseUrl(bool replaceExistingSettings)
    {
        var url = urlTextBox.Text.Trim();
        if (string.IsNullOrEmpty(url))
            return;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            MessageBox.Show(this, "That doesn't look like a valid absolute URL.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        baseUrlTextBox.Text = uri.GetLeftPart(UriPartial.Path);

        var parsed = new Dictionary<string, string>();
        var query = uri.Query.TrimStart('?');
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = pair.IndexOf('=');
            var key = idx >= 0 ? pair[..idx] : pair;
            var value = idx >= 0 ? pair[(idx + 1)..] : string.Empty;
            parsed[Uri.UnescapeDataString(key)] = Uri.UnescapeDataString(value);
        }

        if (replaceExistingSettings)
        {
            PopulateSettingsGrid(parsed);
        }
        else
        {
            // Merge: keep operator-edited values, only add keys that aren't in the grid yet.
            var merged = ReadSettingsGrid();
            foreach (var (key, value) in parsed)
                if (!merged.ContainsKey(key))
                    merged[key] = value;

            PopulateSettingsGrid(merged);
        }

        _lastParsedUrl = url;

        if (parsed.TryGetValue("format", out var format) && string.IsNullOrWhiteSpace(formatTextBox.Text))
            formatTextBox.Text = format;
    }

    private void OkButton_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(urlTextBox.Text))
        {
            MessageBox.Show(this, "Full URL is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        if (string.IsNullOrWhiteSpace(baseUrlTextBox.Text))
        {
            MessageBox.Show(this, "Click 'Parse URL' to derive the base URL before saving.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        var settings = ReadSettingsGrid();

        Feed.Name = string.IsNullOrWhiteSpace(nameTextBox.Text) ? null : nameTextBox.Text.Trim();
        Feed.OriginalUrl = urlTextBox.Text.Trim();
        Feed.BaseUrl = baseUrlTextBox.Text.Trim();
        Feed.Format = string.IsNullOrWhiteSpace(formatTextBox.Text) ? null : formatTextBox.Text.Trim();
        Feed.IsActive = isActiveCheckBox.Checked;
        Feed.ProviderType = string.IsNullOrWhiteSpace(providerTypeComboBox.Text) ? "GenericCsv" : providerTypeComboBox.Text.Trim();

        var pagingParamName = pagingParamNameTextBox.Text.Trim();
        Feed.PagingParamName = string.IsNullOrWhiteSpace(pagingParamName) ? null : pagingParamName;
        Feed.PagingStartValue = Feed.PagingParamName is null ? null : (int)pagingStartValueNumericUpDown.Value;
        Feed.PageDelayMs = (int)pageDelayMsNumericUpDown.Value;
        Feed.ErrorCooldownMs = (int)errorCooldownMsNumericUpDown.Value;
        Feed.MaxRetries = (int)maxRetriesNumericUpDown.Value;
        Feed.MaxPages = (int)maxPagesNumericUpDown.Value;

        Feed.SetSettings(settings);
        Feed.SchemaId = (schemaComboBox.SelectedItem as FeedSchemaItem)?.Id;
    }

    private async Task PreviewFeedAsync(Uri uri)
    {
        previewButton.Enabled = false;
        buttonNextPage.Enabled = false;
        previewTextBox.Text = "Loading...";
        UseWaitCursor = true;
        Cursor.Current = Cursors.WaitCursor;
        try
        {
            using var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);
            using var response = await client.GetAsync(uri);

            if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                previewTextBox.Text =
                    "The feed server responded with 429 (Too Many Requests) - it is rate-limiting this " +
                    "connection. Wait a bit before previewing/paging again; repeatedly clicking Preview or " +
                    "Next Page in quick succession can trigger this.";
                return;
            }

            response.EnsureSuccessStatusCode();
            var raw = await response.Content.ReadAsStringAsync();
            previewTextBox.Text = PrettyPrint(raw, formatTextBox.Text);
        }
        catch (Exception ex)
        {
            previewTextBox.Text = $"Failed to fetch/preview feed: {ex.Message}";
        }
        finally
        {
            previewButton.Enabled = true;
            buttonNextPage.Enabled = !string.IsNullOrWhiteSpace(pagingParamNameTextBox.Text);
            UseWaitCursor = false;
            Cursor.Current = Cursors.Default;
        }
    }

    /// <summary>
    /// Builds the effective feed URL to preview from the Base URL plus the settings grid's current
    /// key/value rows, so edits made in the grid (after parsing) are reflected in the preview instead
    /// of always re-fetching the originally pasted URL.
    /// </summary>
    private bool TryBuildPreviewUri(out Uri uri, out string error, int? pageOverride = null)
    {
        uri = null!;
        error = string.Empty;

        var baseUrl = baseUrlTextBox.Text.Trim();
        if (string.IsNullOrEmpty(baseUrl))
            baseUrl = urlTextBox.Text.Trim();

        if (string.IsNullOrEmpty(baseUrl) || !Uri.TryCreate(baseUrl.Split('?')[0], UriKind.Absolute, out _))
        {
            error = "Enter a valid full URL (and click 'Parse URL') before previewing.";
            return false;
        }

        var pagingParamName = pagingParamNameTextBox.Text.Trim();
        var settings = new Dictionary<string, string>();
        foreach (DataGridViewRow row in settingsGridView.Rows)
        {
            if (row.IsNewRow)
                continue;

            var key = row.Cells["keyColumn"].Value as string;
            if (string.IsNullOrWhiteSpace(key))
                continue;

            settings[key.Trim()] = (row.Cells["valueColumn"].Value as string) ?? string.Empty;
        }

        if (pageOverride is not null && !string.IsNullOrWhiteSpace(pagingParamName))
            settings[pagingParamName] = pageOverride.Value.ToString();

        var queryParts = settings.Select(kv =>
            $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}").ToList();

        var effectiveUrl = baseUrl.Split('?')[0];
        if (queryParts.Count > 0)
            effectiveUrl += "?" + string.Join('&', queryParts);

        if (!Uri.TryCreate(effectiveUrl, UriKind.Absolute, out uri!))
        {
            error = "The Base URL combined with the current settings does not form a valid URL.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Best-effort pretty-print: uses the declared format if set, otherwise sniffs the content
    /// (starts with '&lt;' -&gt; XML, '{'/'[' -&gt; JSON, else treated as CSV/plain text and shown as-is).
    /// </summary>
    private static string PrettyPrint(string raw, string? declaredFormat)
    {
        var format = declaredFormat?.Trim().ToLowerInvariant();
        var trimmed = raw.TrimStart();

        var isXml = format == "xml" || (string.IsNullOrEmpty(format) && trimmed.StartsWith('<'));
        var isJson = format == "json" || (string.IsNullOrEmpty(format) && (trimmed.StartsWith('{') || trimmed.StartsWith('[')));

        try
        {
            if (isXml)
            {
                var doc = XDocument.Parse(raw);
                using var writer = new StringWriter();
                using (var xmlWriter = XmlWriter.Create(writer, new XmlWriterSettings { Indent = true, IndentChars = "  " }))
                    doc.Save(xmlWriter);
                return writer.ToString();
            }

            if (isJson)
            {
                using var doc = JsonDocument.Parse(raw);
                return JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true });
            }
        }
        catch (Exception ex)
        {
            // Fall through to raw text, but let the user know pretty-printing failed (content is
            // still shown below so they can still inspect it, e.g. a malformed feed).
            return $"[Pretty-print failed: {ex.Message}]\r\n\r\n{raw}";
        }

        // CSV/plain text: show as-is.
        return raw;
    }

    private async void previewButton_Click_1(object sender, EventArgs e)
    {
        var pagingParamName = pagingParamNameTextBox.Text.Trim();
        _currentPreviewPage = string.IsNullOrWhiteSpace(pagingParamName)
            ? 0
            : (int)pagingStartValueNumericUpDown.Value;

        if (!TryBuildPreviewUri(out var uri, out var error, _currentPreviewPage == 0 ? null : _currentPreviewPage))
        {
            MessageBox.Show(this, error, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        buttonNextPage.Enabled = !string.IsNullOrWhiteSpace(pagingParamName);

        await PreviewFeedAsync(uri);
    }

    private async void buttonNextPage_Click(object? sender, EventArgs e)
    {
        _currentPreviewPage++;

        if (!TryBuildPreviewUri(out var uri, out var error, _currentPreviewPage))
        {
            MessageBox.Show(this, error, "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _currentPreviewPage--;
            return;
        }

        await PreviewFeedAsync(uri);
    }
}
