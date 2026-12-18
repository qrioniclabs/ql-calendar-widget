using System.Net;
using System.Text.RegularExpressions;

namespace Qrionic.CalendarWidget.Core.Formatting;

/// <summary>
/// Converts event descriptions to safe plain text. Google Calendar stores descriptions edited in
/// its web UI as HTML; we never render HTML (no script/link injection surface), we strip it.
/// </summary>
public static partial class TextSanitizer
{
    public const int MaxLength = 4000;

    public static string? ToPlainText(string? input, int maxLength = MaxLength)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var text = input;
        if (LooksLikeHtml(text))
        {
            text = BreakRegex().Replace(text, "\n");
            text = BlockEndRegex().Replace(text, "\n");
            text = ListItemRegex().Replace(text, "\n• ");
            text = ScriptStyleRegex().Replace(text, string.Empty);
            text = TagRegex().Replace(text, string.Empty);
            text = WebUtility.HtmlDecode(text);
        }

        // Remove control characters except tab/newline (bidi overrides could spoof content).
        var chars = text.Where(c => c is '\n' or '\t' || (!char.IsControl(c) && !IsBidiControl(c))).ToArray();
        text = new string(chars).Replace("\r", string.Empty, StringComparison.Ordinal);
        text = MultiBlankLinesRegex().Replace(text, "\n\n").Trim();

        if (text.Length > maxLength)
        {
            text = text[..maxLength].TrimEnd() + "…";
        }

        return text.Length == 0 ? null : text;
    }

    private static bool LooksLikeHtml(string s) => s.Contains('<', StringComparison.Ordinal) && TagRegex().IsMatch(s);

    private static bool IsBidiControl(char c) => c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069';

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BreakRegex();

    [GeneratedRegex(@"</(p|div|h[1-6]|tr|ul|ol)>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEndRegex();

    [GeneratedRegex(@"<li[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ListItemRegex();

    [GeneratedRegex(@"<(script|style)[^>]*>.*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptStyleRegex();

    [GeneratedRegex(@"</?[a-zA-Z][^>]*>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\n[ \t]*\n(\s*\n)+")]
    private static partial Regex MultiBlankLinesRegex();
}
