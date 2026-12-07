using SkiaSharp;

namespace Asterism.Controls;

public readonly struct DrawSegment
{
    public readonly int Offset;
    public readonly int Count;

    public DrawSegment(int offset, int count)
    {
        Offset = offset;
        Count = count;
    }
}

/// <summary>
/// 断面の Min-Max 間引き。この型のメソッドはヒープを確保しない。
/// </summary>
public static class ProfileDecimator
{
    public const int ConvertNone = 0;
    public const int ConvertLn = 1;
    public const int ConvertLog = 2;

    public static void ComputeScale(
        ReadOnlySpan<double> samples,
        int convertMode,
        bool autoscale,
        double rawMin,
        double rawMax,
        out double usedMin,
        out double usedMax)
    {
        if (!autoscale && TryConvert(rawMin, convertMode, out double lo) && TryConvert(rawMax, convertMode, out double hi))
        {
            if (lo > hi)
                (lo, hi) = (hi, lo);
            usedMin = lo;
            usedMax = hi;
            return;
        }

        bool any = false;
        double min = 0;
        double max = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            if (!TryConvert(samples[i], convertMode, out double c))
                continue;
            if (!any)
            {
                min = max = c;
                any = true;
            }
            else
            {
                if (c < min) min = c;
                if (c > max) max = c;
            }
        }

        if (!any)
        {
            usedMin = 0;
            usedMax = 1;
            return;
        }

        usedMin = min;
        usedMax = max;
    }

    public static int Decimate(
        ReadOnlySpan<double> samples,
        int pixelCount,
        float origin,
        float length,
        double scaleMin,
        double scaleMax,
        int convertMode,
        bool valueOnY,
        float valueOrigin,
        float valueLength,
        SKPoint[] points,
        DrawSegment[] segments,
        out int segmentCount)
    {
        segmentCount = 0;
        int n = samples.Length;
        if (n == 0 || pixelCount <= 0 || points.Length == 0 || segments.Length == 0 || length == 0)
            return 0;

        VisibleRange(n, origin, length, pixelCount, out int i0, out int i1);
        int visible = i1 - i0;
        if (visible <= 0)
            return 0;

        var builder = new Builder(points, segments);
        if (visible <= pixelCount)
        {
            int start = i0 > 0 ? i0 - 1 : i0;
            int end = i1 < n ? i1 + 1 : i1;
            for (int i = start; i < end; i++)
            {
                if (!TryConvert(samples[i], convertMode, out double c))
                {
                    builder.Break();
                    continue;
                }

                builder.Add(Map(i, n, origin, length, c, scaleMin, scaleMax, valueOnY, valueOrigin, valueLength));
            }
        }
        else
        {
            for (int p = 0; p < pixelCount; p++)
            {
                double startF = ((p - origin) / length) * n - 0.5;
                double endF = ((p + 1 - origin) / length) * n - 0.5;
                if (startF > endF)
                    (startF, endF) = (endF, startF);
                int start = ClampFloor(startF, n);
                int end = ClampCeil(endF, n);
                if (start >= end)
                    continue;

                bool any = false;
                bool allMissing = true;
                double cMin = 0;
                double cMax = 0;
                int iMin = 0;
                int iMax = 0;
                for (int i = start; i < end; i++)
                {
                    if (!TryConvert(samples[i], convertMode, out double c))
                        continue;
                    allMissing = false;
                    if (!any)
                    {
                        any = true;
                        cMin = cMax = c;
                        iMin = iMax = i;
                    }
                    else
                    {
                        if (c < cMin) { cMin = c; iMin = i; }
                        if (c > cMax) { cMax = c; iMax = i; }
                    }
                }

                if (!any)
                {
                    if (allMissing)
                        builder.Break();
                    continue;
                }

                if (iMin == iMax || cMin == cMax)
                {
                    builder.Add(Map(iMin, n, origin, length, cMin, scaleMin, scaleMax, valueOnY, valueOrigin, valueLength));
                }
                else if (iMin < iMax)
                {
                    builder.Add(Map(iMin, n, origin, length, cMin, scaleMin, scaleMax, valueOnY, valueOrigin, valueLength));
                    builder.Add(Map(iMax, n, origin, length, cMax, scaleMin, scaleMax, valueOnY, valueOrigin, valueLength));
                }
                else
                {
                    builder.Add(Map(iMax, n, origin, length, cMax, scaleMin, scaleMax, valueOnY, valueOrigin, valueLength));
                    builder.Add(Map(iMin, n, origin, length, cMin, scaleMin, scaleMax, valueOnY, valueOrigin, valueLength));
                }
            }
        }

        builder.Break();
        segmentCount = builder.SegCount;
        return builder.Count;
    }

    public static float Along(int index, int count, float origin, float length)
    {
        if (count <= 0)
            return origin;
        return origin + (index + 0.5f) / count * length;
    }

    public static bool TryConvert(double value, int convertMode, out double converted)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            converted = 0;
            return false;
        }

        if (convertMode == ConvertNone)
        {
            converted = value;
            return true;
        }

        if (value <= 0)
        {
            converted = 0;
            return false;
        }

        converted = convertMode == ConvertLog ? Math.Log10(value) : Math.Log(value);
        return true;
    }

    static SKPoint Map(
        int index,
        int count,
        float origin,
        float length,
        double converted,
        double scaleMin,
        double scaleMax,
        bool valueOnY,
        float valueOrigin,
        float valueLength)
    {
        float along = Along(index, count, origin, length);
        double span = scaleMax - scaleMin;
        float t = span == 0 ? 0.5f : (float)((converted - scaleMin) / span);
        if (t < 0) t = 0;
        if (t > 1) t = 1;
        float across = valueOnY
            ? valueOrigin + valueLength * (1f - t)
            : valueOrigin + valueLength * t;
        return valueOnY ? new SKPoint(along, across) : new SKPoint(across, along);
    }

    static void VisibleRange(int count, float origin, float length, int pixelCount, out int i0, out int i1)
    {
        double a = ((0d - origin) / length) * count - 0.5;
        double b = ((pixelCount - origin) / length) * count - 0.5;
        if (a > b)
            (a, b) = (b, a);
        i0 = ClampFloor(a, count);
        i1 = ClampCeil(b, count);
        if (i0 > i1)
            i0 = i1;
    }

    static int ClampFloor(double value, int count)
    {
        if (double.IsNaN(value) || value <= 0)
            return 0;
        if (value >= count)
            return count;
        return (int)Math.Floor(value);
    }

    static int ClampCeil(double value, int count)
    {
        if (double.IsNaN(value) || value <= 0)
            return 0;
        if (value >= count)
            return count;
        return (int)Math.Ceiling(value);
    }

    ref struct Builder
    {
        readonly SKPoint[] _points;
        readonly DrawSegment[] _segs;
        public int Count;
        public int SegCount;
        int _runStart;
        bool _inRun;

        public Builder(SKPoint[] points, DrawSegment[] segs)
        {
            _points = points;
            _segs = segs;
        }

        public void Add(SKPoint point)
        {
            if (Count >= _points.Length || SegCount >= _segs.Length)
                return;
            if (!_inRun)
            {
                _runStart = Count;
                _inRun = true;
            }

            _points[Count++] = point;
        }

        public void Break()
        {
            if (_inRun && Count > _runStart && SegCount < _segs.Length)
                _segs[SegCount++] = new DrawSegment(_runStart, Count - _runStart);
            _inRun = false;
        }
    }
}
