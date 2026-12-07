using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace Asterism.Controls;

public sealed class FastProfileGraphControl : Control
{
    readonly object _gate = new();

    // タブを離れてもこのインスタンスは残る。ペイントを detach で破棄すると再表示で落ちる。
    readonly SKPaint _fill;
    readonly SKPaint _border;
    readonly SKPaint _tick;
    readonly SKPaint _grid;
    readonly SKPaint _line;
    readonly SKPaint _marker;
    readonly SKPaint _dot;
    readonly SKPaint _legendBg;
    readonly SKPaint _legendBorder;
    readonly SKPaint _legendText;
    readonly SKPathEffect _dash;
    readonly SKPathEffect _markerDash;
    readonly ProfileDrawOperation _operation;
    SKPoint[] _points = new SKPoint[256];
    DrawSegment[] _segments = new DrawSegment[256];
    double[]? _buffer;
    int _offset;
    int _length;
    int _markerIndex = -1;
    int _pointCount;
    int _segmentCount;
    float _origin;
    float _lengthPx = 1;
    double _rawMin;
    double _rawMax = 1;
    double _scaleMin;
    double _scaleMax = 1;
    bool _autoscale = true;
    int _convertMode;
    bool _hasSeries;
    bool _markerVisible;
    float _markerAlong;
    bool _markerHasValue;
    double _markerValue;

    public FastProfileGraphControl()
    {
        ClipToBounds = true;
        _fill = new SKPaint { Color = new SKColor(24, 24, 24), Style = SKPaintStyle.Fill, IsAntialias = false };
        _border = new SKPaint { Color = new SKColor(150, 150, 150), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = false };
        _tick = new SKPaint { Color = new SKColor(150, 150, 150), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = false };
        _dash = SKPathEffect.CreateDash([2f, 3f], 0);
        _markerDash = SKPathEffect.CreateDash([3f, 3f], 0);
        _grid = new SKPaint
        {
            Color = new SKColor(52, 52, 52),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1,
            IsAntialias = false,
            PathEffect = _dash,
        };
        _line = new SKPaint
        {
            Color = new SKColor(59, 130, 246),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.25f,
            IsAntialias = false,
            StrokeJoin = SKStrokeJoin.Miter,
        };
        _marker = new SKPaint
        {
            Color = new SKColor(180, 180, 180, 180),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1,
            IsAntialias = false,
            PathEffect = _markerDash,
        };
        _dot = new SKPaint { Color = new SKColor(235, 235, 235), Style = SKPaintStyle.Fill, IsAntialias = true };
        _legendBg = new SKPaint { Color = new SKColor(18, 18, 18, 230), Style = SKPaintStyle.Fill, IsAntialias = false };
        _legendBorder = new SKPaint { Color = new SKColor(130, 130, 130), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = false };
        _legendText = new SKPaint
        {
            Color = new SKColor(230, 230, 230),
            IsAntialias = true,
            TextSize = 11f,
            Typeface = SKTypeface.Default,
        };
        _operation = new ProfileDrawOperation(this);
    }

    public bool ValueOnY { get; set; } = true;

    public bool Antialias { get; set; }

    public SKColor LineColor { get; set; } = new(59, 130, 246);

    public string LegendTitle { get; set; } = "";

    public double ScaleMin { get; private set; }

    public double ScaleMax { get; private set; }

    public event Action<int>? IndexChosen;

    public void SetMap(float origin, float length)
    {
        (int pixels, float valueOrigin, float valueLength, bool sized) = Layout();
        lock (_gate)
        {
            _origin = origin;
            _lengthPx = length;
            RebuildLocked(pixels, valueOrigin, valueLength, sized);
        }

        InvalidateVisual();
    }

    public void SetSeries(
        double[] buffer,
        int offset,
        int length,
        int markerIndex,
        double rawMin,
        double rawMax,
        bool autoscale,
        int convertMode)
    {
        (int pixels, float valueOrigin, float valueLength, bool sized) = Layout();
        lock (_gate)
        {
            _buffer = buffer;
            _offset = offset;
            _length = length;
            _markerIndex = markerIndex;
            _rawMin = rawMin;
            _rawMax = rawMax;
            _autoscale = autoscale;
            _convertMode = convertMode;
            _hasSeries = length > 0;
            RebuildLocked(pixels, valueOrigin, valueLength, sized);
        }

        InvalidateVisual();
    }

    public void Clear()
    {
        lock (_gate)
        {
            _buffer = null;
            _hasSeries = false;
            _length = 0;
            _pointCount = 0;
            _segmentCount = 0;
            _markerVisible = false;
            _markerHasValue = false;
        }

        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        _operation.Bounds = new Rect(Bounds.Size);
        context.Custom(_operation);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Rebuild();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        e.Pointer.Capture(this);
        Choose(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!Equals(e.Pointer.Captured, this))
            return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        Choose(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (Equals(e.Pointer.Captured, this))
            e.Pointer.Capture(null);
    }

    void Choose(Point position)
    {
        int length;
        float origin;
        float lengthPx;
        bool valueOnY;
        lock (_gate)
        {
            length = _length;
            origin = _origin;
            lengthPx = _lengthPx;
            valueOnY = ValueOnY;
        }

        if (length <= 0 || lengthPx == 0)
            return;
        float along = valueOnY ? (float)position.X : (float)position.Y;
        double index = ((along - origin) / lengthPx) * length - 0.5;
        int chosen = (int)Math.Round(index);
        if (chosen < 0 || chosen >= length)
            return;
        IndexChosen?.Invoke(chosen);
    }

    (int Pixels, float ValueOrigin, float ValueLength, bool Sized) Layout()
    {
        bool valueOnY = ValueOnY;
        int pixels = valueOnY
            ? Math.Max(1, (int)Math.Ceiling(Bounds.Width))
            : Math.Max(1, (int)Math.Ceiling(Bounds.Height));
        float valueLength = valueOnY
            ? Math.Max(1, (float)Bounds.Height - 8)
            : Math.Max(1, (float)Bounds.Width - 8);
        bool sized = Bounds.Width > 1 && Bounds.Height > 1;
        return (pixels, 4, valueLength, sized);
    }

    void Rebuild()
    {
        (int pixels, float valueOrigin, float valueLength, bool sized) = Layout();
        lock (_gate)
            RebuildLocked(pixels, valueOrigin, valueLength, sized);
        InvalidateVisual();
    }

    void RebuildLocked(int pixels, float valueOrigin, float valueLength, bool sized)
    {
        double[]? buffer = _buffer;
        bool rangeOk = buffer != null
            && _length > 0
            && _offset >= 0
            && (long)_offset + _length <= buffer.Length;

        if (!_hasSeries || buffer == null || !rangeOk || !sized)
        {
            _pointCount = 0;
            _segmentCount = 0;
            _scaleMin = _rawMin;
            _scaleMax = _rawMax;
            ScaleMin = _rawMin;
            ScaleMax = _rawMax;
        }
        else
        {
            int cap = pixels * 2 + 4;
            if (_points.Length < cap)
                Array.Resize(ref _points, cap);
            if (_segments.Length < cap)
                Array.Resize(ref _segments, cap);

            ReadOnlySpan<double> samples = buffer.AsSpan(_offset, _length);
            ProfileDecimator.ComputeScale(samples, _convertMode, _autoscale, _rawMin, _rawMax, out double scaleMin, out double scaleMax);
            _scaleMin = scaleMin;
            _scaleMax = scaleMax;
            ScaleMin = scaleMin;
            ScaleMax = scaleMax;
            _pointCount = ProfileDecimator.Decimate(
                samples,
                pixels,
                _origin,
                _lengthPx == 0 ? 1 : _lengthPx,
                scaleMin,
                scaleMax,
                _convertMode,
                ValueOnY,
                valueOrigin,
                valueLength,
                _points,
                _segments,
                out _segmentCount);
        }

        _markerVisible = false;
        _markerHasValue = false;
        if (_hasSeries && buffer != null && rangeOk && (uint)_markerIndex < (uint)_length)
        {
            float lengthPx = _lengthPx == 0 ? 1 : _lengthPx;
            _markerAlong = ProfileDecimator.Along(_markerIndex, _length, _origin, lengthPx);
            _markerHasValue = ProfileDecimator.TryConvert(buffer[_offset + _markerIndex], _convertMode, out _markerValue);
            _markerVisible = true;
        }
    }

    void Draw(SKCanvas canvas)
    {
        float width = (float)Bounds.Width;
        float height = (float)Bounds.Height;
        if (width <= 1 || height <= 1)
            return;

        lock (_gate)
        {
            _line.Color = LineColor;
            _line.IsAntialias = Antialias;
            canvas.Save();
            canvas.ClipRect(new SKRect(0, 0, width, height));
            canvas.DrawRect(new SKRect(0, 0, width, height), _fill);

            float valueOrigin = 4;
            float valueLength = ValueOnY ? height - 8 : width - 8;

            const int divisions = 8;
            for (int i = 0; i <= divisions; i++)
            {
                float t = i / (float)divisions;
                if (ValueOnY)
                {
                    float y = valueOrigin + valueLength * (1f - t);
                    canvas.DrawLine(0, y, width, y, _grid);
                    canvas.DrawLine(0, y, 4, y, _tick);
                    canvas.DrawLine(width - 4, y, width, y, _tick);
                }
                else
                {
                    float x = valueOrigin + valueLength * t;
                    canvas.DrawLine(x, 0, x, height, _grid);
                    canvas.DrawLine(x, 0, x, 4, _tick);
                    canvas.DrawLine(x, height - 4, x, height, _tick);
                }
            }

            const int alongDivisions = 10;
            for (int i = 1; i < alongDivisions; i++)
            {
                float t = i / (float)alongDivisions;
                if (ValueOnY)
                {
                    float x = width * t;
                    canvas.DrawLine(x, 0, x, height, _grid);
                    canvas.DrawLine(x, height - 4, x, height, _tick);
                }
                else
                {
                    float y = height * t;
                    canvas.DrawLine(0, y, width, y, _grid);
                    canvas.DrawLine(0, y, 4, y, _tick);
                }
            }

            for (int s = 0; s < _segmentCount; s++)
            {
                DrawSegment segment = _segments[s];
                if (segment.Count <= 0)
                    continue;
                if (segment.Count == 1)
                {
                    canvas.DrawPoint(_points[segment.Offset], _line);
                }
                else
                {
                    int last = segment.Offset + segment.Count - 1;
                    for (int i = segment.Offset; i < last; i++)
                        canvas.DrawLine(_points[i], _points[i + 1], _line);
                }
            }

            if (_markerVisible)
            {
                float along = _markerAlong;
                if (ValueOnY)
                    canvas.DrawLine(along, 0, along, height, _marker);
                else
                    canvas.DrawLine(0, along, width, along, _marker);

                if (_markerHasValue)
                {
                    double span = _scaleMax - _scaleMin;
                    float t = span == 0 ? 0.5f : (float)((_markerValue - _scaleMin) / span);
                    if (t < 0) t = 0;
                    if (t > 1) t = 1;
                    float across = ValueOnY
                        ? valueOrigin + valueLength * (1f - t)
                        : valueOrigin + valueLength * t;
                    var dot = ValueOnY ? new SKPoint(along, across) : new SKPoint(across, along);
                    canvas.DrawCircle(dot, 2.5f, _dot);
                }
            }

            canvas.DrawRect(new SKRect(0.5f, 0.5f, width - 0.5f, height - 0.5f), _border);

            if (!string.IsNullOrEmpty(LegendTitle))
            {
                float textW = _legendText.MeasureText(LegendTitle);
                float boxW = textW + 28f;
                float boxH = 16f;
                float boxX = ValueOnY ? 8f : Math.Max(4f, width - boxW - 4f);
                float boxY = 4f;
                var boxRect = new SKRect(boxX + 0.5f, boxY + 0.5f, boxX + boxW - 0.5f, boxY + boxH - 0.5f);
                canvas.DrawRect(boxRect, _legendBg);
                canvas.DrawRect(boxRect, _legendBorder);

                float lineY = boxY + boxH * 0.5f;
                canvas.DrawLine(boxX + 5f, lineY, boxX + 21f, lineY, _line);
                canvas.DrawText(LegendTitle, boxX + 24f, boxY + 12f, _legendText);
            }

            canvas.Restore();
        }
    }

    sealed class ProfileDrawOperation : ICustomDrawOperation
    {
        readonly FastProfileGraphControl _owner;

        public ProfileDrawOperation(FastProfileGraphControl owner) => _owner = owner;

        public Rect Bounds { get; set; }

        public bool Equals(ICustomDrawOperation? other) => false;

        public bool HitTest(Point p) => Bounds.Contains(p);

        public void Render(ImmediateDrawingContext context)
        {
            ISkiaSharpApiLeaseFeature? feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (feature == null)
                return;
            using ISkiaSharpApiLease lease = feature.Lease();
            _owner.Draw(lease.SkCanvas);
        }

        public void Dispose()
        {
        }
    }
}