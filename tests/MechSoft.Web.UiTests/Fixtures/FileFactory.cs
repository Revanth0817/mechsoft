using Microsoft.Playwright;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace MechSoft.Web.UiTests.Fixtures;

/// <summary>TD-20: every file is generated when the test runs; nothing binary is committed.</summary>
public static class FileFactory
{
    public const long EightMb = 8_388_608;

    private static byte[] Encode(Action<Image<Rgba32>, Stream> save, int size, int seed)
    {
        using var img = new Image<Rgba32>(size, size);
        var rnd = new Random(seed);
        img.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                    row[x] = new Rgba32((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256));
            }
        });
        using var ms = new MemoryStream();
        save(img, ms);
        return ms.ToArray();
    }

    public static byte[] Jpeg(int seed = 1, int size = 120) => Encode((i, s) => i.SaveAsJpeg(s), size, seed);
    public static byte[] Png(int seed = 1, int size = 120) => Encode((i, s) => i.SaveAsPng(s), size, seed);
    public static byte[] Webp(int seed = 1, int size = 120) => Encode((i, s) => i.SaveAsWebp(s), size, seed);
    public static byte[] Gif(int seed = 1, int size = 120) => Encode((i, s) => i.SaveAsGif(s), size, seed);
    public static byte[] Bmp(int seed = 1, int size = 60) => Encode((i, s) => i.SaveAsBmp(s), size, seed);
    public static byte[] Tiff(int seed = 1, int size = 60) => Encode((i, s) => i.SaveAsTiff(s), size, seed);

    public static byte[] Pdf() => System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF\n");
    public static byte[] Svg() => System.Text.Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"></svg>");
    public static byte[] Text() => System.Text.Encoding.UTF8.GetBytes("this is not an image");

    /// <summary>A valid JPEG followed by zero bytes up to exactly <paramref name="totalBytes"/> bytes.</summary>
    public static byte[] JpegOfSize(long totalBytes)
    {
        if (totalBytes == 0) return Array.Empty<byte>();
        if (totalBytes == 1) return new byte[] { 0xFF };
        var jpeg = Jpeg();
        var result = new byte[totalBytes];
        Array.Copy(jpeg, result, jpeg.Length);
        return result;
    }

    public static FilePayload Payload(string name, string mimeType, byte[] bytes) =>
        new() { Name = name, MimeType = mimeType, Buffer = bytes };
}
