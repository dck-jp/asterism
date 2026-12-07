# asterism

![License](https://img.shields.io/badge/license-MIT-blue.svg)
![.NET](https://img.shields.io/badge/.NET-10.0-purple.svg)
![Platform](https://img.shields.io/badge/platform-Windows-blue.svg)

**asterism** is a viewer with a built-in file browser that rapidly displays CSV/TSV files in a folder as heatmaps for quick visual inspection. With parallel processing and SIMD optimization, it enables fast checking even for large datasets.

<img width="1150" height="822" alt="image" src="https://github.com/user-attachments/assets/28665c1c-32fc-4470-83a3-d10e6995486e" />

## Features

- 📊 **Quick Visualization**: Easily view numerical data arranged in 2D format as heatmap images
- 📁 **Easy File Management**: Browse and open data files through an intuitive file explorer interface
- 📈 **Cross-Section Analysis**: Extract and plot arbitrary rows or columns as line graphs
- 🖼️ **Batch Image Generation**: Generate multiple heatmap images at once
- 🎨 **Flexible Display Options**: Log/Ln scale visualization, customizable color ranges
- 📊 **Supports multiple data formats**: Grid Data and Point Cloud Data (XYZ Format)
- 🚀 **High performance**: Parallel processing + SIMD‑optimized bitmap generation

 
## Supported File Formats

- **File Types**: CSV (comma or space-separated), TSV (tab-separated)
	- **Data Types**: Grid Data (2D matrix), Point Cloud Data (XYZ format)
	- see "Data File Format" section below for details
- **Encodings**: Shift-JIS, EUC, ISO-2022-JP, UTF-7/8/16/32

## System Requirements

- **OS**: Windows 10 or later, x64
- **.NET**: Not required for the published build. It is a NativeAOT executable.

## Installation

### Option 1: Download Pre-built Binary (Recommended)

1. Go to the [Releases](https://github.com/dck-jp/asterism/releases) page
2. Download **asterism-win-x64.zip**
3. Extract to any folder
4. Run `asterism.exe`

**No .NET installation required.** The release build is NativeAOT for win-x64. 32-bit Windows is not supported.

### Option 2: Build from Source

```bash
# Clone the repository
git clone https://github.com/dck-jp/asterism.git
cd asterism

# Test and build
dotnet test -c Release
dotnet build src/Asterism/Asterism.csproj -c Release

# Publish the NativeAOT executable
dotnet publish src/Asterism/Asterism.csproj -c Release -r win-x64

# Run the managed build
bin\Release\asterism.exe
```

## Usage

### Basic Usage

1. Launch `asterism.exe`
2. Open a data file using one of these methods:
   - Drag & drop files onto the window
   - Use the file explorer pane on the left
   - File menu → Open

3. Try the sample files in the `samples` folder to get started

### Batch Image Generation

1. Open a folder in the file list
2. Choose **ファイル → リストを一括 PNG**
3. Each file in the current list is written to `img/<filename>.png` under that folder

Row and column profiles stay aligned with the heatmap, including while zooming. Rotation is limited to 90°, 180°, and horizontal or vertical flips. Arbitrary-angle rotation is not available.

## Data File Format

### Grid Data (GridCSV / 2D Map Data)

Represents numerical data arranged in a grid—commonly used for surface roughness, X‑ray intensity, and raster data.


Data should be organized as a 2D matrix with numerical values:

```
# Header row (optional)
value1  value2  value3  ...
value4  value5  value6  ...
...
```

- Lines containing non-numeric data are treated as headers
- Delimiters: Tab, comma, space
- Missing values are handled as NaN

### Point Cloud Data (XYZ Format)

Contains X, Y, and Z values (multiple Z columns allowed).

```
X1  Y1  Z1
X2  Y2  Z2
...
```

- Delimiters: Tab, comma, space
- Columns: X, Y, Z (multi‑value supported)
- Conversion: Automatically transformed into grid data

### UseCases

- Surface roughness data (Surface Map / Height Map)
- X‑ray intensity distribution (Intensity Map / Raster Map)
- Visualization of temperature or concentration fields
- 2D projection of point‑cloud data
- Gridding and visualization of scattered data
 -Any other 2D map (Grid / Raster) data



## Dependencies

This project uses the following libraries:

- [Avalonia](https://github.com/AvaloniaUI/Avalonia) (11.3.23)
- [SkiaSharp](https://github.com/mono/SkiaSharp) (2.88.9, via Avalonia.Skia)
- [CodeD.CSV2Heatmap](https://www.nuget.org/packages/CodeD.CSV2Heatmap/) (1.3.0)
- [UTF.Unknown](https://github.com/CharsetDetector/UTF-unknown) (2.5.1, via CSV2Heatmap)
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) (8.4.2)

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

Copyright (c) 2009-2026 dck-jp

## Contributing

Contributions are welcome! Please feel free to submit issues or pull requests.

## Author

dck-jp

## Changelog

### Version 4.0.0α (2026)
- Replaced WinForms, DockPanelSuite, and ZedGraph with Avalonia 11.3.23
- Publish a win-x64 NativeAOT build
- Draw row and column profiles directly with Skia, using min-max decimation
- Store settings in `config.json` (`config.xml` is not migrated)
- Removed arbitrary-angle rotation

### Version 3.0.0 (2025)
- Upgraded to .NET 10.0
- Modernized codebase

For previous revision history, see [docs/RevisionHistory.txt](docs/RevisionHistory.txt)
