using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace Asterism.Controls;

static class PixelBuffer
{
    // 表示中の WriteableBitmap は破棄しない。サイズが違うときは新しいインスタンスを返す。
    public static WriteableBitmap Copy(WriteableBitmap? destination, SKBitmap source)
    {
        SKBitmap? converted = null;
        SKBitmap src = source;
        if (source.ColorType != SKColorType.Bgra8888)
        {
            converted = source.Copy(SKColorType.Bgra8888);
            if (converted == null)
                throw new InvalidOperationException("ヒートマップ画像を変換できません。");
            src = converted;
        }

        try
        {
            int width = src.Width;
            int height = src.Height;
            if (width <= 0 || height <= 0)
                throw new InvalidOperationException("ヒートマップ画像が空です。");

            bool reuse = destination != null
                && destination.PixelSize.Width == width
                && destination.PixelSize.Height == height;
            WriteableBitmap target = reuse
                ? destination!
                : new WriteableBitmap(
                    new PixelSize(width, height),
                    new Vector(96, 96),
                    PixelFormat.Bgra8888,
                    AlphaFormat.Opaque);

            try
            {
                using ILockedFramebuffer fb = target.Lock();
                unsafe
                {
                    byte* from = (byte*)src.GetPixels();
                    byte* to = (byte*)fb.Address;
                    int srcStride = src.RowBytes;
                    int dstStride = fb.RowBytes;
                    int rowBytes = width * 4;
                    if (srcStride == dstStride && srcStride == rowBytes)
                    {
                        long bytes = (long)srcStride * height;
                        Buffer.MemoryCopy(from, to, bytes, bytes);
                    }
                    else
                    {
                        for (int y = 0; y < height; y++)
                            Buffer.MemoryCopy(from + (long)y * srcStride, to + (long)y * dstStride, rowBytes, rowBytes);
                    }
                }

                return target;
            }
            catch
            {
                if (!reuse)
                    target.Dispose();
                throw;
            }
        }
        finally
        {
            converted?.Dispose();
        }
    }
}
