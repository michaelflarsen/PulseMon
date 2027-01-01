using System.Diagnostics;
using System.Timers;
using LibreHardwareMonitor.Hardware;
using PulseMon.Models;

namespace PulseMon.Services;

public sealed class HardwareMonitorService : IHardwareMonitorService
{
    private PerformanceCounter? _cpuCounter;
    private Computer? _computer;
    private readonly List<(string GpuName, ISensor Sensor)> _gpuLoadSensors = [];
    private ISensor? _gpuTempSensor;
    private ISensor? _gpuVramUsedSensor;
    private ISensor? _gpuVramTotalSensor;
    private System.Timers.Timer? _timer;
    private bool _disposed;

    public event EventHandler<HardwareReading>? ReadingAvailable;

    public void Start(TimeSpan interval)
    {
        Initialize();
        _timer = new System.Timers.Timer(interval.TotalMilliseconds);
        _timer.Elapsed += OnTimerElapsed;
        _timer.AutoReset = true;
        _timer.Start();
    }

    public void Stop()
    {
        _timer?.Stop();
    }

    private void Initialize()
    {
        _cpuCounter = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total");
        _ = _cpuCounter.NextValue(); // Første opkald returnerer altid 0 — kassér det

        _computer = new Computer
        {
            IsCpuEnabled = false,
            IsGpuEnabled = true
        };
        _computer.Open();

        foreach (var hardware in _computer.Hardware)
        {
            if (hardware.HardwareType is HardwareType.GpuNvidia
                                      or HardwareType.GpuAmd
                                      or HardwareType.GpuIntel)
            {
                hardware.Update();

                // Brug det dedikerede kort (højeste VRAM), ikke iBoard-GPU'en
                if (_gpuVramTotalSensor is null ||
                    hardware.Sensors.Any(s => s.SensorType == SensorType.SmallData && s.Name == "GPU Memory Total" &&
                        (s.Value ?? 0) > (_gpuVramTotalSensor.Value ?? 0)))
                {
                    _gpuLoadSensors.Clear();
                    _gpuTempSensor = null;
                    _gpuVramUsedSensor = null;
                    _gpuVramTotalSensor = null;

                    foreach (var sensor in hardware.Sensors)
                    {
                        if (sensor.SensorType == SensorType.Load &&
                            sensor.Name is "GPU Core" or "D3D 3D" or "D3D Compute 0")
                        {
                            _gpuLoadSensors.Add(($"{hardware.Name}:{sensor.Name}", sensor));
                        }
                        else if (sensor.SensorType == SensorType.Temperature && sensor.Name == "GPU Core")
                        {
                            _gpuTempSensor = sensor;
                        }
                        else if (sensor.SensorType == SensorType.SmallData && sensor.Name == "GPU Memory Used")
                        {
                            _gpuVramUsedSensor = sensor;
                        }
                        else if (sensor.SensorType == SensorType.SmallData && sensor.Name == "GPU Memory Total")
                        {
                            _gpuVramTotalSensor = sensor;
                        }
                    }
                }
            }
        }
    }

    private void OnTimerElapsed(object? sender, ElapsedEventArgs e)
    {
        if (_cpuCounter is null || _computer is null) return;

        float cpu = Math.Clamp(_cpuCounter.NextValue(), 0f, 100f);

        float gpu = 0f;
        foreach (var hardware in _computer.Hardware)
            hardware.Update();
        foreach (var (_, sensor) in _gpuLoadSensors)
        {
            var value = sensor.Value ?? 0f;
            if (value > gpu) gpu = value;
        }
        gpu = Math.Clamp(gpu, 0f, 100f);

        float? temp = _gpuTempSensor is { Value: > 0 } t ? t.Value : null;
        float? vramUsed = _gpuVramUsedSensor?.Value;
        float? vramTotal = _gpuVramTotalSensor?.Value;

        ReadingAvailable?.Invoke(this, new HardwareReading(cpu, gpu, temp, vramUsed, vramTotal, DateTime.Now));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer?.Stop();
        _timer?.Dispose();
        _cpuCounter?.Dispose();
        _computer?.Close();
    }
}