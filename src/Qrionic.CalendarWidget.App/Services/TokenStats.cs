using System.Text.Json;

namespace Qrionic.CalendarWidget.App.Services;

/// <summary>
/// Reads the "crafted with N Claude tokens" figure from the embedded token ledger
/// (maintained by <c>tools/count-claude-tokens.cs</c>).
/// </summary>
internal static class TokenStats
{
    public static long? TotalTokens { get; } = Load();

    private static long? Load()
    {
        try
        {
            using var stream = typeof(TokenStats).Assembly.GetManifestResourceStream("token-ledger.json");
            if (stream is null)
            {
                return null;
            }

            using var doc = JsonDocument.Parse(stream);
            return doc.RootElement.TryGetProperty("totalTokens", out var total) && total.TryGetInt64(out var value) && value > 0
                ? value
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
