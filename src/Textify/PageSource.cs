using PDFtoImage;
using SkiaSharp;

namespace Textify;

/// <param name="Group">The file a page comes from, or null when everything comes from one file (then no file headings are needed).</param>
public record PageLabel(string? Group, int Number, bool StartsGroup);

/// <summary>Turns the files the user chose (one PDF, or several photos) into a list of page images.</summary>
public class PageSource
{
    const int MaxLongSide = 2000;
    readonly List<Func<byte[]>> pages = new();
    readonly List<PageLabel> labels = new();
    public int Count => pages.Count;
    /// <summary>For every page: which file it comes from and its number inside that file, as a PDF viewer shows it.</summary>
    public IReadOnlyList<PageLabel> Labels => labels;
    public string DisplayName { get; }
    public string BaseFilePath { get; }

    public PageSource(IReadOnlyList<string> files)
    {
        var sorted = files.OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
        BaseFilePath = sorted[0];
        int pdfCount = 0;
        bool lastWasPhoto = false;
        int photoNo = 0, groups = 0;
        foreach (var file in sorted)
        {
            if (IsPdf(file))
            {
                pdfCount++;
                groups++;
                lastWasPhoto = false;
                var pdf = File.ReadAllBytes(file);
                int n = Conversion.GetPageCount(pdf, null);
                string name = Path.GetFileNameWithoutExtension(file);
                for (int i = 0; i < n; i++)
                {
                    int index = i;
                    pages.Add(() => RenderPdfPage(pdf, index));
                    labels.Add(new PageLabel(name, i + 1, i == 0));
                }
            }
            else
            {
                // Consecutive photos are pages of one book, numbered on from each other.
                if (!lastWasPhoto) { photoNo = 0; groups++; }
                lastWasPhoto = true;
                string path = file;
                pages.Add(() => LoadImage(path));
                labels.Add(new PageLabel("צילומים", ++photoNo, photoNo == 1));
            }
        }
        if (groups <= 1) for (int i = 0; i < labels.Count; i++) labels[i] = labels[i] with { Group = null };
        DisplayName = sorted.Count == 1 ? Path.GetFileName(sorted[0])
            : pdfCount == 0 ? $"{sorted.Count} תמונות" : $"{sorted.Count} קבצים";
    }

    static bool IsPdf(string path)
    {
        using var f = File.OpenRead(path);
        var head = new byte[5];
        return f.Read(head, 0, 5) == 5 && head[0] == '%' && head[1] == 'P' && head[2] == 'D' && head[3] == 'F';
    }

    /// <summary>Returns the page as JPEG bytes, at most 2000 pixels on the long side.</summary>
    public byte[] GetPageJpeg(int index) => pages[index]();

    static byte[] RenderPdfPage(byte[] pdf, int index)
    {
        using var bmp = Conversion.ToImage(pdf, index, null, new RenderOptions(Dpi: 200, WithAnnotations: true));
        return ToJpeg(bmp);
    }

    static byte[] LoadImage(string path)
    {
        using var codec = SKCodec.Create(path) ?? throw new InvalidDataException("סוג התמונה לא נתמך. אפשר להשתמש ב-JPG או PNG.");
        using var raw = SKBitmap.Decode(codec);
        using var upright = ApplyOrientation(raw, codec.EncodedOrigin);
        return ToJpeg(upright ?? raw);
    }

    static SKBitmap? ApplyOrientation(SKBitmap src, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft) return null;
        bool swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var dst = new SKBitmap(swap ? src.Height : src.Width, swap ? src.Width : src.Height);
        using var c = new SKCanvas(dst);
        switch (origin)
        {
            case SKEncodedOrigin.BottomRight: c.RotateDegrees(180, dst.Width / 2f, dst.Height / 2f); break;
            case SKEncodedOrigin.RightTop: c.Translate(dst.Width, 0); c.RotateDegrees(90); break;
            case SKEncodedOrigin.LeftBottom: c.Translate(0, dst.Height); c.RotateDegrees(270); break;
            default: return null; // mirrored variants are rare in phone photos
        }
        using (var img = SKImage.FromBitmap(src)) c.DrawImage(img, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
        return dst;
    }

    static byte[] ToJpeg(SKBitmap bmp)
    {
        SKBitmap target = bmp;
        SKBitmap? resized = null;
        int longSide = Math.Max(bmp.Width, bmp.Height);
        if (longSide > MaxLongSide)
        {
            double scale = (double)MaxLongSide / longSide;
            resized = bmp.Resize(new SKImageInfo((int)(bmp.Width * scale), (int)(bmp.Height * scale)), new SKSamplingOptions(SKCubicResampler.Mitchell));
            target = resized;
        }
        using var image = SKImage.FromBitmap(target);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 85);
        resized?.Dispose();
        return data.ToArray();
    }
}
