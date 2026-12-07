using System.Text;
using Asterism.Models;

namespace Asterism.ViewModels;

public sealed class RawLine
{
    readonly HeatmapDocument _document;
    readonly int _y;
    readonly int _columns;
    string? _text;

    public RawLine(HeatmapDocument document, int y, int columns)
    {
        _document = document;
        _y = y;
        _columns = columns;
    }

    public string Text => _text ??= Build();

    string Build()
    {
        ReadOnlySpan<double> row = _document.Row(_y);
        int count = Math.Min(_columns, row.Length);
        var text = new StringBuilder();
        text.Append(_y.ToString().PadLeft(6));
        for (int x = 0; x < count; x++)
        {
            text.Append('\t');
            text.Append(row[x].ToString("G7"));
        }

        return text.ToString();
    }
}

public sealed class RawDataViewModel
{
    public const int MaxRows = 5000;
    public const int MaxColumns = 64;

    public string Header { get; private set; } = "";
    public string Note { get; private set; } = "";
    public IReadOnlyList<RawLine> Lines { get; private set; } = [];

    public static RawDataViewModel Create(HeatmapDocument document)
    {
        int rows = Math.Min(document.Height, MaxRows);
        int columns = Math.Min(document.Width, MaxColumns);
        var lines = new RawLine[rows];
        for (int y = 0; y < rows; y++)
            lines[y] = new RawLine(document, y, columns);

        string note = "";
        if (document.Height > rows || document.Width > columns)
            note = $"表示は先頭 {rows} 行、{columns} 列までです（全体 {document.Width} x {document.Height}）。";

        string header = document.Header;
        if (string.IsNullOrWhiteSpace(header))
            header = "- Header Not Found -";

        return new RawDataViewModel
        {
            Header = header,
            Note = note,
            Lines = lines,
        };
    }
}

public sealed class AboutViewModel
{
    public string Heading => AppInfo.VerInfo;
    public string Body { get; } =
        "CSV / TSV ヒートマップビューア" + Environment.NewLine + Environment.NewLine
        + "CodeD.CSV2Heatmap 1.3.0" + Environment.NewLine
        + "Avalonia 11.3.23" + Environment.NewLine
        + "SkiaSharp 2.88" + Environment.NewLine + Environment.NewLine
        + "Copyright 2009-2026";
}
