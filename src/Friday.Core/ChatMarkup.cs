using System.Text;
using System.Text.RegularExpressions;

namespace Friday.Core;

/// <summary>Sohbette gösterilen bir parça: düz ya da kalın yazı; satır sonu "\n" olarak gelir.</summary>
public sealed record ChatSpan(string Text, bool Bold);

/// <summary>
/// Modelin yazdığı markdown sohbet balonunda okunur gösterilir: "**Planlama:**" kalın, "*   madde" "• madde",
/// "# Başlık" kalın satır, `kod` ve [bağlantı](adres) düz yazı. Eskiden yıldızlar olduğu gibi görünüyordu.
/// </summary>
public static partial class ChatMarkup
{
    public static IReadOnlyList<ChatSpan> Parse(string text)
    {
        var spans = new List<ChatSpan>();
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var bold = false;
            if (Heading().Match(line) is { Success: true } heading)
            {
                line = heading.Groups["x"].Value;
                bold = true;
            }
            else if (Bullet().Match(line) is { Success: true } bullet)
            {
                line = bullet.Groups["i"].Value + "• " + bullet.Groups["x"].Value;
            }

            line = Link().Replace(line, "$1");
            line = line.Replace("`", "", StringComparison.Ordinal);
            AddInline(spans, line, bold);
            if (index < lines.Length - 1)
            {
                spans.Add(new ChatSpan("\n", false));
            }
        }

        return Merge(spans);
    }

    /// <summary>"**kalın**" ve "__kalın__" bölümleri; tek yıldızlı vurgu ("*şu*") düz yazı olur.</summary>
    private static void AddInline(List<ChatSpan> spans, string line, bool bold)
    {
        var at = 0;
        foreach (Match match in Strong().Matches(line))
        {
            if (match.Index > at)
            {
                spans.Add(new ChatSpan(Plain(line[at..match.Index]), bold));
            }

            spans.Add(new ChatSpan(Plain(match.Groups["x"].Value), true));
            at = match.Index + match.Length;
        }

        if (at < line.Length)
        {
            spans.Add(new ChatSpan(Plain(line[at..]), bold));
        }
    }

    private static string Plain(string text) => Emphasis().Replace(text, "$1");

    private static List<ChatSpan> Merge(List<ChatSpan> spans)
    {
        var merged = new List<ChatSpan>();
        var builder = new StringBuilder();
        bool? current = null;
        foreach (var span in spans.Where(span => span.Text.Length > 0))
        {
            if (current is { } weight && weight != span.Bold)
            {
                merged.Add(new ChatSpan(builder.ToString(), weight));
                builder.Clear();
            }

            current = span.Bold;
            builder.Append(span.Text);
        }

        if (current is { } last)
        {
            merged.Add(new ChatSpan(builder.ToString(), last));
        }

        return merged;
    }

    [GeneratedRegex(@"^\s{0,3}#{1,6}\s+(?<x>.*?)\s*#*\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(?<i>\s*)[*\-+•]\s+(?<x>.*)$")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"\*\*(?<x>.+?)\*\*|__(?<x>.+?)__")]
    private static partial Regex Strong();

    [GeneratedRegex(@"(?<![\p{L}\d])\*(?!\s)([^*\n]+?)(?<!\s)\*(?![\p{L}\d])")]
    private static partial Regex Emphasis();

    [GeneratedRegex(@"\[([^\]]+)\]\((?:https?://|www\.)[^)\s]+\)")]
    private static partial Regex Link();
}
