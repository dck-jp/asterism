using Asterism.Models;

namespace Asterism.Tests;

public class HeatmapDocumentTests
{
    [Fact]
    public void FourClockwiseTurnsRestoreTheGridAndSelection()
    {
        var doc = HeatmapDocument.FromOwned([1d, 2, 3, 4, 5, 6], 2, 3, 1, 6, "h");
        int x = 1;
        int y = 2;
        try
        {
            for (int i = 0; i < 4; i++)
                doc.Transform(GridTransform.RotateCW, ref x, ref y);

            Assert.Equal(2, doc.Width);
            Assert.Equal(3, doc.Height);
            Assert.Equal([1d, 2, 3, 4, 5, 6], doc.Values);
            Assert.Equal(1, x);
            Assert.Equal(2, y);
        }
        finally
        {
            doc.Dispose();
        }
    }

    [Fact]
    public void ClockwiseTurnReordersCellsWithoutInterpolation()
    {
        var doc = HeatmapDocument.FromOwned([1d, 2, 3, 4, 5, 6], 2, 3, 1, 6, null);
        int x = 0;
        int y = 0;
        try
        {
            doc.Transform(GridTransform.RotateCW, ref x, ref y);
            Assert.Equal(3, doc.Width);
            Assert.Equal(2, doc.Height);
            Assert.Equal([5d, 3, 1, 6, 4, 2], doc.Values);
        }
        finally
        {
            doc.Dispose();
        }
    }

    [Fact]
    public void ColumnSpanMatchesTransposeAndFlipSwapsARow()
    {
        var doc = HeatmapDocument.FromOwned([1d, 2, 3, 4], 2, 2, 1, 4, null);
        int x = 0;
        int y = 0;
        try
        {
            ReadOnlySpan<double> column = doc.Column(0);
            Assert.Equal(1, column[0]);
            Assert.Equal(3, column[1]);
            doc.Transform(GridTransform.FlipHorizontal, ref x, ref y);
            Assert.Equal([2d, 1, 4, 3], doc.Values);
        }
        finally
        {
            doc.Dispose();
        }
    }
}
