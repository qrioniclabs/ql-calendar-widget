// Counts the Claude tokens that went into building this project and records them in
// tools/token-ledger.json (embedded into the app's About page) and in README.md.
//
// Run from the repository root:
//   dotnet run tools/count-claude-tokens.cs
//   dotnet run tools/count-claude-tokens.cs -- --projects-dir "D:\other\.claude\projects\<folder>" [--projects-dir …]
//
// After renaming or moving the repository folder, Claude Code files new transcripts under a new
// folder name. Run once with --projects-dir pointing at the old folder to merge what was added
// there since the last run; the ledger keeps everything counted before.
//
// How it counts:
// - Claude Code keeps one JSONL transcript per session under
//   %USERPROFILE%\.claude\projects\<repo path with every non-alphanumeric char replaced by '-'>\
//   (sub-agent transcripts live in nested folders and are included).
// - Every assistant message carries message.usage. Streaming writes the same message id several
//   times, so usage is de-duplicated per message id (per-field maximum).
// - "Tokens" = input + cache-creation + cache-read + output tokens, i.e. everything the model
//   processed or produced. The ledger keeps the breakdown.
// - Transcripts are deleted by Claude Code after ~30 days, so the ledger keeps, per session,
//   the highest figures ever seen. Re-running never lowers the total.
//
// Privacy: the ledger only stores transcript file names (random session ids) and numbers —
// no paths, prompts or content.

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

var repoRoot = Directory.GetCurrentDirectory();
if (!File.Exists(Path.Combine(repoRoot, "global.json")))
{
    Console.Error.WriteLine("Run this from the repository root (the folder containing global.json).");
    return 1;
}

var transcriptDirs = new List<string>
{
    Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".claude",
        "projects",
        Regex.Replace(repoRoot, "[^A-Za-z0-9]", "-")),
};
for (var i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--projects-dir")
    {
        transcriptDirs.Add(args[i + 1]);
    }
}

var ledgerPath = Path.Combine(repoRoot, "tools", "token-ledger.json");
var ledger = Ledger.Load(ledgerPath);

foreach (var transcriptDir in transcriptDirs.Distinct(StringComparer.OrdinalIgnoreCase))
{
    if (!Directory.Exists(transcriptDir))
    {
        Console.Error.WriteLine($"No transcripts found at {transcriptDir}; skipped.");
        continue;
    }

    foreach (var file in Directory.EnumerateFiles(transcriptDir, "*.jsonl", SearchOption.AllDirectories))
    {
        var key = Path.GetRelativePath(transcriptDir, file).Replace('\\', '/');
        var usage = Usage.FromTranscript(file);
        if (usage.Total > 0)
        {
            ledger.Merge(key, usage);
        }
    }
}

ledger.Save(ledgerPath);

var total = ledger.Total;
var line = Readme.Line(total.Total);
Readme.Update(Path.Combine(repoRoot, "README.md"), line);

Console.WriteLine($"Sessions in ledger: {ledger.Count}");
Console.WriteLine($"  input          {total.Input,16:N0}");
Console.WriteLine($"  cache creation {total.CacheCreation,16:N0}");
Console.WriteLine($"  cache read     {total.CacheRead,16:N0}");
Console.WriteLine($"  output         {total.Output,16:N0}");
Console.WriteLine($"  total          {total.Total,16:N0}");
Console.WriteLine(line);
return 0;

internal sealed record Usage(long Input, long CacheCreation, long CacheRead, long Output)
{
    public static readonly Usage Zero = new(0, 0, 0, 0);

    public long Total => Input + CacheCreation + CacheRead + Output;

    public static Usage Max(Usage a, Usage b) => new(
        Math.Max(a.Input, b.Input),
        Math.Max(a.CacheCreation, b.CacheCreation),
        Math.Max(a.CacheRead, b.CacheRead),
        Math.Max(a.Output, b.Output));

    public static Usage operator +(Usage a, Usage b) => new(
        a.Input + b.Input,
        a.CacheCreation + b.CacheCreation,
        a.CacheRead + b.CacheRead,
        a.Output + b.Output);

    public static Usage FromTranscript(string path)
    {
        var perMessage = new Dictionary<string, Usage>(StringComparer.Ordinal);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (reader.ReadLine() is { } line)
        {
            if (!line.Contains("\"usage\"", StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                using var doc = JsonDocument.Parse(line);
                if (!doc.RootElement.TryGetProperty("message", out var message)
                    || message.ValueKind != JsonValueKind.Object
                    || !message.TryGetProperty("usage", out var usage)
                    || usage.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var id = message.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.String
                    ? idProp.GetString()!
                    : $"line-{perMessage.Count}";
                var current = new Usage(
                    Read(usage, "input_tokens"),
                    Read(usage, "cache_creation_input_tokens"),
                    Read(usage, "cache_read_input_tokens"),
                    Read(usage, "output_tokens"));
                perMessage[id] = perMessage.TryGetValue(id, out var seen) ? Max(seen, current) : current;
            }
            catch (JsonException)
            {
                // A partially written last line: ignore.
            }
        }

        return perMessage.Values.Aggregate(Zero, (sum, u) => sum + u);
    }

    private static long Read(JsonElement usage, string name) =>
        usage.TryGetProperty(name, out var value) && value.TryGetInt64(out var n) && n > 0 ? n : 0;
}

internal sealed class Ledger
{
    private readonly SortedDictionary<string, Usage> _sessions = new(StringComparer.Ordinal);

    public int Count => _sessions.Count;

    public Usage Total => _sessions.Values.Aggregate(Usage.Zero, (sum, u) => sum + u);

    public void Merge(string key, Usage usage) =>
        _sessions[key] = _sessions.TryGetValue(key, out var old) ? Usage.Max(old, usage) : usage;

    public static Ledger Load(string path)
    {
        var ledger = new Ledger();
        if (!File.Exists(path))
        {
            return ledger;
        }

        var root = JsonNode.Parse(File.ReadAllText(path))?.AsObject();
        if (root?["sessions"] is JsonObject sessions)
        {
            foreach (var (key, node) in sessions)
            {
                if (node is JsonObject o)
                {
                    ledger._sessions[key] = new Usage(
                        o["input"]?.GetValue<long>() ?? 0,
                        o["cacheCreation"]?.GetValue<long>() ?? 0,
                        o["cacheRead"]?.GetValue<long>() ?? 0,
                        o["output"]?.GetValue<long>() ?? 0);
                }
            }
        }

        return ledger;
    }

    public void Save(string path)
    {
        var total = Total;
        var sessions = new JsonObject();
        foreach (var (key, u) in _sessions)
        {
            sessions[key] = new JsonObject
            {
                ["input"] = u.Input,
                ["cacheCreation"] = u.CacheCreation,
                ["cacheRead"] = u.CacheRead,
                ["output"] = u.Output,
                ["total"] = u.Total,
            };
        }

        var root = new JsonObject
        {
            ["description"] = "Claude tokens used to build this project. Maintained by tools/count-claude-tokens.cs.",
            ["updatedUtc"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            ["totalTokens"] = total.Total,
            ["breakdown"] = new JsonObject
            {
                ["input"] = total.Input,
                ["cacheCreation"] = total.CacheCreation,
                ["cacheRead"] = total.CacheRead,
                ["output"] = total.Output,
            },
            ["sessions"] = sessions,
        };

        File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
    }
}

internal static class Readme
{
    private const string Start = "<!-- claude-tokens:start -->";
    private const string End = "<!-- claude-tokens:end -->";

    public static string Line(long total)
    {
        var millions = total / 1_000_000d;
        var text = millions >= 10
            ? millions.ToString("N0", CultureInfo.InvariantCulture)
            : millions.ToString("N1", CultureInfo.InvariantCulture);
        return $"Crafted with the help of {text} million Claude tokens.";
    }

    public static void Update(string path, string line)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var text = File.ReadAllText(path);
        var start = text.IndexOf(Start, StringComparison.Ordinal);
        var end = text.IndexOf(End, StringComparison.Ordinal);
        if (start < 0 || end < start)
        {
            Console.Error.WriteLine("README.md has no claude-tokens markers; not updated.");
            return;
        }

        var updated = string.Concat(text.AsSpan(0, start + Start.Length), line, text.AsSpan(end));
        if (!string.Equals(updated, text, StringComparison.Ordinal))
        {
            File.WriteAllText(path, updated);
        }
    }
}
