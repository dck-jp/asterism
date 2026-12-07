using System.Buffers;

namespace Asterism.Models;

public enum GridTransform
{
    RotateCW,
    RotateCCW,
    Rotate180,
    FlipHorizontal,
    FlipVertical,
}

/// <summary>
/// 行優先の数値グリッド。Values の論理長は Width * Height。
/// パーサから受け取った配列は ArrayPool 由来のことがあり、Length は論理長以上になる。
/// </summary>
public sealed class HeatmapDocument : IDisposable
{
    public object Gate { get; } = new();
    public int Width { get; private set; }
    public int Height { get; private set; }
    public double[] Values { get; private set; } = [];
    public double[] TransposedValues { get; private set; } = [];
    public double DataMin { get; private set; }
    public double DataMax { get; private set; }
    public string Header { get; private set; } = "";

    double[,]? _grid;
    bool _pooled;
    bool _disposed;

    public static HeatmapDocument AdoptPooled(
        double[] rented,
        int width,
        int height,
        double dataMin,
        double dataMax,
        string? header)
    {
        long count = (long)width * height;
        if (width <= 0 || height <= 0 || count > int.MaxValue || rented.Length < count)
            throw new InvalidDataException("数値グリッドを構成できません。");

        var doc = new HeatmapDocument
        {
            Width = width,
            Height = height,
            Values = rented,
            DataMin = dataMin,
            DataMax = dataMax,
            Header = header ?? "",
            _pooled = true,
        };
        doc.RebuildTranspose();
        return doc;
    }

    public static HeatmapDocument FromOwned(
        double[] values,
        int width,
        int height,
        double dataMin,
        double dataMax,
        string? header)
    {
        long count = (long)width * height;
        if (width <= 0 || height <= 0 || count > values.Length)
            throw new InvalidDataException("数値グリッドを構成できません。");

        var doc = new HeatmapDocument
        {
            Width = width,
            Height = height,
            Values = values,
            DataMin = dataMin,
            DataMax = dataMax,
            Header = header ?? "",
        };
        doc.RebuildTranspose();
        return doc;
    }

    public ReadOnlySpan<double> Row(int y)
    {
        if ((uint)y >= (uint)Height)
            return [];
        return Values.AsSpan(y * Width, Width);
    }

    public ReadOnlySpan<double> Column(int x)
    {
        if ((uint)x >= (uint)Width)
            return [];
        return TransposedValues.AsSpan(x * Height, Height);
    }

    public double ValueAt(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
            return double.NaN;
        return Values[y * Width + x];
    }

    public double[,] GetGrid()
    {
        if (_grid != null)
            return _grid;

        var grid = new double[Width, Height];
        for (int y = 0; y < Height; y++)
        {
            int row = y * Width;
            for (int x = 0; x < Width; x++)
                grid[x, y] = Values[row + x];
        }

        _grid = grid;
        return grid;
    }

    public void Transform(GridTransform kind, ref int selectedX, ref int selectedY)
    {
        lock (Gate)
        {
            int w = Width;
            int h = Height;
            int nx = selectedX;
            int ny = selectedY;
            Map(kind, w, h, ref nx, ref ny);

            int newW = kind is GridTransform.RotateCW or GridTransform.RotateCCW ? h : w;
            int newH = kind is GridTransform.RotateCW or GridTransform.RotateCCW ? w : h;
            var next = new double[newW * newH];
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    int mx = x;
                    int my = y;
                    Map(kind, w, h, ref mx, ref my);
                    next[my * newW + mx] = Values[row + x];
                }
            }

            if (_pooled)
                ArrayPool<double>.Shared.Return(Values);

            Values = next;
            _pooled = false;
            Width = newW;
            Height = newH;
            _grid = null;
            RebuildTranspose();
            selectedX = Math.Clamp(nx, 0, Math.Max(0, newW - 1));
            selectedY = Math.Clamp(ny, 0, Math.Max(0, newH - 1));
        }
    }

    public void Dispose()
    {
        lock (Gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            if (_pooled)
                ArrayPool<double>.Shared.Return(Values);
            _pooled = false;
            Values = [];
            TransposedValues = [];
            _grid = null;
            Width = 0;
            Height = 0;
        }
    }

    void RebuildTranspose()
    {
        int n = Width * Height;
        if (TransposedValues.Length != n)
            TransposedValues = new double[n];

        for (int y = 0; y < Height; y++)
        {
            int row = y * Width;
            for (int x = 0; x < Width; x++)
                TransposedValues[x * Height + y] = Values[row + x];
        }
    }

    /// <summary>
    /// 画面の y が下向きのとき、内容が時計回りに 90° 回るように写す。
    /// </summary>
    static void Map(GridTransform kind, int width, int height, ref int x, ref int y)
    {
        int ox = x;
        int oy = y;
        switch (kind)
        {
            case GridTransform.RotateCW:
                x = height - 1 - oy;
                y = ox;
                break;
            case GridTransform.RotateCCW:
                x = oy;
                y = width - 1 - ox;
                break;
            case GridTransform.Rotate180:
                x = width - 1 - ox;
                y = height - 1 - oy;
                break;
            case GridTransform.FlipHorizontal:
                x = width - 1 - ox;
                break;
            case GridTransform.FlipVertical:
                y = height - 1 - oy;
                break;
        }
    }
}
