using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Soenneker.Utils.Yaml.Abstract;

namespace Soenneker.Eia.Runners.OpenApiClient.Utils;

internal sealed class ReferenceSource(ILogger<ReferenceSource> logger, IConfiguration configuration, IYamlUtil yaml)
{
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All
    })
    {
        DefaultRequestHeaders =
        {
            { "User-Agent", "Soenneker.Eia/1.0 (+https://github.com/soenneker/soenneker.eia.runners.openapiclient)" },
            { "Accept", "text/html, application/zip, */*" }
        },
        Timeout = TimeSpan.FromSeconds(30),
        MaxResponseContentBufferSize = 32 * 1024 * 1024
    };

    internal async Task<JsonObject> Load(CancellationToken token)
    {
        var page = new Uri(configuration["Eia:ClientGenerationUrl"] ?? "https://www.eia.gov/opendata/documentation.php");
        string html = await Get(page, token);
        var match = System.Text.RegularExpressions.Regex.Match(html, @"(?i)href=[""']([^""']*(?:swagger|openapi)[^""']*\.zip)[""']");
        if (!match.Success || !Uri.TryCreate(page, match.Groups[1].Value, out Uri? archive) ||
            archive.Scheme != "https" || archive.Host != page.Host)
            throw new InvalidDataException("Missing EIA specification archive.");
        return Parse(await Get(archive, token));
    }

    private static async Task<string> ReadDocument(HttpResponseMessage response, Uri uri, CancellationToken token)
    {
        if (!uri.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return await response.Content.ReadAsStringAsync(token);
        using var zip = new System.IO.Compression.ZipArchive(await response.Content.ReadAsStreamAsync(token));
        var entry = zip.Entries.Where(e => Path.GetExtension(e.Name).ToLowerInvariant() is ".json" or ".yaml" or ".yml")
            .OrderByDescending(e => e.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).FirstOrDefault();
        if (entry == null || entry.Length is <= 0 or > 16 * 1024 * 1024)
            throw new InvalidDataException("Invalid EIA specification archive.");
        using var reader = new StreamReader(entry.Open());
        return await reader.ReadToEndAsync(token);
    }

    internal JsonObject Parse(string text)
    {
        // Accept either representation if the provider changes the content type.
        string input = text.TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        string? json = input.StartsWith('{') ? input : yaml.YamlToJson(input);
        if (string.IsNullOrEmpty(json) || JsonNode.Parse(json) is not JsonObject spec)
            throw new InvalidDataException("Expected an OpenAPI object.");
        // EIA supplies the version in each route and omits the API origin.
        spec["info"] ??= new JsonObject { ["title"] = "EIA Open Data", ["version"] = "2" };
        spec["servers"] ??= new JsonArray(new JsonObject { ["url"] = "https://api.eia.gov" });
        spec["security"] ??= new JsonArray(new JsonObject { ["api_key"] = new JsonArray() });
        // EIA's "mixed" indicates data whose fields depend on the requested route.
        if (spec["components"]?["schemas"] is JsonObject models)
            foreach (var model in models)
                if (model.Value?["properties"] is JsonObject properties)
                    foreach (var field in properties)
                        if (field.Value is JsonObject schema && schema["type"]?.ToString() == "mixed")
                            schema.Remove("type");
        return spec;
    }

    private async Task<string> Get(Uri uri, CancellationToken token)
    {
        for (int attempt = 1; ; attempt++)
        {
            TimeSpan delay = TimeSpan.FromSeconds(Math.Pow(2, attempt) + Random.Shared.NextDouble());
            try
            {
                using HttpResponseMessage response = await Client.GetAsync(uri, token);
                if (response.Headers.RetryAfter is { } retry)
                    delay = retry.Delta ?? retry.Date - DateTimeOffset.UtcNow ?? delay;
                response.EnsureSuccessStatusCode();
                string text = await ReadDocument(response, uri, token);
                if (string.IsNullOrWhiteSpace(text))
                    throw new InvalidDataException($"Incomplete documentation at {uri}.");
                return text;
            }
            catch (Exception e) when (attempt < 4 && !token.IsCancellationRequested && e is
                (HttpRequestException { StatusCode: null or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests or >= HttpStatusCode.InternalServerError }
                or TaskCanceledException or InvalidDataException))
            {
                if (delay > TimeSpan.FromMinutes(2))
                    throw;
                logger.LogWarning(e, "Retrying {Page} after attempt {Attempt}", uri, attempt);
                await Task.Delay(delay > TimeSpan.Zero ? delay : TimeSpan.FromSeconds(1), token);
            }
        }
    }
}










