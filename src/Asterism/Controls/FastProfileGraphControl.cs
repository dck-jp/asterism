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
    readonly SKPaint _fill;
    readonly SKPaint _grid;
    readonly SKPaint _line;
    readonly SKPaint _marker;
    readonly SKPaint _dot;
    readonly SKPathEffect _dash;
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

    public FastProfileGraphControl()
    {
        ClipToBounds = true;
        _fill = new SKPaint { Color = new SKColor(248, 248, 248), Style = SKPaintStyle.Fill, IsAntialias = false };
        _dash = SKPathEffect.CreateDash([3f, 3f], 0);
        _grid = new SKPaint
        {
            Color = new SKColor(176, 176, 176),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1,
            IsAntialias = false,
            PathEffect = _dash,
        };
        _line = new SKPaint
        {
            Color = new SKColor(20, 90, 180),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1,
            IsAntialias = false,
            StrokeJoin = SKStrokeJoin.Miter,
        };
        _marker = new SKPaint
        {
            Color = new SKColor(210, 40, 40),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1,
            IsAntialias = false,
        };
        _dot = new SKPaint { Color = new SKColor(210, 40, 40), Style = SKPaintStyle.Fill, IsAntialias = false };
        _operation = new ProfileDrawOperation(this);
    }

    public bool ValueOnY { get; set; } = true;

    public bool Antialias { get; set; }

    public SKColor LineColor { get; set; } = new(20, 90, 180);

    public double ScaleMin { get; private set; }

    public double ScaleMax { get; private set; }

    public event Action<int>? IndexChosen;

    public void SetMap(float origin, float length)
    {
        _origin = origin;
        _lengthPx = length;
        Rebuild();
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
        _buffer = buffer;
        _offset = offset;
        _length = length;
        _markerIndex = markerIndex;
        _rawMin = rawMin;
        _rawMax = rawMax;
        _autoscale = autoscale;
        _convertMode = convertMode;
        _hasSeries = length > 0;
        Rebuild();
    }

    public void Clear()
    {
        _hasSeries = false;
        _length = 0;
        _pointCount = 0;
        _segmentCount = 0;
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

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _fill.Dispose();
        _grid.Dispose();
        _line.Dispose();
        _marker.Dispose();
        _dot.Dispose();
        _dash.Dispose();
    }

    void Choose(Point position)
    {
        if (_length <= 0 || _lengthPx == 0)
            return;
        float along = ValueOnY ? (float)position.X : (float)position.Y;
        double index = ((along - _origin) / _lengthPx) * _length - 0.5;
        int chosen = (int)Math.Round(index);
        if (chosen < 0 || chosen >= _length)
            return;
        IndexChosen?.Invoke(chosen);
    }

    void Rebuild()
    {
        int pixels = ValueOnY
            ? Math.Max(1, (int)Math.Ceiling(Bounds.Width))
            : Math.Max(1, (int)Math.Ceiling(Bounds.Height));
        float valueOrigin = 1;
        float valueLength = ValueOnY
            ? Math.Max(1, (float)Bounds.Height - 2)
            : Math.Max(1, (float)Bounds.Width - 2);

        lock (_gate)
        {
            if (!_hasSeries || _buffer == null || _length <= 0 || Bounds.Width <= 1 || Bounds.Height <= 1)
            {
                _pointCount = 0;
                _segmentCount = 0;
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

                ReadOnlySpan<double> samples = _buffer.AsSpan(_offset, _length);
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
        }

        InvalidateVisual();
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

            float valueOrigin = 1;
            float valueLength = ValueOnY ? height - 2 : width - 2;
            for (int i = 0; i < 3; i++)
            {
                float t = i / 2f;
                if (ValueOnY)
                {
                    float y = valueOrigin + valueLength * (1f - t);
                    canvas.DrawLine(0, y, width, y, _grid);
                }
                else
                {
                    float x = valueOrigin + valueLength * t;
                    canvas.DrawLine(x, 0, x, height, _grid);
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

            if (_hasSeries && _buffer != null && (uint)_markerIndex < (uint)_length)
            {
                float along = ProfileDecimator.Along(_markerIndex, _length, _origin, _lengthPx == 0 ? 1 : _lengthPx);
                if (ValueOnY)
                    canvas.DrawLine(along, 0, along, height, _marker);
                else
                    canvas.DrawLine(0, along, width, along, _marker);

                if (ProfileDecimator.TryConvert(_buffer[_offset + _markerIndex], _convertMode, out double converted))
                {
                    double span = _scaleMax - _scaleMin;
                    float t = span == 0 ? 0.5f : (float)((converted - _scaleMin) / span);
                    if (t < 0) t = 0;
                    if (t > 1) t = 1;
                    float across = ValueOnY
                        ? valueOrigin + valueLength * (1f - t)
                        : valueOrigin + valueLength * t;
                    var dot = ValueOnY ? new SKPoint(along, across) : new SKPoint(across, along);
                    canvas.DrawCircle(dot, 2.5f, _dot);
                }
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
