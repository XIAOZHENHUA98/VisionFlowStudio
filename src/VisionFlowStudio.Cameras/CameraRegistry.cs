using System;
using System.Collections.Generic;
using System.Linq;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.Cameras
{
    public sealed class CameraConnectionSnapshot
    {
        public string Vendor { get; set; }
        public string DeviceId { get; set; }
        public bool HasSession { get; set; }
        public bool IsConnected { get; set; }
        public string DisplayName { get; set; }
        public string SerialNumber { get; set; }
        public string IpAddress { get; set; }
        public string Description { get; set; }
    }

    public sealed class CameraRegistry : IDisposable
    {
        private const string KeySeparator = "";
        private readonly object _sync = new object();
        private readonly Dictionary<string, ICameraProvider> _discoveryProviders;
        private readonly Dictionary<string, Func<ICameraProvider>> _factories;
        private readonly Dictionary<string, ICameraProvider> _deviceProviders = new Dictionary<string, ICameraProvider>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _legacyConnectedDeviceIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public CameraRegistry()
            : this(
                new ICameraProvider[] { new BaslerCameraProvider(), new HikrobotCameraProvider(), new DahuaCameraProvider() },
                new Dictionary<string, Func<ICameraProvider>>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Basler", () => new BaslerCameraProvider() },
                    { "Hikrobot", () => new HikrobotCameraProvider() },
                    { "Dahua", () => new DahuaCameraProvider() }
                })
        {
        }

        public CameraRegistry(IEnumerable<ICameraProvider> providers)
            : this(providers, null)
        {
        }

        public CameraRegistry(IEnumerable<ICameraProvider> discoveryProviders, IDictionary<string, Func<ICameraProvider>> factories)
        {
            if (discoveryProviders == null) throw new ArgumentNullException("discoveryProviders");
            _discoveryProviders = discoveryProviders.ToDictionary(x => x.Vendor, StringComparer.OrdinalIgnoreCase);
            _factories = factories == null
                ? new Dictionary<string, Func<ICameraProvider>>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, Func<ICameraProvider>>(factories, StringComparer.OrdinalIgnoreCase);
        }

        public IReadOnlyCollection<string> Vendors { get { return _discoveryProviders.Keys.ToArray(); } }

        public ICameraProvider Get(string vendor)
        {
            ICameraProvider provider;
            return _discoveryProviders.TryGetValue(vendor ?? string.Empty, out provider) ? provider : null;
        }

        public CameraConnectionSnapshot GetConnectionSnapshot(string vendor, string deviceId)
        {
            var normalizedVendor = (vendor ?? string.Empty).Trim();
            var normalizedDeviceId = (deviceId ?? string.Empty).Trim();
            lock (_sync)
            {
                ICameraProvider provider;
                var hasSession = _deviceProviders.TryGetValue(CreateDeviceKey(normalizedVendor, normalizedDeviceId), out provider);
                if (!hasSession)
                {
                    string connectedDeviceId;
                    if (_legacyConnectedDeviceIds.TryGetValue(normalizedVendor, out connectedDeviceId) &&
                        string.Equals(connectedDeviceId, normalizedDeviceId, StringComparison.OrdinalIgnoreCase))
                    {
                        provider = Get(normalizedVendor);
                        hasSession = provider != null;
                    }
                }
                return CreateConnectionSnapshot(normalizedVendor, normalizedDeviceId, provider, hasSession);
            }
        }

        public bool TryGetConnectionSnapshot(string vendor, string deviceId, out CameraConnectionSnapshot snapshot)
        {
            snapshot = GetConnectionSnapshot(vendor, deviceId);
            return snapshot.HasSession;
        }

        public ICameraProvider Connect(string vendor, string deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId)) throw new InvalidOperationException("未指定相机设备 ID，请先为当前工站绑定相机。");
            var normalizedVendor = vendor ?? string.Empty;
            Func<ICameraProvider> factory;
            if (_factories.TryGetValue(normalizedVendor, out factory))
                return ConnectDedicated(normalizedVendor, deviceId, factory);

            var selected = Get(normalizedVendor);
            if (selected == null) throw new InvalidOperationException("未注册相机厂商：" + vendor);
            lock (_sync)
            {
                string connectedDeviceId;
                if (!selected.IsConnected || !_legacyConnectedDeviceIds.TryGetValue(selected.Vendor, out connectedDeviceId) || !string.Equals(connectedDeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
                {
                    selected.Connect(deviceId);
                    ValidateConnectedDevice(selected, normalizedVendor, deviceId);
                    _legacyConnectedDeviceIds[selected.Vendor] = deviceId;
                }
                return selected;
            }
        }

        private ICameraProvider ConnectDedicated(string vendor, string deviceId, Func<ICameraProvider> factory)
        {
            var key = CreateDeviceKey(vendor, deviceId);
            lock (_sync)
            {
                ICameraProvider provider;
                if (!_deviceProviders.TryGetValue(key, out provider))
                {
                    provider = factory();
                    if (provider == null) throw new InvalidOperationException("相机厂商工厂未能创建实例：" + vendor);
                    try
                    {
                        provider.Connect(deviceId);
                        ValidateConnectedDevice(provider, vendor, deviceId);
                        _deviceProviders.Add(key, provider);
                    }
                    catch
                    {
                        try { provider.Dispose(); } catch { }
                        throw;
                    }
                }
                else if (!provider.IsConnected)
                {
                    provider.Connect(deviceId);
                    ValidateConnectedDevice(provider, vendor, deviceId);
                }
                else
                {
                    ValidateConnectedDevice(provider, vendor, deviceId);
                }
                return provider;
            }
        }

        public void Disconnect(string vendor)
        {
            var normalizedVendor = vendor ?? string.Empty;
            List<ICameraProvider> dedicated;
            lock (_sync)
            {
                var prefix = normalizedVendor + KeySeparator;
                var keys = _deviceProviders.Keys.Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray();
                dedicated = keys.Select(x => _deviceProviders[x]).ToList();
                foreach (var key in keys) _deviceProviders.Remove(key);
                _legacyConnectedDeviceIds.Remove(normalizedVendor);
            }
            foreach (var provider in dedicated) { try { provider.Dispose(); } catch { } }
            var discovery = Get(normalizedVendor);
            if (discovery != null) discovery.Disconnect();
        }

        public void Disconnect(string vendor, string deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId)) { Disconnect(vendor); return; }
            ICameraProvider provider = null;
            lock (_sync)
            {
                var key = CreateDeviceKey(vendor, deviceId);
                if (_deviceProviders.TryGetValue(key, out provider)) _deviceProviders.Remove(key);
            }
            if (provider != null) { try { provider.Dispose(); } catch { } }
        }

        public IReadOnlyList<CameraDeviceInfo> EnumerateAll()
        {
            var result = new List<CameraDeviceInfo>();
            foreach (var provider in _discoveryProviders.Values)
            {
                try { result.AddRange(provider.Enumerate()); }
                catch (Exception ex) { result.Add(new CameraDeviceInfo { Vendor = provider.Vendor, DeviceId = string.Empty, DisplayName = "SDK错误：" + ex.Message }); }
            }
            return result;
        }

        private static string CreateDeviceKey(string vendor, string deviceId)
        {
            return (vendor ?? string.Empty).Trim() + KeySeparator + (deviceId ?? string.Empty).Trim();
        }

        private static CameraConnectionSnapshot CreateConnectionSnapshot(string vendor, string deviceId, ICameraProvider provider, bool hasSession)
        {
            var snapshot = new CameraConnectionSnapshot
            {
                Vendor = vendor ?? string.Empty,
                DeviceId = deviceId ?? string.Empty,
                HasSession = hasSession,
                Description = hasSession ? "相机会话离线" : "未建立相机会话"
            };
            if (!hasSession || provider == null) return snapshot;
            try
            {
                snapshot.IsConnected = provider.IsConnected;
                var actual = provider.ConnectedDevice;
                if (actual != null)
                {
                    snapshot.Vendor = string.IsNullOrWhiteSpace(actual.Vendor) ? snapshot.Vendor : actual.Vendor;
                    snapshot.DeviceId = string.IsNullOrWhiteSpace(actual.DeviceId) ? snapshot.DeviceId : actual.DeviceId;
                    snapshot.DisplayName = actual.DisplayName ?? string.Empty;
                    snapshot.SerialNumber = actual.SerialNumber ?? string.Empty;
                    snapshot.IpAddress = actual.IpAddress ?? string.Empty;
                }
                snapshot.Description = snapshot.IsConnected ? "相机在线" : "相机会话离线";
            }
            catch (Exception ex)
            {
                snapshot.IsConnected = false;
                snapshot.Description = "相机状态不可用：" + ex.Message;
            }
            return snapshot;
        }

        private static void ValidateConnectedDevice(ICameraProvider provider, string vendor, string requestedDeviceId)
        {
            var actual = provider == null ? null : provider.ConnectedDevice;
            if (provider == null || !provider.IsConnected || actual == null)
                throw new InvalidOperationException("相机连接后未返回实际设备身份：" + vendor + "/" + requestedDeviceId);
            var matches = string.Equals(actual.DeviceId, requestedDeviceId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(actual.SerialNumber, requestedDeviceId, StringComparison.OrdinalIgnoreCase);
            if (!matches)
                throw new InvalidOperationException(string.Format("相机设备校验失败：请求 {0}/{1}，实际连接 {2}/{3}。已阻止继续采图。", vendor, requestedDeviceId, actual.Vendor, string.IsNullOrWhiteSpace(actual.SerialNumber) ? actual.DeviceId : actual.SerialNumber));
        }

        public void Dispose()
        {
            List<ICameraProvider> providers;
            lock (_sync)
            {
                providers = _discoveryProviders.Values.Concat(_deviceProviders.Values).Distinct().ToList();
                _deviceProviders.Clear();
                _legacyConnectedDeviceIds.Clear();
            }
            foreach (var provider in providers) { try { provider.Dispose(); } catch { } }
        }
    }
}
