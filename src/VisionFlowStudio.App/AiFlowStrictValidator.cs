using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using VisionFlowStudio.Communications;
using VisionFlowStudio.Core;
using VisionFlowStudio.Scripting;

namespace VisionFlowStudio.App
{
    /// <summary>Performs run-readiness validation that a language model cannot be trusted to perform itself.</summary>
    public static class AiFlowStrictValidator
    {
        private static readonly Regex SetOutputCall = new Regex("\\bSetOutput\\s*\\(\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);
        private static readonly Regex NodeOutputCall = new Regex("\\bGetNodeOutput\\s*<[^>]+>\\s*\\(\\s*\"([^\"]+)\"\\s*,\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);
        private static readonly Regex ContextReadCall = new Regex("(?:Context\\s*\\.\\s*GetValue|\\bGet(?:\\s*<[^>]+>)?)\\s*\\(\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);

        public static void ValidateAndComplete(MainViewModel vm, AiFlowPlanCompilation compilation)
        {
            if (vm == null) throw new ArgumentNullException(nameof(vm));
            if (compilation == null) throw new ArgumentNullException(nameof(compilation));
            var cameras = MergeByName(vm.Cameras, compilation.Cameras, x => x.Name);
            var communications = MergeByName(vm.Communications, compilation.Communications, x => x.Name);
            var initialSources = string.Equals(compilation.Operation, "append", StringComparison.OrdinalIgnoreCase) ? vm.AvailableDataSources.ToArray() : new string[0];
            ValidateNodes(vm, compilation.Nodes, cameras, communications, vm.StationName, true, initialSources, compilation.Errors);
            foreach (var node in compilation.Nodes.Where(x => x != null && x.NodeType == "HalconProcedureNode" && !string.IsNullOrWhiteSpace(Get(x, "ProcedurePath"))))
                compilation.Warnings.RemoveAll(x => string.Equals(x, node.NodeName + " 的视觉工程路径待填写。", StringComparison.OrdinalIgnoreCase));
        }

        public static IReadOnlyList<string> ValidateRuntime(MainViewModel vm, IEnumerable<FlowNodeConfig> nodes, string stationName)
        {
            if (vm == null) throw new ArgumentNullException(nameof(vm));
            var errors = new List<string>();
            ValidateNodes(vm, nodes == null ? new List<FlowNodeConfig>() : nodes.ToList(), vm.Cameras.ToList(), vm.Communications.ToList(), stationName, false, new string[0], errors);
            return errors;
        }

        private static void ValidateNodes(MainViewModel vm, IList<FlowNodeConfig> nodes, IList<CameraDefinition> cameras, IList<CommunicationDefinition> communications, string stationName, bool autoComplete, IEnumerable<string> initialSources, IList<string> errors)
        {
            var sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CameraImage", "CameraImagePath", "CameraFrame", "ImagePath", "CommunicationTrigger.Raw", "CommunicationTrigger.ConnectionId" };
            foreach (var source in initialSources ?? Enumerable.Empty<string>()) if (!string.IsNullOrWhiteSpace(source)) sources.Add(source.Trim());
            foreach (var node in nodes.Where(x => x != null))
            {
                if (!autoComplete && !node.Enabled) continue;
                if (string.IsNullOrWhiteSpace(node.NodeName)) { Add(errors, "存在名称为空的节点。"); continue; }
                var outputs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (string.Equals(node.NodeType, "CSharpScriptNode", StringComparison.OrdinalIgnoreCase)) ValidateScript(vm, node, sources, outputs, autoComplete, errors);
                else if (string.Equals(node.NodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase)) ValidateHalcon(vm, node, outputs, autoComplete, errors);
                else if (string.Equals(node.NodeType, "VisionMasterProcedureNode", StringComparison.OrdinalIgnoreCase)) ValidateProgramFile(vm, node, "SolutionPath", "VisionMaster Solution", errors);
                else if (string.Equals(node.NodeType, "VisionProToolBlockNode", StringComparison.OrdinalIgnoreCase)) ValidateProgramFile(vm, node, "ToolBlockPath", "VisionPro VPP", errors);
                else if (MainViewModel.IsYoloNodeType(node.NodeType)) ValidateProgramFile(vm, node, "ModelPath", "YOLO 模型", errors);
                else if (string.Equals(node.NodeType, "CameraGrabNode", StringComparison.OrdinalIgnoreCase)) ValidateCamera(node, cameras, stationName, outputs, errors);
                else if (string.Equals(node.NodeType, "CommunicationWriteNode", StringComparison.OrdinalIgnoreCase)) ValidateCommunication(node, communications, sources, errors);
                else if (string.Equals(node.NodeType, "SetValueNode", StringComparison.OrdinalIgnoreCase)) outputs.Add(Get(node, "Key"));
                else if (string.Equals(node.NodeType, "SaveImageNode", StringComparison.OrdinalIgnoreCase)) { outputs.Add("SavedImagePath"); outputs.Add("ImagePath"); outputs.Add("ImageSource"); }
                ValidateGenericSources(node, sources, errors);
                foreach (var output in outputs.Where(x => !string.IsNullOrWhiteSpace(x))) { sources.Add(output); sources.Add(node.NodeName + "." + output); }
                sources.Add(node.NodeName + ".Status"); sources.Add(node.NodeName + ".Message"); sources.Add(node.NodeName + ".CostMs");
            }
        }

        private static void ValidateScript(MainViewModel vm, FlowNodeConfig node, ISet<string> sources, ISet<string> outputs, bool autoComplete, IList<string> errors)
        {
            if (autoComplete) { NormalizeList(node, "OutputNames"); NormalizeList(node, "References"); NormalizeList(node, "Imports"); }
            var declared = CSharpScriptEngine.ParseList(Get(node, "OutputNames")); foreach (var output in declared) outputs.Add(output);
            if (declared.Count == 0) Add(errors, node.NodeName + " 没有声明任何脚本输出，OutputNames 必须使用分号分隔。");
            var config = new ScriptNodeConfig { Code = Get(node, "Code"), ScriptFile = Get(node, "ScriptFile"), References = CSharpScriptEngine.ParseList(Get(node, "References")), Imports = CSharpScriptEngine.ParseList(Get(node, "Imports")), DeclaredOutputs = declared };
            if (string.IsNullOrWhiteSpace(config.Code) && string.IsNullOrWhiteSpace(config.ScriptFile)) Add(errors, node.NodeName + " 的 C# Code 和 ScriptFile 都为空。");
            else
            {
                var compile = vm.CompileScript(new FlowNodeViewModel(node), config);
                foreach (var diagnostic in compile.Diagnostics.Where(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase))) Add(errors, node.NodeName + " C# 编译失败：" + diagnostic.Message);
            }
            var code = config.Code ?? string.Empty;
            if (code.IndexOf("Context.SetValue", StringComparison.Ordinal) >= 0) Add(errors, node.NodeName + " 使用了不存在的 Context.SetValue；节点输出必须使用 SetOutput(name, value)。");
            foreach (Match match in SetOutputCall.Matches(code)) if (!declared.Contains(match.Groups[1].Value, StringComparer.OrdinalIgnoreCase)) Add(errors, node.NodeName + " 调用了 SetOutput(\"" + match.Groups[1].Value + "\")，但 OutputNames 未声明该输出。");
            foreach (Match match in NodeOutputCall.Matches(code)) { var source = match.Groups[1].Value + "." + match.Groups[2].Value; if (!sources.Contains(source)) Add(errors, node.NodeName + " 引用了不存在或尚未产生的节点输出：" + source); }
            foreach (Match match in ContextReadCall.Matches(code)) { var source = match.Groups[1].Value; if (!sources.Contains(source)) Add(errors, node.NodeName + " 读取了不存在或尚未产生的数据源：" + source); }
        }

        private static void ValidateHalcon(MainViewModel vm, FlowNodeConfig node, ISet<string> outputs, bool autoComplete, IList<string> errors)
        {
            var configured = Get(node, "ProcedurePath");
            if (autoComplete && string.IsNullOrWhiteSpace(configured) && !string.IsNullOrWhiteSpace(vm.HalconProcedurePath)) { configured = vm.HalconProcedurePath; Set(node, "ProcedurePath", configured); }
            if (string.IsNullOrWhiteSpace(configured)) { Add(errors, node.NodeName + " 的 ProcedurePath 为空。请先生成或选择 HDVP，禁止应用不可运行的 HALCON 节点。"); return; }
            string path; try { path = vm.ResolveVisionProgramPath(configured); } catch (Exception ex) { Add(errors, node.NodeName + " 的 HDVP 路径无效：" + ex.Message); return; }
            if (!File.Exists(path)) { Add(errors, node.NodeName + " 的 HDVP 文件不存在：" + path); return; }
            if (!string.Equals(Path.GetExtension(path), ".hdvp", StringComparison.OrdinalIgnoreCase)) { Add(errors, node.NodeName + " 的 ProcedurePath 不是 .hdvp 文件：" + path); return; }
            try
            {
                var document = XDocument.Load(path); var procedure = document.Descendants("procedure").FirstOrDefault(); var contract = procedure == null ? null : procedure.Element("interface");
                if (procedure == null || contract == null) { Add(errors, node.NodeName + " 的 HDVP 缺少 procedure/interface。"); return; }
                if (!string.Equals((string)procedure.Attribute("name"), Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase)) Add(errors, node.NodeName + " 的 HDVP 文件名必须与 procedure 名称一致。");
                var iconicInputs = Names(contract, "io"); var controlInputs = Names(contract, "ic"); var controlOutputs = Names(contract, "oc");
                var imageInput = Get(node, "ImageInputName"); if (!iconicInputs.Contains(imageInput, StringComparer.OrdinalIgnoreCase) && autoComplete && iconicInputs.Count == 1) { imageInput = iconicInputs[0]; Set(node, "ImageInputName", imageInput); }
                if (!iconicInputs.Contains(imageInput, StringComparer.OrdinalIgnoreCase)) Add(errors, node.NodeName + " 的 ImageInputName 与 HDVP 图像输入不匹配：" + imageInput);
                var okOutput = Get(node, "OkOutputName"); if (!controlOutputs.Contains(okOutput, StringComparer.OrdinalIgnoreCase) && autoComplete && controlOutputs.Contains("IsOK", StringComparer.OrdinalIgnoreCase)) { okOutput = "IsOK"; Set(node, "OkOutputName", okOutput); }
                if (!controlOutputs.Contains(okOutput, StringComparer.OrdinalIgnoreCase)) Add(errors, node.NodeName + " 的 OkOutputName 与 HDVP 控制输出不匹配：" + okOutput);
                FlowNodeViewModel currentNode = null;
                if (autoComplete)
                    currentNode = vm.FlowSteps.FirstOrDefault(x => x.NodeType == "HalconProcedureNode" && SameProgramPath(vm, x.Get("ProcedurePath", string.Empty), path));
                foreach (var input in controlInputs.Where(x => !string.Equals(x, "ResourceDirectory", StringComparison.OrdinalIgnoreCase)))
                {
                    if (!Has(node, "Input." + input) && currentNode != null && currentNode.Parameters.Any(x => string.Equals(x.Key, "Input." + input, StringComparison.OrdinalIgnoreCase))) Set(node, "Input." + input, currentNode.Get("Input." + input, string.Empty));
                    if (!Has(node, "Input." + input)) Add(errors, node.NodeName + " 缺少 HDVP 控制输入参数：Input." + input);
                }
                foreach (var parameter in node.Parameters.Where(x => x.Key != null && x.Key.StartsWith("Input.", StringComparison.OrdinalIgnoreCase))) if (!controlInputs.Contains(parameter.Key.Substring(6), StringComparer.OrdinalIgnoreCase)) Add(errors, node.NodeName + " 包含 HDVP 接口中不存在的参数：" + parameter.Key);
                var definitions = vm.HalconAdapter.GetOutputs(new HalconRunConfig { ProcedurePath = path }); foreach (var output in definitions.Where(x => x != null && !string.IsNullOrWhiteSpace(x.Name))) outputs.Add(output.Name);
                outputs.Add("HalconOK"); outputs.Add("Procedure"); Set(node, "DiscoveredOutputs", string.Join(";", definitions.Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase)));
                var validator = vm.HalconAdapter as IHalconProcedureValidator; if (validator == null) Add(errors, node.NodeName + " 无法执行 HDevEngine 加载校验。"); else { var validation = validator.ValidateProcedure(path); if (!validation.IsValid) Add(errors, node.NodeName + " 的 HDVP 加载失败：" + validation.Message); }
            }
            catch (Exception ex) { Add(errors, node.NodeName + " 的 HDVP 校验失败：" + ex.GetBaseException().Message); }
        }

        private static void ValidateProgramFile(MainViewModel vm, FlowNodeConfig node, string key, string label, IList<string> errors)
        {
            var configured = Get(node, key); if (string.IsNullOrWhiteSpace(configured)) { Add(errors, node.NodeName + " 的 " + key + " 为空，不能运行。"); return; }
            try { var path = vm.ResolveVisionProgramPath(configured); if (!File.Exists(path)) Add(errors, node.NodeName + " 的 " + label + " 不存在：" + path); } catch (Exception ex) { Add(errors, node.NodeName + " 的 " + label + " 路径无效：" + ex.Message); }
        }

        private static void ValidateCamera(FlowNodeConfig node, IEnumerable<CameraDefinition> cameras, string stationName, ISet<string> outputs, IList<string> errors)
        {
            var name = Get(node, "CameraName"); var camera = cameras.FirstOrDefault(x => x != null && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase) && string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrWhiteSpace(name)) Add(errors, node.NodeName + " 的 CameraName 为空。"); else if (camera == null) Add(errors, node.NodeName + " 引用的工站相机不存在：" + name); else if (string.IsNullOrWhiteSpace(camera.DeviceId)) Add(errors, node.NodeName + " 引用的相机 " + name + " 尚未配置 DeviceId。");
            foreach (var output in new[] { "ImagePath", Get(node, "OutputPathKey", "CameraImagePath"), Get(node, "OutputImageKey", "CameraImage"), "ExposureTime", "ExposureTimeUtc" }) outputs.Add(output);
        }

        private static void ValidateCommunication(FlowNodeConfig node, IEnumerable<CommunicationDefinition> communications, ISet<string> sources, IList<string> errors)
        {
            var channelName = Get(node, "Channel"); var channel = communications.FirstOrDefault(x => x != null && string.Equals(x.Name, channelName, StringComparison.OrdinalIgnoreCase));
            if (channel == null) Add(errors, node.NodeName + " 引用的通信通道不存在：" + channelName);
            else { if (!CommunicationRegistry.Protocols.Contains(channel.Protocol, StringComparer.OrdinalIgnoreCase)) Add(errors, node.NodeName + " 的通信协议无效：" + channel.Protocol); if (!string.Equals(channel.Protocol, "Modbus RTU", StringComparison.OrdinalIgnoreCase) && !string.Equals(channel.Protocol, "TCP/IP Server", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(channel.Host)) Add(errors, "通信通道 " + channel.Name + " 尚未配置 Host/IP。"); if (string.Equals(channel.Protocol, "Modbus RTU", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(channel.SerialPort)) Add(errors, "通信通道 " + channel.Name + " 尚未配置串口。"); }
            var count = ParseInt(Get(node, "WriteCount"), 0); if (count <= 0) ValidateWrite(node.NodeName, Get(node, "Address"), Get(node, "SourceKey"), false, string.Empty, sources, errors); else for (var index = 0; index < count; index++) if (ParseBool(Get(node, "Write" + index + ".Enabled", "True"), true)) ValidateWrite(node.NodeName + " 第 " + (index + 1) + " 项", Get(node, "Write" + index + ".Address"), Get(node, "Write" + index + ".SourceKey"), ParseBool(Get(node, "Write" + index + ".UseConstant", "False"), false), Get(node, "Write" + index + ".ConstantValue"), sources, errors);
        }

        private static void ValidateWrite(string owner, string address, string source, bool useConstant, string constant, ISet<string> sources, IList<string> errors)
        {
            if (string.IsNullOrWhiteSpace(address)) Add(errors, owner + " 的写入地址为空。"); if (useConstant) { if (constant == null) Add(errors, owner + " 的常量值无效。"); } else if (string.IsNullOrWhiteSpace(source)) Add(errors, owner + " 的 SourceKey 为空。"); else if (!sources.Contains(source)) Add(errors, owner + " 引用了不存在或尚未产生的数据源：" + source);
        }

        private static void ValidateGenericSources(FlowNodeConfig node, ISet<string> sources, IList<string> errors)
        {
            foreach (var key in new[] { "RunWhenKey", "InputKey" }) { var source = Get(node, key); if (!string.IsNullOrWhiteSpace(source) && !sources.Contains(source)) Add(errors, node.NodeName + " 的 " + key + " 引用了不存在或尚未产生的数据源：" + source); }
            if (node.NodeType == "HalconProcedureNode" || node.NodeType == "VisionMasterProcedureNode" || node.NodeType == "VisionProToolBlockNode" || MainViewModel.IsYoloNodeType(node.NodeType)) { var source = Get(node, "ImageSourceKey"); if (!string.IsNullOrWhiteSpace(source) && !sources.Contains(source)) Add(errors, node.NodeName + " 的 ImageSourceKey 引用了不存在或尚未产生的数据源：" + source); }
        }

        private static IList<T> MergeByName<T>(IEnumerable<T> existing, IEnumerable<T> replacements, Func<T, string> name) where T : class { var result = (existing ?? Enumerable.Empty<T>()).Where(x => x != null).ToList(); foreach (var replacement in replacements ?? Enumerable.Empty<T>()) { var index = result.FindIndex(x => string.Equals(name(x), name(replacement), StringComparison.OrdinalIgnoreCase)); if (index >= 0) result[index] = replacement; else result.Add(replacement); } return result; }
        private static bool SameProgramPath(MainViewModel vm, string configured, string fullPath) { if (string.IsNullOrWhiteSpace(configured)) return false; try { return string.Equals(vm.ResolveVisionProgramPath(configured), fullPath, StringComparison.OrdinalIgnoreCase); } catch { return false; } }
        private static List<string> Names(XElement contract, string group) { var element = contract.Element(group); return element == null ? new List<string>() : element.Elements("par").Select(x => (string)x.Attribute("name") ?? string.Empty).Where(x => x.Length > 0).ToList(); }
        private static void NormalizeList(FlowNodeConfig node, string key) { var value = Get(node, key).Replace(',', ';').Replace('，', ';'); Set(node, key, string.Join(";", CSharpScriptEngine.ParseList(value))); }
        private static string Get(FlowNodeConfig node, string key, string fallback = "") { var value = node.Parameters.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)); return value == null ? fallback : value.Value ?? string.Empty; }
        private static bool Has(FlowNodeConfig node, string key) { return node.Parameters.Any(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)); }
        private static void Set(FlowNodeConfig node, string key, string value) { var item = node.Parameters.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)); if (item == null) node.Parameters.Add(new NodeParameter { Key = key, Value = value ?? string.Empty }); else item.Value = value ?? string.Empty; }
        private static int ParseInt(string value, int fallback) { int parsed; return int.TryParse(value, out parsed) ? parsed : fallback; }
        private static bool ParseBool(string value, bool fallback) { bool parsed; return bool.TryParse(value, out parsed) ? parsed : fallback; }
        private static void Add(IList<string> errors, string error) { if (!string.IsNullOrWhiteSpace(error) && !errors.Contains(error, StringComparer.OrdinalIgnoreCase)) errors.Add(error); }
    }
}
