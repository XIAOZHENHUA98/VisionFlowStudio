using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace VisionFlowStudio.App
{
    public enum DeviceHealthState
    {
        Unknown = 0,
        Disabled = 1,
        Connecting = 2,
        Online = 3,
        Degraded = 4,
        Offline = 5,
        Fault = 6
    }

    public enum DeviceHealthKind
    {
        Camera = 0,
        LightController = 1,
        Communication = 2,
        VisionPlatform = 3,
        Other = 4
    }

    /// <summary>Stable identity and display metadata for a monitored device.</summary>
    public sealed class DeviceHealthDescriptor
    {
        public DeviceHealthDescriptor(
            string deviceKey,
            string displayName,
            DeviceHealthKind kind,
            string stationName = null,
            bool isRequired = true,
            bool includeInSummary = true)
        {
            if (string.IsNullOrWhiteSpace(deviceKey))
                throw new ArgumentException("设备键不能为空。", nameof(deviceKey));

            DeviceKey = deviceKey.Trim();
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? DeviceKey : displayName.Trim();
            Kind = kind;
            StationName = stationName == null ? string.Empty : stationName.Trim();
            IsRequired = isRequired;
            IncludeInSummary = includeInSummary;
        }

        public string DeviceKey { get; private set; }
        public string DisplayName { get; private set; }
        public DeviceHealthKind Kind { get; private set; }
        public string StationName { get; private set; }
        public bool IsRequired { get; private set; }
        public bool IncludeInSummary { get; private set; }
    }

    /// <summary>A vendor-neutral result that the service turns into a revisioned snapshot.</summary>
    public sealed class DeviceHealthProbeResult
    {
        public DeviceHealthProbeResult(
            DeviceHealthState state,
            string message = null,
            string remoteAddress = null,
            int? connectedClientCount = null,
            DateTimeOffset? observedAtUtc = null,
            DateTimeOffset? lastCommunicationAtUtc = null,
            IDictionary<string, string> properties = null)
        {
            State = state;
            Message = message ?? string.Empty;
            RemoteAddress = remoteAddress ?? string.Empty;
            ConnectedClientCount = connectedClientCount;
            ObservedAtUtc = observedAtUtc ?? DateTimeOffset.UtcNow;
            LastCommunicationAtUtc = lastCommunicationAtUtc;
            Properties = DeviceHealthCollections.Copy(properties);
        }

        public DeviceHealthState State { get; private set; }
        public string Message { get; private set; }
        public string RemoteAddress { get; private set; }
        public int? ConnectedClientCount { get; private set; }
        public DateTimeOffset ObservedAtUtc { get; private set; }
        public DateTimeOffset? LastCommunicationAtUtc { get; private set; }
        public IReadOnlyDictionary<string, string> Properties { get; private set; }

        public static DeviceHealthProbeResult Online(string message = null)
        {
            return new DeviceHealthProbeResult(DeviceHealthState.Online, message);
        }

        public static DeviceHealthProbeResult Offline(string message = null)
        {
            return new DeviceHealthProbeResult(DeviceHealthState.Offline, message);
        }

        public static DeviceHealthProbeResult Fault(string message)
        {
            return new DeviceHealthProbeResult(DeviceHealthState.Fault, message);
        }
    }

    /// <summary>Immutable point-in-time health data. It never owns a vendor SDK object.</summary>
    public sealed class DeviceHealthSnapshot
    {
        internal DeviceHealthSnapshot(
            long revision,
            DeviceHealthDescriptor descriptor,
            DeviceHealthProbeResult result,
            DateTimeOffset? lastOnlineAtUtc,
            DateTimeOffset? lastCommunicationAtUtc)
        {
            if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
            if (result == null) throw new ArgumentNullException(nameof(result));

            Revision = revision;
            DeviceKey = descriptor.DeviceKey;
            DisplayName = descriptor.DisplayName;
            Kind = descriptor.Kind;
            StationName = descriptor.StationName;
            IsRequired = descriptor.IsRequired;
            IncludeInSummary = descriptor.IncludeInSummary;
            State = result.State;
            Message = result.Message;
            RemoteAddress = result.RemoteAddress;
            ConnectedClientCount = result.ConnectedClientCount;
            ObservedAtUtc = result.ObservedAtUtc;
            LastOnlineAtUtc = lastOnlineAtUtc;
            LastCommunicationAtUtc = lastCommunicationAtUtc;
            Properties = result.Properties;
        }

        public long Revision { get; private set; }
        public string DeviceKey { get; private set; }
        public string DisplayName { get; private set; }
        public DeviceHealthKind Kind { get; private set; }
        public string StationName { get; private set; }
        public bool IsRequired { get; private set; }
        public bool IncludeInSummary { get; private set; }
        public DeviceHealthState State { get; private set; }
        public string Message { get; private set; }
        public string RemoteAddress { get; private set; }
        public int? ConnectedClientCount { get; private set; }
        public DateTimeOffset ObservedAtUtc { get; private set; }
        public DateTimeOffset? LastOnlineAtUtc { get; private set; }
        public DateTimeOffset? LastCommunicationAtUtc { get; private set; }
        public IReadOnlyDictionary<string, string> Properties { get; private set; }

        public string StateText { get { return DeviceHealthVisuals.GetStateText(State); } }
        public string StatusColorHex { get { return DeviceHealthVisuals.GetColorHex(State); } }
        public bool IsOnline { get { return State == DeviceHealthState.Online; } }
        public bool IsAvailable { get { return State == DeviceHealthState.Online || State == DeviceHealthState.Degraded; } }
        public bool IsFailure { get { return State == DeviceHealthState.Offline || State == DeviceHealthState.Fault; } }
        public bool IsPending { get { return State == DeviceHealthState.Unknown || State == DeviceHealthState.Connecting; } }
    }

    /// <summary>Stable binding item whose immutable Snapshot is replaced atomically.</summary>
    public sealed class DeviceHealthEntry : INotifyPropertyChanged
    {
        private DeviceHealthSnapshot _snapshot;

        internal DeviceHealthEntry(DeviceHealthSnapshot snapshot)
        {
            _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        }

        public DeviceHealthSnapshot Snapshot { get { return _snapshot; } }
        public long Revision { get { return _snapshot.Revision; } }
        public string DeviceKey { get { return _snapshot.DeviceKey; } }
        public string DisplayName { get { return _snapshot.DisplayName; } }
        public DeviceHealthKind Kind { get { return _snapshot.Kind; } }
        public string StationName { get { return _snapshot.StationName; } }
        public bool IsRequired { get { return _snapshot.IsRequired; } }
        public DeviceHealthState State { get { return _snapshot.State; } }
        public string StateText { get { return _snapshot.StateText; } }
        public string StatusColorHex { get { return _snapshot.StatusColorHex; } }
        public string Message { get { return _snapshot.Message; } }
        public string RemoteAddress { get { return _snapshot.RemoteAddress; } }
        public int? ConnectedClientCount { get { return _snapshot.ConnectedClientCount; } }
        public DateTimeOffset ObservedAtUtc { get { return _snapshot.ObservedAtUtc; } }
        public DateTimeOffset? LastOnlineAtUtc { get { return _snapshot.LastOnlineAtUtc; } }
        public DateTimeOffset? LastCommunicationAtUtc { get { return _snapshot.LastCommunicationAtUtc; } }
        public bool IsOnline { get { return _snapshot.IsOnline; } }
        public bool IsAvailable { get { return _snapshot.IsAvailable; } }
        public bool IsFailure { get { return _snapshot.IsFailure; } }
        public bool IsPending { get { return _snapshot.IsPending; } }
        public IReadOnlyDictionary<string, string> Properties { get { return _snapshot.Properties; } }

        public event PropertyChangedEventHandler PropertyChanged;

        internal void ApplySnapshot(DeviceHealthSnapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            _snapshot = snapshot;
            var handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(string.Empty));
        }
    }

    public sealed class DeviceHealthChangedEventArgs : EventArgs
    {
        internal DeviceHealthChangedEventArgs(DeviceHealthSnapshot previous, DeviceHealthSnapshot current)
        {
            Previous = previous;
            Current = current;
        }

        public DeviceHealthSnapshot Previous { get; private set; }
        public DeviceHealthSnapshot Current { get; private set; }
        public bool StateChanged { get { return Previous == null || Previous.State != Current.State; } }
    }

    public sealed class DeviceHealthProbeReportedEventArgs : EventArgs
    {
        public DeviceHealthProbeReportedEventArgs(DeviceHealthProbeResult result)
        {
            Result = result ?? throw new ArgumentNullException(nameof(result));
        }

        public DeviceHealthProbeResult Result { get; private set; }
    }
}
