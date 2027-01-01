using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PulseMon.Models;
using PulseMon.Services;
using ScottPlot.Plottables;

namespace PulseMon.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IHardwareMonitorService _service;

    [ObservableProperty] private float _cpuPercent;
    [ObservableProperty] private float _gpuPercent;
    [ObservableProperty] private string _cpuLabel = "CPU: --%";
    [ObservableProperty] private string _gpuLabel = "GPU: --%";
    [ObservableProperty] private bool _isAlwaysOnTop;
    [ObservableProperty] private bool _isAutoScale;
    [ObservableProperty] private string _statusText = "Starter ...";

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

    [RelayCommand]
    private void ToggleAlwaysOnTop() => IsAlwaysOnTop = !IsAlwaysOnTop;

    public void Dispose()
    {
        _service.ReadingAvailable -= OnReadingAvailable;
        _service.Stop();
        _service.Dispose();
    }
}
