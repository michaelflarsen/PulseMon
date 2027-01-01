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
    private readonly List<(string Name, ISensor Sensor)> _otherSensors = [];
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
                // "GPU Core" er den samlede GPU-load. AMD driveren kan også
                // raporte 0 her mens f.eks. LLM-inferens kører på Compute 0,
                // så saml alle relevante load-sensorer op og brug max.
                foreach (var sensor in hardware.Sensors)
                {
                    if (sensor.SensorType == SensorType.Load &&
                        sensor.Name is "GPU Core" or "D3D 3D" or "D3D Compute 0")
                    {
                        _gpuLoadSensors.Add(($"{hardware.Name}:{sensor.Name}", sensor));
                    }
                    else if (sensor.Value is > 0)
                    {
                        // Temps, clocks, memory mm. — bruges af "status-tænkeren"
                        _otherSensors.Add(($"{hardware.Name}|{sensor.SensorType}|{sensor.Name}", sensor));
                    }
                }
            }
        }
    }

    private void OnTimerElapsed(object? sender, ElapsedEventArgs e)
    {
        if (_cpuCounter is null) return;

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

        ReadingAvailable?.Invoke(this, new HardwareReading(cpu, gpu, DateTime.Now));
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
