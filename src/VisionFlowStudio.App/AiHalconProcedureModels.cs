using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace VisionFlowStudio.App
{
    [DataContract]
    public sealed class AiHalconProcedurePlan
    {
        [DataMember(Name = "summary")] public string Summary { get; set; } = string.Empty;
        [DataMember(Name = "procedure_name")] public string ProcedureName { get; set; } = string.Empty;
        [DataMember(Name = "input_iconic")] public List<AiHalconParameterPlan> InputIconic { get; set; } = new List<AiHalconParameterPlan>();
        [DataMember(Name = "output_iconic")] public List<AiHalconParameterPlan> OutputIconic { get; set; } = new List<AiHalconParameterPlan>();
        [DataMember(Name = "input_control")] public List<AiHalconParameterPlan> InputControl { get; set; } = new List<AiHalconParameterPlan>();
        [DataMember(Name = "output_control")] public List<AiHalconParameterPlan> OutputControl { get; set; } = new List<AiHalconParameterPlan>();
        [DataMember(Name = "body_lines")] public List<string> BodyLines { get; set; } = new List<string>();
        [DataMember(Name = "warnings")] public List<string> Warnings { get; set; } = new List<string>();
        [DataMember(Name = "questions")] public List<string> Questions { get; set; } = new List<string>();

        internal void Normalize()
        {
            Summary = Summary ?? string.Empty; ProcedureName = (ProcedureName ?? string.Empty).Trim();
            InputIconic = InputIconic ?? new List<AiHalconParameterPlan>(); OutputIconic = OutputIconic ?? new List<AiHalconParameterPlan>();
            InputControl = InputControl ?? new List<AiHalconParameterPlan>(); OutputControl = OutputControl ?? new List<AiHalconParameterPlan>();
            BodyLines = BodyLines ?? new List<string>(); Warnings = Warnings ?? new List<string>(); Questions = Questions ?? new List<string>();
            foreach (var item in InputIconic.Concat(OutputIconic).Concat(InputControl).Concat(OutputControl).Where(x => x != null)) item.Normalize();
        }
    }

    [DataContract]
    public sealed class AiHalconParameterPlan
    {
        [DataMember(Name = "name")] public string Name { get; set; } = string.Empty;
        [DataMember(Name = "dimension")] public int Dimension { get; set; }
        [DataMember(Name = "default_value")] public string DefaultValue { get; set; } = string.Empty;
        internal void Normalize() { Name = (Name ?? string.Empty).Trim(); DefaultValue = DefaultValue ?? string.Empty; }
    }

    public sealed class AiHalconProcedureCompilation
    {
        public string Summary { get; internal set; } = string.Empty;
        public string ProcedureName { get; internal set; } = string.Empty;
        public string Xml { get; internal set; } = string.Empty;
        public List<AiHalconParameterPlan> InputIconic { get; } = new List<AiHalconParameterPlan>();
        public List<AiHalconParameterPlan> OutputIconic { get; } = new List<AiHalconParameterPlan>();
        public List<AiHalconParameterPlan> InputControl { get; } = new List<AiHalconParameterPlan>();
        public List<AiHalconParameterPlan> OutputControl { get; } = new List<AiHalconParameterPlan>();
        public List<string> BodyLines { get; } = new List<string>();
        public List<string> Warnings { get; } = new List<string>();
        public List<string> Questions { get; } = new List<string>();
        public List<string> Errors { get; } = new List<string>();
        public bool HDevEngineValidated { get; internal set; }
        public bool IsValid { get { return Errors.Count == 0 && HDevEngineValidated && !string.IsNullOrWhiteSpace(Xml); } }
        public string ImageInputName { get { return InputIconic.Select(x => x.Name).FirstOrDefault() ?? "Image"; } }
        public string OkOutputName { get { return OutputControl.Select(x => x.Name).FirstOrDefault(x => string.Equals(x, "IsOK", StringComparison.OrdinalIgnoreCase)) ?? "IsOK"; } }

        public string ToPreviewText()
        {
            var text = new StringBuilder();
            text.AppendLine(string.IsNullOrWhiteSpace(Summary) ? "DeepSeek 已生成 HALCON Procedure 草稿。" : Summary.Trim());
            text.AppendLine("过程名：" + ProcedureName);
            text.AppendLine("HDevEngine：" + (HDevEngineValidated ? "加载校验通过" : "未通过"));
            Append(text, "错误（必须修正后才能保存）：", Errors);
            Append(text, "需要工程师确认：", Questions);
            Append(text, "警告：", Warnings);
            text.AppendLine(); text.AppendLine("接口：");
            AppendParameters(text, "  图像输入", InputIconic); AppendParameters(text, "  图像输出", OutputIconic);
            AppendParameters(text, "  控制输入", InputControl); AppendParameters(text, "  控制输出", OutputControl);
            text.AppendLine(); text.AppendLine("HDevelop 过程体：");
            for (var i = 0; i < BodyLines.Count; i++) text.AppendLine(string.Format("{0,4}: {1}", i + 1, BodyLines[i]));
            return text.ToString().TrimEnd();
        }

        private static void AppendParameters(StringBuilder text, string title, IEnumerable<AiHalconParameterPlan> values)
        {
            var items = (values ?? Enumerable.Empty<AiHalconParameterPlan>()).Where(x => x != null).ToArray();
            text.AppendLine(title + "：" + (items.Length == 0 ? "（无）" : string.Join(", ", items.Select(x => x.Name + (x.Dimension == 0 ? string.Empty : "[]")))));
        }
        private static void Append(StringBuilder text, string title, IEnumerable<string> values)
        {
            var items = (values ?? Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray(); if (items.Length == 0) return;
            text.AppendLine(); text.AppendLine(title); foreach (var item in items) text.AppendLine("  - " + item.Trim());
        }
    }

    public static class AiHalconProcedureCompiler
    {
        private static readonly Regex Identifier = new Regex("^[A-Za-z][A-Za-z0-9_]*$", RegexOptions.CultureInvariant);
        private static readonly Regex ForbiddenOperator = new Regex(@"\b(dev_[A-Za-z0-9_]*|system_call|execute_program|open_pipe|open_file|fwrite_[A-Za-z0-9_]*|delete_file|remove_dir|rename_file|copy_file|write_image|write_tuple|write_region|write_shape_model|socket_[A-Za-z0-9_]*)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static AiHalconProcedureCompilation Compile(AiHalconProcedurePlan plan)
        {
            var result = new AiHalconProcedureCompilation();
            if (plan == null) { result.Errors.Add("DeepSeek 未返回 HALCON Procedure 方案。"); return result; }
            plan.Normalize(); result.Summary = plan.Summary; result.ProcedureName = plan.ProcedureName;
            Copy(plan.InputIconic, result.InputIconic); Copy(plan.OutputIconic, result.OutputIconic); Copy(plan.InputControl, result.InputControl); Copy(plan.OutputControl, result.OutputControl);
            result.BodyLines.AddRange(plan.BodyLines.Select(x => x ?? string.Empty)); result.Warnings.AddRange(plan.Warnings.Where(x => !string.IsNullOrWhiteSpace(x))); result.Questions.AddRange(plan.Questions.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (!Identifier.IsMatch(result.ProcedureName)) result.Errors.Add("过程名只能以英文字母开头，并且只能包含英文字母、数字和下划线。");
            var allParameters = result.InputIconic.Concat(result.OutputIconic).Concat(result.InputControl).Concat(result.OutputControl).ToList();
            foreach (var parameter in allParameters)
            {
                if (!Identifier.IsMatch(parameter.Name)) result.Errors.Add("接口参数名无效：" + (string.IsNullOrWhiteSpace(parameter.Name) ? "<空>" : parameter.Name));
                if (parameter.Dimension < 0 || parameter.Dimension > 1) result.Errors.Add(parameter.Name + " 的 dimension 只能是 0 或 1。");
            }
            foreach (var duplicate in allParameters.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Where(x => !string.IsNullOrWhiteSpace(x.Key) && x.Count() > 1)) result.Errors.Add("接口参数名重复：" + duplicate.Key);
            if (result.InputIconic.Count == 0) result.Errors.Add("至少需要一个图像输入参数。");
            if (!result.OutputControl.Any(x => string.Equals(x.Name, "IsOK", StringComparison.OrdinalIgnoreCase))) result.Errors.Add("控制输出必须包含 IsOK。");
            if (result.BodyLines.Count == 0) result.Errors.Add("过程体不能为空。");
            if (result.BodyLines.Count > 1000 || result.BodyLines.Sum(x => x.Length) > 200000) result.Errors.Add("过程体过大，已拒绝生成；请拆分为多个 Procedure。");
            for (var index = 0; index < result.BodyLines.Count; index++)
            {
                var line = result.BodyLines[index];
                if (!line.TrimStart().StartsWith("*", StringComparison.Ordinal) && ForbiddenOperator.IsMatch(line)) result.Errors.Add("第 " + (index + 1) + " 行包含禁止自动生成的外部或写入操作：" + ForbiddenOperator.Match(line).Value);
            }
            if (!result.BodyLines.Any(x => !x.TrimStart().StartsWith("*", StringComparison.Ordinal) && Regex.IsMatch(x, @"\bIsOK\s*:=", RegexOptions.IgnoreCase))) result.Errors.Add("过程体必须显式给 IsOK 赋值。");
            if (result.Errors.Count > 0) return result;
            try { result.Xml = BuildXml(result); }
            catch (Exception ex) { result.Errors.Add("生成 HDVP XML 失败：" + ex.Message); }
            return result;
        }

        private static void Copy(IEnumerable<AiHalconParameterPlan> source, ICollection<AiHalconParameterPlan> target) { foreach (var item in source.Where(x => x != null)) target.Add(item); }
        private static string BuildXml(AiHalconProcedureCompilation compilation)
        {
            var interfaceElement = new XElement("interface");
            AddGroup(interfaceElement, "io", "iconic", compilation.InputIconic); AddGroup(interfaceElement, "oo", "iconic", compilation.OutputIconic);
            AddGroup(interfaceElement, "ic", "ctrl", compilation.InputControl); AddGroup(interfaceElement, "oc", "ctrl", compilation.OutputControl);
            var body = new XElement("body"); HalconScriptBodyCodec.Write(body, string.Join(Environment.NewLine, compilation.BodyLines));
            var document = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("hdevelop", new XAttribute("file_version", "1.2"), new XAttribute("halcon_version", "18.11.0.1"), new XElement("procedure", new XAttribute("name", compilation.ProcedureName), interfaceElement, body)));
            using (var stream = new MemoryStream())
            {
                var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false, NewLineHandling = NewLineHandling.None };
                using (var writer = XmlWriter.Create(stream, settings)) document.Save(writer);
                return Encoding.UTF8.GetString(stream.ToArray());
            }
        }
        private static void AddGroup(XElement parent, string name, string baseType, IEnumerable<AiHalconParameterPlan> parameters)
        {
            var items = parameters.ToArray(); if (items.Length == 0) return;
            parent.Add(new XElement(name, items.Select(x => new XElement("par", new XAttribute("name", x.Name), new XAttribute("base_type", baseType), new XAttribute("dimension", x.Dimension)))));
        }
    }

    public static class AiHalconPromptBuilder
    {
        public static string Build(MainViewModel vm)
        {
            var text = new StringBuilder();
            text.AppendLine("你是 HALCON 18.11 HDevelop 外部过程工程师。只输出一个合法 JSON 对象，不要 Markdown、XML 或额外解释。");
            text.AppendLine("目标是生成可保存为 .hdvp 的初版视觉算法草稿，由工程师后续审核和调参。只使用 HALCON 18.11 已有算子，不得虚构算子。");
            text.AppendLine("body_lines 中每个元素必须是一条完整 HDevelop 语句或以 * 开头的注释；不要放 <l>、<c> 等 XML 标签，不要使用反斜杠续行。");
            text.AppendLine("禁止 dev_*、系统命令、启动进程、管道、网络通信、删除/改名/复制/写入文件。算法只处理传入参数并返回结果。");
            text.AppendLine("procedure_name 与所有参数名必须是英文标识符。必须至少有一个 iconic 图像输入；必须有标量 ctrl 输出 IsOK，并在过程体开头赋初值、在判定后更新。");
            text.AppendLine("不能确定的阈值、标定方式、模型文件和业务判定必须写入 questions，不得猜测。输入阈值应设计为 input_control 参数并给出 default_value。");
            text.AppendLine("JSON结构：{\"summary\":\"...\",\"procedure_name\":\"LocatePart\",\"input_iconic\":[{\"name\":\"Image\",\"dimension\":0,\"default_value\":\"\"}],\"output_iconic\":[{\"name\":\"ResultRegion\",\"dimension\":0,\"default_value\":\"\"}],\"input_control\":[{\"name\":\"MinGray\",\"dimension\":0,\"default_value\":\"100\"}],\"output_control\":[{\"name\":\"IsOK\",\"dimension\":0,\"default_value\":\"\"}],\"body_lines\":[\"* 初始化\",\"IsOK := false\",\"threshold (Image, ResultRegion, MinGray, 255)\",\"IsOK := true\"],\"warnings\":[],\"questions\":[]}");
            if (vm != null) text.AppendLine(string.Format("当前上下文：项目={0}；工站={1}；配方={2}；流程={3}", vm.ProjectName, vm.StationName, vm.RecipeName, vm.FlowName));
            return text.ToString();
        }
    }
}
