using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Textify;

public static class Export
{
    public const string PageHeadingPrefix = "עמוד ";
    const string PrintedMarker = "PRINTED_PAGE:";

    /// <summary>Splits a converted page into its heading and its text. The engine puts the page number printed in the book
    /// on the first line; the heading then shows the book's number first and the file's page number after it.</summary>
    /// <summary>Every page with its headings. FileHeading is set on the first page of each file when several files were converted together.</summary>
    public static IEnumerable<(string? FileHeading, string Heading, string Body)> Blocks(IReadOnlyList<string?> pages, IReadOnlyList<PageLabel>? labels)
    {
        for (int i = 0; i < pages.Count; i++)
        {
            var label = labels != null && i < labels.Count ? labels[i] : new PageLabel(null, i + 1, i == 0);
            var (heading, body) = Page(label.Number, pages[i]);
            yield return (label.Group != null && label.StartsGroup ? label.Group : null, heading, body);
        }
    }

    public static (string Heading, string Body) Page(int number, string? raw)
    {
        string fileNo = number.ToString();
        if (raw == null) return (PageHeadingPrefix + fileNo + " בקובץ", "[העמוד עוד לא הומר]");
        var text = raw.Replace("\r\n", "\n").TrimStart();
        string? printed = null;
        if (text.StartsWith(PrintedMarker, StringComparison.OrdinalIgnoreCase))
        {
            int nl = text.IndexOf('\n');
            string value = (nl < 0 ? text : text[..nl])[PrintedMarker.Length..].Trim();
            text = nl < 0 ? "" : text[(nl + 1)..].TrimStart('\n');
            if (value.Length > 0 && value.Length <= 12 && !value.Equals("none", StringComparison.OrdinalIgnoreCase)) printed = value;
        }
        if (text.Trim().Length == 0) text = "[עמוד ריק]";
        string heading = printed != null ? $"{PageHeadingPrefix}{printed} (בקובץ {fileNo})" : $"{PageHeadingPrefix}{fileNo} בקובץ";
        return (heading, text);
    }

    public static void SaveText(string path, IReadOnlyList<string?> pages, IReadOnlyList<PageLabel>? labels = null)
    {
        var sb = new StringBuilder();
        foreach (var (file, heading, text) in Blocks(pages, labels))
        {
            if (file != null) { sb.AppendLine("קובץ: " + file); sb.AppendLine(); }
            sb.AppendLine(heading);
            sb.AppendLine(Bidi.MarkLines(text));
            sb.AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    /// <summary>Word file, right to left, with every page as Heading 2 so screen reader users can jump between pages with H.</summary>
    public static void SaveWord(string path, IReadOnlyList<string?> pages, IReadOnlyList<PageLabel>? labels = null)
    {
        using var doc = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = doc.AddMainDocumentPart();
        AddStyles(main);
        var body = new Body();
        foreach (var (file, heading, text) in Blocks(pages, labels))
        {
            if (file != null) body.Append(Para("קובץ: " + file, "Heading1"));
            body.Append(Para(heading, "Heading2"));
            foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
                if (line.Trim().Length > 0) body.Append(Para(line.TrimEnd(), null));
        }
        body.Append(new SectionProperties(new BiDi()));
        main.Document = new Document(body);
        main.Document.Save();
    }

    static Paragraph Para(string text, string? style)
    {
        // Right-to-left paragraph. No w:jc on purpose: in a bidi paragraph Word swaps left/right (jc="right" shows on the left),
        // and the default alignment of a right-to-left paragraph is already the right edge.
        var pPr = new ParagraphProperties(new BiDi());
        if (style != null) pPr.PrependChild(new ParagraphStyleId { Val = style });
        var para = new Paragraph(pPr);
        // Hebrew pieces are right-to-left runs; math and English are left-to-right runs, wrapped in an embedding
        // so that signs, brackets and numbers keep their order inside the right-to-left paragraph.
        foreach (var (piece, ltr) in Bidi.Split(text))
        {
            var t = new Text(ltr ? Bidi.LRE + piece + Bidi.PDF : piece) { Space = SpaceProcessingModeValues.Preserve };
            para.Append(ltr ? new Run(t) : new Run(new RunProperties(new RightToLeftText()), t));
        }
        return para;
    }

    static void AddStyles(MainDocumentPart main)
    {
        var part = main.AddNewPart<StyleDefinitionsPart>();
        var fonts = new RunFonts { Ascii = "Arial", HighAnsi = "Arial", ComplexScript = "Arial" };
        part.Styles = new Styles(
            new DocDefaults(
                new RunPropertiesDefault(new RunPropertiesBaseStyle(fonts, new FontSize { Val = "28" }, new FontSizeComplexScript { Val = "28" },
                    new Languages { Bidi = "he-IL" })),
                new ParagraphPropertiesDefault(new ParagraphPropertiesBaseStyle(new BiDi(), new SpacingBetweenLines { After = "160" }))),
            new Style(new StyleName { Val = "Normal" }, new PrimaryStyle()) { Type = StyleValues.Paragraph, StyleId = "Normal", Default = true },
            new Style(
                new StyleName { Val = "heading 2" }, new BasedOn { Val = "Normal" }, new NextParagraphStyle { Val = "Normal" }, new PrimaryStyle(),
                new StyleParagraphProperties(new KeepNext(), new SpacingBetweenLines { Before = "240" }, new OutlineLevel { Val = 1 }),
                new StyleRunProperties(new Bold(), new BoldComplexScript(), new FontSize { Val = "32" }, new FontSizeComplexScript { Val = "32" }))
            { Type = StyleValues.Paragraph, StyleId = "Heading2" },
            new Style(
                new StyleName { Val = "heading 1" }, new BasedOn { Val = "Normal" }, new NextParagraphStyle { Val = "Normal" }, new PrimaryStyle(),
                new StyleParagraphProperties(new KeepNext(), new SpacingBetweenLines { Before = "480" }, new OutlineLevel { Val = 0 }),
                new StyleRunProperties(new Bold(), new BoldComplexScript(), new FontSize { Val = "40" }, new FontSizeComplexScript { Val = "40" }))
            { Type = StyleValues.Paragraph, StyleId = "Heading1" });
        part.Styles.Save();
    }
}
