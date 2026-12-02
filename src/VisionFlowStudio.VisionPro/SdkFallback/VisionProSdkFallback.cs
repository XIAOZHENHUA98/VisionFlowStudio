#if !VISIONPRO_SDK
using System;
using System.Collections.Generic;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.VisionPro
{
    // 本机未安装 VisionPro SDK 时的占位实现，保证解决方案可构建、主程序可正常启动。
    public sealed class VisionProAdapter : IVisionProAdapter
    {
        private const string MissingSdkMessage = "未安装 VisionPro 7.3 SDK（缺少 Cognex.VisionPro.dll），VisionPro 节点不可用。";

        public VisionPlatformStatus GetStatus()
        {
            return new VisionPlatformStatus { Name = "VisionPro 7.3", Installed = false, Loaded = false, Message = MissingSdkMessage };
        }

        public IReadOnlyList<VisionOutputDefinition> GetOutputs(VisionProRunConfig config) { return new List<VisionOutputDefinition>(); }

        public NodeRunResult Run(VisionProRunConfig config, VisionContext context)
        {
            return new NodeRunResult { Status = NodeRunStatus.Error, Message = MissingSdkMessage };
        }

        public void Dispose() { }
    }
}
#endif
