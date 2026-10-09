using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using MvCamCtrl.NET;
using MvCamCtrl.NET.CameraParams;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.Cameras
{
    public sealed class HikrobotCameraProvider : ICameraProvider, ICameraAcquisitionControl
    {
        private sealed class MvsCameraException : InvalidOperationException
        {
            public MvsCameraException(string operation, int code)
                : base(string.Format("{0}失败，MVS=0x{1:X8}", operation, code))
            {
                Code = code;
            }

            public int Code { get; private set; }
        }

        private const string RuntimeDirectory = @"C:\Program Files (x86)\Common Files\MVS\Runtime\Win64_x64";
        private readonly object _sync = new object();
        private CCamera _camera;
        private CameraDeviceInfo _connectedDevice;
        private CameraSettings _settings = new CameraSettings();
        private cbExceptiondelegate _exceptionCallback;
        private bool _isGrabbing;
        private int _deviceDisconnected;
        public string Vendor { get { return "Hikrobot"; } }
        public bool IsConnected { get; private set; }
        public CameraDeviceInfo ConnectedDevice { get { return CloneDevice(_connectedDevice); } }
        public bool IsAcquiring { get { lock (_sync) return _isGrabbing; } }

        public IReadOnlyList<CameraDeviceInfo> Enumerate()
        {
            EnsureRuntime();
            var devices = new List<CCameraInfo>();
            EnsureOk(CSystem.EnumDevices(CSystem.MV_GIGE_DEVICE | CSystem.MV_USB_DEVICE, ref devices), "枚举海康相机");
            return devices.Select(ToInfo).ToArray();
        }

        public void Connect(string deviceId)
        {
            lock (_sync)
            {
                if (IsConnected && _camera != null && DeviceMatches(_connectedDevice, deviceId) &&
                    Volatile.Read(ref _deviceDisconnected) == 0 && _camera.IsDeviceConnected()) return;
                DisconnectCore();
                _settings = new CameraSettings();
                ConnectCore(deviceId);
            }
        }

        private void ConnectCore(string deviceId)
        {
            EnsureRuntime();
            var devices = new List<CCameraInfo>();
            EnsureOk(CSystem.EnumDevices(CSystem.MV_GIGE_DEVICE | CSystem.MV_USB_DEVICE, ref devices), "枚举海康相机");
            var selected = devices.FirstOrDefault(x => string.IsNullOrWhiteSpace(deviceId) || GetSerial(x) == deviceId);
            if (selected == null) throw new InvalidOperationException("未找到海康相机：" + deviceId);
            var camera = new CCamera(); var handleCreated = false; var opened = false;
            try
            {
                EnsureOk(camera.CreateHandle(ref selected), "创建海康相机句柄"); handleCreated = true;
                // Keep the access mode identical to Hikrobot's official BasicDemo.
                // The SDK chooses the correct exclusive/control privilege for the device.
                EnsureOk(camera.OpenDevice(), "打开海康相机"); opened = true;
                if (selected.nTLayerType == CSystem.MV_GIGE_DEVICE)
                {
                    var packetSize = camera.GIGE_GetOptimalPacketSize();
                    if (packetSize > 0) camera.SetIntValue("GevSCPSPacketSize", (uint)packetSize);
                }
                Volatile.Write(ref _deviceDisconnected, 0);
                _exceptionCallback = OnCameraException;
                EnsureOk(camera.RegisterExceptionCallBack(_exceptionCallback, IntPtr.Zero), "注册海康断线回调");
                // Keep the handle open for fast routing, but leave acquisition stopped while idle.
                // Starting free-run here would consume a full GigE link before any flow is triggered.
                _camera = camera; _connectedDevice = ToInfo(selected); IsConnected = true;
                _isGrabbing = false;
            }
            catch
            {
                if (opened) { try { camera.CloseDevice(); } catch { } }
                if (handleCreated) { try { camera.DestroyHandle(); } catch { } }
                _exceptionCallback = null;
                throw;
            }
        }

        public CameraSettings GetSettings()
        {
            lock (_sync)
            {
                EnsureConnected(); var exposure = new CFloatValue(); var gain = new CFloatValue(); var rate = new CFloatValue(); bool rateEnabled = _settings.FrameRateEnabled;
                if (_camera.GetFloatValue("ExposureTime", ref exposure) == CErrorDefine.MV_OK) _settings.ExposureUs = exposure.CurValue;
                if (_camera.GetFloatValue("Gain", ref gain) == CErrorDefine.MV_OK) _settings.Gain = gain.CurValue;
                if (_camera.GetFloatValue("AcquisitionFrameRate", ref rate) == CErrorDefine.MV_OK) _settings.FrameRate = rate.CurValue;
                if (_camera.GetBoolValue("AcquisitionFrameRateEnable", ref rateEnabled) == CErrorDefine.MV_OK) _settings.FrameRateEnabled = rateEnabled;
                return CloneSettings(_settings);
            }
        }

        public void ApplySettings(CameraSettings settings)
        {
            if (settings == null) return;
            var requested = CloneSettings(settings);
            lock (_sync)
            {
                try { ApplySettingsCore(requested); }
                catch (MvsCameraException ex)
                {
                    if (!IsRecoverableNetworkError(ex.Code)) throw;
                    ReconnectCore();
                    ApplySettingsCore(requested);
                }
            }
        }

        private void ApplySettingsCore(CameraSettings settings)
        {
            EnsureConnected();
            StopAcquisitionCore(true);
            _camera.SetEnumValueByString("ExposureAuto", "Off"); EnsureOk(_camera.SetFloatValue("ExposureTime", (float)settings.ExposureUs), "设置海康曝光");
            _camera.SetEnumValueByString("GainAuto", "Off"); EnsureOk(_camera.SetFloatValue("Gain", (float)settings.Gain), "设置海康增益");
            if (!string.IsNullOrWhiteSpace(settings.PixelFormat)) _camera.SetEnumValueByString("PixelFormat", settings.PixelFormat);
            if (!string.IsNullOrWhiteSpace(settings.TriggerSource)) _camera.SetEnumValueByString("TriggerSource", settings.TriggerSource);
            EnsureOk(_camera.SetEnumValueByString("TriggerMode", settings.TriggerMode), "设置海康触发模式");
            _camera.SetBoolValue("AcquisitionFrameRateEnable", settings.FrameRateEnabled); if (settings.FrameRateEnabled) _camera.SetFloatValue("AcquisitionFrameRate", (float)settings.FrameRate);
            _settings = CloneSettings(settings);
        }

        public void LoadUserSet(string userSet) { ExecuteUserSet(userSet, "UserSetLoad"); }
        public void SaveUserSet(string userSet) { ExecuteUserSet(userSet, "UserSetSave"); }

        public CameraFrameData Acquire(int timeoutMs)
        {
            lock (_sync)
            {
                var currentSettings = CloneSettings(_settings);
                try { return AcquireCore(timeoutMs); }
                catch (MvsCameraException ex)
                {
                    if (!IsRecoverableNetworkError(ex.Code)) throw;
                    ReconnectCore();
                    ApplySettingsCore(currentSettings);
                    return AcquireCore(timeoutMs);
                }
            }
        }

        private CameraFrameData AcquireCore(int timeoutMs)
        {
            EnsureConnected();
            StartAcquisitionCore();
            if (string.Equals(_settings.TriggerMode, "On", StringComparison.OrdinalIgnoreCase) && string.Equals(_settings.TriggerSource, "Software", StringComparison.OrdinalIgnoreCase)) EnsureOk(_camera.SetCommandValue("TriggerSoftware"), "海康软触发");
            var frame = new CFrameout(); EnsureOk(_camera.GetImageBuffer(ref frame, timeoutMs), "采集海康图像");
            try { using (var bitmap = _camera.ImageToBitmap(ref frame)) { if (bitmap == null) throw new InvalidOperationException("海康像素格式暂不支持"); return FrameUtility.FromBitmap(bitmap); } }
            finally { _camera.FreeImageBuffer(ref frame); }
        }

        public void StopAcquisition()
        {
            lock (_sync) StopAcquisitionCore(false);
        }

        public void Disconnect()
        {
            lock (_sync) DisconnectCore();
        }

        private void DisconnectCore()
        {
            var camera = _camera; _camera = null; _connectedDevice = null; IsConnected = false;
            Volatile.Write(ref _deviceDisconnected, 0);
            if (camera == null) { _isGrabbing = false; _exceptionCallback = null; return; }
            if (_isGrabbing) { try { camera.StopGrabbing(); } catch { } }
            _isGrabbing = false;
            try { camera.CloseDevice(); } catch { }
            try { camera.DestroyHandle(); } catch { }
            _exceptionCallback = null;
        }
        private static CameraDeviceInfo ToInfo(CCameraInfo info) { return new CameraDeviceInfo { Vendor = "Hikrobot", DeviceId = GetSerial(info), SerialNumber = GetSerial(info), IpAddress = info is CGigECameraInfo ? FormatIp(((CGigECameraInfo)info).nCurrentIp) : string.Empty, DisplayName = info is CGigECameraInfo ? ((CGigECameraInfo)info).chModelName : ((CUSBCameraInfo)info).chModelName }; }
        private static string GetSerial(CCameraInfo info) { return info is CGigECameraInfo ? ((CGigECameraInfo)info).chSerialNumber : info is CUSBCameraInfo ? ((CUSBCameraInfo)info).chSerialNumber : string.Empty; }
        private static string FormatIp(uint ip) { return string.Format("{0}.{1}.{2}.{3}", (ip >> 24) & 255, (ip >> 16) & 255, (ip >> 8) & 255, ip & 255); }
        private void EnsureConnected()
        {
            if (!IsConnected || _camera == null) throw new InvalidOperationException("海康相机未连接");
            if (Volatile.Read(ref _deviceDisconnected) != 0 || !_camera.IsDeviceConnected())
                throw new MvsCameraException("海康相机网络连接已断开", CErrorDefine.MV_E_NETER);
        }
        private void ExecuteUserSet(string userSet, string command)
        {
            lock (_sync)
            {
                try { ExecuteUserSetCore(userSet, command); }
                catch (MvsCameraException ex)
                {
                    if (!IsRecoverableNetworkError(ex.Code)) throw;
                    ReconnectCore();
                    ExecuteUserSetCore(userSet, command);
                }
            }
        }
        private void ExecuteUserSetCore(string userSet, string command)
        {
            EnsureConnected(); var value = string.IsNullOrWhiteSpace(userSet) ? "UserSet1" : userSet;
            StopAcquisitionCore(true);
            EnsureOk(_camera.SetEnumValueByString("UserSetSelector", value), "选择海康 UserSet");
            EnsureOk(_camera.SetCommandValue(command), "执行海康 " + command);
            _settings.UserSet = value;
        }
        private void StartAcquisitionCore()
        {
            if (_isGrabbing) return;
            EnsureOk(_camera.StartGrabbing(), "启动海康采集");
            _isGrabbing = true;
            try { EnsureOk(_camera.ClearImageBuffer(), "清空海康图像缓存"); }
            catch { StopAcquisitionCore(false); throw; }
        }
        private void StopAcquisitionCore(bool throwOnFailure)
        {
            if (!_isGrabbing || _camera == null) return;
            var code = _camera.StopGrabbing();
            _isGrabbing = false;
            if (code == CErrorDefine.MV_OK) return;
            if (IsRecoverableNetworkError(code)) Volatile.Write(ref _deviceDisconnected, 1);
            if (throwOnFailure) EnsureOk(code, "停止海康采集");
        }
        private void ReconnectCore()
        {
            var deviceId = _connectedDevice == null ? string.Empty : _connectedDevice.DeviceId;
            Exception last = null;
            for (var attempt = 0; attempt < 3; attempt++)
            {
                DisconnectCore();
                if (attempt > 0) Thread.Sleep(100 * attempt);
                try { ConnectCore(deviceId); return; }
                catch (Exception ex) { last = ex; }
            }
            throw new InvalidOperationException("海康相机网络恢复失败：" + deviceId, last);
        }
        private void OnCameraException(uint messageType, IntPtr user)
        {
            if (messageType != CCameraParams.MV_EXCEPTION_DEV_DISCONNECT) return;
            Volatile.Write(ref _deviceDisconnected, 1);
            _isGrabbing = false;
        }
        private static bool DeviceMatches(CameraDeviceInfo device, string deviceId) { return device != null && (string.Equals(device.DeviceId, deviceId ?? string.Empty, StringComparison.OrdinalIgnoreCase) || string.Equals(device.SerialNumber, deviceId ?? string.Empty, StringComparison.OrdinalIgnoreCase)); }
        private static CameraDeviceInfo CloneDevice(CameraDeviceInfo value) { return value == null ? null : new CameraDeviceInfo { Vendor = value.Vendor, DeviceId = value.DeviceId, DisplayName = value.DisplayName, SerialNumber = value.SerialNumber, IpAddress = value.IpAddress }; }
        private static CameraSettings CloneSettings(CameraSettings value) { return new CameraSettings { ExposureUs = value.ExposureUs, Gain = value.Gain, TriggerMode = value.TriggerMode, TriggerSource = value.TriggerSource, PixelFormat = value.PixelFormat, FrameRate = value.FrameRate, FrameRateEnabled = value.FrameRateEnabled, UserSet = value.UserSet }; }
        private static void EnsureRuntime() { if (!Directory.Exists(RuntimeDirectory)) throw new DirectoryNotFoundException(RuntimeDirectory); var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty; if (path.IndexOf(RuntimeDirectory, StringComparison.OrdinalIgnoreCase) < 0) Environment.SetEnvironmentVariable("PATH", RuntimeDirectory + ";" + path); }
        private static void EnsureOk(int code, string operation)
        {
            if (code == CErrorDefine.MV_OK) return;
            if (code == CErrorDefine.MV_E_ACCESS_DENIED) throw new InvalidOperationException(string.Format("{0}失败：设备无访问权限，请确认 MVS/MV Viewer 等软件已断开该相机。MVS=0x{1:X8}", operation, code));
            throw new MvsCameraException(operation, code);
        }
        private static bool IsRecoverableNetworkError(int code) { return code == CErrorDefine.MV_E_NETER || code == CErrorDefine.MV_E_PACKET || code == CErrorDefine.MV_E_BUSY; }
        public void Dispose() { Disconnect(); }
    }
}
