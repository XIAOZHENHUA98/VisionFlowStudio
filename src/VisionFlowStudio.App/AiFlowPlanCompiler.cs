using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using VisionFlowStudio.Communications;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.App
{
    public static class AiFlowPlanCompiler
    {
        private static readonly Regex DynamicWriteParameter = new Regex(@"^Write\d+\.(Enabled|Address|SourceKey|DataType|UseConstant|ConstantValue)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly HashSet<string> CommonNodeParameters = Set("RunWhenKey", "RunWhenMode", "RunWhenValue");
        private static readonly HashSet<string> CameraProperties = Set("Vendor", "DeviceId", "ExposureUs", "Gain", "TriggerMode", "TriggerSource", "PixelFormat", "FrameRate", "FrameRateEnabled", "UserSet", "LightControllerName", "LightChannels", "LightWarmupMs", "TurnLightOffAfterGrab", "Enabled");
        private static readonly HashSet<string> CommunicationProperties = Set("Protocol", "PlcModel", "Host", "Port", "Station", "Rack", "Slot", "SerialPort", "BaudRate", "DataBits", "Parity", "StopBits", "ConnectTimeoutMs", "ReceiveTimeoutMs", "HeartbeatIntervalMs", "ReconnectResultGraceMs", "TextEncoding", "FrameMode", "LengthPrefixBytes", "LengthByteOrder", "MaxFrameBytes", "PayloadFormat", "FieldSeparator", "SendTerminator", "ReceiveTerminator", "MessageTerminator", "Enabled");

        public static AiFlowPlanCompilation Compile(AiFlowPlan plan, IEnumerable<CameraDefinition> existingCameras, IEnumerable<CommunicationDefinition> existingCommunications, string stationName)
        {
            var result = new AiFlowPlanCompilation();
            if (plan == null) { result.Errors.Add("DeepSeek 没有返回流程方案。"); return result; }
            plan.Normalize(); result.Summary = plan.Summary; result.Operation = plan.Operation;
            result.Warnings.AddRange(plan.Warnings.Where(x => !string.IsNullOrWhiteSpace(x)));
            result.Questions.AddRange(plan.Questions.Where(x => !string.IsNullOrWhiteSpace(x)));
            CompileNodes(plan.Nodes, result);
            CompileCameras(plan.Cameras, existingCameras, stationName, result);
            CompileCommunications(plan.Communications, existingCommunications, result);
            if (result.Nodes.Count == 0 && result.Cameras.Count == 0 && result.Communications.Count == 0) result.Errors.Add("方案中没有可应用的节点或资源配置。");
            return result;
        }

        private static void CompileNodes(IEnumerable<AiFlowNodePlan> plans, AiFlowPlanCompilation result)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var index = 0;
            foreach (var plan in plans ?? Enumerable.Empty<AiFlowNodePlan>())
            {
                index++;
                if (plan == null) { result.Errors.Add("第 " + index + " 个节点为空。"); continue; }
                var definition = NodeCatalog.All.FirstOrDefault(x => string.Equals(x.NodeType, plan.NodeType, StringComparison.OrdinalIgnoreCase));
                if (definition == null) { result.Errors.Add("不支持的节点类型：" + plan.NodeType); continue; }
                var node = NodeCatalog.CreateConfig(definition.NodeType);
                node.NodeName = string.IsNullOrWhiteSpace(plan.NodeName) ? definition.DisplayName : plan.NodeName.Trim();
                if (!names.Add(node.NodeName)) { result.Errors.Add("节点名称重复：" + node.NodeName); continue; }
                node.Enabled = plan.Enabled;
                if (plan.TimeoutMs > 0) node.TimeoutMs = Math.Max(50, Math.Min(3600000, plan.TimeoutMs));
                node.OnError = string.Equals(plan.OnError, "Continue", StringComparison.OrdinalIgnoreCase) ? "Continue" : "StopFlow";
                var allowed = new HashSet<string>(definition.DefaultParameters.Select(x => x.Key), StringComparer.OrdinalIgnoreCase);
                var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var parameter in plan.Parameters ?? Enumerable.Empty<AiPropertyPlan>())
                {
                    if (parameter == null || string.IsNullOrWhiteSpace(parameter.Key)) continue;
                    if (!keys.Add(parameter.Key)) { result.Errors.Add(node.NodeName + " 参数重复：" + parameter.Key); continue; }
                    if (!AllowedNodeParameter(node.NodeType, parameter.Key, allowed)) { result.Errors.Add(node.NodeName + " 不支持参数 " + parameter.Key + "。"); continue; }
                    SetParameter(node, parameter.Key, parameter.Value ?? string.Empty);
                }
                ValidateNode(node, result); result.Nodes.Add(node);
            }
        }

        private static bool AllowedNodeParameter(string nodeType, string key, ISet<string> allowed)
        {
            if (allowed.Contains(key) || CommonNodeParameters.Contains(key)) return true;
            if (nodeType.Equals("CommunicationWriteNode", StringComparison.OrdinalIgnoreCase) && (key.Equals("WriteCount", StringComparison.OrdinalIgnoreCase) || DynamicWriteParameter.IsMatch(key))) return true;
            return nodeType.Equals("HalconProcedureNode", StringComparison.OrdinalIgnoreCase) && key.StartsWith("Input.", StringComparison.OrdinalIgnoreCase) && key.Length > 6;
        }

        private static void ValidateNode(FlowNodeConfig node, AiFlowPlanCompilation result)
        {
            if (node.NodeType.Equals("CommunicationWriteNode", StringComparison.OrdinalIgnoreCase))
            {
                var count = ParseInt(GetParameter(node, "WriteCount"), 0);
                if (count > 100) result.Errors.Add(node.NodeName + " 的 WriteCount 超过 100。");
                if (count > 0)
                {
                    for (var i = 0; i < Math.Min(100, count); i++)
                    {
                        var prefix = "Write" + i + ".";
                        if (string.IsNullOrWhiteSpace(GetParameter(node, prefix + "Address"))) result.Warnings.Add(node.NodeName + " 的第 " + (i + 1) + " 个写入地址待填写。");
                        var type = GetParameter(node, prefix + "DataType");
                        if (!CommunicationRegistry.DataTypes.Contains(type, StringComparer.OrdinalIgnoreCase)) result.Errors.Add(node.NodeName + " 使用了不支持的数据类型：" + type);
                    }
                }
                else if (string.IsNullOrWhiteSpace(GetParameter(node, "Address"))) result.Warnings.Add(node.NodeName + " 的写入地址待填写。");
            }
            if (node.NodeType.Equals("CameraGrabNode", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(GetParameter(node, "CameraName"))) result.Warnings.Add(node.NodeName + " 尚未指定 CameraName。");
            var programKey = node.NodeType.Equals("VisionMasterProcedureNode", StringComparison.OrdinalIgnoreCase) ? "SolutionPath" : node.NodeType.Equals("VisionProToolBlockNode", StringComparison.OrdinalIgnoreCase) ? "ToolBlockPath" : node.NodeType.Equals("HalconProcedureNode", StringComparison.OrdinalIgnoreCase) ? "ProcedurePath" : string.Empty;
            if (!string.IsNullOrEmpty(programKey) && string.IsNullOrWhiteSpace(GetParameter(node, programKey))) result.Warnings.Add(node.NodeName + " 的视觉工程路径待填写。");
        }

        private static void CompileCameras(IEnumerable<AiResourcePlan> plans, IEnumerable<CameraDefinition> existing, string stationName, AiFlowPlanCompilation result)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var plan in plans ?? Enumerable.Empty<AiResourcePlan>())
            {
                if (plan == null || string.IsNullOrWhiteSpace(plan.Name)) { result.Errors.Add("相机配置名称不能为空。"); continue; }
                if (!names.Add(plan.Name)) { result.Errors.Add("相机配置名称重复：" + plan.Name); continue; }
                var source = (existing ?? Enumerable.Empty<CameraDefinition>()).FirstOrDefault(x => string.Equals(x.Name, plan.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase));
                var camera = source == null ? new CameraDefinition() : Clone(source);
                camera.Name = plan.Name; camera.StationName = string.IsNullOrWhiteSpace(stationName) ? "Station_01" : stationName; camera.RecipeName = string.Empty;
                ApplyProperties(camera, plan.Properties, CameraProperties, "相机 " + plan.Name, result);
                if (source != null && string.IsNullOrWhiteSpace(camera.DeviceId) && !string.IsNullOrWhiteSpace(source.DeviceId)) camera.DeviceId = source.DeviceId;
                if (string.IsNullOrWhiteSpace(camera.DeviceId)) result.Warnings.Add("相机 " + camera.Name + " 的设备序列号待填写。");
                result.Cameras.Add(camera);
            }
        }

        private static void CompileCommunications(IEnumerable<AiResourcePlan> plans, IEnumerable<CommunicationDefinition> existing, AiFlowPlanCompilation result)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var plan in plans ?? Enumerable.Empty<AiResourcePlan>())
            {
                if (plan == null || string.IsNullOrWhiteSpace(plan.Name)) { result.Errors.Add("通信配置名称不能为空。"); continue; }
                if (!names.Add(plan.Name)) { result.Errors.Add("通信配置名称重复：" + plan.Name); continue; }
                var source = (existing ?? Enumerable.Empty<CommunicationDefinition>()).FirstOrDefault(x => string.Equals(x.Name, plan.Name, StringComparison.OrdinalIgnoreCase));
                var communication = source == null ? new CommunicationDefinition { Host = string.Empty } : Clone(source); communication.Name = plan.Name;
                ApplyProperties(communication, plan.Properties, CommunicationProperties, "通信 " + plan.Name, result);
                if (source != null && string.IsNullOrWhiteSpace(communication.Host) && !string.IsNullOrWhiteSpace(source.Host)) communication.Host = source.Host;
                if (source != null && string.IsNullOrWhiteSpace(communication.SerialPort) && !string.IsNullOrWhiteSpace(source.SerialPort)) communication.SerialPort = source.SerialPort;
                if (!CommunicationRegistry.Protocols.Contains(communication.Protocol, StringComparer.OrdinalIgnoreCase)) result.Errors.Add("通信 " + plan.Name + " 使用了不支持的协议：" + communication.Protocol);
                result.Communications.Add(communication);
            }
        }

        private static void ApplyProperties<T>(T target, IEnumerable<AiPropertyPlan> properties, ISet<string> allowed, string owner, AiFlowPlanCompilation result)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in properties ?? Enumerable.Empty<AiPropertyPlan>())
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Key)) continue;
                if (!seen.Add(item.Key)) { result.Errors.Add(owner + " 属性重复：" + item.Key); continue; }
                if (!allowed.Contains(item.Key)) { result.Errors.Add(owner + " 不支持属性 " + item.Key + "。"); continue; }
                var property = typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public).FirstOrDefault(x => x.CanWrite && string.Equals(x.Name, item.Key, StringComparison.OrdinalIgnoreCase));
                if (property == null) { result.Errors.Add(owner + " 不存在属性 " + item.Key + "。"); continue; }
                try { property.SetValue(target, ConvertText(item.Value, property.PropertyType), null); }
                catch (Exception ex) { result.Errors.Add(owner + " 的 " + item.Key + " 值无效：" + ex.GetBaseException().Message); }
            }
        }

        private static object ConvertText(string value, Type type)
        {
            var text = value ?? string.Empty; if (type == typeof(string)) return text;
            if (type == typeof(bool)) { bool parsed; if (bool.TryParse(text, out parsed)) return parsed; if (text == "1") return true; if (text == "0") return false; throw new FormatException("应为 True 或 False"); }
            if (type == typeof(int)) return int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
            if (type == typeof(double)) return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            return Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
        }

        private static T Clone<T>(T source) where T : new()
        {
            var clone = new T(); foreach (var p in typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(x => x.CanRead && x.CanWrite)) p.SetValue(clone, p.GetValue(source, null), null); return clone;
        }
        private static void SetParameter(FlowNodeConfig node, string key, string value) { var item = node.Parameters.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)); if (item == null) node.Parameters.Add(new NodeParameter { Key = key, Value = value }); else item.Value = value; }
        private static string GetParameter(FlowNodeConfig node, string key) { var item = node.Parameters.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)); return item == null ? string.Empty : item.Value ?? string.Empty; }
        private static int ParseInt(string value, int fallback) { int parsed; return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) ? parsed : fallback; }
        private static HashSet<string> Set(params string[] values) { return new HashSet<string>(values, StringComparer.OrdinalIgnoreCase); }
    }
}
