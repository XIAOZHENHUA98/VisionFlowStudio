#if !VISIONMASTER_SDK
using System;
using System.Collections.Generic;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.VisionMaster
{
    // 本机未安装 VisionMaster 4.4 SDK 时的占位实现，保证解决方案可构建、主程序可正常启动。
    public static class VisionMasterRuntime
    {
        public const string InstallDirectory = @"C:\Program Files\VisionMaster4.4.0";
        public const string SdkAssemblyDirectory = InstallDirectory + @"\Development\V4.x\ComControls\Assembly";
        public const string ApplicationDirectory = InstallDirectory + @"\Applications";

        public static bool IsInstalled { get { return false; } }

        public static void Initialize() { }

        public static T InvokeWithApplicationDirectory<T>(Func<T> action)
        {
            if (action == null) throw new ArgumentNullException("action");
            return action();
        }

        public static void InvokeWithApplicationDirectory(Action action)
        {
            if (action == null) throw new ArgumentNullException("action");
            action();
        }

        public static int GetErrorCode(Exception exception) { return 0; }
    }

    public sealed class VisionMasterAdapter : IVisionMasterAdapter
    {
        private const string MissingSdkMessage = "未安装 VisionMaster 4.4 SDK（缺少 VM.Core.dll），VisionMaster 节点不可用。";

        public VisionPlatformStatus GetStatus()
        {
            return new VisionPlatformStatus { Name = "VisionMaster 4.4", Installed = false, Loaded = false, Message = MissingSdkMessage };
        }

        public IReadOnlyList<string> LoadSolution(string path, string password) { return new List<string>(); }

        public IReadOnlyList<VisionOutputDefinition> GetOutputs(VisionMasterRunConfig config) { return new List<VisionOutputDefinition>(); }

        public NodeRunResult Run(VisionMasterRunConfig config, VisionContext context)
        {
            return new NodeRunResult { Status = NodeRunStatus.Error, Message = MissingSdkMessage };
        }

        public void CloseSolution() { }

        public void Dispose() { }
    }
}
#endif
