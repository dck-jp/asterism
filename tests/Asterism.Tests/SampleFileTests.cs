using Asterism.Services;
using CodeD;
using SkiaSharp;

namespace Asterism.Tests;

public class SampleFileTests
{
    public static IEnumerable<object[]> SampleFiles()
    {
        string root = FindSamples();
        yield return [Path.Combine(root, "sample.txt"), false, 3];
        yield return [Path.Combine(root, "sample2.txt"), false, 3];
        yield return [Path.Combine(root, "sample3.txt"), false, 3];
        yield return [Path.Combine(root, "xyz例１.txt"), true, 3];
        yield return [Path.Combine(root, "xyz例２.txt"), true, 3];
        yield return [Path.Combine(root, "xyz例２.txt"), true, 4];
    }

    [Theory]
    [MemberData(nameof(SampleFiles))]
    public async Task ParserAcceptsSample(string path, bool xyz, int zColumn)
    {
        Assert.True(File.Exists(path), path);
        var doc = await CsvHeatmapService.LoadAsync(path, xyz, zColumn);
        try
        {
            Assert.True(doc.Width > 0);
            Assert.True(doc.Height > 0);
            Assert.True(doc.Values.Length >= doc.Width * doc.Height);
        }
        finally
        {
            doc.Dispose();
        }
    }

    [Fact]
    public async Task Sample2BitmapMatchesTheGrid()
    {
        string path = Path.Combine(FindSamples(), "sample2.txt");
        var doc = await CsvHeatmapService.LoadAsync(path, false, 3);
        try
        {
            using SKBitmap bitmap = CsvHeatmapService.Render(
                doc,
                null,
                null,
                HeatmapRenderer.ColorMode.Rainbow,
                HeatmapRenderer.ConvertMode.None,
                false,
                SKColors.Black);
            Assert.Equal(doc.Width, bitmap.Width);
            Assert.Equal(doc.Height, bitmap.Height);
        }
        finally
        {
            doc.Dispose();
        }
    }

    static string FindSamples()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "samples", "sample.txt");
            if (File.Exists(candidate))
                return Path.Combine(dir.FullName, "samples");
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("samples/sample.txt が見つかりません。");
    }
}
