using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PulseMon.Models;
using PulseMon.Services;
using ScottPlot.Plottables;

namespace PulseMon.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IHardwareMonitorService _service;
    /// <summary>Om sidste reading påførte topmost — bruges til at fjerne den igen.</summary>
    private bool _autoTopMostApplied;
    /// <summary>Om manual 📌-pin er tændt (vinder over >80%-reglen).</summary>
    private bool _manualTopMost;

    [ObservableProperty] private float _cpuPercent;
    [ObservableProperty] private float _gpuPercent;
    [ObservableProperty] private string _cpuLabel = "CPU: --%";
    [ObservableProperty] private string _gpuLabel = "GPU: --%";
    [ObservableProperty] private bool _isAlwaysOnTop;
    [ObservableProperty] private bool _isAutoScale;
    /// <summary>Til/fra for auto-topmost: når den er tændt, ligger vinduet
    /// forrest når GPU'en har over 80% load. Standard: slukket — brugeren sætter den selv.</summary>
    [ObservableProperty] private bool _autoTopMost;
    [ObservableProperty] private string _statusText = "Starter ...";
    [ObservableProperty] private string _tempText = "";
    [ObservableProperty] private Brush _tempBrush = TextSecondary;
    [ObservableProperty] private string _vramText = "";
    [ObservableProperty] private Brush _vramBrush = TextSecondary;

    // Farver skifter efter niveau — blå (kold), grøn (normal), orange (heftig), rød (ild)
    [ObservableProperty]
    private Brush _gpuLabelBrush = (Brush)new BrushConverter().ConvertFromString("#81C784")!;

    [ObservableProperty]
    private Brush _gpuBorderBrush = (Brush)new BrushConverter().ConvertFromString("#333333")!;

    [ObservableProperty]
    private Brush _cpuBorderBrush = (Brush)new BrushConverter().ConvertFromString("#333333")!;

    private static readonly Brush Cold = new SolidColorBrush(Color.FromRgb(0x4F, 0xC3, 0xF7));   // blå
    private static readonly Brush Normal = new SolidColorBrush(Color.FromRgb(0x81, 0xC7, 0x84)); // grøn
    private static readonly Brush Hot = new SolidColorBrush(Color.FromRgb(0xFF, 0xA7, 0x26));    // orange
    private static readonly Brush Fire = new SolidColorBrush(Color.FromRgb(0xEF, 0x53, 0x50));   // rød
    private static readonly Brush Idle = (Brush)new BrushConverter().ConvertFromString("#333333")!;
    private static readonly Brush TextSecondary = new SolidColorBrush(Color.FromRgb(0x9E, 0x9E, 0x9E));

    // Sættes fra MainWindow.xaml.cs efter ScottPlot-kontrollerne er konfigurerede
    public DataStreamer? CpuStreamer { get; set; }
    public DataStreamer? GpuStreamer { get; set; }

    public MainViewModel(IHardwareMonitorService service)
    {
        _service = service;
        _service.ReadingAvailable += OnReadingAvailable;
        _service.Start(TimeSpan.FromSeconds(1));
    }

    private void OnReadingAvailable(object? sender, HardwareReading reading)
    {
        Application.Current?.Dispatcher.InvokeAsync(() =>
        {
            CpuPercent = reading.CpuPercent;
            GpuPercent = reading.GpuPercent;
            CpuLabel = $"CPU: {reading.CpuPercent:F0}%";
            GpuLabel = $"GPU: {reading.GpuPercent:F0}%";
            BuildGpuDetail(reading);
            GpuLabelBrush = GpuColor(reading.GpuPercent);
            GpuBorderBrush = GpuBorder(reading.GpuTempC);
            CpuBorderBrush = CpuBorder(reading.CpuPercent);
            // Auto-pin (🔝): vinduet ligger forrest når GPU'en har over 80% load,
            // medmindre manual pin (📌) er tændt — den vinder.
            if (AutoTopMost && !_manualTopMost)
            {
                if (reading.GpuPercent >= 80f)
                {
                    IsAlwaysOnTop = true;
                    _autoTopMostApplied = true;
                }
                else
                {
                    IsAlwaysOnTop = false;
                    _autoTopMostApplied = false;
                }
            }
            StatusText = BuildStatus(reading.CpuPercent, reading.GpuPercent);

            CpuStreamer?.Add(reading.CpuPercent);
            GpuStreamer?.Add(reading.GpuPercent);
        });
    }

    /// <summary>
    /// Beskriver med egne ord hvad appen ser lige nu — den "tænker" højt.
    /// </summary>
    private static string BuildStatus(float cpu, float gpu)
    {
        var parts = new List<string>();

        if (cpu >= 90) parts.Add("CPU'et presser hårdt — AI'en arbejder på fuld kraft");
        else if (cpu >= 60) parts.Add("CPU'et har travlt — modelinferens i gang");
        else if (cpu >= 25) parts.Add("CPU'et er i normal belastning");
        else parts.Add("CPU'en hviler — afventer instruktioner");

        if (gpu >= 70) parts.Add("GPU'en sveder — Qwen genererer tokens");
        else if (gpu >= 20) parts.Add("GPU'en er aktivering — model har fat i den");
        else parts.Add("GPU'en er i tomgang");

        return string.Join(" · ", parts);
    }

    /// <summary>
    /// Bygger detaljelinjen under GPU-procenten: temperatur + VRAM-forbrug.
    /// Hver del har sin egen farve efter niveau.
    /// </summary>
    private void BuildGpuDetail(HardwareReading reading)
    {
        if (reading.GpuTempC is { } temp)
        {
            var emoji = temp >= 85 ? "🔥" : temp >= 70 ? "♨️" : "❄️";
            TempText = $"{emoji} {temp:F0}°C   ";
            TempBrush = temp >= 85 ? Fire : temp >= 70 ? Hot : Cold;
        }
        else
        {
            TempText = "";
        }

        if (reading.GpuVramUsedMb is { } used && reading.GpuVramTotalMb is { } total && total > 0)
        {
            var gb = used / 1024f;
            var totalGb = total / 1024f;
            var emoji = used / total >= 0.95f ? "🔴" : used / total >= 0.8f ? "🟠" : "🟢";
            VramText = $"{emoji} VRAM {gb:F1} / {totalGb:F1} GB";
            VramBrush = used / total >= 0.95f ? Fire : used / total >= 0.8f ? Hot : Normal;
        }
        else
        {
            VramText = "";
        }
    }

    // GPU-label farve efter load-niveau
    private static Brush GpuColor(float load)
        => load < 5 ? Cold : load < 40 ? Normal : load < 80 ? Hot : Fire;

    // Graf-ramme farve efter GPU-temp: blå < 70, orange 70-85, rød > 85
    private static Brush GpuBorder(float? temp)
    {
        if (temp is null) return Idle;
        return temp.Value < 70 ? Cold : temp.Value < 85 ? Hot : Fire;
    }

    // CPU-graf-ramme farve efter load: blå < 60, orange 60-90, rød > 90
    private static Brush CpuBorder(float load)
        => load < 60 ? Cold : load < 90 ? Hot : Fire;

    [RelayCommand]
    private void ToggleAlwaysOnTop() => IsAlwaysOnTop = !IsAlwaysOnTop;

    /// <summary>Manual pin (📌): altid øverst uanset load. Vinder over >80%-reglen.</summary>
    partial void OnIsAlwaysOnTopChanged(bool value)
    {
        _manualTopMost = value;
        if (value) _autoTopMostApplied = true;
    }

    /// <summary>Auto-pin (🔝): øverst når GPU'en har over 80% load.</summary>
    partial void OnAutoTopMostChanged(bool value)
    {
        if (!value && !_manualTopMost) IsAlwaysOnTop = false;
    }

    public void Dispose()
    {
        _service.ReadingAvailable -= OnReadingAvailable;
        _service.Stop();
        _service.Dispose();
    }
}
