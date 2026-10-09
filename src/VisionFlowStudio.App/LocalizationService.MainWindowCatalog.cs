using System.Collections.Generic;

namespace VisionFlowStudio.App
{
    public static partial class LocalizationService
    {
        private static void AddMainWindowTranslations(IDictionary<string, string> map)
        {
            Add(map, "工程模式映射...", "Project Mode Mapping...");
            Add(map, "型号 / 工位 / 相机 / 光源 / 通信配置", "Recipes / Stations / Cameras / Lights / Communications");
            Add(map, "添加 YOLO 节点", "Add YOLO Node");
            Add(map, "目标检测 Detection", "Object Detection");
            Add(map, "实例分割 Segment", "Instance Segmentation");
            Add(map, "图像分类 Classification", "Image Classification");
            Add(map, "关键点 Pose", "Keypoint Pose");
            Add(map, "旋转框 OBB", "Oriented Bounding Box");
            Add(map, "运行界面设计器...", "Runtime UI Designer...");
            Add(map, "进入生产运行界面", "Open Production Runtime");
            Add(map, "光源控制器管理", "Light Controller Manager");
            Add(map, "深度学习数据集标注", "Deep Learning Dataset Annotation");
            Add(map, "VisionFlow 模型训练中心", "VisionFlow Model Training Center");
            Add(map, "软件授权", "Software License");
            Add(map, "从节点目录选择...", "Select from Node Catalog...");
            Add(map, "VisionMaster 节点", "VisionMaster Node");
            Add(map, "VisionPro 节点", "VisionPro Node");
            Add(map, "YOLO 检测节点", "YOLO Detection Node");
            Add(map, "通讯写入节点", "Communication Write Node");
            Add(map, "选择要添加的流程节点", "Select a flow node to add");
            Add(map, "复制选中节点", "Copy selected node");
            Add(map, "删除选中节点，可撤回", "Delete selected node; can be undone");
            Add(map, "撤回最近一次删除", "Undo the most recent deletion");
            Add(map, "上移选中节点", "Move selected node up");
            Add(map, "下移选中节点", "Move selected node down");
            Add(map, "切换选中节点的启用状态", "Toggle selected node");
            Add(map, "连续循环运行当前流程", "Run the current flow continuously");
            Add(map, "进入通讯触发待命", "Arm communication trigger");
            Add(map, "仅运行选中节点", "Run only the selected node");
            Add(map, "从选中节点开始运行", "Run from the selected node");
            Add(map, "停止当前运行", "Stop the current run");
            Add(map, "设计生产运行界面", "Design the production runtime UI");
            Add(map, "进入生产运行界面（F5）", "Open production runtime (F5)");
            Add(map, "拖动调整项目结构宽度", "Drag to resize the project explorer");
            Add(map, "拖动调整属性面板宽度", "Drag to resize the property panel");
            Add(map, "拖动调整运行日志高度", "Drag to resize the runtime log");
            Add(map, "通用运行条件（可选）", "Common Run Condition (Optional)");
            Add(map, "在节点参数中配置 RunWhenKey、RunWhenMode、RunWhenValue。示例：CommunicationTrigger.Camera / Equals / A。未满足时该节点跳过。",
                "Configure RunWhenKey, RunWhenMode and RunWhenValue in Node Parameters. Example: CommunicationTrigger.Camera / Equals / A. The node is skipped when the condition is not met.");
            Add(map, "工站相机", "Station Camera");
            Add(map, "这里仅显示当前工站的相机。请先双击项目树中的相机，将它绑定到实际设备。",
                "Only cameras in the current station are shown. Double-click a camera in Project Explorer to bind it to a physical device.");
            Add(map, "打开 CogToolBlockEditV2", "Open CogToolBlockEditV2");

            Add(map, "深度学习", "Deep Learning");
            Add(map, "五任务节点共享取图和模型管理；模型任务必须与节点一致。支持 Detection、Segment、Classification、Pose、OBB。",
                "All five task nodes share image acquisition and model management. The model task must match the node. Detection, Segmentation, Classification, Pose and OBB are supported.");
            Add(map, "ONNX模型", "ONNX Model");
            Add(map, "图像输入方式", "Image Input Mode");
            Add(map, "单文件 / 流程图像", "Single File / Flow Image");
            Add(map, "文件夹依次读取", "Read Folder Sequentially");
            Add(map, "单张测试图像（为空时使用流程图像）", "Single Test Image (uses flow image when empty)");
            Add(map, "选择文件", "Select File");
            Add(map, "图像文件夹", "Image Folder");
            Add(map, "选择文件夹", "Select Folder");
            Add(map, "重置序列", "Reset Sequence");
            Add(map, "包含子文件夹", "Include Subfolders");
            Add(map, "读完后循环", "Loop After Last Image");
            Add(map, "按名称升序", "Name Ascending");
            Add(map, "按名称降序", "Name Descending");
            Add(map, "按修改时间升序", "Modified Time Ascending");
            Add(map, "按修改时间降序", "Modified Time Descending");
            Add(map, "流程图像来源（仅单文件模式且测试图像为空时使用）", "Flow Image Source (single-file mode, when test image is empty)");
            Add(map, "置信度", "Confidence");
            Add(map, "IoU阈值", "IoU Threshold");
            Add(map, "模型输入宽（0=自动）", "Model Input Width (0 = Auto)");
            Add(map, "模型输入高（0=自动）", "Model Input Height (0 = Auto)");
            Add(map, "关键点置信度", "Keypoint Confidence");
            Add(map, "分类 Top-K", "Classification Top-K");
            Add(map, "分类 OK 类别（逗号分隔）", "OK Classes (comma-separated)");
            Add(map, "分类最低得分", "Minimum Classification Score");
            Add(map, "最大检测数", "Maximum Detections");
            Add(map, "检测类别过滤（ID或名称，逗号分隔）", "Class Filter (IDs or names, comma-separated)");
            Add(map, "工业缺陷框筛选（像素）", "Industrial Defect Box Filter (pixels)");
            Add(map, "最小框宽", "Minimum Box Width");
            Add(map, "最小框高", "Minimum Box Height");
            Add(map, "最小框面积（0=不限）", "Minimum Box Area (0 = Unlimited)");
            Add(map, "最大框面积（0=不限）", "Maximum Box Area (0 = Unlimited)");
            Add(map, "跨类别执行 NMS（类别无关）", "Class-Agnostic NMS");
            Add(map, "判定与运行", "Judgment and Runtime");
            Add(map, "满足NG条件时判定为NG", "Return NG When the NG Condition Is Met");
            Add(map, "NG最少缺陷数", "Minimum Defects for NG");
            Add(map, "NG类别过滤（空=所有类别）", "NG Class Filter (empty = all classes)");
            Add(map, "执行设备", "Execution Device");
            Add(map, "自动", "Auto");
            Add(map, "打开数据集标注", "Open Dataset Annotation");
            Add(map, "打开模型训练中心", "Open Model Training Center");

            Add(map, "通信通道", "Communication Channel");
            Add(map, "多项结果写入映射", "Multiple Result Write Mappings");
            Add(map, "流程输出", "Flow Output");
            Add(map, "常量", "Constant");
            Add(map, "常量值", "Constant Value");
            Add(map, "PLC地址 / TCP模板 / JSON路径", "PLC Address / TCP Template / JSON Path");
            Add(map, "删除写入", "Remove Write");
            Add(map, "流程运行与通信触发", "Flow Execution and Communication Trigger");
            Add(map, "触发匹配字段", "Trigger Match Field");
            Add(map, "留空时匹配完整接收帧", "Leave empty to match the complete received frame");
            Add(map, "TCP 接收字段提取", "TCP Receive Field Extraction");
            Add(map, "字段名 / 数据Key", "Field Name / Data Key");
            Add(map, "提取方式", "Extraction Method");
            Add(map, "字段序号(0起)", "Field Index (0-based)");
            Add(map, "起始位置(0起)", "Start Position (0-based)");
            Add(map, "长度(0到末尾)", "Length (0 = to end)");
            Add(map, "JSON路径", "JSON Path");
            Add(map, "可选", "Optional");
            Add(map, "去空白", "Trim");
            Add(map, "+添加提取字段", "+ Add Extraction Field");
            Add(map, "删除提取字段", "Remove Extraction Field");
            Add(map, "分隔提取：字段序号从 0 开始；位置提取按解码字符计算；JSON 路径示例 Command、Data.Center1.X、Data.Trajectory[0].X。脚本可使用 Get<string>(\"CommunicationTrigger.字段名\")。",
                "Delimited extraction uses zero-based field indexes; position extraction counts decoded characters. JSON path examples: Command, Data.Center1.X and Data.Trajectory[0].X. Scripts can use Get<string>(\"CommunicationTrigger.FieldName\").");
            Add(map, "可选配方切换", "Optional Recipe Switching");
            Add(map, "TCP 报文字段命令（兼容）", "TCP Message Field Commands (Compatibility)");
            Add(map, "这里保留流程内 TCP 字段命令兼容。所有协议共用的工程切换请在“项目 → 工程模式映射”中配置全局触发器。",
                "This section preserves workflow-level TCP field-command compatibility. Configure the global trigger under Project → Project Mode Mapping for project switching shared by all protocols.");
            Add(map, "这里保留流程内 TCP 字段命令兼容：SetMode 使用工程模式 ID，SetRecipe 使用当前工程的型号名称、产品编码或序号。所有协议共用的工程切换请在“项目 → 工程模式映射”中配置全局触发器。",
                "This section preserves workflow-level TCP field-command compatibility: SetMode uses a project mode ID, while SetRecipe uses a recipe name, product code, or index in the current project. Configure the global trigger under Project → Project Mode Mapping for project switching shared by all protocols.");
            Add(map, "命令字段", "Command Field");
            Add(map, "切换命令值", "Switch Command Value");
            Add(map, "配方值字段", "Recipe Value Field");
            Add(map, "配方值可匹配型号名称、产品编码，或使用从 0 开始的型号序号。命令/值字段留空时禁用此功能。",
                "The recipe value can match a recipe name, product code, or zero-based recipe index. Leave the command/value fields empty to disable this feature.");
            Add(map, "TCP 文本字段模式会合并为一帧；JSON 模式把每行“JSON路径”组装成嵌套对象。勾选常量可发送 Command、Result 等固定值；$Now/$UtcNow 可作为动态时间数据源。",
                "TCP text-field mode combines rows into one frame. JSON mode builds a nested object from each JSON Path. Constants can send fixed values such as Command and Result; $Now/$UtcNow can be used as dynamic time sources.");
            Add(map, "每个流程可配置独立的匹配字段和值；启动后，共享 TCP 通道会在当前型号的所有已启用流程中路由。TextEquals：字段完全相等；TextContains：字段包含指定值。",
                "Each flow can use an independent match field and value. After startup, a shared TCP channel routes messages across all enabled flows in the current recipe. TextEquals requires an exact match; TextContains checks whether the field contains the value.");
            Add(map, "RisingEdge：0→非0；ValueEquals：进入目标值时触发；AnyChange：数值变化时触发。",
                "RisingEdge: 0 to non-zero; ValueEquals: triggers when the target value is reached; AnyChange: triggers when the numeric value changes.");
        }
    }
}
