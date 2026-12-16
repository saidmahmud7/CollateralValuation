using System.Globalization;
using System.Net.Http.Json;
using System.Xml.Linq;
using CollateralValuation.Application.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CollateralValuation.Infrastructure.Services;

public class PasswordHasherAdapter : IPasswordHasher
{
    private readonly PasswordHasher<object> _hasher = new();
    private static readonly object Marker = new();

    public string Hash(string password) => _hasher.HashPassword(Marker, password);

    public bool Verify(string hash, string password) =>
        _hasher.VerifyHashedPassword(Marker, hash, password) != PasswordVerificationResult.Failed;
}

// ---------------- Файловое хранилище ----------------

public class FileStorageOptions
{
    public string RootPath { get; set; } = "storage";
}

public class LocalFileStorage(IOptions<FileStorageOptions> options) : IFileStorage
{
    private string Root => Path.GetFullPath(options.Value.RootPath);

    public async Task<string> SaveAsync(Stream content, string fileName, string folder, CancellationToken ct = default)
    {
        var ext = Path.GetExtension(fileName);
        if (ext.Length > 10) ext = string.Empty;
        var relative = Path.Combine(folder, $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}").Replace('\\', '/');
        var full = Resolve(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var fs = File.Create(full);
        await content.CopyToAsync(fs, ct);
        return relative;
    }

    public Task<Stream> OpenReadAsync(string path, CancellationToken ct = default)
    {
        var full = Resolve(path);
        if (!File.Exists(full)) throw new FileNotFoundException("Файл не найден в хранилище.", path);
        return Task.FromResult<Stream>(File.OpenRead(full));
    }

    public Task DeleteAsync(string path, CancellationToken ct = default)
    {
        var full = Resolve(path);
        if (File.Exists(full)) File.Delete(full);
        return Task.CompletedTask;
    }

    /// <summary>Защита от выхода за пределы корня хранилища (path traversal).</summary>
    private string Resolve(string relative)
    {
        var full = Path.GetFullPath(Path.Combine(Root, relative));
        if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Недопустимый путь к файлу.");
        return full;
    }
}

// ---------------- Курс НБТ ----------------

public class NbtOptions
{
    /// <summary>{0} — дата yyyy-MM-dd.</summary>
    public string UrlTemplate { get; set; } = "https://nbt.tj/ru/kurs/export_xml.php?date={0}&export=xmlout";
    public int TimeoutSeconds { get; set; } = 10;
}

/// <summary>Курс USD с сайта НБТ. XML: &lt;ValCurs&gt;&lt;Valute&gt;&lt;CharCode&gt;USD&lt;/CharCode&gt;&lt;Nominal&gt;1&lt;/Nominal&gt;&lt;Value&gt;9.2244&lt;/Value&gt;…</summary>
public class NbtExchangeRateProvider(HttpClient http, IOptions<NbtOptions> options, ILogger<NbtExchangeRateProvider> logger)
    : IExchangeRateProvider
{
    public async Task<decimal?> GetUsdRateAsync(DateOnly date, CancellationToken ct = default)
    {
        var url = string.Format(CultureInfo.InvariantCulture, options.Value.UrlTemplate, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));
            var xml = await http.GetStringAsync(url, cts.Token);
            return Parse(xml);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Xml.XmlException)
        {
            logger.LogWarning(ex, "Не удалось получить курс НБТ на {Date}", date);
            return null;
        }
    }

    public static decimal? Parse(string xml)
    {
        var doc = XDocument.Parse(xml);
        var usd = doc.Descendants().FirstOrDefault(e =>
            e.Name.LocalName == "Valute" &&
            string.Equals(e.Elements().FirstOrDefault(x => x.Name.LocalName == "CharCode")?.Value.Trim(), "USD", StringComparison.OrdinalIgnoreCase));
        if (usd is null) return null;

        var valueText = usd.Elements().FirstOrDefault(x => x.Name.LocalName == "Value")?.Value.Trim().Replace(',', '.');
        var nominalText = usd.Elements().FirstOrDefault(x => x.Name.LocalName == "Nominal")?.Value.Trim() ?? "1";
        if (!decimal.TryParse(valueText, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)) return null;
        if (!decimal.TryParse(nominalText, NumberStyles.Number, CultureInfo.InvariantCulture, out var nominal) || nominal <= 0) nominal = 1;
        return Math.Round(value / nominal, 4);
    }
}






