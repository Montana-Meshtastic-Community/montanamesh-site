using Microsoft.AspNetCore.Mvc;
using MontanaMesh.Web.Models;
using System.Text.Json;

namespace MontanaMesh.Web.Controllers;

[ApiController]
[Route("api/nodes")]
public class NodesController : ControllerBase
{
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<NodesController> _logger;

    public NodesController(IWebHostEnvironment environment, ILogger<NodesController> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    [HttpGetOrHead("stats")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public ActionResult<NodeStatsResponse> GetStats()
    {
        var statsFilePath = Path.Combine(_environment.ContentRootPath, "data", "node-stats.json");
        try
        {
            var json = System.IO.File.ReadAllText(statsFilePath);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("The node statistics snapshot must be a JSON object.");
            }

            var source = GetValue(root, "source", "Source", "");
            var updatedAtUtc = GetValue(root, "updatedAtUtc", "UpdatedAtUtc", "Not yet updated");
            if (IsFromTheFuture(updatedAtUtc))
            {
                // A snapshot dated ahead of this server is a clock or data error, not fresh data.
                return Ok(new NodeStatsResponse());
            }

            return Ok(new NodeStatsResponse
            {
                TotalNodes = GetValue(root, "totalNodes", "TotalNodes", "0"),
                Nodes30Min = GetValue(root, "nodes30Min", "Nodes30Min", "0"),
                Nodes2Hr = GetValue(root, "nodes2Hr", "Nodes2Hr", "0"),
                Nodes24Hr = GetValue(root, "nodes24Hr", "Nodes24Hr", "0"),
                UpdatedAtUtc = updatedAtUtc,
                Source = source is "meshmonitor-db" or "mqtt" ? source : null
            });
        }
        catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Ok(new NodeStatsResponse());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            LogReadFailureOnce(ex, statsFilePath);
            return Ok(new NodeStatsResponse());
        }
    }

    // A bad snapshot stays bad until the updater rewrites it; log once per file version,
    // not on every page view.
    private static long _lastLoggedFailureStamp = long.MinValue;

    private void LogReadFailureOnce(Exception exception, string statsFilePath)
    {
        long stamp;
        try { stamp = System.IO.File.GetLastWriteTimeUtc(statsFilePath).Ticks; }
        catch (Exception statException) when (statException is IOException or UnauthorizedAccessException) { stamp = 0; }

        if (Interlocked.Exchange(ref _lastLoggedFailureStamp, stamp) != stamp)
        {
            _logger.LogError(exception, "Failed to read node stats from {StatsFilePath}", statsFilePath);
        }
    }

    private static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);

    private static bool IsFromTheFuture(string updatedAtUtc) =>
        DateTimeOffset.TryParse(updatedAtUtc, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var updated)
        && updated - DateTimeOffset.UtcNow > FutureTolerance;

    private static string GetValue(JsonElement root, string camelName, string pascalName, string fallback)
    {
        if (root.TryGetProperty(camelName, out var camelValue))
        {
            return camelValue.ValueKind == JsonValueKind.String ? camelValue.GetString() ?? fallback : camelValue.ToString();
        }

        if (root.TryGetProperty(pascalName, out var pascalValue))
        {
            return pascalValue.ValueKind == JsonValueKind.String ? pascalValue.GetString() ?? fallback : pascalValue.ToString();
        }

        return fallback;
    }
}
