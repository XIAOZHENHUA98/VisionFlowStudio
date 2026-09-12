# VisionFlow Studio

独立的工业视觉流程平台项目，技术栈为 **WPF + .NET Framework 4.8 + x64**，统一接入 VisionMaster 4.4、VisionPro 7.3 与 HALCON 18.11。

## 为什么采用 WPF

- WPF 使用设备无关单位、Grid 与可伸缩布局，多 DPI 和窗口缩放时不容易出现 WinForms 的控件错位。
- VisionMaster 4.4 官方 C# 示例基于 .NET Framework，进程内接入兼容性高。
- VisionMaster/VisionPro 的 WinForms 控件后续仍可通过 `WindowsFormsHost` 嵌入。
- 流程卡片、时间线、主题与后续节点画布更适合用 WPF 实现。

## 当前功能

- 文件、项目、流程、运行、工具和帮助主菜单。
- 流程 JSON 新建、打开、保存和另存为。
- 节点添加、复制、删除、上移、下移、启用和禁用。
- 节点名称、类型、类别、平台、超时、错误策略和参数表编辑。
- 全部运行、单步运行、从当前节点运行和停止。
- Delay、SetValue、LimitJudge、Log 与 VisionMasterProcedure 通用节点。
- VisionPro ToolBlock 节点：加载 VPP、设置图像输入、运行并读取 OK 输出。
- HALCON Procedure 节点：加载 HDVP、设置 iconic/control 输入并读取结果。
- 五类 YOLO11 节点：目标检测、实例分割、图像分类、关键点和旋转框 OBB。节点加载匹配任务的 ONNX 模型，接收相机帧、单张图像或文件夹图像序列，并输出任务化结果、统一画面叠加、实际图像路径、OK/NG 和推理耗时。
- YOLO 工业运行参数：置信度、IoU、输入尺寸、最大检测数、类别过滤、框尺寸/面积过滤、类别无关 NMS、关键点阈值、分类 Top-K/OK 类别和 NG 条件。
- 内置 WPF 数据集标注工具：按任务切换矩形、多边形、整图类别、对象框+关键点及四点旋转框；支持撤销/重做、负样本、Labelme JSON 保存，并导出五种 Ultralytics YOLO 数据集结构。
- 独立进程的 VisionFlow 模型训练中心：可选择五种 YOLO11 任务及对应基础模型，检查环境、训练、最终验证、ONNX导出和 `.vfmodel` 任务模型包生成；从节点打开时会自动带入任务，完成后回填 ONNX。
- 元数据驱动的节点目录与选择窗口；节点默认参数由定义生成，不再由界面写死。
- Basler pylon 6、海康 MVS、大华 MVSDK 相机枚举、连接和单帧采集。
- 型号、工位、相机配置的新增、删除、编辑及项目 JSON 持久化。
- 专业图像视窗：滚轮缩放、左键拖动、适应、1:1、实时坐标与灰度。
- 选中图像/相机节点时联动显示其输入或最近采集图像。
- 工具菜单包含相机管理、平台状态和运行数据目录；帮助菜单包含快速入门。
- 响应式三栏工程界面，所有主要区域支持 GridSplitter 调整。
- 检测 VisionMaster 4.4 SDK 安装状态。
- 加载 `.sol` 并读取其中的流程列表。
- 选择流程并运行。
- 可选 BMP/PNG/JPG/TIFF 图像输入，并转为 VisionMaster `ImageBaseData`。
- 校验流程是否发布指定 IMAGE 动态输入。
- 读取指定整型 OK 输出；留空时使用 `VmProcedure.IsRunOK`。
- 返回统一的 OK / NG / Error、VM 原生耗时和错误码。
- 结果写入统一 `VisionContext`，便于后续流程节点复用。

## 项目结构

```text
src/
├─ VisionFlowStudio.Core/          # 平台无关模型与接口
├─ VisionFlowStudio.VisionMaster/  # VisionMaster 4.4 进程内适配器
├─ VisionFlowStudio.VisionPro/     # Cognex VisionPro ToolBlock 适配器
├─ VisionFlowStudio.Halcon/        # HALCON HDevEngine 适配器
├─ VisionFlowStudio.DeepLearning/  # ONNX Runtime、YOLO预处理/后处理与数据集格式
├─ VisionFlowStudio.Trainer/       # 独立YOLO11训练、验证、ONNX导出与模型打包程序
├─ VisionFlowStudio.Cameras/       # Basler/Hikrobot/Dahua 相机适配器
└─ VisionFlowStudio.App/           # WPF 主程序
```

## 编译与运行

环境要求：

- Visual Studio 2022 或 .NET SDK
- .NET Framework 4.8 Developer Pack
- VisionMaster 4.4.0，默认安装在 `C:\Program Files\VisionMaster4.4.0`
- x64 运行环境及对应 VisionMaster 授权
- YOLO节点使用随程序部署的 x64 ONNX Runtime；运行时选择训练导出的 `.onnx` 模型，不要求目标机安装 Python/Conda
- 使用模型训练中心的电脑需要Python/Conda、Ultralytics、PyTorch、OpenCV及ONNX导出依赖；生产检测电脑如果不训练模型，仍不需要Python环境

```powershell
dotnet build VisionFlowStudio.sln -c Debug
dotnet run --project src\VisionFlowStudio.App\VisionFlowStudio.App.csproj
```

不启动 UI 的 SDK/Solution 自检：

```powershell
dotnet run --project tests\VisionFlowStudio.SmokeTests -- VisionPrograms\2DInspection.sol
```

## Whole-project mode switching

For large model sets, keep one encrypted `.vfsproj` and its vision assets in each subfolder of `VisionPrograms`. Configure the global mapping from **Project → Project Mode Mapping**. The runtime file `VisionPrograms/ProjectModeCatalog.json` maps the external `RecipeMode` number to a complete project such as `Mode_002/Model_002.vfsproj`.

`SetMode` validates and loads the target project while preserving the live TCP transport and global communication definitions. `QueryStatus` reports `ProjectName` and the current `RecipeMode`. Passwords are never stored in the catalog; unattended switching uses the Windows-protected project password configured in System Settings.

首次测试：

1. 选择一个 `.sol` 文件并点击“加载 Solution”。
2. 选择 Solution 内的流程。
3. 如流程需要外部图像，选择测试图像并填写已发布的动态输入名。
4. 填写整型 OK 输出名，例如 `IsOK`；如果流程没有该输出，可以留空。
5. 点击“运行流程”，查看统一结果、耗时和 VM 错误码。

## 下一步

1. 加入 VisionMaster 原生流程编辑控件 `VmMainViewConfigControl`。
2. 将 VisionMaster 调用封装成正式 `IFlowNode`。
3. 完成项目/型号/工位 JSON 配置。
4. 接入海康相机、PLC 与生产运行界面。
