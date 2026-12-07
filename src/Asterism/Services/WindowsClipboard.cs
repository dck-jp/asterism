using System.Runtime.InteropServices;
using System.Text;
using SkiaSharp;

namespace Asterism.Services;

static partial class WindowsClipboard
{
    const uint GmemMoveable = 0x0002;
    const uint CfDib = 8;
    const uint CfUnicodeText = 13;

    public static void SetText(string text)
    {
        byte[] data = Encoding.Unicode.GetBytes(text + "\0");
        SetFormats([(CfUnicodeText, data)]);
    }

    public static void SetImage(SKBitmap bitmap)
    {
        SKBitmap? converted = null;
        SKBitmap source = bitmap;
        if (bitmap.ColorType != SKColorType.Bgra8888)
        {
            converted = bitmap.Copy(SKColorType.Bgra8888);
            if (converted == null)
                throw new InvalidOperationException("画像をクリップボード用に変換できません。");
            source = converted;
        }

        try
        {
            byte[] dib = BuildDib(source);
            byte[] png = CsvHeatmapService.EncodePng(source);
            uint pngFormat = RegisterClipboardFormat("PNG");
            if (pngFormat == 0)
                SetFormats([(CfDib, dib)]);
            else
                SetFormats([(CfDib, dib), (pngFormat, png)]);
        }
        finally
        {
            converted?.Dispose();
        }
    }

    static void SetFormats(ReadOnlySpan<(uint Format, byte[] Data)> items)
    {
        if (OpenClipboard(IntPtr.Zero) == 0)
        {
            Thread.Sleep(20);
            if (OpenClipboard(IntPtr.Zero) == 0)
                throw new IOException("クリップボードを開けません。");
        }

        try
        {
            if (EmptyClipboard() == 0)
                throw new IOException("クリップボードを初期化できません。");

            foreach ((uint format, byte[] data) in items)
                Put(format, data);
        }
        finally
        {
            CloseClipboard();
        }
    }

    static void Put(uint format, byte[] data)
    {
        IntPtr memory = GlobalAlloc(GmemMoveable, (nuint)data.Length);
        if (memory == IntPtr.Zero)
            throw new IOException("クリップボード用のメモリを確保できません。");

        IntPtr pointer = GlobalLock(memory);
        try
        {
            Marshal.Copy(data, 0, pointer, data.Length);
        }
        finally
        {
            GlobalUnlock(memory);
        }

        if (SetClipboardData(format, memory) == IntPtr.Zero)
        {
            GlobalFree(memory);
            throw new IOException("クリップボードへコピーできません。");
        }
    }

    static byte[] BuildDib(SKBitmap bitmap)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;
        int header = 40;
        int stride = width * 4;
        long bytes = header + (long)stride * height;
        if (bytes > int.MaxValue)
            throw new IOException("画像が大きすぎてクリップボードに載せられません。");
        var dib = new byte[(int)bytes];
        Write32(dib, 0, 40);
        Write32(dib, 4, width);
        Write32(dib, 8, height);
        Write16(dib, 12, 1);
        Write16(dib, 14, 32);

        IntPtr pixels = bitmap.GetPixels();
        int srcStride = bitmap.RowBytes;
        for (int y = 0; y < height; y++)
        {
            long dst = header + (long)(height - 1 - y) * stride;
            Marshal.Copy(pixels + y * srcStride, dib, (int)dst, stride);
        }

        return dib;
    }

    static void Write16(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
    }

    static void Write32(byte[] buffer, int offset, int value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
        buffer[offset + 2] = (byte)(value >> 16);
        buffer[offset + 3] = (byte)(value >> 24);
    }

    [LibraryImport("user32.dll")]
    private static partial int OpenClipboard(IntPtr hWndNewOwner);

    [LibraryImport("user32.dll")]
    private static partial int CloseClipboard();

    [LibraryImport("user32.dll")]
    private static partial int EmptyClipboard();

    [LibraryImport("user32.dll")]
    private static partial IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [LibraryImport("user32.dll", EntryPoint = "RegisterClipboardFormatW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterClipboardFormat(string lpszFormat);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GlobalAlloc(uint uFlags, nuint dwBytes);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GlobalLock(IntPtr hMem);

    [LibraryImport("kernel32.dll")]
    private static partial int GlobalUnlock(IntPtr hMem);

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GlobalFree(IntPtr hMem);
}
