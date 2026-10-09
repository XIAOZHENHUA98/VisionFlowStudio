using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace VisionFlowStudio.Core
{
    public sealed class CameraDeviceInfo
    {
        public string Vendor { get; set; }
        public string DeviceId { get; set; }
        public string DisplayName { get; set; }
        public string SerialNumber { get; set; }
        public string IpAddress { get; set; }
    }

    public sealed class CameraFrameData
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public int Stride { get; set; }
        public byte[] BgrPixels { get; set; }
        public DateTime Timestamp { get; set; }
    }

    public sealed class VisionIconicSnapshot
    {
        public string ObjectType { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public CameraFrameData Preview { get; set; }
    }

    public sealed class CameraSettings
    {
        public double ExposureUs { get; set; } = 10000;
        public double Gain { get; set; }
        public string TriggerMode { get; set; } = "Off";
        public string TriggerSource { get; set; } = "Software";
        public string PixelFormat { get; set; } = "Mono8";
        public double FrameRate { get; set; } = 10;
        public bool FrameRateEnabled { get; set; }
        public string UserSet { get; set; } = "UserSet1";
    }

    public interface ICameraProvider : IDisposable
    {
        string Vendor { get; }
        bool IsConnected { get; }
        CameraDeviceInfo ConnectedDevice { get; }
        IReadOnlyList<CameraDeviceInfo> Enumerate();
        void Connect(string deviceId);
        CameraSettings GetSettings();
        void ApplySettings(CameraSettings settings);
        void LoadUserSet(string userSet);
        void SaveUserSet(string userSet);
        CameraFrameData Acquire(int timeoutMs);
        void Disconnect();
    }

    public interface ICameraAcquisitionControl
    {
        bool IsAcquiring { get; }
        void StopAcquisition();
    }

    public sealed class VisionPlatformStatus
    {
        public string Name { get; set; }
        public bool Installed { get; set; }
        public bool Loaded { get; set; }
        public string Message { get; set; }
    }

    public sealed class VisionOutputDefinition
    {
        public string Name { get; set; }
        public string DataType { get; set; }
    }

    public interface IVisionMasterAdapter : IDisposable
    {
        VisionPlatformStatus GetStatus();
        IReadOnlyList<string> LoadSolution(string path, string password);
        IReadOnlyList<VisionOutputDefinition> GetOutputs(VisionMasterRunConfig config);
        NodeRunResult Run(VisionMasterRunConfig config, VisionContext context);
        void CloseSolution();
    }

    public interface IVisionProAdapter : IDisposable
    {
        VisionPlatformStatus GetStatus();
        IReadOnlyList<VisionOutputDefinition> GetOutputs(VisionProRunConfig config);
        NodeRunResult Run(VisionProRunConfig config, VisionContext context);
    }

    public interface IHalconAdapter : IDisposable
    {
        VisionPlatformStatus GetStatus();
        IReadOnlyList<VisionOutputDefinition> GetOutputs(HalconRunConfig config);
        NodeRunResult Run(HalconRunConfig config, VisionContext context);
        void ReloadProcedure(string path);
    }

    public sealed class HalconProcedureValidationResult
    {
        public bool IsValid { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public interface IHalconProcedureValidator
    {
        HalconProcedureValidationResult ValidateProcedure(string path);
    }

    public sealed class HalconDebugSessionOptions
    {
        public int Port { get; set; } = 57786;
        public string Password { get; set; } = string.Empty;
    }

    public interface IHalconDebugSession : IDisposable
    {
        int Port { get; }
        string Password { get; }
        bool IsRunning { get; }
        bool IsServerRunning { get; }
        Task<NodeRunResult> ExecuteAsync(HalconRunConfig config, VisionContext context);
        void Stop();
    }

    public interface IHalconDebugSessionFactory
    {
        IHalconDebugSession CreateDebugSession(HalconDebugSessionOptions options);
    }
}
