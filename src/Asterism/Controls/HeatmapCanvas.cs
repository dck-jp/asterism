using Asterism.Models;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;

namespace Asterism.Controls;

public sealed class HeatmapCanvas : Control
{
    readonly Pen _pen;
    readonly Queue<RetiredBitmap> _retired = new();
    WriteableBitmap? _bitmap;
    int _frame;
    HeatmapDocument? _document;
    Rect _dest;
    int _selX;
    int _selY;
    bool _hasSelection;
    bool _dragSelect;
    bool _dragPan;
    Point _lastPan;
    double _zoom = 1;
    double _panX;
    double _panY;

    public HeatmapCanvas()
    {
        Focusable = true;
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Cross);
        _pen = new Pen(
            new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)),
            1,
            new DashStyle(new double[] { 3, 3 }, 0));
        DoubleTapped += OnCanvasDoubleTapped;
    }

    bool _nearest = true;
    bool _keepAspect;

    public bool NearestNeighbor
    {
        get => _nearest;
        set
        {
            if (_nearest == value)
                return;
            _nearest = value;
            InvalidateVisual();
        }
    }

    public bool KeepAspect
    {
        get => _keepAspect;
        set
        {
            if (_keepAspect == value)
                return;
            _keepAspect = value;
            UpdateContentRect();
            InvalidateVisual();
        }
    }

    public Rect ContentRect => _dest;

    public event Action<int, int>? CellSelected;

    public event Action<int, int, double>? Hovered;

    public event EventHandler? ContentRectChanged;

    public void SetDocument(HeatmapDocument? document)
    {
        _document = document;
        _zoom = 1;
        _panX = 0;
        _panY = 0;
        _hasSelection = false;
        if (document == null)
            ClearBitmap();
        UpdateContentRect();
        InvalidateVisual();
    }

    public void SetBitmap(SKBitmap source)
    {
        WriteableBitmap next = PixelBuffer.Copy(_bitmap, source);
        WriteableBitmap? previous = ReferenceEquals(next, _bitmap) ? null : _bitmap;
        _bitmap = next;
        RetireBitmap(previous);
        UpdateContentRect();
        InvalidateVisual();
    }

    public void ClearBitmap()
    {
        WriteableBitmap? current = _bitmap;
        _bitmap = null;
        RetireBitmap(current);
        InvalidateVisual();
    }

    public void RetireBitmap(WriteableBitmap? bitmap)
    {
        if (bitmap == null || ReferenceEquals(bitmap, _bitmap))
            return;
        _retired.Enqueue(new RetiredBitmap(bitmap, _frame));
    }

    public void SetSelection(int x, int y)
    {
        int width = _document?.Width ?? 0;
        int height = _document?.Height ?? 0;
        if (width <= 0 || height <= 0)
            return;
        _selX = Math.Clamp(x, 0, width - 1);
        _selY = Math.Clamp(y, 0, height - 1);
        _hasSelection = true;
        InvalidateVisual();
    }

    static readonly IBrush EmptyCanvasBrush = new SolidColorBrush(Color.FromRgb(15, 15, 15));
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        _frame++;
        while (_retired.Count > 0 && _frame - _retired.Peek().Frame >= 2)
            _retired.Dequeue().Bitmap.Dispose();

        context.FillRectangle(EmptyCanvasBrush, new Rect(Bounds.Size));
        if (_retired.Count > 0)
            Dispatcher.UIThread.Post(InvalidateVisual, DispatcherPriority.Background);

        if (_bitmap == null)
            return;

        var mode = NearestNeighbor ? BitmapInterpolationMode.None : BitmapInterpolationMode.HighQuality;
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = mode }))
            context.DrawImage(_bitmap, _dest);

        if (!_hasSelection || _document == null || _dest.Width <= 0 || _dest.Height <= 0)
            return;

        double x = _dest.X + (_selX + 0.5) / _document.Width * _dest.Width;
        double y = _dest.Y + (_selY + 0.5) / _document.Height * _dest.Height;
        context.DrawLine(_pen, new Point(x, _dest.Y), new Point(x, _dest.Bottom));
        context.DrawLine(_pen, new Point(_dest.X, y), new Point(_dest.Right, y));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Size size = base.ArrangeOverride(finalSize);
        UpdateContentRect();
        return size;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        PointerPoint point = e.GetCurrentPoint(this);
        _lastPan = point.Position;
        if (point.Properties.IsLeftButtonPressed)
        {
            _dragSelect = true;
            e.Pointer.Capture(this);
            TrySelect(point.Position);
            e.Handled = true;
        }
        else if (point.Properties.IsMiddleButtonPressed || point.Properties.IsRightButtonPressed)
        {
            _dragPan = true;
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point position = e.GetPosition(this);
        if (_dragPan)
        {
            _panX += position.X - _lastPan.X;
            _panY += position.Y - _lastPan.Y;
            _lastPan = position;
            UpdateContentRect();
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (_dragSelect && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            TrySelect(position);
            e.Handled = true;
            return;
        }

        if (TryCell(position, out int x, out int y))
            Hovered?.Invoke(x, y, _document?.ValueAt(x, y) ?? double.NaN);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragSelect = false;
        _dragPan = false;
        if (Equals(e.Pointer.Captured, this))
            e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_document == null)
            return;

        Point cursor = e.GetPosition(this);
        Rect before = _dest;
        if (before.Width <= 0 || before.Height <= 0)
            return;

        double u = (cursor.X - before.X) / before.Width;
        double v = (cursor.Y - before.Y) / before.Height;
        double factor = e.Delta.Y > 0 ? 1.12 : 1 / 1.12;
        _zoom = Math.Clamp(_zoom * factor, 1, 64);
        UpdateContentRect();
        double shiftedX = _dest.X + u * _dest.Width;
        double shiftedY = _dest.Y + v * _dest.Height;
        _panX += cursor.X - shiftedX;
        _panY += cursor.Y - shiftedY;
        UpdateContentRect();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragSelect = false;
        _dragPan = false;
    }

    void OnCanvasDoubleTapped(object? sender, TappedEventArgs e)
    {
        _zoom = 1;
        _panX = 0;
        _panY = 0;
        UpdateContentRect();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_document == null || _document.Width <= 0 || _document.Height <= 0)
            return;

        int x = _hasSelection ? _selX : 0;
        int y = _hasSelection ? _selY : 0;
        int nextX = x;
        int nextY = y;
        switch (e.Key)
        {
            case Key.Left: nextX--; break;
            case Key.Right: nextX++; break;
            case Key.Up: nextY--; break;
            case Key.Down: nextY++; break;
            default: return;
        }

        nextX = Math.Clamp(nextX, 0, _document.Width - 1);
        nextY = Math.Clamp(nextY, 0, _document.Height - 1);
        e.Handled = true;
        if (nextX != x || nextY != y)
            CellSelected?.Invoke(nextX, nextY);
    }

    void TrySelect(Point position)
    {
        if (TryCell(position, out int x, out int y))
            CellSelected?.Invoke(x, y);
    }

    bool TryCell(Point position, out int x, out int y)
    {
        x = 0;
        y = 0;
        if (_document == null || _dest.Width <= 0 || _dest.Height <= 0)
            return false;

        double u = (position.X - _dest.X) / _dest.Width;
        double v = (position.Y - _dest.Y) / _dest.Height;
        if (u < 0 || v < 0 || u >= 1 || v >= 1)
            return false;

        x = Math.Clamp((int)(u * _document.Width), 0, _document.Width - 1);
        y = Math.Clamp((int)(v * _document.Height), 0, _document.Height - 1);
        return true;
    }

    void UpdateContentRect()
    {
        Rect next = ComputeDest(Bounds.Width, Bounds.Height);
        if (next == _dest)
            return;
        _dest = next;
        ContentRectChanged?.Invoke(this, EventArgs.Empty);
    }

    Rect ComputeDest(double viewW, double viewH)
    {
        int gridW = _document?.Width ?? 0;
        int gridH = _document?.Height ?? 0;
        if (viewW <= 0 || viewH <= 0 || gridW <= 0 || gridH <= 0)
            return new Rect(0, 0, Math.Max(0, viewW), Math.Max(0, viewH));

        Rect fit;
        if (!KeepAspect)
        {
            fit = new Rect(0, 0, viewW, viewH);
        }
        else
        {
            double scale = Math.Min(viewW / gridW, viewH / gridH);
            double w = gridW * scale;
            double h = gridH * scale;
            fit = new Rect((viewW - w) / 2, (viewH - h) / 2, w, h);
        }

        double zoomW = fit.Width * _zoom;
        double zoomH = fit.Height * _zoom;
        double cx = fit.Center.X + _panX;
        double cy = fit.Center.Y + _panY;
        return new Rect(cx - zoomW / 2, cy - zoomH / 2, zoomW, zoomH);
    }

    readonly record struct RetiredBitmap(WriteableBitmap Bitmap, int Frame);
}
