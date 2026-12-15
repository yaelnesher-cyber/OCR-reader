using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace KoreSrikot;

public static class Export
{
    public const string PageHeadingPrefix = "עמוד ";

    public static void SaveText(string path, IReadOnlyList<string?> pages)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < pages.Count; i++)
        {
            sb.AppendLine(PageHeadingPrefix + (i + 1));
            sb.AppendLine(pages[i] ?? "[העמוד עוד לא הומר]");
            sb.AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    /// <summary>Word file, right to left, with every page as Heading 2 so screen reader users can jump between pages with H.</summary>
    public static void SaveWord(string path, IReadOnlyList<string?> pages)
    {
        using var doc = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = doc.AddMainDocumentPart();
        AddStyles(main);
        var body = new Body();
        for (int i = 0; i < pages.Count; i++)
        {
            body.Append(Para(PageHeadingPrefix + (i + 1), "Heading2"));
            var text = pages[i] ?? "[העמוד עוד לא הומר]";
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
        var run = new Run(new RunProperties(new RightToLeftText()), new Text(text) { Space = SpaceProcessingModeValues.Preserve });
        return new Paragraph(pPr, run);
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
            { Type = StyleValues.Paragraph, StyleId = "Heading2" });
        part.Styles.Save();
    }
}
