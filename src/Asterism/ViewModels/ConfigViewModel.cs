using Asterism.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Asterism.ViewModels;

public partial class ConfigViewModel : ObservableObject
{
    [ObservableProperty] private bool _exitWithSavingDirectoryInfo = true;
    [ObservableProperty] private string _initialDirectory = "";
    [ObservableProperty] private decimal _fileMaskNumber = 5;
    [ObservableProperty] private decimal _alarmFileSize = 20;
    [ObservableProperty] private bool _showStrings = true;
    [ObservableProperty] private bool _enablesOutOfRangeColor;
    [ObservableProperty] private double _outR;
    [ObservableProperty] private double _outG;
    [ObservableProperty] private double _outB;
    [ObservableProperty] private bool _nearestNeighbor = true;
    [ObservableProperty] private bool _keepAspect;
    [ObservableProperty] private bool _profileAutoscale = true;
    [ObservableProperty] private bool _profileAntialias;

    public bool UseFixedFolder
    {
        get => !ExitWithSavingDirectoryInfo;
        set => ExitWithSavingDirectoryInfo = !value;
    }

    partial void OnExitWithSavingDirectoryInfoChanged(bool value)
        => OnPropertyChanged(nameof(UseFixedFolder));

    public static ConfigViewModel From(AppConfig config)
    {
        return new ConfigViewModel
        {
            ExitWithSavingDirectoryInfo = config.ExitWithSavingDirectoryInfo,
            InitialDirectory = config.InitialDirectory,
            FileMaskNumber = Math.Clamp(config.FileMaskNumber, 1, 50),
            AlarmFileSize = Math.Clamp(config.AlarmFileSize, 1, 100000),
            ShowStrings = config.ShowStrings,
            EnablesOutOfRangeColor = config.EnablesOutOfRangeColor,
            OutR = config.OutOfRangeR,
            OutG = config.OutOfRangeG,
            OutB = config.OutOfRangeB,
            NearestNeighbor = config.NearestNeighbor,
            KeepAspect = config.KeepAspect,
            ProfileAutoscale = config.ProfileAutoscale,
            ProfileAntialias = config.ProfileAntialias,
        };
    }

    public void Apply(AppConfig config)
    {
        config.ExitWithSavingDirectoryInfo = ExitWithSavingDirectoryInfo;
        config.InitialDirectory = InitialDirectory ?? "";
        config.FileMaskNumber = (int)Math.Clamp(FileMaskNumber, 1, 50);
        config.AlarmFileSize = (int)Math.Clamp(AlarmFileSize, 1, 100000);
        config.ShowStrings = ShowStrings;
        config.EnablesOutOfRangeColor = EnablesOutOfRangeColor;
        config.OutOfRangeR = ToByte(OutR);
        config.OutOfRangeG = ToByte(OutG);
        config.OutOfRangeB = ToByte(OutB);
        config.NearestNeighbor = NearestNeighbor;
        config.KeepAspect = KeepAspect;
        config.ProfileAutoscale = ProfileAutoscale;
        config.ProfileAntialias = ProfileAntialias;
        config.EnsureDefaults();
    }

    public string SwatchText => $"RGB {ToByte(OutR)}, {ToByte(OutG)}, {ToByte(OutB)}";

    partial void OnOutRChanged(double value) => OnPropertyChanged(nameof(SwatchText));
    partial void OnOutGChanged(double value) => OnPropertyChanged(nameof(SwatchText));
    partial void OnOutBChanged(double value) => OnPropertyChanged(nameof(SwatchText));

    static byte ToByte(double value) => (byte)Math.Clamp((int)Math.Round(value), 0, 255);
}
