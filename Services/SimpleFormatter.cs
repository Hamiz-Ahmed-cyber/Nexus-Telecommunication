using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Nexus.Services;

/// <summary>
/// Turns the plain text an admin types into safe HTML. Everything is HTML-encoded FIRST, so a page can never
/// contain a script tag, and only these patterns are turned into markup:
///   "## Heading", "### Smaller heading", "- bullet", **bold**, blank line = new paragraph.
/// </summary>
public static class SimpleFormatter
{
    private static readonly Regex Bold = new(@"\*\*(.+?)\*\*", RegexOptions.Compiled);

    public static string ToHtml(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";

        var sb = new StringBuilder();
        var para = new List<string>();
        var bullets = new List<string>();

        void FlushPara()
        {
            if (para.Count == 0) return;
            sb.Append("<p>").Append(string.Join("<br>", para)).Append("</p>\n");
            para.Clear();
        }
        void FlushBullets()
        {
            if (bullets.Count == 0) return;
            sb.Append("<ul>");
            foreach (var b in bullets) sb.Append("<li>").Append(b).Append("</li>");
            sb.Append("</ul>\n");
            bullets.Clear();
        }

        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0) { FlushPara(); FlushBullets(); continue; }

            if (line.StartsWith("### ")) { FlushPara(); FlushBullets(); sb.Append("<h3>").Append(Inline(line[4..])).Append("</h3>\n"); }
            else if (line.StartsWith("## ")) { FlushPara(); FlushBullets(); sb.Append("<h2>").Append(Inline(line[3..])).Append("</h2>\n"); }
            else if (line.StartsWith("- ")) { FlushPara(); bullets.Add(Inline(line[2..])); }
            else { FlushBullets(); para.Add(Inline(line)); }
        }
        FlushPara();
        FlushBullets();
        return sb.ToString();
    }

    private static string Inline(string s) => Bold.Replace(WebUtility.HtmlEncode(s), "<strong>$1</strong>");
}
