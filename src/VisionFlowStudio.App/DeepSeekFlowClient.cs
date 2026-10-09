using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VisionFlowStudio.Communications;

namespace VisionFlowStudio.App
{
    public sealed class AiProviderDefinition
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string DefaultBaseUrl { get; set; }
        public string DefaultModel { get; set; }
        public string[] SuggestedModels { get; set; }

        public override string ToString() { return DisplayName ?? Id ?? string.Empty; }
    }

    public static class AiProviderCatalog
    {
        public const string DeepSeek = "DeepSeek";
        public const string Kimi = "Kimi";
        public const string Qwen = "Qwen";

        private static readonly AiProviderDefinition[] Items =
        {
            new AiProviderDefinition
            {
                Id = DeepSeek, DisplayName = "DeepSeek", DefaultBaseUrl = "https://api.deepseek.com", DefaultModel = "deepseek-v4-pro",
                SuggestedModels = new[] { "deepseek-v4-pro", "deepseek-flash", "deepseek-chat", "deepseek-reasoner" }
            },
            new AiProviderDefinition
            {
                Id = Kimi, DisplayName = "Kimi（月之暗面）", DefaultBaseUrl = "https://api.moonshot.cn/v1", DefaultModel = "kimi-k2.6",
                SuggestedModels = new[] { "kimi-k3", "kimi-k2.7-code", "kimi-k2.6", "kimi-k2.5" }
            },
            new AiProviderDefinition
            {
                Id = Qwen, DisplayName = "千问（阿里云百炼）", DefaultBaseUrl = "https://dashscope.aliyuncs.com/compatible-mode/v1", DefaultModel = "qwen3.8-max",
                SuggestedModels = new[] { "qwen3.8-max", "qwen3-coder-plus", "qwen3-coder-next", "qwen-plus" }
            }
        };

        public static IList<AiProviderDefinition> All { get { return Items; } }

        public static AiProviderDefinition Get(string id)
        {
            return Items.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Items[0];
        }

        public static string NormalizeId(string id) { return Get(id).Id; }

        public static bool SupportsJsonObject(string providerId, string model)
        {
            return !string.Equals(NormalizeId(providerId), Qwen, StringComparison.OrdinalIgnoreCase) ||
                   !string.Equals((model ?? string.Empty).Trim(), "qwen3-coder-next", StringComparison.OrdinalIgnoreCase);
        }

        public static string BuildChatCompletionsEndpoint(string baseUrl, string providerId)
        {
            var provider = Get(providerId);
            var root = string.IsNullOrWhiteSpace(baseUrl) ? provider.DefaultBaseUrl : baseUrl.Trim();
            if (!Uri.IsWellFormedUriString(root, UriKind.Absolute)) throw new InvalidOperationException(provider.DisplayName + " API 地址无效。");
            root = root.TrimEnd('/');
            return root.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase) ? root : root + "/chat/completions";
        }
    }

    public sealed class AiFlowClient
    {
        private static readonly HttpClient Client = CreateClient();

        public async Task<AiFlowPlan> GenerateAsync(string providerId, string baseUrl, string apiKey, string model, string systemPrompt, string userPrompt, CancellationToken token)
        {
            var content = await CompleteJsonAsync(providerId, baseUrl, apiKey, model, systemPrompt, userPrompt, token).ConfigureAwait(false);
            var plan = Deserialize<AiFlowPlan>(content);
            if (plan == null) throw new InvalidOperationException("无法解析 " + AiProviderCatalog.Get(providerId).DisplayName + " 返回的流程 JSON。");
            plan.Normalize(); return plan;
        }

        public async Task<AiHalconProcedurePlan> GenerateHalconAsync(string providerId, string baseUrl, string apiKey, string model, string systemPrompt, string userPrompt, CancellationToken token)
        {
            var content = await CompleteJsonAsync(providerId, baseUrl, apiKey, model, systemPrompt, userPrompt, token).ConfigureAwait(false);
            var plan = Deserialize<AiHalconProcedurePlan>(content);
            if (plan == null) throw new InvalidOperationException("无法解析 " + AiProviderCatalog.Get(providerId).DisplayName + " 返回的 HALCON Procedure JSON。");
            plan.Normalize(); return plan;
        }

        private static async Task<string> CompleteJsonAsync(string providerId, string baseUrl, string apiKey, string model, string systemPrompt, string userPrompt, CancellationToken token)
        {
            var provider = AiProviderCatalog.Get(providerId);
            if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("请输入 " + provider.DisplayName + " API Key。");
            if (string.IsNullOrWhiteSpace(userPrompt)) throw new InvalidOperationException("请输入需要生成的需求。");
            var body = new ChatRequest
            {
                Model = string.IsNullOrWhiteSpace(model) ? provider.DefaultModel : model.Trim(), Temperature = 0.1, MaxTokens = 8000, Stream = false,
                ResponseFormat = AiProviderCatalog.SupportsJsonObject(provider.Id, string.IsNullOrWhiteSpace(model) ? provider.DefaultModel : model) ? new ResponseFormat { Type = "json_object" } : null,
                Messages = new List<ChatMessage> { new ChatMessage { Role = "system", Content = systemPrompt ?? string.Empty }, new ChatMessage { Role = "user", Content = userPrompt.Trim() } }
            };
            using (var request = new HttpRequestMessage(HttpMethod.Post, AiProviderCatalog.BuildChatCompletionsEndpoint(baseUrl, provider.Id)))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                request.Content = new StringContent(Serialize(body), Encoding.UTF8, "application/json");
                using (var response = await Client.SendAsync(request, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false))
                {
                    var responseText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode) throw new InvalidOperationException(provider.DisplayName + " API 请求失败（" + (int)response.StatusCode + "）：" + ErrorText(responseText));
                    var envelope = Deserialize<ChatResponse>(responseText);
                    var content = envelope == null || envelope.Choices == null ? null : envelope.Choices.Select(x => x == null || x.Message == null ? null : x.Message.Content).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
                    if (string.IsNullOrWhiteSpace(content)) throw new InvalidOperationException(provider.DisplayName + " API 未返回内容，请重试或检查模型名称。");
                    return JsonObject(content, provider.DisplayName);
                }
            }
        }

        private static HttpClient CreateClient() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; return new HttpClient { Timeout = TimeSpan.FromSeconds(120) }; }
        private static string JsonObject(string content, string providerName)
        {
            var value = (content ?? string.Empty).Trim(); var firstBreak = value.IndexOf('\n'); var lastFence = value.LastIndexOf("```", StringComparison.Ordinal);
            if (value.StartsWith("```", StringComparison.Ordinal) && firstBreak >= 0 && lastFence > firstBreak) value = value.Substring(firstBreak + 1, lastFence - firstBreak - 1).Trim();
            var start = value.IndexOf('{'); var end = value.LastIndexOf('}');
            if (start < 0 || end <= start) throw new InvalidOperationException(providerName + " 返回内容不是有效 JSON 对象。");
            return value.Substring(start, end - start + 1);
        }
        private static string ErrorText(string json)
        {
            try { var value = Deserialize<ErrorEnvelope>(json); if (value != null && value.Error != null && !string.IsNullOrWhiteSpace(value.Error.Message)) return value.Error.Message; } catch { }
            var compact = (json ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim(); return compact.Length > 500 ? compact.Substring(0, 500) : compact;
        }
        private static string Serialize<T>(T value) { var serializer = Serializer(typeof(T)); using (var stream = new MemoryStream()) { serializer.WriteObject(stream, value); return Encoding.UTF8.GetString(stream.ToArray()); } }
        private static T Deserialize<T>(string json) where T : class { var serializer = Serializer(typeof(T)); using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json ?? string.Empty))) return serializer.ReadObject(stream) as T; }
        private static DataContractJsonSerializer Serializer(Type type) { return new DataContractJsonSerializer(type, new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }); }

        [DataContract] private sealed class ChatRequest
        {
            [DataMember(Name = "model")] public string Model { get; set; }
            [DataMember(Name = "messages")] public List<ChatMessage> Messages { get; set; }
            [DataMember(Name = "response_format", EmitDefaultValue = false)] public ResponseFormat ResponseFormat { get; set; }
            [DataMember(Name = "temperature")] public double Temperature { get; set; }
            [DataMember(Name = "max_tokens")] public int MaxTokens { get; set; }
            [DataMember(Name = "stream")] public bool Stream { get; set; }
        }
        [DataContract] private sealed class ChatMessage { [DataMember(Name = "role")] public string Role { get; set; } [DataMember(Name = "content")] public string Content { get; set; } }
        [DataContract] private sealed class ResponseFormat { [DataMember(Name = "type")] public string Type { get; set; } }
        [DataContract] private sealed class ChatResponse { [DataMember(Name = "choices")] public List<Choice> Choices { get; set; } }
        [DataContract] private sealed class Choice { [DataMember(Name = "message")] public ResponseMessage Message { get; set; } }
        [DataContract] private sealed class ResponseMessage { [DataMember(Name = "content")] public string Content { get; set; } }
        [DataContract] private sealed class ErrorEnvelope { [DataMember(Name = "error")] public ApiError Error { get; set; } }
        [DataContract] private sealed class ApiError { [DataMember(Name = "message")] public string Message { get; set; } }
    }

    // 保留旧类型，避免已有插件或二次开发代码因升级而中断。
    public sealed class DeepSeekFlowClient
    {
        private readonly AiFlowClient _inner = new AiFlowClient();

        public Task<AiFlowPlan> GenerateAsync(string baseUrl, string apiKey, string model, string systemPrompt, string userPrompt, CancellationToken token)
        {
            return _inner.GenerateAsync(AiProviderCatalog.DeepSeek, baseUrl, apiKey, model, systemPrompt, userPrompt, token);
        }

        public Task<AiHalconProcedurePlan> GenerateHalconAsync(string baseUrl, string apiKey, string model, string systemPrompt, string userPrompt, CancellationToken token)
        {
            return _inner.GenerateHalconAsync(AiProviderCatalog.DeepSeek, baseUrl, apiKey, model, systemPrompt, userPrompt, token);
        }
    }

    public static class AiFlowPromptBuilder
    {
        public static string Build(MainViewModel vm)
        {
            var text = new StringBuilder();
            text.AppendLine("你是 VisionFlow Studio 流程规划器。只输出一个合法 JSON 对象，不要 Markdown 或解释。只能使用下列节点类型和参数；所有 value 必须是字符串。");
            text.AppendLine("operation 只能是 replace 或 append。完整搭建/重建用 replace；明确要求追加时用 append。相机和通信按 name 新增或更新，不删除未提及资源。");
            text.AppendLine("不能确定的现场参数填空字符串，并写入 questions；禁止猜测 PLC 地址、设备号、IP 和文件路径。任何启用节点的运行必需参数为空都会被拒绝应用。视觉输出只能使用下方当前可用数据源中列出的精确名称，或本方案前序节点明确声明的输出。");
            text.AppendLine("通信多写入必须使用 WriteCount 及 Write0.Enabled/Address/SourceKey/DataType/UseConstant/ConstantValue，序号从 0 开始。");
            text.AppendLine("CSharpScriptNode 只能使用 ScriptFile、References、Imports、OutputNames、Code 参数。OutputNames、References、Imports 必须使用英文分号分隔，严禁逗号分隔。");
            text.AppendLine("C# Code 默认是语句脚本。读取前序节点必须写 GetNodeOutput<T>(\"精确节点名\", \"精确输出名\", fallback)；发布输出必须写 SetOutput(\"输出名\", value)。禁止 Context.SetValue、dynamic 属性猜测、虚构节点名或输出名。示例：double x = GetNodeOutput<double>(\"HALCON Locate\", \"CenterCol\", 0.0); SetOutput(\"X\", x);");
            text.AppendLine("HalconProcedureNode 的 ProcedurePath、ImageInputName、OkOutputName 以及全部 Input.<控制输入名> 必须与真实 HDVP 接口一致。若当前上下文没有可用 HDVP 路径，不得生成启用的 HALCON 节点，应在 questions 中要求用户先生成或选择 HDVP。");
            text.AppendLine("当需求中的能力没有独立节点时，优先使用现有 CSharpScriptNode 的 Code 参数实现，并在 questions/warnings 中说明，不得虚构 CsvNode、DataProcessNode、TcpSendNode 等节点。");
            text.AppendLine("JSON结构：{\"summary\":\"...\",\"operation\":\"replace\",\"nodes\":[{\"node_type\":\"CameraGrabNode\",\"node_name\":\"工业相机采图\",\"enabled\":true,\"timeout_ms\":30000,\"on_error\":\"StopFlow\",\"parameters\":[{\"key\":\"CameraName\",\"value\":\"Camera_01\"}]}],\"cameras\":[{\"name\":\"Camera_01\",\"properties\":[{\"key\":\"TriggerMode\",\"value\":\"On\"}]}],\"communications\":[{\"name\":\"PLC_01\",\"properties\":[{\"key\":\"Protocol\",\"value\":\"Siemens S7Net\"}]}],\"warnings\":[],\"questions\":[]}");
            text.AppendLine(); text.AppendLine("可用节点：");
            foreach (var x in NodeCatalog.All) text.AppendLine(string.Format("- {0} | 平台={1} | 参数={2} | {3}", x.NodeType, x.Platform, string.Join(",", x.DefaultParameters.Select(p => p.Key)), x.Description));
            text.AppendLine("通用参数：RunWhenKey,RunWhenMode,RunWhenValue。HalconProcedureNode 还允许 Input.<参数名>。CommunicationWriteNode 还允许 WriteCount 和 WriteN.*。");
            text.AppendLine("相机 properties：Vendor,DeviceId,ExposureUs,Gain,TriggerMode,TriggerSource,PixelFormat,FrameRate,FrameRateEnabled,UserSet,LightControllerName,LightChannels,LightWarmupMs,TurnLightOffAfterGrab,Enabled");
            text.AppendLine("通信 properties：Protocol,PlcModel,Host,Port,Station,Rack,Slot,SerialPort,BaudRate,DataBits,Parity,StopBits,ConnectTimeoutMs,ReceiveTimeoutMs,HeartbeatIntervalMs,ReconnectResultGraceMs,TextEncoding,FrameMode,LengthPrefixBytes,LengthByteOrder,MaxFrameBytes,PayloadFormat,FieldSeparator,SendTerminator,ReceiveTerminator,MessageTerminator,Enabled");
            text.AppendLine("协议：" + string.Join(",", CommunicationRegistry.Protocols)); text.AppendLine("数据类型：" + string.Join(",", CommunicationRegistry.DataTypes));
            if (vm != null)
            {
                text.AppendLine(string.Format("当前上下文：项目={0}；工站={1}；配方={2}；流程={3}", vm.ProjectName, vm.StationName, vm.RecipeName, vm.FlowName));
                text.AppendLine("现有节点：" + string.Join(";", vm.FlowSteps.Select(x => x.NodeName + "[" + x.NodeType + "]")));
                text.AppendLine("现有相机：" + string.Join(";", vm.Cameras.Where(x => string.Equals(x.StationName, vm.StationName, StringComparison.OrdinalIgnoreCase)).Select(x => x.Name + "(" + x.Vendor + "," + x.DeviceId + ")")));
                text.AppendLine("现有通信：" + string.Join(";", vm.Communications.Select(x => x.Name + "(" + x.Protocol + "," + x.Host + ")")));
                text.AppendLine("当前 HALCON 默认路径（存在时必须原样复用）：" + (string.IsNullOrWhiteSpace(vm.HalconProcedurePath) ? "<无>" : vm.HalconProcedurePath));
                text.AppendLine("当前可用数据源（节点名和输出名必须原样使用）：" + string.Join(";", vm.AvailableDataSources));
                foreach (var node in vm.FlowSteps.Where(x => string.Equals(x.NodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase))) text.AppendLine(string.Format("当前 HALCON 节点：名称={0}；路径={1}；图像输入={2}；OK输出={3}；控制输入={4}；已发现输出={5}", node.NodeName, node.Get("ProcedurePath", string.Empty), node.Get("ImageInputName", "Image"), node.Get("OkOutputName", "IsOK"), string.Join(";", node.Parameters.Where(x => x.Key != null && x.Key.StartsWith("Input.", StringComparison.OrdinalIgnoreCase)).Select(x => x.Key + "=" + x.Value)), node.Get("DiscoveredOutputs", string.Empty)));
            }
            return text.ToString();
        }
    }
}
