using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace DLuzSensiBS.Core;

public class UpdateInfo
{
    public bool TemAtualizacao { get; set; }
    public string VersaoAtual { get; set; } = "1.1.0";
    public string NovaVersao { get; set; } = "";
    public string UrlDownload { get; set; } = "";
    public string ReleaseNotes { get; set; } = "";
}

public static class UpdateService
{
    private const string RepoOwner = "dluzgames";
    private const string RepoName = "DLuzSensiBS";
    private const string ApiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";

    public static Version VersaoAtual
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v ?? new Version(1, 1, 0);
        }
    }

    public static async Task<UpdateInfo> VerificarAtualizacaoAsync()
    {
        var info = new UpdateInfo
        {
            VersaoAtual = VersaoAtual.ToString(3)
        };

        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("User-Agent", "DLuzSensiBS-App");
            client.Timeout = TimeSpan.FromSeconds(8);

            var res = await client.GetAsync(ApiUrl);
            if (!res.IsSuccessStatusCode) return info;

            var json = await res.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("tag_name", out var tagElem))
            {
                string tag = tagElem.GetString() ?? "";
                string versaoStr = tag.TrimStart('v', 'V').Trim();
                if (Version.TryParse(versaoStr, out var versaoRemota))
                {
                    if (versaoRemota > VersaoAtual)
                    {
                        info.TemAtualizacao = true;
                        info.NovaVersao = versaoStr;

                        if (root.TryGetProperty("body", out var bodyElem))
                        {
                            info.ReleaseNotes = bodyElem.GetString() ?? "";
                        }

                        if (root.TryGetProperty("assets", out var assetsElem) && assetsElem.GetArrayLength() > 0)
                        {
                            foreach (var asset in assetsElem.EnumerateArray())
                            {
                                string name = asset.GetProperty("name").GetString() ?? "";
                                if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
                                    name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    info.UrlDownload = asset.GetProperty("browser_download_url").GetString() ?? "";
                                    break;
                                }
                            }
                        }

                        if (string.IsNullOrEmpty(info.UrlDownload) && root.TryGetProperty("html_url", out var htmlElem))
                        {
                            info.UrlDownload = htmlElem.GetString() ?? "";
                        }
                    }
                }
            }
        }
        catch
        {
            // Falha silenciosa de rede/timeout
        }

        return info;
    }

    public static void AbrirLinkDownload(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch { }
    }
}
