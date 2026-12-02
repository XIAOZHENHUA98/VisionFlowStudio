using System;
using System.Collections.Generic;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.Cameras
{
    // 未安装厂家相机 SDK 时的降级实现：工程仍可构建，界面会显示 SDK 缺失原因。
#if !BASLER_SDK
    public sealed class BaslerCameraProvider : ICameraProvider
    {
        private const string MissingSdkMessage = "未安装 Basler pylon SDK（缺少 Basler.Pylon.dll），无法发现或连接 Basler 相机。";

        public string Vendor { get { return "Basler"; } }
        public bool IsConnected { get { return false; } }
        public CameraDeviceInfo ConnectedDevice { get { return null; } }

        public IReadOnlyList<CameraDeviceInfo> Enumerate() { throw new InvalidOperationException(MissingSdkMessage); }

        public void Connect(string deviceId) { throw new InvalidOperationException(MissingSdkMessage); }

        public CameraSettings GetSettings() { throw new InvalidOperationException(MissingSdkMessage); }

        public void ApplySettings(CameraSettings settings) { throw new InvalidOperationException(MissingSdkMessage); }

        public void LoadUserSet(string userSet) { throw new InvalidOperationException(MissingSdkMessage); }

        public void SaveUserSet(string userSet) { throw new InvalidOperationException(MissingSdkMessage); }

        public CameraFrameData Acquire(int timeoutMs) { throw new InvalidOperationException(MissingSdkMessage); }

        public void Disconnect() { }

        public void Dispose() { }
    }
#endif

#if !HIKROBOT_SDK
    public sealed class HikrobotCameraProvider : ICameraProvider, ICameraAcquisitionControl
    {
        private const string MissingSdkMessage = "未安装 Hikrobot MVS SDK（缺少 MvCamCtrl.Net.dll），无法发现或连接海康相机。";

        public string Vendor { get { return "Hikrobot"; } }
        public bool IsConnected { get { return false; } }
        public bool IsAcquiring { get { return false; } }
        public CameraDeviceInfo ConnectedDevice { get { return null; } }

        public IReadOnlyList<CameraDeviceInfo> Enumerate() { throw new InvalidOperationException(MissingSdkMessage); }

        public void Connect(string deviceId) { throw new InvalidOperationException(MissingSdkMessage); }

        public CameraSettings GetSettings() { throw new InvalidOperationException(MissingSdkMessage); }

        public void ApplySettings(CameraSettings settings) { throw new InvalidOperationException(MissingSdkMessage); }

        public void LoadUserSet(string userSet) { throw new InvalidOperationException(MissingSdkMessage); }

        public void SaveUserSet(string userSet) { throw new InvalidOperationException(MissingSdkMessage); }

        public CameraFrameData Acquire(int timeoutMs) { throw new InvalidOperationException(MissingSdkMessage); }

        public void StopAcquisition() { }

        public void Disconnect() { }

        public void Dispose() { }
    }
#endif

#if !DAHUA_SDK
    public sealed class DahuaCameraProvider : ICameraProvider
    {
        private const string MissingSdkMessage = "未安装 Dahua MVSDK（缺少 MVSDK_Net.dll），无法发现或连接大华相机。";

        public string Vendor { get { return "Dahua"; } }
        public bool IsConnected { get { return false; } }
        public CameraDeviceInfo ConnectedDevice { get { return null; } }

        public IReadOnlyList<CameraDeviceInfo> Enumerate() { throw new InvalidOperationException(MissingSdkMessage); }

        public void Connect(string deviceId) { throw new InvalidOperationException(MissingSdkMessage); }

        public CameraSettings GetSettings() { throw new InvalidOperationException(MissingSdkMessage); }

        public void ApplySettings(CameraSettings settings) { throw new InvalidOperationException(MissingSdkMessage); }

        public void LoadUserSet(string userSet) { throw new InvalidOperationException(MissingSdkMessage); }

        public void SaveUserSet(string userSet) { throw new InvalidOperationException(MissingSdkMessage); }

        public CameraFrameData Acquire(int timeoutMs) { throw new InvalidOperationException(MissingSdkMessage); }

        public void Disconnect() { }

        public void Dispose() { }
    }
#endif
}
