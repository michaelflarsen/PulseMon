namespace PulseMon.Models;

public record HardwareReading(
    float CpuPercent,
    float GpuPercent,
    float? GpuTempC,
    float? GpuVramUsedMb,
    float? GpuVramTotalMb,
    DateTime Timestamp);