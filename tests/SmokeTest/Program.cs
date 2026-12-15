using Textify;
// Usage: SmokeTest <outdir> <file>...  Renders every page to JPEG and writes a Word and a text file.
var outDir = args[0];
var src = new PageSource(args.Skip(1).ToArray());
Console.WriteLine($"{src.DisplayName}: {src.Count} pages");
var texts = new List<string?>();
for (int i = 0; i < Math.Min(src.Count, 3); i++)
{
    var jpg = src.GetPageJpeg(i);
    File.WriteAllBytes(Path.Combine(outDir, $"page{i + 1}.jpg"), jpg);
    Console.WriteLine($"page {i + 1}: {jpg.Length / 1024} KB");
    texts.Add((i == 1 ? "PRINTED_PAGE: none\n" : $"PRINTED_PAGE: {186 + i}\n") + $"שורה ראשונה בעמוד {i + 1}\nf(x) = x^2 + 3 ≤ 5\n[איור: ציור של עץ]");
}
texts.Add(null);
Export.SaveWord(Path.Combine(outDir, "out.docx"), texts, src.Labels);
Export.SaveText(Path.Combine(outDir, "out.txt"), texts, src.Labels);
