using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace NeoDock.Core.Updates;

/// <summary>A newer release that has an installer attached.</summary>
public sealed record UpdateInfo(Version Version, string MsiUrl, long Size, string? Sha256, string ReleasePageUrl);

public sealed class GitHubAsset
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("browser_download_url")] public string DownloadUrl { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("digest")] public string? Digest { get; set; }
}

public sealed class GitHubRelease
{
    [JsonPropertyName("tag_name")] public string Tag { get; set; } = "";
    [JsonPropertyName("html_url")] public string Url { get; set; } = "";
    [JsonPropertyName("draft")] public bool Draft { get; set; }
    [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
    [JsonPropertyName("assets")] public List<GitHubAsset> Assets { get; set; } = [];
}

[JsonSerializable(typeof(GitHubRelease))]
internal partial class UpdateJsonContext : JsonSerializerContext;

/// <summary>
/// Looks for a newer release of the app on GitHub and downloads its installer. The release workflow names the
/// asset <c>NeoDock-X.Y.Z.msi</c> on tag <c>vX.Y.Z</c>; renaming either breaks updates.
/// </summary>
public sealed class GitHubUpdateSource(string repository, string userAgentVersion)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };

    private HttpRequestMessage Request(string url, string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("NeoDock", userAgentVersion));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        return request;
    }

    /// <summary>The latest release if it is newer than <paramref name="current"/>; null when up to date.</summary>
    public async Task<UpdateInfo?> CheckAsync(Version current, CancellationToken ct = default)
    {
        using var request = Request($"https://api.github.com/repos/{repository}/releases/latest", "application/vnd.github+json");
        using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var release = await System.Text.Json.JsonSerializer.DeserializeAsync(stream, UpdateJsonContext.Default.GitHubRelease, ct).ConfigureAwait(false);
        if (release == null || release.Draft || release.Prerelease) return null;

        var tag = release.Tag.TrimStart('v', 'V');
        if (!Version.TryParse(tag, out var version) || version <= current) return null;

        var msi = release.Assets.FirstOrDefault(a =>
            a.Name.StartsWith("NeoDock-", StringComparison.OrdinalIgnoreCase) && a.Name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase));
        if (msi == null || !msi.DownloadUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;

        var sha = msi.Digest is { } d && d.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? d[7..] : null;
        return new UpdateInfo(version, msi.DownloadUrl, msi.Size, sha, release.Url);
    }

    /// <summary>Downloads the installer into the temp folder and returns its path; verifies the size and, when GitHub gave one, the SHA-256.</summary>
    public async Task<string> DownloadAsync(UpdateInfo update, IProgress<double>? progress, CancellationToken ct = default)
    {
        var folder = Path.Combine(Path.GetTempPath(), "NeoDock");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, $"NeoDock-{update.Version.ToString(3)}.msi");
        var part = target + ".part";

        try
        {
            using var request = Request(update.MsiUrl, "application/octet-stream");
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? update.Size;

            await using (var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
            await using (var file = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                    done += read;
                    if (total > 0) progress?.Report((double)done / total);
                }
            }

            var length = new FileInfo(part).Length;
            if (update.Size > 0 && length != update.Size) throw new InvalidDataException("The downloaded installer has the wrong size.");

            if (update.Sha256 != null)
            {
                await using var check = File.OpenRead(part);
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(check, ct).ConfigureAwait(false));
                if (!hash.Equals(update.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The downloaded installer failed the checksum test.");
            }

            File.Move(part, target, true);
            return target;
        }
        catch
        {
            try { File.Delete(part); } catch (IOException) { }
            throw;
        }
    }
}
