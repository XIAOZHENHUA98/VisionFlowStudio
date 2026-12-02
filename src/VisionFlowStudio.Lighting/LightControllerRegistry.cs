using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
#if LIGHTING_SDK
using ControllerDllCSharp;
#endif
using VisionFlowStudio.Core;

namespace VisionFlowStudio.Lighting
{
    public sealed class LightChannelSetting
    {
        public int Channel { get; set; }
        public int Brightness { get; set; }
    }

    public sealed class LightControllerTestResult
    {
        public bool Success { get; set; }
        public int ChannelCount { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public sealed class LightControllerConnection
    {
        public long Handle { get; set; }
        public int ConnectionType { get; set; }
    }

    public sealed class LightControllerConnectionSnapshot
    {
        public string Name { get; set; }
        public bool IsEnabled { get; set; }
        public bool HasSession { get; set; }
        public bool ConfigurationMatches { get; set; }
        public bool IsConnected { get; set; }
        public string ConnectionMode { get; set; }
        public string Description { get; set; }
    }

    public interface ILightControllerSdk
    {
        LightControllerConnection Connect(LightControllerDefinition definition);
        void Disconnect(LightControllerConnection connection);
        int GetChannelCount(LightControllerConnection connection);
        void SetBrightness(LightControllerConnection connection, IReadOnlyList<LightChannelSetting> channels);
        void SetPower(LightControllerConnection connection, IReadOnlyList<int> channels, bool on);
    }

    public sealed class LightControllerRegistry : IDisposable
    {
        private sealed class Session
        {
            public string Name { get; set; }
            public string Signature { get; set; }
            public LightControllerConnection Connection { get; set; }
            public object SyncRoot { get; } = new object();
        }

        private readonly ILightControllerSdk _sdk;
        private readonly object _sessionsSync = new object();
        private readonly Dictionary<string, Session> _sessions = new Dictionary<string, Session>(StringComparer.OrdinalIgnoreCase);
        private bool _disposed;

        public LightControllerRegistry(ILightControllerSdk sdk = null)
        {
            _sdk = sdk ?? new VendorLightControllerSdk();
        }

        public LightControllerConnectionSnapshot GetConnectionSnapshot(LightControllerDefinition definition)
        {
            if (definition == null)
                return new LightControllerConnectionSnapshot
                {
                    Name = string.Empty,
                    ConfigurationMatches = true,
                    Description = "未配置光源控制器"
                };

            var key = SessionKey(definition);
            var signature = ConnectionSignature(definition);
            lock (_sessionsSync)
            {
                Session session;
                if (!_sessions.TryGetValue(key, out session))
                    return new LightControllerConnectionSnapshot
                    {
                        Name = definition.Name ?? string.Empty,
                        IsEnabled = definition.Enabled,
                        ConfigurationMatches = true,
                        ConnectionMode = definition.ConnectionMode ?? string.Empty,
                        Description = definition.Enabled ? "未建立光源控制器会话" : "光源控制器已禁用"
                    };

                var matches = string.Equals(session.Signature, signature, StringComparison.OrdinalIgnoreCase);
                return CreateConnectionSnapshot(session, definition.Enabled, matches, definition.ConnectionMode);
            }
        }

        public LightControllerConnectionSnapshot GetConnectionSnapshot(string sessionName)
        {
            var key = sessionName ?? string.Empty;
            lock (_sessionsSync)
            {
                Session session;
                return _sessions.TryGetValue(key, out session)
                    ? CreateConnectionSnapshot(session, true, true, null)
                    : new LightControllerConnectionSnapshot
                    {
                        Name = key,
                        IsEnabled = true,
                        ConfigurationMatches = true,
                        Description = "未建立光源控制器会话"
                    };
            }
        }

        public bool TryGetConnectionSnapshot(string sessionName, out LightControllerConnectionSnapshot snapshot)
        {
            snapshot = GetConnectionSnapshot(sessionName);
            return snapshot.HasSession;
        }

        public static IReadOnlyList<LightChannelSetting> ParseChannels(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return new LightChannelSetting[0];
            var result = new List<LightChannelSetting>();
            var used = new HashSet<int>();
            foreach (var raw in value.Split(new[] { ';', ',', '，', '；' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var item = raw.Trim();
                var separator = item.IndexOf('=');
                if (separator < 0) separator = item.IndexOf(':');
                if (separator <= 0 || separator >= item.Length - 1)
                    throw new FormatException("光源通道格式应为 通道=亮度，例如 1=100;2=200。");
                int channel;
                int brightness;
                if (!int.TryParse(item.Substring(0, separator).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out channel) || channel <= 0)
                    throw new FormatException("光源通道号必须是大于 0 的整数：" + item);
                if (!int.TryParse(item.Substring(separator + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out brightness) || brightness < 0 || brightness > 255)
                    throw new FormatException("光源亮度必须是 0 到 255 的整数：" + item);
                if (!used.Add(channel)) throw new FormatException("光源通道重复：" + channel);
                result.Add(new LightChannelSetting { Channel = channel, Brightness = brightness });
            }
            return result.OrderBy(x => x.Channel).ToArray();
        }

        public LightControllerTestResult TestConnection(LightControllerDefinition definition)
        {
            try
            {
                var session = GetSession(definition);
                lock (session.SyncRoot)
                {
                    var count = _sdk.GetChannelCount(session.Connection);
                    return new LightControllerTestResult
                    {
                        Success = true,
                        ChannelCount = count,
                        Message = string.Format("{0} 连接成功，控制器报告 {1} 个通道。", definition.Name, count)
                    };
                }
            }
            catch (Exception ex)
            {
                return new LightControllerTestResult { Success = false, Message = definition.Name + " 连接失败：" + ex.Message };
            }
        }

        public void TurnOn(LightControllerDefinition definition, IReadOnlyList<LightChannelSetting> channels)
        {
            Validate(definition, channels);
            var session = GetSession(definition);
            lock (session.SyncRoot)
            {
                _sdk.SetBrightness(session.Connection, channels);
                _sdk.SetPower(session.Connection, channels.Select(x => x.Channel).ToArray(), true);
            }
        }

        public void TurnOff(LightControllerDefinition definition, IEnumerable<int> channels)
        {
            if (definition == null) throw new ArgumentNullException("definition");
            var channelArray = (channels ?? Enumerable.Empty<int>()).Distinct().OrderBy(x => x).ToArray();
            if (channelArray.Length == 0) return;
            var session = GetSession(definition);
            lock (session.SyncRoot) _sdk.SetPower(session.Connection, channelArray, false);
        }

        public async Task<T> RunIlluminatedAsync<T>(LightControllerDefinition definition, IReadOnlyList<LightChannelSetting> channels,
            int warmupMilliseconds, bool turnOffAfter, Func<T> acquire, CancellationToken token)
        {
            if (acquire == null) throw new ArgumentNullException("acquire");
            Validate(definition, channels);
            if (warmupMilliseconds < 0 || warmupMilliseconds > 60000)
                throw new ArgumentOutOfRangeException("warmupMilliseconds", "光源稳定等待时间必须在 0 到 60000 ms 之间。");

            TurnOn(definition, channels);
            Exception failure = null;
            T value = default(T);
            try
            {
                if (warmupMilliseconds > 0) await Task.Delay(warmupMilliseconds, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                value = acquire();
            }
            catch (Exception ex) { failure = ex; }

            if (turnOffAfter)
            {
                try { TurnOff(definition, channels.Select(x => x.Channel)); }
                catch (Exception ex) { failure = failure == null ? ex : new AggregateException("采图与光源关闭均失败。", failure, ex); }
            }

            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            return value;
        }

        public void Disconnect(LightControllerDefinition definition)
        {
            if (definition == null) return;
            Session session = null;
            var key = SessionKey(definition);
            lock (_sessionsSync)
            {
                if (_sessions.TryGetValue(key, out session)) _sessions.Remove(key);
            }
            if (session != null) lock (session.SyncRoot) _sdk.Disconnect(session.Connection);
        }

        private Session GetSession(LightControllerDefinition definition)
        {
            ThrowIfDisposed();
            if (definition == null) throw new ArgumentNullException("definition");
            if (!definition.Enabled) throw new InvalidOperationException("光源控制器已禁用：" + definition.Name);
            var key = SessionKey(definition);
            var signature = ConnectionSignature(definition);
            lock (_sessionsSync)
            {
                Session existing;
                if (_sessions.TryGetValue(key, out existing))
                {
                    if (string.Equals(existing.Signature, signature, StringComparison.OrdinalIgnoreCase)) return existing;
                    lock (existing.SyncRoot) _sdk.Disconnect(existing.Connection);
                    _sessions.Remove(key);
                }
                var session = new Session { Name = definition.Name ?? string.Empty, Signature = signature, Connection = _sdk.Connect(definition) };
                _sessions[key] = session;
                return session;
            }
        }

        private static LightControllerConnectionSnapshot CreateConnectionSnapshot(Session session, bool enabled, bool configurationMatches, string connectionMode)
        {
            var connected = false;
            try
            {
                lock (session.SyncRoot)
                    connected = session.Connection != null && session.Connection.Handle != 0;
            }
            catch
            {
                connected = false;
            }
            return new LightControllerConnectionSnapshot
            {
                Name = session.Name ?? string.Empty,
                IsEnabled = enabled,
                HasSession = true,
                ConfigurationMatches = configurationMatches,
                IsConnected = connected && configurationMatches,
                ConnectionMode = connectionMode ?? string.Empty,
                Description = !configurationMatches
                    ? "光源配置已变更，会话待重建"
                    : connected ? "光源控制器在线" : "光源控制器离线"
            };
        }

        private static void Validate(LightControllerDefinition definition, IReadOnlyCollection<LightChannelSetting> channels)
        {
            if (definition == null) throw new ArgumentNullException("definition");
            if (channels == null || channels.Count == 0) throw new InvalidOperationException("没有配置要点亮的光源通道。");
        }

        private static string SessionKey(LightControllerDefinition definition)
        {
            return string.IsNullOrWhiteSpace(definition.Name) ? ConnectionSignature(definition) : definition.Name.Trim();
        }

        private static string ConnectionSignature(LightControllerDefinition definition)
        {
            return string.Join("|", definition.ConnectionMode ?? string.Empty, definition.Host ?? string.Empty,
                definition.ConnectTimeoutSeconds.ToString(CultureInfo.InvariantCulture), definition.SerialPortNumber.ToString(CultureInfo.InvariantCulture),
                definition.BaudRate.ToString(CultureInfo.InvariantCulture));
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(typeof(LightControllerRegistry).FullName);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Session[] sessions;
            lock (_sessionsSync) { sessions = _sessions.Values.ToArray(); _sessions.Clear(); }
            foreach (var session in sessions)
            {
                try { lock (session.SyncRoot) _sdk.Disconnect(session.Connection); } catch { }
            }
        }
    }

#if LIGHTING_SDK
    internal sealed class VendorLightControllerSdk : ILightControllerSdk
    {
        public LightControllerConnection Connect(LightControllerDefinition definition)
        {
            long handle = 0;
            int result;
            int mode;
            if (string.Equals(definition.ConnectionMode, "Serial", StringComparison.OrdinalIgnoreCase))
            {
                mode = ClassLibControllerDll.Rs232Mode;
                result = definition.BaudRate > 0
                    ? ClassLibControllerDll.CreateSerialPort_Baud(definition.SerialPortNumber, definition.BaudRate, ref handle)
                    : ClassLibControllerDll.CreateSerialPort(definition.SerialPortNumber, ref handle);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(definition.Host)) throw new InvalidOperationException("以太网光源控制器 IP 不能为空。");
                mode = ClassLibControllerDll.EthernetMode;
                result = ClassLibControllerDll.ConnectIP(definition.Host.Trim(), Math.Max(1, definition.ConnectTimeoutSeconds), ref handle);
            }
            EnsureSuccess(result, "连接光源控制器");
            return new LightControllerConnection { Handle = handle, ConnectionType = mode };
        }

        public void Disconnect(LightControllerConnection connection)
        {
            if (connection == null || connection.Handle == 0) return;
            var result = connection.ConnectionType == ClassLibControllerDll.Rs232Mode
                ? ClassLibControllerDll.ReleaseSerialPort(connection.Handle)
                : ClassLibControllerDll.DestroyIpConnection(connection.Handle);
            EnsureSuccess(result, "断开光源控制器");
            connection.Handle = 0;
        }

        public int GetChannelCount(LightControllerConnection connection)
        {
            var count = 0;
            EnsureSuccess(ClassLibControllerDll.GetChannelNumberSummary_s(connection.ConnectionType, ref count, connection.Handle), "读取控制器通道数");
            return count;
        }

        public void SetBrightness(LightControllerConnection connection, IReadOnlyList<LightChannelSetting> channels)
        {
            var values = channels.Select(x => new ClassLibControllerDll.MulDigitalValue_s { channelIndex = x.Channel, DigitalValue = x.Brightness }).ToArray();
            EnsureSuccess(ClassLibControllerDll.SetMulDigitalValue_s(connection.ConnectionType, values, values.Length, connection.Handle), "批量设置光源亮度");
        }

        public void SetPower(LightControllerConnection connection, IReadOnlyList<int> channels, bool on)
        {
            var values = channels.Select(x => new ClassLibControllerDll.MulONOFF_s { channelIndex = x, onoffState = on ? 1 : 0 }).ToArray();
            EnsureSuccess(ClassLibControllerDll.SetMulON_OFF_s(connection.ConnectionType, values, values.Length, connection.Handle), on ? "批量点亮光源" : "批量关闭光源");
        }

        private static void EnsureSuccess(int result, string operation)
        {
            if (result == ClassLibControllerDll.SUCCESS) return;
            var buffer = new byte[512];
            string detail = null;
            try
            {
                ClassLibControllerDll.GetErrMsg(result, buffer);
                detail = System.Text.Encoding.Default.GetString(buffer).TrimEnd('\0', ' ', '\r', '\n');
            }
            catch { }
            throw new InvalidOperationException(string.Format("{0}失败，SDK 错误码 {1}{2}", operation, result,
                string.IsNullOrWhiteSpace(detail) ? string.Empty : "：" + detail));
        }
    }
#else
    // 未部署厂家光源 SDK 时的降级实现：保持工程可构建，运行到光源节点时给出明确提示。
    internal sealed class VendorLightControllerSdk : ILightControllerSdk
    {
        private const string MissingSdkMessage =
            "未部署光源控制器 SDK：缺少 lib\\ControllerSdk.4.0.0.1\\x64\\ControllerDllCSharp.dll，请补齐厂家 DLL 后重新构建。";

        public LightControllerConnection Connect(LightControllerDefinition definition)
        {
            throw new InvalidOperationException(MissingSdkMessage);
        }

        public void Disconnect(LightControllerConnection connection) { }

        public int GetChannelCount(LightControllerConnection connection)
        {
            throw new InvalidOperationException(MissingSdkMessage);
        }

        public void SetBrightness(LightControllerConnection connection, IReadOnlyList<LightChannelSetting> channels)
        {
            throw new InvalidOperationException(MissingSdkMessage);
        }

        public void SetPower(LightControllerConnection connection, IReadOnlyList<int> channels, bool on)
        {
            throw new InvalidOperationException(MissingSdkMessage);
        }
    }
#endif
}
