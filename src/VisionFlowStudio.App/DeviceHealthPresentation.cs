using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;

namespace VisionFlowStudio.App
{
    public sealed class DeviceHealthCategorySummary
    {
        internal DeviceHealthCategorySummary(
            DeviceHealthKind kind,
            int configuredCount,
            int activeCount,
            int onlineCount,
            int degradedCount,
            int pendingCount,
            int failureCount,
            int disabledCount,
            DeviceHealthState state)
        {
            Kind = kind;
            Label = DeviceHealthVisuals.GetKindLabel(kind);
            ConfiguredCount = configuredCount;
            ActiveCount = activeCount;
            OnlineCount = onlineCount;
            DegradedCount = degradedCount;
            PendingCount = pendingCount;
            FailureCount = failureCount;
            DisabledCount = disabledCount;
            State = state;
            StatusColorHex = DeviceHealthVisuals.GetColorHex(state);
            Text = activeCount == 0
                ? Label + " 未启用"
                : string.Format("{0} {1}/{2} 在线", Label, onlineCount, activeCount);
        }

        public DeviceHealthKind Kind { get; private set; }
        public string Label { get; private set; }
        public int ConfiguredCount { get; private set; }
        public int ActiveCount { get; private set; }
        public int OnlineCount { get; private set; }
        public int DegradedCount { get; private set; }
        public int PendingCount { get; private set; }
        public int FailureCount { get; private set; }
        public int DisabledCount { get; private set; }
        public DeviceHealthState State { get; private set; }
        public string StatusColorHex { get; private set; }
        public string Text { get; private set; }
        public bool IsAllOnline { get { return ActiveCount > 0 && OnlineCount == ActiveCount; } }
    }

    public sealed class DeviceHealthSummary
    {
        internal DeviceHealthSummary(
            IList<DeviceHealthCategorySummary> categories,
            int configuredCount,
            int activeCount,
            int onlineCount,
            int requiredNotReadyCount,
            int failureCount,
            DeviceHealthState state,
            string text)
        {
            Categories = new ReadOnlyCollection<DeviceHealthCategorySummary>(
                categories ?? new List<DeviceHealthCategorySummary>());
            ConfiguredCount = configuredCount;
            ActiveCount = activeCount;
            OnlineCount = onlineCount;
            RequiredNotReadyCount = requiredNotReadyCount;
            FailureCount = failureCount;
            State = state;
            Text = text ?? string.Empty;
            StatusColorHex = DeviceHealthVisuals.GetColorHex(state);
        }

        public IReadOnlyList<DeviceHealthCategorySummary> Categories { get; private set; }
        public int ConfiguredCount { get; private set; }
        public int ActiveCount { get; private set; }
        public int OnlineCount { get; private set; }
        public int RequiredNotReadyCount { get; private set; }
        public int FailureCount { get; private set; }
        public DeviceHealthState State { get; private set; }
        public string Text { get; private set; }
        public string StatusColorHex { get; private set; }
        public bool HasBlockingFailure { get { return RequiredNotReadyCount > 0; } }
        public bool IsReady { get { return ActiveCount > 0 && RequiredNotReadyCount == 0; } }
    }

    /// <summary>
    /// A probe owns the SDK-specific timer or event subscription and only reports neutral data.
    /// StartAsync completes after startup; it must not remain alive for the full probe lifetime.
    /// </summary>
    public interface IDeviceHealthProbe : IDisposable
    {
        DeviceHealthDescriptor Descriptor { get; }
        event EventHandler<DeviceHealthProbeReportedEventArgs> HealthReported;
        Task StartAsync(CancellationToken cancellationToken);
        Task StopAsync();
    }

    public interface IDeviceHealthProbeRegistration : IDisposable
    {
        string DeviceKey { get; }
        bool IsRunning { get; }
        Task StartAsync();
        Task StopAsync();
    }

    public static class DeviceHealthVisuals
    {
        public const string OnlineColorHex = "#16A34A";
        public const string WarningColorHex = "#D97706";
        public const string OfflineColorHex = "#DC2626";
        public const string NeutralColorHex = "#94A3B8";

        public static string GetStateText(DeviceHealthState state)
        {
            switch (state)
            {
                case DeviceHealthState.Disabled: return "未启用";
                case DeviceHealthState.Connecting: return "连接中";
                case DeviceHealthState.Online: return "在线";
                case DeviceHealthState.Degraded: return "降级";
                case DeviceHealthState.Offline: return "离线";
                case DeviceHealthState.Fault: return "故障";
                default: return "未知";
            }
        }

        public static string GetColorHex(DeviceHealthState state)
        {
            switch (state)
            {
                case DeviceHealthState.Online: return OnlineColorHex;
                case DeviceHealthState.Connecting:
                case DeviceHealthState.Degraded: return WarningColorHex;
                case DeviceHealthState.Offline:
                case DeviceHealthState.Fault: return OfflineColorHex;
                default: return NeutralColorHex;
            }
        }

        public static string GetKindLabel(DeviceHealthKind kind)
        {
            switch (kind)
            {
                case DeviceHealthKind.Camera: return "相机";
                case DeviceHealthKind.LightController: return "光源";
                case DeviceHealthKind.Communication: return "通讯";
                case DeviceHealthKind.VisionPlatform: return "视觉平台";
                default: return "设备";
            }
        }

        internal static int GetSeverity(DeviceHealthState state)
        {
            switch (state)
            {
                case DeviceHealthState.Fault: return 60;
                case DeviceHealthState.Offline: return 50;
                case DeviceHealthState.Degraded: return 40;
                case DeviceHealthState.Connecting: return 30;
                case DeviceHealthState.Unknown: return 20;
                case DeviceHealthState.Disabled: return 10;
                case DeviceHealthState.Online: return 0;
                default: return 20;
            }
        }
    }

    internal static class DeviceHealthCollections
    {
        private static readonly IReadOnlyDictionary<string, string> Empty =
            new ReadOnlyDictionary<string, string>(new Dictionary<string, string>());

        public static IReadOnlyDictionary<string, string> Copy(IDictionary<string, string> source)
        {
            if (source == null || source.Count == 0) return Empty;
            return new ReadOnlyDictionary<string, string>(
                new Dictionary<string, string>(source, StringComparer.OrdinalIgnoreCase));
        }

        public static IDictionary<string, string> CopyToMutable(IReadOnlyDictionary<string, string> source)
        {
            var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (source == null) return copy;
            foreach (var pair in source) copy[pair.Key] = pair.Value;
            return copy;
        }
    }
}
