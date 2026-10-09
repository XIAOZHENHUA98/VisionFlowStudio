using System.Collections.Generic;

namespace VisionFlowStudio.App
{
    public static partial class LocalizationService
    {
        private static void AddToolTranslations(IDictionary<string, string> map)
        {
            Add(map, "图形输入", "Iconic Input");
            Add(map, "图形输出", "Iconic Output");
            Add(map, "控制输入", "Control Input");
            Add(map, "控制输出", "Control Output");
            Add(map, "找不到 HALCON Procedure", "HALCON Procedure Not Found");
            Add(map, "HALCON HDVP 脚本调试 - ", "HALCON HDVP Script Debugger - ");
            Add(map, "保存脚本", "Save Script");
            Add(map, "重新载入", "Reload");
            Add(map, "保存并运行", "Save and Run");
            Add(map, "用 HDevelop 打开", "Open in HDevelop");
            Add(map, "＋ 新增", "+ Add");
            Add(map, "标量/向量", "Scalar / Vector");
            Add(map, "参数类别", "Parameter Category");
            Add(map, "参数名称", "Parameter Name");
            Add(map, "维度", "Dimension");
            Add(map, "函数接口", "Procedure Interface");
            Add(map, "调用参数（Input.参数名 会作为控制输入）", "Call Parameters (Input.ParameterName is passed as control input)");
            Add(map, "调用参数", "Call Parameters");
            Add(map, "C# 高级脚本 - ", "C# Advanced Script - ");
            Add(map, "另存为 C#", "Save As C#");
            Add(map, "添加 DLL", "Add DLL");
            Add(map, "添加 using", "Add using");
            Add(map, "转换为完整类", "Convert to Full Class");
            Add(map, "编译检查", "Compile Check");
            Add(map, "运行到此节点", "Run to This Node");
            Add(map, "用 Visual Studio 打开", "Open in Visual Studio");
            Add(map, "  Ctrl+Space 补全 · F6 编译 · F5 运行", "  Ctrl+Space Complete · F6 Compile · F5 Run");
            Add(map, "脚本文件", "Script File");
            Add(map, "外部 DLL", "External DLL");
            Add(map, "using（源码顶部）", "using (top of source)");
            Add(map, "声明输出", "Declared Outputs");
            Add(map, "类型导航", "Type Navigation");
            Add(map, "成员导航", "Member Navigation");
            Add(map, "流程数据 / 脚本 API（双击插入）", "Flow Data / Script API (double-click to insert)");
            Add(map, "节点输出", "Node Outputs");
            Add(map, "宿主 API", "Host API");
            Add(map, "行", "Line");
            Add(map, "列", "Column");
            Add(map, "代码", "Code");
            Add(map, "编译通过", "Compilation Succeeded");
            Add(map, "编译失败：", "Compilation failed: ");

            Add(map, "打开图片文件夹", "Open Image Folder");
            Add(map, "任务", "Task");
            Add(map, "目标检测", "Object Detection");
            Add(map, "实例分割", "Instance Segmentation");
            Add(map, "图像分类", "Image Classification");
            Add(map, "关键点", "Keypoints");
            Add(map, "保存 Ctrl+S", "Save Ctrl+S");
            Add(map, "撤销 Ctrl+Z", "Undo Ctrl+Z");
            Add(map, "重做 Ctrl+Y", "Redo Ctrl+Y");
            Add(map, "上一张 A", "Previous A");
            Add(map, "下一张 D", "Next D");
            Add(map, "已确认无缺陷（负样本）", "Confirmed Defect-Free (Negative Sample)");
            Add(map, "导出YOLO数据集", "Export YOLO Dataset");
            Add(map, "适应窗口 F", "Fit to Window F");
            Add(map, "滚轮缩放 / 按住右键拖动", "Wheel to zoom / Hold right mouse button to pan");
            Add(map, "图片（未标注 / 已标注 / 负样本）", "Images (Unlabeled / Labeled / Negative)");
            Add(map, "鼠标滚轮缩放；按住右键拖动平移", "Use the mouse wheel to zoom; hold the right mouse button to pan");
            Add(map, "缺陷类别", "Defect Classes");
            Add(map, "添加", "Add");
            Add(map, "将选中类别设为当前图片分类", "Set selected class for the current image");
            Add(map, "关键点名称（逗号分隔，顺序固定）", "Keypoint Names (comma-separated, fixed order)");
            Add(map, "标注对象", "Annotations");
            Add(map, "删除选中", "Delete Selected");
            Add(map, "请选择图片文件夹", "Select an image folder");
            Add(map, "分类：", "Class: ");
            Add(map, "矩形标注", "Bounding Box");
            Add(map, "分割多边形（双击结束）", "Segmentation Polygon (double-click to finish)");
            Add(map, "图片分类", "Image Classification");
            Add(map, "关键点对象", "Keypoint Object");
            Add(map, "旋转框（依次点4角）", "Oriented Box (click four corners)");
            Add(map, "已标注", "Labeled");
            Add(map, "未标注", "Unlabeled");
            Add(map, "[负样本] ", "[Negative] ");
            Add(map, "[已标注] ", "[Labeled] ");
            Add(map, "[异常] ", "[Error] ");
            Add(map, "[未标注] ", "[Unlabeled] ");
            Add(map, "选择需要标注的图片文件夹", "Select an image folder to annotate");
            Add(map, "文件夹中没有支持的图片", "No supported images were found in the folder");
            Add(map, "打开图片失败", "Failed to Open Image");
            Add(map, "保存标注失败", "Failed to Save Annotation");
            Add(map, "请选择YOLO数据集输出目录", "Select a YOLO dataset output folder");
            Add(map, "导出完成", "Export Complete");
            Add(map, "导出失败", "Export Failed");
        }
    }
}
