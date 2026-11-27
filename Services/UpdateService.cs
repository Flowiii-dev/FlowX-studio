using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Windows;

namespace flowX.Services;

public sealed class UpdateService
{
    private const string ReleasesApi = "https://api.github.com/repos/Flowiii-dev/FlowX-studio/releases/latest";
    private static readonly HttpClient Client = CreateClient();
    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FlowX-Studio-Updater/1.0");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public async Task CheckAndOfferAsync(Window owner)
    {
        try
        {
            using var response = await Client.GetAsync(ReleasesApi);
            if (!response.IsSuccessStatusCode) return;
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = doc.RootElement;
            var tag = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
            if (!TryVersion(tag, out var latest) || latest <= CurrentVersion()) return;
            var asset = root.GetProperty("assets").EnumerateArray()
                .FirstOrDefault(a => string.Equals(a.GetProperty("name").GetString(), "flowx-setup.exe", StringComparison.OrdinalIgnoreCase));
            if (asset.ValueKind == JsonValueKind.Undefined || !asset.TryGetProperty("browser_download_url", out var urlProp)) return;
            var url = urlProp.GetString();
            if (string.IsNullOrWhiteSpace(url)) return;
            var choice = MessageBox.Show(owner,
                $"FlowX {tag} is available. Download and install the update now? FlowX will close and reopen after installation.",
                "FlowX update available", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (choice != MessageBoxResult.Yes) return;
            var target = Path.Combine(Path.GetTempPath(), "flowx-setup-update.exe");
            await using (var input = await Client.GetStreamAsync(url))
            await using (var output = File.Create(target)) await input.CopyToAsync(output);
            Process.Start(new ProcessStartInfo(target, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS") { UseShellExecute = true });
            App.IsExiting = true;
            Application.Current.Shutdown();
        }
        catch { /* Update checks are best-effort; offline startup should remain unaffected. */ }
    }

    private static Version CurrentVersion() => typeof(UpdateService).Assembly.GetName().Version ?? new Version(1, 0, 0);
    private static bool TryVersion(string? tag, out Version version)
    {
        var normalized = (tag ?? "").TrimStart('v', 'V');
        return Version.TryParse(normalized, out version!);
    }
}
