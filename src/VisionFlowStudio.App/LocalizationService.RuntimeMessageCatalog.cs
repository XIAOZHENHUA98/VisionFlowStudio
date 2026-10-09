using System.Collections.Generic;

namespace VisionFlowStudio.App
{
    public static partial class LocalizationService
    {
        private static void AddRuntimeMessageTranslations(IDictionary<string, string> map)
        {
            Add(map, "图像已保存：", "Image saved: ");
            Add(map, "项目已自动保存：", "Project automatically saved: ");
            Add(map, "加密项目已保存：", "Encrypted project saved: ");
            Add(map, "已新增流程：", "Flow added: ");
            Add(map, "已删除节点：", "Node deleted: ");
            Add(map, "（可使用 Ctrl+Z 撤回）", " (Ctrl+Z to undo)");
            Add(map, "已撤回删除节点：", "Node deletion undone: ");
            Add(map, "节点已复制，可切换流程后在流程空白处右键粘贴：", "Node copied. Switch flows and right-click an empty area to paste: ");
            Add(map, "节点已粘贴到 ", "Node pasted into ");
            Add(map, "新节点", "New Node");
            Add(map, " 副本", " Copy");
            Add(map, "生产单次运行：型号 {0}，共 {1} 个已启用流程。", "Production run once: recipe {0}, {1} enabled flows.");
            Add(map, "开始执行 ", "Starting ");
            Add(map, "全部流程执行完成：共 {0}，OK {1}，NG {2}，Error {3}", "All flows completed: Total {0}, OK {1}, NG {2}, Error {3}");
            Add(map, "全部流程执行完成", "All Flows Completed");
            Add(map, "全部流程执行失败", "All Flows Failed");
            Add(map, "通讯触发准备中", "Preparing Communication Trigger");
            Add(map, "正在建立 TCP 通道并预热相机与 C# 脚本", "Opening TCP channels and warming up cameras and C# scripts");
            Add(map, "通讯触发预热完成：TCP 通道 {0} 个、相机 {1} 台、C# 脚本 {2} 个，耗时 {3:0} ms。",
                "Communication trigger warm-up complete: {0} TCP channels, {1} cameras, {2} C# scripts, {3:0} ms.");
            Add(map, "型号 {0} / {1} 个流程 / {2} 个 TCP 通道待命", "Recipe {0} / {1} flows / {2} TCP channels armed");
            Add(map, "流程执行完成：OK", "Flow completed: OK");
            Add(map, "流程执行完成：NG / Error", "Flow completed: NG / Error");
            Add(map, "因上游节点失败未执行", "Not run because an upstream node failed");
            Add(map, "节点执行完成", "Node completed");
            Add(map, "没有找到可保存的图像。请先执行采图/视觉节点，或将 ImageSourceKey 指向有效的图像数据。",
                "No image is available to save. Run an acquisition/vision node first, or set ImageSourceKey to valid image data.");
            Add(map, "没有可保存的图像数据。", "No image data is available to save.");
            Add(map, "不支持的图像格式：", "Unsupported image format: ");
            Add(map, "。可选 bmp、png、jpg、jpeg、tif、tiff。", ". Supported formats: bmp, png, jpg, jpeg, tif and tiff.");
            Add(map, "YOLO 文件夹图像序列已重置，下次从第一张开始。", "The YOLO folder image sequence was reset and will restart from the first image.");
            Add(map, "视觉平台文件夹图像序列已重置，下次从第一张开始。", "The visual-platform folder image sequence was reset and will restart from the first image.");
            Add(map, "选择需要依次处理的图像文件夹", "Select the image folder to process sequentially");
            Add(map, "图像文件夹为空。", "The image folder is empty.");
            Add(map, "图像文件夹不存在：", "The image folder does not exist: ");
            Add(map, "图像文件夹中没有支持的图像文件。", "The image folder contains no supported image files.");
            Add(map, "文件夹图像已全部运行，请点击“重置序列”后再运行。", "All folder images have been processed. Click Reset Sequence before running again.");
            Add(map, "内存 {0:0}%", "Memory {0:0}%");
            Add(map, "已打开VisionFlow模型训练中心。", "VisionFlow Model Training Center opened.");
            Add(map, "已为YOLO节点打开模型训练中心，完成并返回后将自动回填ONNX模型。",
                "Model Training Center opened for the YOLO node. The ONNX model will be filled in automatically after training.");
            Add(map, "自动加载方案完成，正在启动通讯触发。", "Automatic project loading completed. Starting communication trigger.");
            Add(map, "自动加载方案完成，正在进入生产运行界面。", "Automatic project loading completed. Opening production runtime.");
            Add(map, "相机操作失败", "Camera Operation Failed");
            Add(map, "请先选择光源控制器。", "Select a light controller first.");
            Add(map, "请先选择通信通道。", "Select a communication channel first.");
            Add(map, "没有启用的通信通道。", "No communication channel is enabled.");
            Add(map, "保存系统设置失败", "Failed to Save System Settings");
            Add(map, "权限配置缺失", "Access Configuration Missing");
            Add(map, "权限配置不完整", "Access Configuration Incomplete");
            Add(map, "机器码已复制。", "Machine code copied.");
            Add(map, "激活失败", "Activation Failed");
            Add(map, "激活成功，正在启动软件...", "Activation succeeded. Starting the application...");
            Add(map, "许可证无效。", "The license is invalid.");
            Add(map, "尚未安装许可证。", "No license is installed.");
            Add(map, "许可证格式不正确。", "The license format is invalid.");
            Add(map, "许可证签名无效，文件可能已被修改。", "The license signature is invalid; the file may have been modified.");
            Add(map, "该许可证不属于 VisionFlow Studio。", "This license is not for VisionFlow Studio.");
            Add(map, "该许可证与本机机器码不匹配。", "The license does not match this machine code.");
            Add(map, "许可证尚未生效，请检查系统时间。", "The license is not yet valid. Check the system time.");
            Add(map, "许可证已过期。", "The license has expired.");
            Add(map, "检测到系统时间回退，请校正时间；如仍失败请联系供应商。", "A system clock rollback was detected. Correct the time or contact the supplier.");
            Add(map, "许可证有效。", "The license is valid.");
        }
    }
}
