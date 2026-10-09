using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using VisionFlowStudio.Core;
using VisionFlowStudio.Scripting;

namespace VisionFlowStudio.App
{
    public sealed class NodeDefinition
    {
        public string NodeType { get; set; }
        public string DisplayName { get; set; }
        public string Category { get; set; }
        public string Platform { get; set; }
        public string Description { get; set; }
        public string LocalizedDisplayName { get { return LocalizationService.TDynamic(DisplayName); } }
        public string LocalizedDescription { get { return LocalizationService.TDynamic(Description); } }
        public IList<NodeParameter> DefaultParameters { get; set; } = new List<NodeParameter>();
        public override string ToString() { return DisplayName; }
    }

    public enum NodeParameterEditorKind
    {
        Text,
        Boolean,
        Enum
    }

    public sealed class NodeParameterEditorDefinition
    {
        public NodeParameterEditorDefinition(NodeParameterEditorKind kind, IEnumerable<string> options = null, bool allowCustomValue = false)
        {
            Kind = kind;
            Options = new ReadOnlyCollection<string>((options ?? Enumerable.Empty<string>()).ToList());
            AllowCustomValue = allowCustomValue;
        }

        public NodeParameterEditorKind Kind { get; private set; }
        public IReadOnlyList<string> Options { get; private set; }
        public bool AllowCustomValue { get; private set; }
    }

    public static class NodeCatalog
    {
        private static readonly NodeParameterEditorDefinition TextEditor = new NodeParameterEditorDefinition(NodeParameterEditorKind.Text);
        private static readonly NodeParameterEditorDefinition BooleanEditor = new NodeParameterEditorDefinition(NodeParameterEditorKind.Boolean);
        private static readonly NodeParameterEditorDefinition RunConditionEditor = Choice(false, "Equals", "NotEquals", "EqualsIgnoreCase", "Contains", "NotContains", "Exists", "NotExists");
        private static readonly NodeParameterEditorDefinition CameraVendorEditor = Choice(false, "Hikrobot", "Basler", "Dahua");
        private static readonly NodeParameterEditorDefinition TriggerModeEditor = Choice(false, "Off", "On");
        private static readonly NodeParameterEditorDefinition TriggerSourceEditor = Choice(true, "Software", "Line0", "Line1", "Line2", "Line3", "Counter0", "FrequencyConverter");
        private static readonly NodeParameterEditorDefinition PixelFormatEditor = Choice(true, "Mono8", "Mono10", "Mono10Packed", "Mono12", "Mono12Packed", "BayerGR8", "BayerRG8", "BayerGB8", "BayerBG8", "RGB8Packed", "BGR8Packed");
        private static readonly NodeParameterEditorDefinition UserSetEditor = Choice(true, "Default", "UserSet1", "UserSet2", "UserSet3");
        private static readonly NodeParameterEditorDefinition LightActionEditor = Choice(false, "On", "Off");
        private static readonly NodeParameterEditorDefinition YoloTaskEditor = Choice(false, "detect", "segment", "classify", "pose", "obb");
        private static readonly NodeParameterEditorDefinition ImageInputModeEditor = Choice(false, "SingleFile", "FolderSequence");
        private static readonly NodeParameterEditorDefinition FolderSortEditor = Choice(false, "NameAscending", "NameDescending", "ModifiedAscending", "ModifiedDescending");
        private static readonly NodeParameterEditorDefinition ExecutionProviderEditor = Choice(false, "CPU", "Auto");
        private static readonly NodeParameterEditorDefinition CommunicationDataTypeEditor = Choice(false, "Bool", "Byte", "Int16", "UInt16", "Int32", "UInt32", "Int64", "UInt64", "Float", "Double", "String", "Json", "BoolArray", "ByteArray", "Int16Array", "UInt16Array", "Int32Array", "UInt32Array", "Int64Array", "UInt64Array", "FloatArray", "DoubleArray");
        private static readonly NodeParameterEditorDefinition ImageFormatEditor = Choice(false, "bmp", "png", "jpg", "jpeg", "tif", "tiff");

        public static readonly IReadOnlyList<NodeDefinition> All = new[]
        {
            Define("CameraGrabNode", "工业相机采图", "采集", "Camera", "可先批量点亮工位光源、等待稳定后，再从 Basler/海康/大华相机采集命名图像", "CameraName","","Vendor","Hikrobot","DeviceId","","TimeoutMs","30000","ExposureUs","10000","Gain","0","TriggerMode","Off","TriggerSource","Software","PixelFormat","Mono8","FrameRateEnabled","False","FrameRate","10","UserSet","UserSet1","LightControllerName","","LightChannels","","LightWarmupMs","300","TurnLightOffAfterGrab","True","OutputImageKey","CameraImage","OutputPathKey","CameraImagePath"),
            Define("LightControlNode", "光源控制", "采集", "Light", "批量设置多路通道亮度并点亮或关闭工位光源", "ControllerName","","Channels","1=100;2=100","Action","On"),
            Define("DelayNode", "延时", "通用", "Common", "等待指定时间", "DelayMs","100"),
            Define("SetValueNode", "变量赋值", "数据", "Common", "向运行上下文写入变量", "Key","Value","Value","0"),
            Define("LimitJudgeNode", "上下限判定", "判定", "Common", "按上下限判定数值", "InputKey","Value","Min","0","Max","1"),
            Define("LogNode", "日志", "数据", "Common", "写入运行日志", "Message","流程节点执行完成"),
            Define("VisionMasterProcedureNode", "VisionMaster 流程", "算法", "VisionMaster", "运行 VisionMaster Solution 中的流程", "SolutionPath","","SolutionPassword","","ProcedureName","流程1","ImageInputMode","SingleFile","ImagePath","","ImageFolder","","IncludeSubfolders","False","LoopFolder","True","FolderSort","NameAscending","ImageSourceKey","CameraImagePath","ImageInputName","InputImage","OkOutputName","IsOK"),
            Define("VisionProToolBlockNode", "VisionPro ToolBlock", "算法", "VisionPro", "加载并运行 CogToolBlock VPP", "ToolBlockPath","","ImageInputMode","SingleFile","ImagePath","","ImageFolder","","IncludeSubfolders","False","LoopFolder","True","FolderSort","NameAscending","ImageSourceKey","CameraImagePath","ImageInputName","InputImage","OkOutputName","IsOK"),
            Define("HalconProcedureNode", "HALCON Procedure", "算法", "HALCON", "通过 HDevEngine 运行 external procedure", "ProcedurePath","","ImageInputMode","SingleFile","ImagePath","","ImageFolder","","IncludeSubfolders","False","LoopFolder","True","FolderSort","NameAscending","ImageSourceKey","CameraImagePath","ImageInputName","Image","OkOutputName","IsOK"),
            DefineYolo("YoloDetectionNode", "YOLO 目标检测", "detect", "检测缺陷位置并输出类别、置信度和矩形框"),
            DefineYolo("YoloSegmentationNode", "YOLO 实例分割", "segment", "检测并分割每个缺陷实例，输出类别、置信度、框和轮廓"),
            DefineYolo("YoloClassificationNode", "YOLO 图像分类", "classify", "对整张图像分类并输出 Top-K 类别与置信度"),
            DefineYolo("YoloPoseNode", "YOLO 关键点", "pose", "检测对象并输出边界框和关键点坐标/置信度"),
            DefineYolo("YoloObbNode", "YOLO 旋转框", "obb", "检测有方向的目标并输出中心、尺寸、角度和四个角点"),
            Define("CommunicationWriteNode", "通信结果写入", "通讯", "Communication", "将流程结果写入 PLC 地址或通过 TCP/IP 客户端/服务器发送文本", "Channel","PLC_01","Address","DB1.0","SourceKey","","DataType","Bool"),
            Define("CSharpScriptNode", "C# 高级脚本", "脚本", "CSharp", "使用 Roslyn 执行 C# 脚本，可读取任意前序节点输入输出并加载外部 DLL",
                "ScriptFile","", "References","", "Imports","System;System.Linq;System.Collections.Generic", "OutputNames","Result;IsOK",
                "Code",CSharpScriptEngine.DefaultClassTemplate),
            Define("SaveImageNode", "保存图像", "数据", "Common", "将当前图像保存到指定目录", "ImageSourceKey","ImagePath", "Folder","RunData\\Images","Format","bmp")
        };

        public static FlowNodeConfig CreateConfig(string nodeType)
        {
            var definition = All.First(x => x.NodeType == nodeType);
            var config = new FlowNodeConfig { NodeName = definition.DisplayName, NodeType = definition.NodeType, Category = definition.Category, Platform = definition.Platform };
            if (definition.NodeType == "CameraGrabNode") config.TimeoutMs = 30000;
            foreach (var item in definition.DefaultParameters) config.Parameters.Add(new NodeParameter { Key = item.Key, Value = item.Value });
            return config;
        }

        public static NodeParameterEditorDefinition ResolveParameterEditor(string nodeType, string key)
        {
            var normalizedType = nodeType ?? string.Empty;
            var normalizedKey = key ?? string.Empty;
            if (string.IsNullOrWhiteSpace(normalizedKey)) return TextEditor;
            if (EqualsKey(normalizedKey, "FrameRateEnabled", "TurnLightOffAfterGrab", "IncludeSubfolders", "LoopFolder", "AgnosticNms", "NgWhenDetected") ||
                normalizedKey.EndsWith(".Enabled", StringComparison.OrdinalIgnoreCase) || normalizedKey.EndsWith(".UseConstant", StringComparison.OrdinalIgnoreCase))
                return BooleanEditor;
            if (string.Equals(normalizedKey, "RunWhenMode", StringComparison.OrdinalIgnoreCase)) return RunConditionEditor;
            if (string.Equals(normalizedKey, "ImageInputMode", StringComparison.OrdinalIgnoreCase)) return ImageInputModeEditor;
            if (string.Equals(normalizedKey, "FolderSort", StringComparison.OrdinalIgnoreCase)) return FolderSortEditor;

            if (string.Equals(normalizedType, "CameraGrabNode", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(normalizedKey, "Vendor", StringComparison.OrdinalIgnoreCase)) return CameraVendorEditor;
                if (string.Equals(normalizedKey, "TriggerMode", StringComparison.OrdinalIgnoreCase)) return TriggerModeEditor;
                if (string.Equals(normalizedKey, "TriggerSource", StringComparison.OrdinalIgnoreCase)) return TriggerSourceEditor;
                if (string.Equals(normalizedKey, "PixelFormat", StringComparison.OrdinalIgnoreCase)) return PixelFormatEditor;
                if (string.Equals(normalizedKey, "UserSet", StringComparison.OrdinalIgnoreCase)) return UserSetEditor;
            }
            else if (string.Equals(normalizedType, "LightControlNode", StringComparison.OrdinalIgnoreCase) && string.Equals(normalizedKey, "Action", StringComparison.OrdinalIgnoreCase))
                return LightActionEditor;
            else if (normalizedType.StartsWith("Yolo", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(normalizedKey, "TaskType", StringComparison.OrdinalIgnoreCase)) return YoloTaskEditor;
                if (string.Equals(normalizedKey, "ExecutionProvider", StringComparison.OrdinalIgnoreCase)) return ExecutionProviderEditor;
            }
            else if (string.Equals(normalizedType, "CommunicationWriteNode", StringComparison.OrdinalIgnoreCase) &&
                     (string.Equals(normalizedKey, "DataType", StringComparison.OrdinalIgnoreCase) || normalizedKey.EndsWith(".DataType", StringComparison.OrdinalIgnoreCase)))
                return CommunicationDataTypeEditor;
            else if (string.Equals(normalizedType, "SaveImageNode", StringComparison.OrdinalIgnoreCase) && string.Equals(normalizedKey, "Format", StringComparison.OrdinalIgnoreCase))
                return ImageFormatEditor;

            return TextEditor;
        }

        private static NodeParameterEditorDefinition Choice(bool allowCustomValue, params string[] options)
        {
            return new NodeParameterEditorDefinition(NodeParameterEditorKind.Enum, options, allowCustomValue);
        }

        private static bool EqualsKey(string value, params string[] candidates)
        {
            return candidates.Any(x => string.Equals(value, x, StringComparison.OrdinalIgnoreCase));
        }

        private static NodeDefinition Define(string type, string name, string category, string platform, string description, params string[] values)
        {
            var result = new NodeDefinition { NodeType = type, DisplayName = name, Category = category, Platform = platform, Description = description };
            for (var i = 0; i + 1 < values.Length; i += 2) result.DefaultParameters.Add(new NodeParameter { Key = values[i], Value = values[i + 1] });
            return result;
        }

        private static NodeDefinition DefineYolo(string type, string name, string task, string description)
        {
            return Define(type, name, "算法", "DeepLearning", description,
                "TaskType", task, "ModelPath", "", "ImageInputMode", "SingleFile", "ImagePath", "", "ImageFolder", "", "IncludeSubfolders", "False", "LoopFolder", "True", "FolderSort", "NameAscending", "ImageSourceKey", "CameraImage",
                "ConfidenceThreshold", "0.25", "IoUThreshold", "0.45", "InputWidth", "0", "InputHeight", "0", "MaxDetections", "300", "ClassFilter", "",
                "MinBoxWidth", "0", "MinBoxHeight", "0", "MinBoxArea", "0", "MaxBoxArea", "0", "AgnosticNms", "False",
                "NgWhenDetected", "True", "NgMinimumCount", "1", "NgClassFilter", "", "KeypointThreshold", "0.25",
                "ClassificationTopK", "5", "OkClassFilter", "OK", "MinimumClassificationScore", "0", "ExecutionProvider", "CPU");
        }
    }

    public sealed class NodePickerWindow : Window
    {
        public NodeDefinition SelectedDefinition { get; private set; }
        private readonly ListBox _list;
        public NodePickerWindow()
        {
            Title = "选择流程节点"; Width = 620; Height = 520; WindowStartupLocation = WindowStartupLocation.CenterOwner; MinWidth = 500; MinHeight = 400;
            var root = new DockPanel { Margin = new Thickness(12) };
            var title = new TextBlock { Text = "从节点目录中选择", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 2, 4, 10) }; DockPanel.SetDock(title, Dock.Top); root.Children.Add(title);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var ok = new Button { Content = "添加节点", Width = 90, IsDefault = true }; var cancel = new Button { Content = "取消", Width = 76, IsCancel = true }; buttons.Children.Add(ok); buttons.Children.Add(cancel); DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);
            _list = new ListBox { ItemsSource = NodeCatalog.All };
            _list.ItemTemplate = BuildTemplate(); root.Children.Add(_list); Content = root;
            ok.Click += delegate { SelectedDefinition = _list.SelectedItem as NodeDefinition; if (SelectedDefinition != null) DialogResult = true; };
            _list.MouseDoubleClick += delegate { SelectedDefinition = _list.SelectedItem as NodeDefinition; if (SelectedDefinition != null) DialogResult = true; };
        }
        private static DataTemplate BuildTemplate()
        {
            var template = new DataTemplate(typeof(NodeDefinition));
            var panel = new FrameworkElementFactory(typeof(StackPanel)); panel.SetValue(StackPanel.MarginProperty, new Thickness(6));
            var name = new FrameworkElementFactory(typeof(TextBlock)); name.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("LocalizedDisplayName")); name.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold); panel.AppendChild(name);
            var detail = new FrameworkElementFactory(typeof(TextBlock)); detail.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("LocalizedDescription")); detail.SetValue(TextBlock.ForegroundProperty, System.Windows.Media.Brushes.SlateGray); detail.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap); panel.AppendChild(detail);
            template.VisualTree = panel; return template;
        }
    }
}
