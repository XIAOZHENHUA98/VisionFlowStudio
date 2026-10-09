using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.App
{
    [DataContract]
    public sealed class AiFlowPlan
    {
        [DataMember(Name = "summary")] public string Summary { get; set; } = string.Empty;
        [DataMember(Name = "operation")] public string Operation { get; set; } = "replace";
        [DataMember(Name = "nodes")] public List<AiFlowNodePlan> Nodes { get; set; } = new List<AiFlowNodePlan>();
        [DataMember(Name = "cameras")] public List<AiResourcePlan> Cameras { get; set; } = new List<AiResourcePlan>();
        [DataMember(Name = "communications")] public List<AiResourcePlan> Communications { get; set; } = new List<AiResourcePlan>();
        [DataMember(Name = "warnings")] public List<string> Warnings { get; set; } = new List<string>();
        [DataMember(Name = "questions")] public List<string> Questions { get; set; } = new List<string>();

        internal void Normalize()
        {
            Summary = Summary ?? string.Empty;
            Operation = string.Equals(Operation, "append", StringComparison.OrdinalIgnoreCase) ? "append" : "replace";
            Nodes = Nodes ?? new List<AiFlowNodePlan>(); Cameras = Cameras ?? new List<AiResourcePlan>(); Communications = Communications ?? new List<AiResourcePlan>();
            Warnings = Warnings ?? new List<string>(); Questions = Questions ?? new List<string>();
            foreach (var item in Nodes.Where(x => x != null)) item.Normalize();
            foreach (var item in Cameras.Concat(Communications).Where(x => x != null)) item.Normalize();
        }
    }

    [DataContract]
    public sealed class AiFlowNodePlan
    {
        [DataMember(Name = "node_type")] public string NodeType { get; set; } = string.Empty;
        [DataMember(Name = "node_name")] public string NodeName { get; set; } = string.Empty;
        [DataMember(Name = "enabled")] public bool Enabled { get; set; } = true;
        [DataMember(Name = "timeout_ms")] public int TimeoutMs { get; set; }
        [DataMember(Name = "on_error")] public string OnError { get; set; } = "StopFlow";
        [DataMember(Name = "parameters")] public List<AiPropertyPlan> Parameters { get; set; } = new List<AiPropertyPlan>();
        internal void Normalize()
        {
            NodeType = (NodeType ?? string.Empty).Trim(); NodeName = (NodeName ?? string.Empty).Trim(); OnError = (OnError ?? string.Empty).Trim();
            Parameters = Parameters ?? new List<AiPropertyPlan>(); foreach (var item in Parameters.Where(x => x != null)) item.Normalize();
        }
    }

    [DataContract]
    public sealed class AiResourcePlan
    {
        [DataMember(Name = "name")] public string Name { get; set; } = string.Empty;
        [DataMember(Name = "properties")] public List<AiPropertyPlan> Properties { get; set; } = new List<AiPropertyPlan>();
        internal void Normalize() { Name = (Name ?? string.Empty).Trim(); Properties = Properties ?? new List<AiPropertyPlan>(); foreach (var item in Properties.Where(x => x != null)) item.Normalize(); }
    }

    [DataContract]
    public sealed class AiPropertyPlan
    {
        [DataMember(Name = "key")] public string Key { get; set; } = string.Empty;
        [DataMember(Name = "value")] public string Value { get; set; } = string.Empty;
        internal void Normalize() { Key = (Key ?? string.Empty).Trim(); Value = Value ?? string.Empty; }
    }

    public sealed class AiFlowPlanCompilation
    {
        public string Summary { get; internal set; } = string.Empty;
        public string Operation { get; internal set; } = "replace";
        public List<FlowNodeConfig> Nodes { get; } = new List<FlowNodeConfig>();
        public List<CameraDefinition> Cameras { get; } = new List<CameraDefinition>();
        public List<CommunicationDefinition> Communications { get; } = new List<CommunicationDefinition>();
        public List<string> Warnings { get; } = new List<string>();
        public List<string> Questions { get; } = new List<string>();
        public List<string> Errors { get; } = new List<string>();
        public bool IsValid { get { return Errors.Count == 0 && (Nodes.Count > 0 || Cameras.Count > 0 || Communications.Count > 0); } }

        public string ToPreviewText()
        {
            var text = new StringBuilder(); text.AppendLine(string.IsNullOrWhiteSpace(Summary) ? "DeepSeek 已生成流程方案。" : Summary.Trim()); text.AppendLine();
            text.AppendLine("应用方式：" + (Operation == "append" ? "追加到当前流程" : "替换当前流程"));
            Append(text, "错误（必须修正后才能应用）：", Errors);
            Append(text, "需要工程师确认：", Questions);
            Append(text, "警告：", Warnings);
            if (Cameras.Count > 0) { text.AppendLine(); text.AppendLine("相机配置（按名称新增或更新）："); foreach (var x in Cameras) text.AppendLine(string.Format("  - {0} | {1} | 触发 {2}/{3} | 设备 {4}", x.Name, x.Vendor, x.TriggerMode, x.TriggerSource, Pending(x.DeviceId))); }
            if (Communications.Count > 0) { text.AppendLine(); text.AppendLine("通信配置（按名称新增或更新）："); foreach (var x in Communications) text.AppendLine(string.Format("  - {0} | {1} {2} | {3}:{4}", x.Name, x.Protocol, x.PlcModel, Pending(x.Host), x.Port)); }
            if (Nodes.Count > 0)
            {
                text.AppendLine(); text.AppendLine("流程节点：");
                for (var i = 0; i < Nodes.Count; i++) { var node = Nodes[i]; text.AppendLine(string.Format("  {0}. {1} [{2}]  超时={3}ms  错误={4}", i + 1, node.NodeName, node.NodeType, node.TimeoutMs, node.OnError)); foreach (var p in node.Parameters) text.AppendLine(string.Format("       {0} = {1}", p.Key, Pending(p.Value))); }
            }
            return text.ToString().TrimEnd();
        }
        private static string Pending(string value) { return string.IsNullOrWhiteSpace(value) ? "<待填写>" : value; }
        private static void Append(StringBuilder text, string title, IEnumerable<string> values)
        {
            var items = (values ?? Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray(); if (items.Length == 0) return;
            text.AppendLine(); text.AppendLine(title); foreach (var item in items) text.AppendLine("  - " + item.Trim());
        }
    }
}
