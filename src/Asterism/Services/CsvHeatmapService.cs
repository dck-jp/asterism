using Asterism.Models;
using CodeD;
using SkiaSharp;

namespace Asterism.Services;

public static class CsvHeatmapService
{
    public static async Task<HeatmapDocument> LoadAsync(string path, bool xyz, int zColumn)
    {
        if (xyz)
        {
            XyzCsvParser parser = await XyzCsvParser.CreateAsync(path, Math.Max(3, zColumn));
            try
            {
                return Adopt(parser.ExtractRowMajorBuffer(true), parser.XSize, parser.YSize, parser.Min, parser.Max, parser.Header);
            }
            finally
            {
                parser.Dispose();
            }
        }

        GridCsvParser grid = await GridCsvParser.CreateAsync(path);
        try
        {
            return Adopt(grid.ExtractRowMajorBuffer(true), grid.XSize, grid.YSize, grid.Min, grid.Max, grid.Header);
        }
        finally
        {
            grid.Dispose();
        }
    }

    public static SKBitmap Render(
        HeatmapDocument document,
        double? min,
        double? max,
        HeatmapRenderer.ColorMode colorMode,
        HeatmapRenderer.ConvertMode convertMode,
        bool enableOutOfRange,
        SKColor outOfRange)
    {
        lock (document.Gate)
        {
            using HeatmapRenderer renderer = CreateRenderer(document);
            renderer.EnablesOutOfRangeColor = enableOutOfRange;
            renderer.OutOfRangeColor = outOfRange;
            return renderer.ToBitmap(min, max, colorMode, convertMode);
        }
    }

    public static SKBitmap RenderColorBar(HeatmapRenderer.ColorMode colorMode)
    {
        var ramp = new double[256, 1];
        for (int x = 0; x < 256; x++)
            ramp[x, 0] = x;

        using var renderer = new HeatmapRenderer(ramp, 0, "");
        return renderer.ToBitmap(0, 255, colorMode, HeatmapRenderer.ConvertMode.None);
    }

    public static void SaveGrid(HeatmapDocument document, string path)
    {
        lock (document.Gate)
        {
            using HeatmapRenderer renderer = CreateRenderer(document);
            renderer.SaveAs(path);
        }
    }

    public static byte[] EncodePng(SKBitmap bitmap)
    {
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public static HeatmapRenderer.ColorMode ToColorMode(int index) => index switch
    {
        0 => HeatmapRenderer.ColorMode.Monochorome,
        2 => HeatmapRenderer.ColorMode.BlackPurpleWhite,
        _ => HeatmapRenderer.ColorMode.Rainbow,
    };

    public static HeatmapRenderer.ConvertMode ToConvertMode(int index) => index switch
    {
        1 => HeatmapRenderer.ConvertMode.ln,
        2 => HeatmapRenderer.ConvertMode.log,
        _ => HeatmapRenderer.ConvertMode.None,
    };

    static HeatmapRenderer CreateRenderer(HeatmapDocument document)
        => new(document.GetGrid(), 0, document.Header);

    static HeatmapDocument Adopt(double[] rented, int width, int height, double min, double max, string? header)
    {
        try
        {
            return HeatmapDocument.AdoptPooled(rented, width, height, min, max, header);
        }
        catch
        {
            System.Buffers.ArrayPool<double>.Shared.Return(rented);
            throw;
        }
    }
}
