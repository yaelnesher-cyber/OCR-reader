using System.Text;

namespace Textify;

/// <summary>Keeps math and English in the right order inside right-to-left text.
/// In a Hebrew line, "x + 12/x = -7" gets scrambled by the bidi algorithm (signs and numbers jump around).
/// Every stretch without Hebrew letters that holds a Latin letter or a digit is cut out as a left-to-right piece.</summary>
public static class Bidi
{
    public const char LRE = '\u202A', PDF = '\u202C', LRM = '\u200E';

    static bool IsHebrew(char c) => c is >= '֐' and <= '׿' or >= 'יִ' and <= 'ﭏ';
    static bool IsStrongLtr(char c) => char.IsLetterOrDigit(c) && !IsHebrew(c);

    /// <summary>Splits a line into pieces; Ltr pieces are math or English.</summary>
    public static List<(string Text, bool Ltr)> Split(string line)
    {
        var result = new List<(string, bool)>();
        int i = 0, n = line.Length;
        var heb = new StringBuilder();
        while (i < n)
        {
            if (IsHebrew(line[i])) { heb.Append(line[i++]); continue; }
            // A stretch with no Hebrew letters.
            int j = i;
            while (j < n && !IsHebrew(line[j])) j++;
            // Trim it so that it starts and ends sensibly: spaces, and brackets that belong to the Hebrew around it, stay outside.
            int s = i, e = j;
            while (s < e && (char.IsWhiteSpace(line[s]) || line[s] is ')' or ']' or ',' or ':' or ';')) s++;
            while (e > s && (char.IsWhiteSpace(line[e - 1]) || line[e - 1] is '(' or '[' or '"' or '\'')) e--;
            // A bracket without its partner in the piece belongs to the Hebrew around it, as in "(בקובץ 1)".
            while (true)
            {
                int open = 0, close = 0;
                for (int k = s; k < e; k++) { if (line[k] is '(' or '[') open++; else if (line[k] is ')' or ']') close++; }
                if (close > open && e > s && line[e - 1] is ')' or ']') { e--; continue; }
                if (open > close && e > s && line[s] is '(' or '[') { s++; continue; }
                break;
            }
            while (s < e && char.IsWhiteSpace(line[s])) s++;
            while (e > s && char.IsWhiteSpace(line[e - 1])) e--;
            // Keep "(1)" or "(א)" style labels whole: if the piece is only a bracket around Hebrew, leave it.
            bool hasStrong = false;
            for (int k = s; k < e; k++) if (IsStrongLtr(line[k])) { hasStrong = true; break; }
            if (!hasStrong || e - s == 0)
            {
                heb.Append(line, i, j - i);
            }
            else
            {
                heb.Append(line, i, s - i);
                if (heb.Length > 0) { result.Add((heb.ToString(), false)); heb.Clear(); }
                result.Add((line[s..e], true));
                heb.Append(line, e, j - e);
            }
            i = j;
        }
        if (heb.Length > 0) result.Add((heb.ToString(), false));
        return result;
    }

    /// <summary>The line as plain text, with each left-to-right piece wrapped in invisible direction marks (for the text box and .txt).</summary>
    public static string Mark(string line)
    {
        bool anyHebrew = false;
        foreach (char c in line) if (IsHebrew(c)) { anyHebrew = true; break; }
        if (!anyHebrew) return line.Length > 0 && HasStrong(line) ? Wrap(line) : line;
        var sb = new StringBuilder();
        foreach (var (text, ltr) in Split(line)) sb.Append(ltr ? Wrap(text) : text);
        return sb.ToString();
    }

    // The Windows text box ignores embedding marks but obeys LRM, so both are used.
    static string Wrap(string t) => $"{LRE}{LRM}{t}{LRM}{PDF}";

    static bool HasStrong(string s) { foreach (char c in s) if (IsStrongLtr(c)) return true; return false; }

    public static string MarkLines(string text) =>
        string.Join("\n", text.Replace("\r\n", "\n").Split('\n').Select(Mark));
}
