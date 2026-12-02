# VisionFlow Studio

[中文](#chinese) | [English](#english)

<a id="chinese"></a>

VisionFlow Studio 是一个面向工业检测项目的桌面流程平台，基于 **WPF + .NET Framework 4.8 + x64**，统一管理项目、工站、型号、相机、光源、视觉算法、深度学习、脚本、工业通信和生产运行界面。

项目可接入 VisionMaster 4.4、VisionPro 7.3、HALCON 18.11、Basler/Hikrobot/Dahua 工业相机、Controller SDK 光源控制器，以及 TCP/IP 和常用 PLC 协议。

## 主要能力

### 项目与流程

- 使用带密码认证加密的 `.vfsproj` 保存项目、工站、型号、相机、光源、通信、流程及生产界面配置。
- 一个工站/型号组合可包含多个独立流程，每个流程拥有自己的节点序列、触发条件和图像画面。
- 支持节点新增、复制、跨流程粘贴、删除与撤回、排序、启用/禁用、超时和错误策略。
- 支持工站、型号和流程的重命名；支持工站及流程深复制，并同步内部引用。
- 支持单次、连续、通讯触发、单步和从当前节点运行。

### 视觉平台与脚本

- VisionMaster：加载 `.sol`、选择流程、传入动态图像并读取公开输出。
- VisionPro：加载 `.vpp` CogToolBlock、设置图像输入、运行并读取基础类型输出。
- HALCON：运行 `.hdvp` 外部过程，支持 iconic/control 输入输出、内置脚本编辑以及同目录资源解析。
- VisionMaster、VisionPro、HALCON 均支持上游流程图像、单张离线图和按名称/修改时间排序的文件夹序列；每个节点独立维护读取位置，可循环或手动重置。
- VisionMaster 与 VisionPro 作为可选平台模块加载；未安装某个平台时，其余主程序能力仍可独立初始化。
- C# 高级脚本支持完整类、节点输入输出、外部 DLL、`using`、编译诊断、自动完成和参数提示。

### YOLO 深度学习

- 提供 Detection、Segment、Classification、Pose、OBB 五类 YOLO11 节点。
- 使用 x64 ONNX Runtime 推理，支持上游图像、单张文件和文件夹序列输入。
- 支持置信度、IoU、输入尺寸、最大检测数、类别过滤、NMS、框尺寸/面积、关键点、Top-K 和 OK/NG 规则。
- 输出任务化结果、检测数量、最高分、OK/NG、推理耗时、实际图像路径及统一图形叠加。
- 内置 WPF 数据集标注工具，可导出五种 Ultralytics YOLO 数据集结构。
- 独立模型训练中心负责环境检查、训练、最终验证、ONNX 导出和 `.vfmodel` 任务模型包生成。

生产检测电脑只需部署 ONNX Runtime，不需要 Python；使用训练中心的电脑需要 Python/Conda、Ultralytics、PyTorch、OpenCV 和 ONNX 导出依赖。

### 相机与光源

- 支持 Basler pylon 6、Hikrobot MVS 和 Dahua MVSDK 的设备发现、连接和采集。
- 支持曝光、增益、触发模式、触发源、像素格式、帧率和 UserSet。
- 相机按工站绑定，运行时校验设备身份，避免多工站流程误用同一设备。
- 支持 Ethernet/Serial 光源控制器、多通道亮度与开关测试。
- CameraGrabNode 可自动完成“设置亮度 → 点亮 → 等待稳定 → 采图 → 安全关灯”。
- LightControlNode 可在流程中独立控制多路光源。

光源 SDK 的配置和部署见 [光源控制器 SDK 集成说明](docs/光源控制器SDK集成与配置.md)。

### 工业通信与工程切换

- 支持 TCP/IP Client、TCP/IP Server、Siemens S7Net、Mitsubishi MC ASCII、Modbus TCP/RTU、Omron FINS TCP 和 Allen-Bradley EtherNet/IP。
- TCP 支持结束符帧和 1/2/4/8 字节长度头，处理拆包、粘包、UTF-8 文本和 JSON。
- 支持 JSONPath 字段提取、固定值/动态值结果组装、自动应答和请求连接定向回包。
- 多个流程可共享同一个 TCP Server，并根据报文内容选择唯一命中的流程。
- 支持断线重连后的安全结果回传；多个候选连接时拒绝误投。
- 工程切换使用全局、协议无关的模式映射；TCP/IP 兼容 `SetMode / RecipeMode` JSON 命令。
- Siemens S7Net、Mitsubishi MC ASCII、Modbus TCP/RTU、Omron FINS TCP、Allen-Bradley EtherNet/IP 可从指定地址读取模式 ID。例如配置 `DB7.0 / Int16` 后，PLC 写入 `1` 即切换到模式 1。
- `QueryStatus` 返回 Ready、Busy、Message、ProjectName 和当前 RecipeMode。

在“项目 → 工程模式映射”中配置映射及全局工程切换触发器。地址型协议会直接把读取值作为模式 ID；TCP/IP 通道会保持在线并处理 `SetMode`。工程切换独立于单个流程的运行触发，不需要拆分 TCP JSON 字段。示例见 [ProjectModeCatalog.example.json](VisionPrograms/ProjectModeCatalog.example.json)。映射文件不保存项目密码；无人值守切换使用系统设置中由 Windows 当前用户保护的密码。

### 图像与生产运行界面

- 每个流程维护独立图像文档，支持多画面、单画面和弹出窗口。
- 图像控件支持滚轮缩放、左键平移、适应窗口、1:1、坐标及像素值查看。
- VisionMaster、VisionPro、HALCON 和 YOLO 结果可统一显示文本、检测框、轮廓、关键点和旋转框。
- 运行界面设计器支持多页面、拖动、缩放、层级、锁定、预览和项目内持久化。
- 可配置图像、状态、数值、按钮、表格、日志、趋势、柱状图、仪表、统计、报警及操作员输入控件。
- 生产界面支持 F11 全屏、CPU/内存监控、生产统计和运行状态按钮。
- 可启用操作员、工程师和管理员三级权限；生产参数默认只读，授权后才能解锁或返回编辑器。

### 桌面体验

- WPF 三栏工作区，主要区域支持拖动调整。
- 工业风格确认窗口、统一应用图标、独立“关于”窗口和中英文即时切换。
- 完整用户手册同时提供 HTML 和 CHM；主窗口按 F1 可直接打开。
- 界面运行日志异步按日写入 `RunData/Logs/VisionFlowStudio_yyyyMMdd.log`（UTF-8）；界面仍保留最近 300 条。
- 主窗口快捷键：

| 快捷键 | 功能 |
| --- | --- |
| `Ctrl+N` / `Ctrl+O` / `Ctrl+S` | 新建、打开、保存项目 |
| `Ctrl+Shift+N` / `Ctrl+Shift+O` / `Ctrl+Shift+S` | 新建、打开、保存流程 |
| `Ctrl+Z` | 撤回最近一次节点删除 |
| `F5` | 进入生产运行界面 |
| `F1` | 打开用户手册 |

## 项目结构

```text
src/
├─ VisionFlowStudio.Core/           # 平台无关模型、流程及运行界面定义
├─ VisionFlowStudio.App/            # WPF 主程序、编辑器和生产界面
├─ VisionFlowStudio.Cameras/        # Basler/Hikrobot/Dahua 相机适配器
├─ VisionFlowStudio.Lighting/       # 光源控制器与采图联动
├─ VisionFlowStudio.Communications/ # TCP/IP 与 PLC 通信
├─ VisionFlowStudio.VisionMaster/   # VisionMaster 4.4 适配器和调试窗口
├─ VisionFlowStudio.VisionPro/      # Cognex VisionPro 适配器和调试窗口
├─ VisionFlowStudio.Halcon/         # HALCON HDevEngine 适配器
├─ VisionFlowStudio.DeepLearning/   # ONNX Runtime、YOLO 后处理和数据集格式
├─ VisionFlowStudio.Scripting/      # C# 高级脚本运行与编辑支持
├─ VisionFlowStudio.Licensing/      # 本机授权校验
└─ VisionFlowStudio.Trainer/        # 独立 YOLO11 训练与模型导出程序

tests/VisionFlowStudio.SmokeTests/  # SDK、流程、通信和 UI 冒烟测试
tools/VisionFlowStudio.LicenseTool/ # 内部许可证签发工具
VisionPrograms/                     # 示例及现场视觉程序目录
```

## 构建要求

- Windows x64
- Visual Studio 2022 与 .NET Framework 4.8 Developer Pack
- NuGet 包还原能力
- 需要构建对应适配器时安装相匹配的 VisionMaster、VisionPro 和 HALCON SDK
- 需要光源功能时，从已授权的厂家 SDK 中提供 `ControllerDllCSharp.dll`、`CommonToolDll.dll`、`ControllerDll.dll` 和 `sControllerDll.dll`

厂家 DLL 不包含在公开仓库中。默认 Release x64 构建：

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe" `
  VisionFlowStudio.sln /t:Build /p:Configuration=Release /p:Platform=x64 /m
```

### 第三方 SDK 路径配置

各模块的厂家 SDK 引用路径统一放在仓库根目录的 `Directory.Build.props` 中，构建时按常见安装位置自动探测，不需要每个开发机改 csproj。需要指向其它版本时可用 MSBuild 属性覆盖：

```powershell
dotnet build VisionFlowStudio.sln /p:HalconSdkDir="C:\Program Files\MVTec\HALCON-18.11-Progress\bin\dotnet35"
```

| 属性 | 对应 SDK |
| --- | --- |
| `HalconSdkDir` | HALCON 的 `bin\dotnet35`（必填，含 `halcondotnet.dll` 与 `hdevenginedotnet.dll`） |
| `VisionProSdkDir` | VisionPro `ReferencedAssemblies`（可选） |
| `VisionMasterSdkDir` | VisionMaster 4.4 `Development\V4.x\ComControls\Assembly`（可选） |
| `BaslerSdkDir` / `HikrobotSdkDir` / `DahuaSdkDir` | 相机 SDK（可选） |
| `ControllerSdkDir` | 光源控制器 SDK，默认 `lib\ControllerSdk.4.0.0.1\x64`（可选） |

可选 SDK 缺失时不会中断构建：对应适配器改用 `SdkFallback` 中的占位实现，程序正常运行并在状态栏提示该平台不可用，补齐 SDK 后重新构建即可自动启用。HALCON 是主程序必需项，缺失时会给出明确的构建错误。VisionPro 需与主程序同为 x64，32 位 VisionPro 引用会产生 `CS8012` 警告且运行时无法加载。

输出目录：

```text
src/VisionFlowStudio.App/bin/Release/net48/
```

## 快速开始

1. 启动 `VisionFlowStudio.exe`，完成软件授权。
2. 新建项目，在“项目 → 型号 / 工位 / 相机 / 光源 / 通信配置”中建立生产结构。
3. 在工站和型号下新建流程，按执行顺序添加采图、视觉、判定、脚本和通信节点。
4. 使用右侧属性区配置节点；数据源和输出优先从下拉列表选择。
5. 先单步验证节点，再执行单次运行；确认稳定后启用连续或通讯触发。
6. 使用“运行界面设计器”配置生产页面，按 F5 进入生产运行界面。
7. 保存为加密 `.vfsproj`，并妥善保管项目密码及视觉程序文件。

详细操作见 [用户手册](src/VisionFlowStudio.App/Help/manual.html)。

## 冒烟测试

构建后可以按模块运行测试程序：

```powershell
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --structure-editing
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --communication-only
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --mode-commands
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --lighting
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --deep-learning-smoke
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --runtime-ui
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --localization
```

涉及真实相机、SOL、VPP、HDVP 或 ONNX 的测试需要相应硬件、授权和测试文件。

## 帮助文档

HTML 源文件位于 `src/VisionFlowStudio.App/Help/`。安装 Microsoft HTML Help Workshop 后可重新生成 CHM：

```powershell
& src\VisionFlowStudio.App\Help\BuildHelp.ps1
```

生成的 `VisionFlowStudio.chm` 会在构建时复制到程序的 `Help` 目录，主窗口可通过“帮助 → 用户手册”或 F1 打开。

## 公开仓库注意事项

- 不要提交许可证私钥、`license-admin/`、`.vfslic`、本机激活数据、日志、缓存和构建输出。
- VisionMaster、VisionPro、HALCON、相机及光源厂家 SDK/运行库遵循各自许可证，不由本仓库许可证授权再分发。
- 提交 `VisionPrograms` 下的 `.sol`、`.vpp`、`.hdvp`、模型和加密项目之前，确认它们是允许公开的样例，不包含客户工艺或现场参数。
- 光源厂家 DLL 已由 `.gitignore` 排除；克隆后需从获得授权的 SDK 中补齐。

## License

本仓库源码使用 [GNU General Public License v3.0](LICENSE)。第三方商业 SDK、模型和运行库不包含在该许可授权范围内。

---

<a id="english"></a>

# English

[Back to Chinese](#chinese)

VisionFlow Studio is a desktop workflow platform for industrial inspection. It is built with **WPF, .NET Framework 4.8, and x64**, and provides unified management for projects, stations, product models, cameras, lighting controllers, vision algorithms, deep learning, scripts, industrial communication, and production dashboards.

The platform can integrate VisionMaster 4.4, VisionPro 7.3, HALCON 18.11, Basler/Hikrobot/Dahua industrial cameras, Controller SDK lighting devices, TCP/IP, and commonly used PLC protocols.

## Features

### Projects and workflows

- Save projects, stations, product models, cameras, lighting, communication, workflows, and production UI layouts in password-authenticated encrypted `.vfsproj` files.
- Define multiple independent workflows for each station/model combination, each with its own node sequence, trigger settings, and image view.
- Add, copy, paste across workflows, delete, undo deletion, reorder, enable, or disable nodes, with configurable timeout and error policies.
- Rename stations, product models, and workflows; deep-copy stations and workflows while keeping internal references consistent.
- Run workflows once, continuously, from communication triggers, one node at a time, or from the selected node.

### Vision platforms and scripting

- VisionMaster: load `.sol` solutions, select procedures, provide dynamic image inputs, and read published outputs.
- VisionPro: load `.vpp` CogToolBlocks, assign image inputs, execute tools, and read primitive outputs.
- HALCON: execute `.hdvp` external procedures with iconic/control inputs and outputs, built-in script editing, and automatic sidecar-resource resolution.
- VisionMaster, VisionPro, and HALCON accept upstream flow images, one offline image, or a folder sequence sorted by name or modification time. Each node keeps its own cursor and supports looping or manual reset.
- VisionMaster and VisionPro are loaded as optional platform modules, allowing the rest of the application to initialize when one platform is unavailable.
- Advanced C# scripting supports full classes, node inputs and outputs, external DLLs, `using` directives, compilation diagnostics, completion, and signature help.

### YOLO deep learning

- Five YOLO11 task nodes: Detection, Segmentation, Classification, Pose, and OBB.
- x64 ONNX Runtime inference with upstream images, single image files, or ordered folder sequences.
- Configurable confidence, IoU, input size, maximum detections, class filtering, NMS, box size/area limits, keypoint thresholds, Top-K, and OK/NG rules.
- Task-specific results plus detection counts, maximum score, OK/NG state, inference time, actual image path, and unified graphical overlays.
- A built-in WPF annotation tool that exports all five Ultralytics YOLO dataset formats.
- A separate model-training application for environment checks, training, final validation, ONNX export, and task-aware `.vfmodel` packaging.

Production inspection computers only require ONNX Runtime and do not need Python. Computers used for training require Python or Conda, Ultralytics, PyTorch, OpenCV, and the ONNX export dependencies.

### Cameras and lighting

- Device discovery, connection, and acquisition for Basler pylon 6, Hikrobot MVS, and Dahua MVSDK cameras.
- Exposure, gain, trigger mode, trigger source, pixel format, frame rate, and UserSet configuration.
- Station-specific camera binding and runtime identity checks to prevent workflows from using the wrong device.
- Ethernet and serial lighting controllers with multi-channel brightness and power tests.
- CameraGrabNode can perform the complete sequence: set brightness, turn lights on, wait for stabilization, acquire an image, and safely turn lights off.
- LightControlNode provides independent multi-channel lighting control inside a workflow.

See the [lighting controller SDK integration guide](docs/光源控制器SDK集成与配置.md) for configuration and deployment details.

### Industrial communication and project switching

- TCP/IP Client, TCP/IP Server, Siemens S7Net, Mitsubishi MC ASCII, Modbus TCP/RTU, Omron FINS TCP, and Allen-Bradley EtherNet/IP.
- Terminator framing and 1/2/4/8-byte length prefixes, including fragmented/combined packet handling, UTF-8 text, and JSON payloads.
- JSONPath field extraction, constant/dynamic result composition, automatic responses, and replies routed to the requesting connection.
- Multiple workflows can share one TCP server and select exactly one workflow from message content.
- Safe result delivery after reconnection; ambiguous connection candidates are rejected to prevent misrouting.
- Project switching uses a global, protocol-neutral mode catalog. TCP/IP remains compatible with the `SetMode / RecipeMode` JSON command.
- Siemens S7Net, Mitsubishi MC ASCII, Modbus TCP/RTU, Omron FINS TCP, and Allen-Bradley EtherNet/IP can read the mode ID from a configured address. For example, with `DB7.0 / Int16`, writing `1` switches to mode 1.
- `QueryStatus` returns Ready, Busy, Message, ProjectName, and the active RecipeMode.

Configure both the mappings and the global project-switch trigger under Project → Project Mode Mapping. Address-based protocols use the value read from the configured address directly as the mode ID; a TCP/IP channel remains online and processes `SetMode`. Project switching is independent of any single workflow trigger and does not require TCP field extraction. See [ProjectModeCatalog.example.json](VisionPrograms/ProjectModeCatalog.example.json) for an example. The catalog never stores project passwords. Unattended switching uses the password protected for the current Windows user in System Settings.

### Imaging and production dashboards

- One independent image document per workflow, with multi-view, single-view, and detached windows.
- Mouse-wheel zoom, left-button pan, fit-to-window, 1:1 view, coordinates, and pixel-value inspection.
- Unified text, bounding-box, contour, keypoint, and oriented-box overlays from VisionMaster, VisionPro, HALCON, and YOLO.
- A multi-page production UI designer with drag, resize, z-order, locking, preview, and project-level persistence.
- Image, status, value, button, table, log, trend, bar chart, gauge, statistics, alarm, and operator-input controls.
- F11 full screen, CPU/memory monitoring, production statistics, and visible run-mode states.
- Optional Operator, Engineer, and Administrator roles. Production parameters stay read-only until an authorized user unlocks them.

### Desktop experience

- Resizable WPF three-pane workspace.
- Application-themed confirmation dialogs, consistent application icons, a dedicated About window, and live Chinese/English switching.
- HTML and CHM user documentation, available from Help → User Manual or by pressing F1.
- Runtime messages are asynchronously persisted as daily UTF-8 files under `RunData/Logs/VisionFlowStudio_yyyyMMdd.log`; the UI still keeps the latest 300 entries.
- Main-window shortcuts:

| Shortcut | Action |
| --- | --- |
| `Ctrl+N` / `Ctrl+O` / `Ctrl+S` | Create, open, or save a project |
| `Ctrl+Shift+N` / `Ctrl+Shift+O` / `Ctrl+Shift+S` | Create, open, or save a workflow |
| `Ctrl+Z` | Undo the most recent node deletion |
| `F5` | Open the production dashboard |
| `F1` | Open the user manual |

## Repository layout

```text
src/
├─ VisionFlowStudio.Core/           # Platform-independent models, workflows, and runtime UI definitions
├─ VisionFlowStudio.App/            # WPF application, editors, and production dashboard
├─ VisionFlowStudio.Cameras/        # Basler/Hikrobot/Dahua camera adapters
├─ VisionFlowStudio.Lighting/       # Lighting controllers and acquisition sequencing
├─ VisionFlowStudio.Communications/ # TCP/IP and PLC communication
├─ VisionFlowStudio.VisionMaster/   # VisionMaster 4.4 adapter and debugger
├─ VisionFlowStudio.VisionPro/      # Cognex VisionPro adapter and debugger
├─ VisionFlowStudio.Halcon/         # HALCON HDevEngine adapter
├─ VisionFlowStudio.DeepLearning/   # ONNX Runtime, YOLO post-processing, and dataset formats
├─ VisionFlowStudio.Scripting/      # Advanced C# scripting runtime and editor support
├─ VisionFlowStudio.Licensing/      # Machine-bound license validation
└─ VisionFlowStudio.Trainer/        # Separate YOLO11 training and model-export application

tests/VisionFlowStudio.SmokeTests/  # SDK, workflow, communication, and UI smoke tests
tools/VisionFlowStudio.LicenseTool/ # Internal license-issuing tool
VisionPrograms/                     # Sample and deployment-specific vision programs
```

## Build requirements

- Windows x64
- Visual Studio 2022 and the .NET Framework 4.8 Developer Pack
- NuGet package restore access
- Matching VisionMaster, VisionPro, and HALCON SDK installations when building their adapters
- For lighting support, authorized copies of `ControllerDllCSharp.dll`, `CommonToolDll.dll`, `ControllerDll.dll`, and `sControllerDll.dll`

Vendor DLLs are not included in the public repository. The default Release x64 build command is:

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe" `
  VisionFlowStudio.sln /t:Build /p:Configuration=Release /p:Platform=x64 /m
```

### Vendor SDK path configuration

All vendor SDK references are resolved in the repository root `Directory.Build.props`, so no per-machine csproj edits are needed. Override any path from the command line:

```powershell
dotnet build VisionFlowStudio.sln /p:HalconSdkDir="C:\Program Files\MVTec\HALCON-18.11-Progress\bin\dotnet35"
```

| Property | SDK |
| --- | --- |
| `HalconSdkDir` | HALCON `bin\dotnet35` (required; contains `halcondotnet.dll` and `hdevenginedotnet.dll`) |
| `VisionProSdkDir` | VisionPro `ReferencedAssemblies` (optional) |
| `VisionMasterSdkDir` | VisionMaster 4.4 `Development\V4.x\ComControls\Assembly` (optional) |
| `BaslerSdkDir` / `HikrobotSdkDir` / `DahuaSdkDir` | Camera SDKs (optional) |
| `ControllerSdkDir` | Lighting controller SDK, defaults to `lib\ControllerSdk.4.0.0.1\x64` (optional) |

A missing optional SDK never breaks the build: the adapter falls back to a placeholder implementation under `SdkFallback`, the application still starts and reports the platform as unavailable, and the full adapter is used again once the SDK is present. HALCON is required by the main application and fails the build with an explicit message when absent. VisionPro must be x64 to match the application; referencing a 32-bit VisionPro raises a `CS8012` warning and cannot load at runtime.

Build output:

```text
src/VisionFlowStudio.App/bin/Release/net48/
```

## Quick start

1. Start `VisionFlowStudio.exe` and complete software activation.
2. Create a project and define product models, stations, cameras, lighting, and communication channels under Project → Model / Station / Camera / Lighting / Communication Configuration.
3. Create workflows for the required station/model combinations and add acquisition, vision, judgment, scripting, and communication nodes in execution order.
4. Configure nodes in the property panel. Prefer selectable data sources and outputs over manually typed keys.
5. Validate individual nodes first, then run the whole workflow once. Enable continuous or communication-triggered operation after verification.
6. Configure production pages in the Runtime UI Designer and press F5 to enter production mode.
7. Save the encrypted `.vfsproj` project and securely retain its password and related vision-program files.

See the [user manual](src/VisionFlowStudio.App/Help/manual.html) for detailed operation instructions.

## Smoke tests

After building, run tests by feature area:

```powershell
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --structure-editing
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --communication-only
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --mode-commands
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --lighting
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --deep-learning-smoke
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --runtime-ui
tests\VisionFlowStudio.SmokeTests\bin\Release\net48\VisionFlowStudio.SmokeTests.exe --localization
```

Tests that use physical cameras, SOL, VPP, HDVP, or ONNX files require the corresponding hardware, licenses, and test assets.

## Help documentation

The HTML sources are located in `src/VisionFlowStudio.App/Help/`. After installing Microsoft HTML Help Workshop, rebuild the CHM file with:

```powershell
& src\VisionFlowStudio.App\Help\BuildHelp.ps1
```

The generated `VisionFlowStudio.chm` is copied into the application's `Help` directory during the build. Open it from Help → User Manual or press F1 in the main window.

## Public repository notes

- Do not commit license private keys, `license-admin/`, `.vfslic` files, local activation data, logs, caches, or build output.
- VisionMaster, VisionPro, HALCON, camera, and lighting SDK/runtime files remain subject to their vendor licenses and are not made redistributable by this repository's license.
- Before committing `.sol`, `.vpp`, `.hdvp`, model, or encrypted project files from `VisionPrograms`, verify that they are publishable samples and contain no customer processes or deployment parameters.
- Lighting vendor DLLs are excluded by `.gitignore`; restore them from an authorized SDK after cloning.

## License

The repository source code is licensed under the [GNU General Public License v3.0](LICENSE). Third-party commercial SDKs, models, and runtime files are outside the scope of that license.
