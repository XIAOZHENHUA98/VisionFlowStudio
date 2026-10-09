using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace VisionFlowStudio.App
{
    /// <summary>
    /// Thread-safe, vendor-neutral device health registry. It captures the construction
    /// SynchronizationContext so its observable collection is safe for WPF binding.
    /// </summary>
    public sealed class DeviceHealthService : INotifyPropertyChanged, IDisposable
    {
        private static readonly DeviceHealthKind[] SummaryOrder =
        {
            DeviceHealthKind.Camera,
            DeviceHealthKind.LightController,
            DeviceHealthKind.Communication,
            DeviceHealthKind.VisionPlatform,
            DeviceHealthKind.Other
        };

        private readonly object _gate = new object();
        private readonly SynchronizationContext _notificationContext;
        private readonly ObservableCollection<DeviceHealthEntry> _mutableDevices;
        private readonly Dictionary<string, DeviceHealthEntry> _devices;
        private readonly Dictionary<string, ProbeRegistration> _probes;
        private readonly CancellationTokenSource _lifetime;
        private volatile DeviceHealthSummary _summary;
        private long _revision;
        private bool _stopped;
        private bool _disposed;

        public DeviceHealthService(SynchronizationContext notificationContext = null)
        {
            _notificationContext = notificationContext ?? SynchronizationContext.Current;
            _mutableDevices = new ObservableCollection<DeviceHealthEntry>();
            Devices = new ReadOnlyObservableCollection<DeviceHealthEntry>(_mutableDevices);
            _devices = new Dictionary<string, DeviceHealthEntry>(StringComparer.OrdinalIgnoreCase);
            _probes = new Dictionary<string, ProbeRegistration>(StringComparer.OrdinalIgnoreCase);
            _lifetime = new CancellationTokenSource();
            _summary = CreateEmptySummary();
        }

        public ReadOnlyObservableCollection<DeviceHealthEntry> Devices { get; private set; }
        public DeviceHealthSummary Summary { get { return _summary; } }
        public string SummaryText { get { return _summary.Text; } }
        public string SummaryColorHex { get { return _summary.StatusColorHex; } }
        public DeviceHealthState OverallState { get { return _summary.State; } }
        public bool HasBlockingFailure { get { return _summary.HasBlockingFailure; } }
        public int OnlineCount { get { return _summary.OnlineCount; } }
        public int ActiveCount { get { return _summary.ActiveCount; } }
        public bool IsStopped { get { lock (_gate) return _stopped; } }

        public event PropertyChangedEventHandler PropertyChanged;
        public event EventHandler<DeviceHealthChangedEventArgs> HealthChanged;
        public event EventHandler<DeviceHealthChangedEventArgs> DeviceStateChanged;

        public void RegisterDevice(DeviceHealthDescriptor descriptor)
        {
            Observe(RegisterDeviceAsync(descriptor));
        }

        public Task RegisterDeviceAsync(DeviceHealthDescriptor descriptor)
        {
            if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
            ThrowIfNotAcceptingRegistrations();
            return OnNotificationContextAsync(delegate
            {
                if (!CanAcceptReports()) return;
                ApplyDescriptorCore(descriptor);
            });
        }

        public void Report(string deviceKey, DeviceHealthProbeResult result)
        {
            Observe(ReportAsync(deviceKey, result));
        }

        public Task ReportAsync(string deviceKey, DeviceHealthProbeResult result)
        {
            if (string.IsNullOrWhiteSpace(deviceKey))
                throw new ArgumentException("设备键不能为空。", nameof(deviceKey));
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (!CanAcceptReports()) return Task.CompletedTask;

            var normalizedKey = deviceKey.Trim();
            return OnNotificationContextAsync(delegate
            {
                if (!CanAcceptReports()) return;
                ApplyReportCore(normalizedKey, null, result);
            });
        }

        public void Report(DeviceHealthDescriptor descriptor, DeviceHealthProbeResult result)
        {
            Observe(ReportAsync(descriptor, result));
        }

        public Task ReportAsync(DeviceHealthDescriptor descriptor, DeviceHealthProbeResult result)
        {
            if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (!CanAcceptReports()) return Task.CompletedTask;

            return OnNotificationContextAsync(delegate
            {
                if (!CanAcceptReports()) return;
                ApplyReportCore(descriptor.DeviceKey, descriptor, result);
            });
        }

        public bool TryGetSnapshot(string deviceKey, out DeviceHealthSnapshot snapshot)
        {
            snapshot = null;
            if (string.IsNullOrWhiteSpace(deviceKey)) return false;
            lock (_gate)
            {
                DeviceHealthEntry entry;
                if (!_devices.TryGetValue(deviceKey.Trim(), out entry)) return false;
                snapshot = entry.Snapshot;
                return true;
            }
        }

        public IReadOnlyList<DeviceHealthSnapshot> GetSnapshots()
        {
            lock (_gate)
            {
                return new ReadOnlyCollection<DeviceHealthSnapshot>(
                    _devices.Values.Select(x => x.Snapshot).ToList());
            }
        }

        public void RemoveDevice(string deviceKey)
        {
            Observe(RemoveDeviceAsync(deviceKey));
        }

        public Task RemoveDeviceAsync(string deviceKey)
        {
            if (string.IsNullOrWhiteSpace(deviceKey)) return Task.CompletedTask;
            var normalizedKey = deviceKey.Trim();
            UnregisterProbe(normalizedKey);
            return OnNotificationContextAsync(delegate
            {
                DeviceHealthEntry entry;
                lock (_gate)
                {
                    if (!_devices.TryGetValue(normalizedKey, out entry)) return;
                    _devices.Remove(normalizedKey);
                }
                _mutableDevices.Remove(entry);
                RefreshSummaryCore();
            });
        }

        public IDeviceHealthProbeRegistration RegisterProbe(
            IDeviceHealthProbe probe,
            bool startImmediately = true,
            bool ownsProbe = true)
        {
            if (probe == null) throw new ArgumentNullException(nameof(probe));
            if (probe.Descriptor == null)
                throw new ArgumentException("设备健康探针必须提供 Descriptor。", nameof(probe));
            ThrowIfNotAcceptingRegistrations();

            var registration = new ProbeRegistration(this, probe, ownsProbe);
            lock (_gate)
            {
                if (_probes.ContainsKey(probe.Descriptor.DeviceKey))
                    throw new InvalidOperationException("设备键已注册健康探针：" + probe.Descriptor.DeviceKey);
                _probes.Add(probe.Descriptor.DeviceKey, registration);
            }

            RegisterDevice(probe.Descriptor);
            if (startImmediately) Observe(registration.StartAsync());
            return registration;
        }

        public bool UnregisterProbe(string deviceKey)
        {
            if (string.IsNullOrWhiteSpace(deviceKey)) return false;
            ProbeRegistration registration;
            lock (_gate)
            {
                if (!_probes.TryGetValue(deviceKey.Trim(), out registration)) return false;
                _probes.Remove(deviceKey.Trim());
            }
            Observe(registration.DisposeFromOwnerAsync());
            return true;
        }

        public void Stop()
        {
            ProbeRegistration[] registrations;
            lock (_gate)
            {
                if (_stopped) return;
                _stopped = true;
                _lifetime.Cancel();
                registrations = _probes.Values.ToArray();
            }
            foreach (var registration in registrations) registration.RequestStop();
        }

        public async Task StopAsync()
        {
            ProbeRegistration[] registrations;
            lock (_gate)
            {
                if (!_stopped)
                {
                    _stopped = true;
                    _lifetime.Cancel();
                }
                registrations = _probes.Values.ToArray();
            }

            foreach (var registration in registrations) registration.RequestStop();
            var tasks = registrations.Select(x => x.StopSafelyAsync()).ToArray();
            if (tasks.Length > 0) await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        public void Dispose()
        {
            ProbeRegistration[] registrations;
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                _stopped = true;
                _lifetime.Cancel();
                registrations = _probes.Values.ToArray();
                _probes.Clear();
            }

            var cleanup = registrations.Select(x => x.DisposeFromOwnerAsync()).ToArray();
            if (cleanup.Length == 0)
            {
                _lifetime.Dispose();
            }
            else
            {
                Task.WhenAll(cleanup).ContinueWith(
                    delegate { _lifetime.Dispose(); },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }

            HealthChanged = null;
            DeviceStateChanged = null;
            PropertyChanged = null;
            GC.SuppressFinalize(this);
        }

        private void ApplyDescriptorCore(DeviceHealthDescriptor descriptor)
        {
            DeviceHealthEntry entry;
            DeviceHealthSnapshot previous = null;
            DeviceHealthSnapshot current;
            var isNew = false;

            lock (_gate)
            {
                if (_devices.TryGetValue(descriptor.DeviceKey, out entry))
                {
                    previous = entry.Snapshot;
                    var result = ResultFromSnapshot(previous);
                    current = new DeviceHealthSnapshot(
                        Interlocked.Increment(ref _revision),
                        descriptor,
                        result,
                        previous.LastOnlineAtUtc,
                        previous.LastCommunicationAtUtc);
                }
                else
                {
                    var result = new DeviceHealthProbeResult(DeviceHealthState.Unknown, "尚未获取设备状态");
                    current = new DeviceHealthSnapshot(
                        Interlocked.Increment(ref _revision), descriptor, result, null, null);
                    entry = new DeviceHealthEntry(current);
                    _devices.Add(descriptor.DeviceKey, entry);
                    isNew = true;
                }
            }

            if (isNew) _mutableDevices.Add(entry);
            else entry.ApplySnapshot(current);
            RefreshSummaryCore();
            RaiseHealthChanged(previous, current);
        }

        private void ApplyReportCore(
            string deviceKey,
            DeviceHealthDescriptor descriptor,
            DeviceHealthProbeResult result)
        {
            DeviceHealthEntry entry;
            DeviceHealthSnapshot previous = null;
            DeviceHealthSnapshot current;
            var isNew = false;

            lock (_gate)
            {
                if (_devices.TryGetValue(deviceKey, out entry))
                {
                    previous = entry.Snapshot;
                    if (descriptor == null) descriptor = DescriptorFromSnapshot(previous);
                }
                else
                {
                    descriptor = descriptor ?? new DeviceHealthDescriptor(
                        deviceKey, deviceKey, DeviceHealthKind.Other, null, false, true);
                    isNew = true;
                }

                var lastOnline = result.State == DeviceHealthState.Online
                    ? (DateTimeOffset?)result.ObservedAtUtc
                    : previous == null ? null : previous.LastOnlineAtUtc;
                var lastCommunication = result.LastCommunicationAtUtc ??
                    (previous == null ? null : previous.LastCommunicationAtUtc);
                current = new DeviceHealthSnapshot(
                    Interlocked.Increment(ref _revision),
                    descriptor,
                    result,
                    lastOnline,
                    lastCommunication);

                if (isNew)
                {
                    entry = new DeviceHealthEntry(current);
                    _devices.Add(deviceKey, entry);
                }
            }

            if (isNew) _mutableDevices.Add(entry);
            else entry.ApplySnapshot(current);
            RefreshSummaryCore();
            RaiseHealthChanged(previous, current);
        }

        private void RefreshSummaryCore()
        {
            var snapshots = _mutableDevices
                .Select(x => x.Snapshot)
                .Where(x => x.IncludeInSummary)
                .ToList();
            var categories = new List<DeviceHealthCategorySummary>();

            foreach (var kind in SummaryOrder)
            {
                var items = snapshots.Where(x => x.Kind == kind).ToList();
                if (items.Count == 0) continue;
                var active = items.Where(x => x.State != DeviceHealthState.Disabled).ToList();
                categories.Add(new DeviceHealthCategorySummary(
                    kind,
                    items.Count,
                    active.Count,
                    active.Count(x => x.State == DeviceHealthState.Online),
                    active.Count(x => x.State == DeviceHealthState.Degraded),
                    active.Count(x => x.IsPending),
                    active.Count(x => x.IsFailure),
                    items.Count - active.Count,
                    active.Count == 0 ? DeviceHealthState.Disabled : WorstState(active)));
            }

            var activeSnapshots = snapshots.Where(x => x.State != DeviceHealthState.Disabled).ToList();
            var requiredNotReady = snapshots.Count(x => x.IsRequired && !x.IsAvailable);
            var requiredDisabled = snapshots.Any(x => x.IsRequired && x.State == DeviceHealthState.Disabled);
            var overall = snapshots.Count == 0
                ? DeviceHealthState.Unknown
                : activeSnapshots.Count == 0
                    ? DeviceHealthState.Disabled
                    : WorstState(activeSnapshots);
            if (requiredDisabled) overall = DeviceHealthState.Fault;

            var text = categories.Count == 0
                ? "未配置硬件"
                : string.Join("｜", categories.Select(x => x.Text));
            _summary = new DeviceHealthSummary(
                categories,
                snapshots.Count,
                activeSnapshots.Count,
                activeSnapshots.Count(x => x.State == DeviceHealthState.Online),
                requiredNotReady,
                activeSnapshots.Count(x => x.IsFailure),
                overall,
                text);
            RaiseSummaryChanged();
        }

        private static DeviceHealthState WorstState(IList<DeviceHealthSnapshot> snapshots)
        {
            var worst = DeviceHealthState.Online;
            var severity = -1;
            foreach (var snapshot in snapshots)
            {
                var candidate = DeviceHealthVisuals.GetSeverity(snapshot.State);
                if (candidate <= severity) continue;
                severity = candidate;
                worst = snapshot.State;
            }
            return worst;
        }

        private void RaiseHealthChanged(DeviceHealthSnapshot previous, DeviceHealthSnapshot current)
        {
            var args = new DeviceHealthChangedEventArgs(previous, current);
            var changed = HealthChanged;
            if (changed != null) changed(this, args);
            if (!args.StateChanged) return;
            var stateChanged = DeviceStateChanged;
            if (stateChanged != null) stateChanged(this, args);
        }

        private void RaiseSummaryChanged()
        {
            var handler = PropertyChanged;
            if (handler == null) return;
            handler(this, new PropertyChangedEventArgs(nameof(Summary)));
            handler(this, new PropertyChangedEventArgs(nameof(SummaryText)));
            handler(this, new PropertyChangedEventArgs(nameof(SummaryColorHex)));
            handler(this, new PropertyChangedEventArgs(nameof(OverallState)));
            handler(this, new PropertyChangedEventArgs(nameof(HasBlockingFailure)));
            handler(this, new PropertyChangedEventArgs(nameof(OnlineCount)));
            handler(this, new PropertyChangedEventArgs(nameof(ActiveCount)));
        }

        private Task OnNotificationContextAsync(Action action)
        {
            if (_notificationContext == null || ReferenceEquals(SynchronizationContext.Current, _notificationContext))
            {
                action();
                return Task.CompletedTask;
            }

            var completion = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                _notificationContext.Post(delegate
                {
                    try
                    {
                        action();
                        completion.TrySetResult(null);
                    }
                    catch (Exception ex)
                    {
                        completion.TrySetException(ex);
                    }
                }, null);
            }
            catch (Exception ex)
            {
                completion.TrySetException(ex);
            }
            return completion.Task;
        }

        private bool CanAcceptReports()
        {
            lock (_gate) return !_stopped && !_disposed;
        }

        private void ThrowIfNotAcceptingRegistrations()
        {
            lock (_gate)
            {
                if (_disposed) throw new ObjectDisposedException(GetType().FullName);
                if (_stopped) throw new InvalidOperationException("设备健康服务已停止。");
            }
        }

        private void RemoveRegistration(ProbeRegistration registration)
        {
            lock (_gate)
            {
                ProbeRegistration current;
                if (_probes.TryGetValue(registration.DeviceKey, out current) &&
                    ReferenceEquals(current, registration))
                    _probes.Remove(registration.DeviceKey);
            }
        }

        private static DeviceHealthDescriptor DescriptorFromSnapshot(DeviceHealthSnapshot snapshot)
        {
            return new DeviceHealthDescriptor(
                snapshot.DeviceKey,
                snapshot.DisplayName,
                snapshot.Kind,
                snapshot.StationName,
                snapshot.IsRequired,
                snapshot.IncludeInSummary);
        }

        private static DeviceHealthProbeResult ResultFromSnapshot(DeviceHealthSnapshot snapshot)
        {
            return new DeviceHealthProbeResult(
                snapshot.State,
                snapshot.Message,
                snapshot.RemoteAddress,
                snapshot.ConnectedClientCount,
                snapshot.ObservedAtUtc,
                snapshot.LastCommunicationAtUtc,
                DeviceHealthCollections.CopyToMutable(snapshot.Properties));
        }

        private static DeviceHealthSummary CreateEmptySummary()
        {
            return new DeviceHealthSummary(
                new List<DeviceHealthCategorySummary>(),
                0, 0, 0, 0, 0,
                DeviceHealthState.Unknown,
                "未配置硬件");
        }

        private static void Observe(Task task)
        {
            if (task == null || task.Status == TaskStatus.RanToCompletion) return;
            task.ContinueWith(
                completed => { var ignored = completed.Exception; },
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        private sealed class ProbeRegistration : IDeviceHealthProbeRegistration
        {
            private readonly object _sync = new object();
            private readonly DeviceHealthService _owner;
            private readonly IDeviceHealthProbe _probe;
            private readonly bool _ownsProbe;
            private CancellationTokenSource _cancellation;
            private bool _running;
            private bool _disposed;

            public ProbeRegistration(DeviceHealthService owner, IDeviceHealthProbe probe, bool ownsProbe)
            {
                _owner = owner;
                _probe = probe;
                _ownsProbe = ownsProbe;
                DeviceKey = probe.Descriptor.DeviceKey;
                _probe.HealthReported += ProbeOnHealthReported;
            }

            public string DeviceKey { get; private set; }
            public bool IsRunning { get { lock (_sync) return _running; } }

            public async Task StartAsync()
            {
                CancellationToken token;
                lock (_sync)
                {
                    if (_disposed) throw new ObjectDisposedException(GetType().FullName);
                    if (_running) return;
                    _owner.ThrowIfNotAcceptingRegistrations();
                    _cancellation = CancellationTokenSource.CreateLinkedTokenSource(_owner._lifetime.Token);
                    token = _cancellation.Token;
                    _running = true;
                }

                _owner.Report(_probe.Descriptor,
                    new DeviceHealthProbeResult(DeviceHealthState.Connecting, "正在获取设备状态"));
                try
                {
                    await _probe.StartAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    if (!token.IsCancellationRequested) throw;
                }
                catch (Exception ex)
                {
                    lock (_sync) _running = false;
                    _owner.Report(_probe.Descriptor,
                        DeviceHealthProbeResult.Fault("健康监控启动失败：" + ex.Message));
                    throw;
                }
            }

            public async Task StopAsync()
            {
                CancellationTokenSource cancellation;
                lock (_sync)
                {
                    cancellation = _cancellation;
                    _cancellation = null;
                    _running = false;
                }

                if (cancellation != null)
                {
                    try { cancellation.Cancel(); }
                    catch (ObjectDisposedException) { }
                }
                try
                {
                    await _probe.StopAsync().ConfigureAwait(false);
                }
                finally
                {
                    if (cancellation != null) cancellation.Dispose();
                }
            }

            public void Dispose()
            {
                _owner.RemoveRegistration(this);
                Observe(DisposeFromOwnerAsync());
            }

            public void RequestStop()
            {
                lock (_sync)
                {
                    _running = false;
                    if (_cancellation == null) return;
                    try { _cancellation.Cancel(); }
                    catch (ObjectDisposedException) { }
                }
            }

            public async Task StopSafelyAsync()
            {
                try { await StopAsync().ConfigureAwait(false); }
                catch { }
            }

            public async Task DisposeFromOwnerAsync()
            {
                lock (_sync)
                {
                    if (_disposed) return;
                    _disposed = true;
                }

                _probe.HealthReported -= ProbeOnHealthReported;
                await StopSafelyAsync().ConfigureAwait(false);
                if (_ownsProbe)
                {
                    try { _probe.Dispose(); }
                    catch { }
                }
            }

            private void ProbeOnHealthReported(object sender, DeviceHealthProbeReportedEventArgs e)
            {
                if (e == null || e.Result == null || !IsRunning) return;
                _owner.Report(_probe.Descriptor, e.Result);
            }
        }
    }
}
