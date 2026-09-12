using System;
using System.Runtime.InteropServices;

namespace VisionFlowStudio.App
{
    public enum ResourceUsageLevel
    {
        Normal,
        Warning,
        Critical
    }

    public sealed class SystemResourceMonitor
    {
        private readonly object _sync = new object();
        private bool _hasPreviousCpuSample;
        private ulong _previousIdle;
        private ulong _previousKernel;
        private ulong _previousUser;
        private double _lastCpuPercent;

        public bool TrySample(out double cpuPercent, out double memoryPercent)
        {
            lock (_sync)
            {
                cpuPercent = _lastCpuPercent;
                memoryPercent = 0;
                try
                {
                    FileTime idle;
                    FileTime kernel;
                    FileTime user;
                    if (GetSystemTimes(out idle, out kernel, out user))
                    {
                        var idleValue = ToUInt64(idle);
                        var kernelValue = ToUInt64(kernel);
                        var userValue = ToUInt64(user);
                        if (_hasPreviousCpuSample)
                        {
                            var idleDelta = idleValue - _previousIdle;
                            var kernelDelta = kernelValue - _previousKernel;
                            var userDelta = userValue - _previousUser;
                            var total = kernelDelta + userDelta;
                            if (total > 0)
                                _lastCpuPercent = Clamp(100.0 * (total - Math.Min(total, idleDelta)) / total);
                        }
                        _previousIdle = idleValue;
                        _previousKernel = kernelValue;
                        _previousUser = userValue;
                        _hasPreviousCpuSample = true;
                        cpuPercent = _lastCpuPercent;
                    }

                    var memory = new MemoryStatusEx();
                    memory.Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx));
                    if (GlobalMemoryStatusEx(ref memory)) memoryPercent = Clamp(memory.MemoryLoad);
                    return true;
                }
                catch
                {
                    cpuPercent = _lastCpuPercent;
                    memoryPercent = 0;
                    return false;
                }
            }
        }

        public static ResourceUsageLevel Classify(double percent)
        {
            if (percent > 85.0) return ResourceUsageLevel.Critical;
            if (percent > 60.0) return ResourceUsageLevel.Warning;
            return ResourceUsageLevel.Normal;
        }

        private static double Clamp(double value) { return Math.Max(0, Math.Min(100, value)); }
        private static ulong ToUInt64(FileTime value) { return ((ulong)value.High << 32) | value.Low; }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

        [StructLayout(LayoutKind.Sequential)]
        private struct FileTime
        {
            public uint Low;
            public uint High;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MemoryStatusEx
        {
            public uint Length;
            public uint MemoryLoad;
            public ulong TotalPhysical;
            public ulong AvailablePhysical;
            public ulong TotalPageFile;
            public ulong AvailablePageFile;
            public ulong TotalVirtual;
            public ulong AvailableVirtual;
            public ulong AvailableExtendedVirtual;
        }
    }
}