using System.Text.Json;

namespace Qrionic.CalendarWidget.App.Services;

/// <summary>
/// Reads the "crafted with N Claude tokens" figure from the embedded token ledger
/// (maintained by <c>tools/count-claude-tokens.cs</c>).
/// </summary>
internal static class TokenStats
{
    private static readonly (long? Total, IReadOnlyList<string> Models) Ledger = Load();

    public static long? TotalTokens => Ledger.Total;

    /// <summary>Display names of the Claude models that built the app (e.g. "Claude Opus 5.5").</summary>
    public static IReadOnlyList<string> Models => Ledger.Models;

    private static (long?, IReadOnlyList<string>) Load()
    {
        try
        {
            using var stream = typeof(TokenStats).Assembly.GetManifestResourceStream("token-ledger.json");
            if (stream is null)
            {
                return (null, []);
            }

            using var doc = JsonDocument.Parse(stream);
            var root = doc.RootElement;
            long? total = root.TryGetProperty("totalTokens", out var t) && t.TryGetInt64(out var value) && value > 0 ? value : null;
            var models = root.TryGetProperty("models", out var m) && m.ValueKind == JsonValueKind.Array
                ? m.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList()
                : [];
            return (total, models);
        }
        catch (JsonException)
        {
            return (null, []);
        }
    }
}
