using System.Collections.Generic;

namespace VisionFlowStudio.App
{
    public static partial class LocalizationService
    {
        private static void AddManagementTranslations(IDictionary<string, string> map)
        {
            Add(map, "型号 / 工位 / 相机 / 光源 / 通信配置管理", "Recipe / Station / Camera / Light / Communication Manager");
            Add(map, "产品编码", "Product Code");
            Add(map, "型号管理", "Recipe Management");
            Add(map, "工位管理", "Station Management");
            Add(map, "相机名称", "Camera Name");
            Add(map, "所属工站", "Station");
            Add(map, "厂商", "Vendor");
            Add(map, "设备ID/序列号", "Device ID / Serial Number");
            Add(map, "光源控制器", "Light Controller");
            Add(map, "通道=亮度", "Channel=Brightness");
            Add(map, "亮灯等待ms", "Light Stabilization (ms)");
            Add(map, "采图后关灯", "Turn Off After Acquisition");
            Add(map, "相机配置", "Camera Configuration");
            Add(map, "连接方式", "Connection");
            Add(map, "IP地址", "IP Address");
            Add(map, "超时(s)", "Timeout (s)");
            Add(map, "串口号", "Serial Port");
            Add(map, "＋ 新增", "+ Add");
            Add(map, "工程模式映射", "Project Mode Mapping");
            Add(map, "外部模式值映射到完整 .vfsproj。TCP/IP 使用 SetMode / RecipeMode；S7、三菱、Modbus、欧姆龙、AB 等协议统一读取指定地址的模式值。映射文件不保存密码。",
                "External mode values map to complete .vfsproj files. TCP/IP uses SetMode / RecipeMode; S7, Mitsubishi, Modbus, Omron, AB, and other address-based protocols read the mode value from a configured address. Passwords are not stored in the mapping.");
            Add(map, "全局工程切换触发器", "Global Project Switch Trigger");
            Add(map, "启用独立监听", "Enable Independent Listener");
            Add(map, "轮询周期 (ms)", "Polling Interval (ms)");
            Add(map, "例如 Siemens S7：DB7.0；TCP/IP 使用 SetMode 时忽略此项。",
                "Example for Siemens S7: DB7.0. This field is ignored when TCP/IP uses SetMode.");
            Add(map, "地址型协议会把读取值直接作为工程模式 ID：例如 Siemens S7 通道读取 DB7.0 (Int16)，PLC 写入 1 即切换到模式 1。TCP/IP 仍发送 JSON：{\"CmdId\":1,\"Command\":\"SetMode\",\"RecipeMode\":1}。切换前会检查流程状态、未保存修改、密码和目标工程文件。",
                "Address-based protocols use the value read from the configured address directly as the project mode ID. For example, read DB7.0 (Int16) on a Siemens S7 channel; writing 1 switches to mode 1. TCP/IP still sends JSON: {\"CmdId\":1,\"Command\":\"SetMode\",\"RecipeMode\":1}. Before switching, the application checks flow state, unsaved changes, the password, and target project files.");
            Add(map, "工程切换监听未启用", "Project switch listener is disabled");
            Add(map, "工程切换通道不存在或未启用：", "Project switch channel does not exist or is disabled: ");
            Add(map, "工程切换监听中：TCP JSON SetMode / RecipeMode", "Project switch listener: TCP JSON SetMode / RecipeMode");
            Add(map, "工程切换监听中：", "Project switch listener: ");
            Add(map, "工程切换 TCP 通道未就绪：", "Project switch TCP channel is not ready: ");
            Add(map, "工程切换读取失败：", "Project switch read failed: ");
            Add(map, "工程切换值无效：", "Invalid project switch value: ");
            Add(map, "工程切换等待流程结束：请求模式 ", "Project switch is waiting for the flow to finish; requested mode ");
            Add(map, "工程切换模式 ", "Project switch mode ");
            Add(map, " 失败：", " failed: ");
            Add(map, "当前模式 ", "active mode ");
            Add(map, "已切换到模式 ", "switched to mode ");
            Add(map, "＋ 新增映射", "+ Add Mapping");
            Add(map, "添加当前工程", "Add Current Project");
            Add(map, "选择工程...", "Select Project...");
            Add(map, "重新加载", "Reload");
            Add(map, "模式编号", "Mode Number");
            Add(map, "显示名称", "Display Name");
            Add(map, "工程路径（相对 VisionPrograms）", "Project Path (relative to VisionPrograms)");
            Add(map, "＋ 新增通道", "+ Add Channel");
            Add(map, "TCP/IP 支持结束符和长度头分帧；Payload 可选文本字段或 JSON。长度头模式会按字节长度循环拼包。",
                "TCP/IP supports delimiter and length-prefixed framing. Payload can use text fields or JSON. Length-prefixed mode assembles frames by byte length.");
            Add(map, "PLC型号", "PLC Model");
            Add(map, "IP/主机", "IP / Host");
            Add(map, "站号", "Station Number");
            Add(map, "文本编码", "Text Encoding");
            Add(map, "帧格式", "Frame Format");
            Add(map, "负载格式", "Payload Format");
            Add(map, "长度头字节", "Length Header Bytes");
            Add(map, "字节序", "Byte Order");
            Add(map, "最大帧字节", "Maximum Frame Bytes");
            Add(map, "重连回传窗口(ms)", "Reconnect Replay Window (ms)");
            Add(map, "字段分隔符", "Field Delimiter");
            Add(map, "发送结束符", "Send Terminator");
            Add(map, "接收结束符", "Receive Terminator");
            Add(map, "TCP JSON 自动应答", "TCP JSON Auto Reply");
            Add(map, "＋ 添加规则", "+ Add Rule");
            Add(map, "删除规则", "Remove Rule");
            Add(map, "匹配JSON路径", "Match JSON Path");
            Add(map, "方式", "Mode");
            Add(map, "应答JSON模板（{{路径}}引用请求）", "Reply JSON Template ({{path}} references request)");
            Add(map, "应答后消费", "Consume After Reply");
            Add(map, "工业相机管理", "Industrial Camera Manager");
            Add(map, "刷新设备", "Refresh Devices");
            Add(map, "采集一帧", "Grab One Frame");
            Add(map, "实时显示", "Live View");
            Add(map, "应用并绑定", "Apply and Bind");
            Add(map, "点击“刷新设备”枚举 Basler、海康和大华相机。", "Click “Refresh Devices” to enumerate Basler, Hikrobot and Dahua cameras.");
            Add(map, "设备", "Device");
            Add(map, "序列号", "Serial Number");
            Add(map, "设备ID", "Device ID");
            Add(map, "曝光时间 (μs)", "Exposure Time (μs)");
            Add(map, "增益", "Gain");
            Add(map, "触发模式", "Trigger Mode");
            Add(map, "触发源", "Trigger Source");
            Add(map, "像素格式", "Pixel Format");
            Add(map, "启用采集帧率", "Enable Acquisition Frame Rate");
            Add(map, "采集帧率 (fps)", "Acquisition Frame Rate (fps)");
            Add(map, "相机用户配置", "Camera User Set");
            Add(map, "停止实时", "Stop Live View");
            Add(map, "＋ 新增控制器", "+ Add Controller");
            Add(map, "点亮通道", "Turn On Channels");
            Add(map, "关闭通道", "Turn Off Channels");
            Add(map, "断开连接", "Disconnect");
            Add(map, "测试通道：", "Test Channels:");
            Add(map, "连接超时(s)", "Connection Timeout (s)");
            Add(map, "格式：通道=亮度；多个通道用分号分隔，例如 1=100;2=200", "Format: channel=brightness; separate channels with semicolons, for example 1=100;2=200");
            Add(map, "每个工站可配置多个控制器；相机的“通道=亮度”支持 1=100;2=200。采图节点默认点亮后等待 300 ms。",
                "Each station can have multiple controllers. Camera Channel=Brightness supports 1=100;2=200. The acquisition node waits 300 ms after lighting by default.");

            Add(map, "生产运行权限", "Production Runtime Access");
            Add(map, "进入生产运行后默认使用操作员权限，避免现场人员误改流程参数。密码仅保存在本机当前 Windows 用户下。",
                "Production runtime starts with Operator access to prevent accidental parameter changes. Passwords are stored only for the current Windows user.");
            Add(map, "启用生产权限管理", "Enable Production Access Control");
            Add(map, "启用后，修改生产参数、返回编辑器和关闭生产窗口均需工程师或管理员验证。",
                "When enabled, editing production parameters, returning to the editor and closing the production window require Engineer or Administrator verification.");
            Add(map, "角色说明", "Role Descriptions");
            Add(map, "运行、停止、查看结果；参数只读。", "Run, stop and view results; parameters are read-only.");
            Add(map, "解锁生产参数并返回编辑器。", "Unlock production parameters and return to the editor.");
            Add(map, "拥有工程师权限，并可修改权限设置。", "Includes Engineer permissions and can change access settings.");
            Add(map, "工程师密码（可选）", "Engineer Password (Optional)");
            Add(map, "新密码", "New Password");
            Add(map, "确认密码", "Confirm Password");
            Add(map, "管理员密码（启用权限管理时必填）", "Administrator Password (required when access control is enabled)");
            Add(map, "密码至少 6 个字符。留空表示保持原密码不变。", "Passwords must contain at least 6 characters. Leave empty to keep the existing password.");
            Add(map, "生产权限验证", "Production Access Verification");
            Add(map, "身份", "Role");
            Add(map, "验证成功后，本次生产会话可修改参数并返回编辑器。", "After verification, this production session can edit parameters and return to the editor.");
            Add(map, "验证并解锁", "Verify and Unlock");
            Add(map, "此操作需要更高权限，请验证身份。", "This action requires elevated access. Verify your identity.");
            Add(map, "安全确认", "Safety Confirmation");
            Add(map, "ESC 取消", "ESC Cancel");
            Add(map, "节点删除确认", "Node Deletion Confirmation");
            Add(map, "流程安全确认", "Flow Safety Confirmation");
            Add(map, "删除流程节点", "Delete Flow Node");
            Add(map, "确认删除节点“", "Delete node “");
            Add(map, "”吗？", "”?");
            Add(map, "删除后可使用 Ctrl+Z 撤回。", "You can undo the deletion with Ctrl+Z.");
            Add(map, "退出 VisionFlow Studio", "Exit VisionFlow Studio");
            Add(map, "项目安全确认", "Project Safety Confirmation");
            Add(map, "保存当前项目后退出？", "Save the current project before exiting?");
            Add(map, "未保存的流程、参数和运行界面修改可能会丢失。", "Unsaved flows, parameters and runtime UI changes may be lost.");
            Add(map, "保存并退出：写入当前项目后关闭\n不保存退出：放弃本次未保存修改\n取消：返回流程编辑器",
                "Save and Exit: save the current project, then close\nExit Without Saving: discard unsaved changes\nCancel: return to the flow editor");
            Add(map, "保存并退出", "Save and Exit");
            Add(map, "不保存退出", "Exit Without Saving");
            Add(map, "VisionFlow Studio - 软件激活", "VisionFlow Studio - Software Activation");
            Add(map, "软件尚未激活", "Software Is Not Activated");
            Add(map, "请复制本机机器码并发送给软件供应商，收到许可证后粘贴或导入完成激活。",
                "Copy this machine code and send it to the software supplier. Paste or import the license you receive to activate the software.");
            Add(map, "本机机器码", "Machine Code");
            Add(map, "复制机器码", "Copy Machine Code");
            Add(map, "许可证密钥", "License Key");
            Add(map, "导入许可证文件...", "Import License File...");
            Add(map, "激活", "Activate");
            Add(map, "等待输入许可证。机器码不会因修改 IP 或更换网卡而变化。", "Waiting for a license. The machine code does not change when the IP address or network adapter changes.");
            Add(map, "关于 VisionFlow Studio", "About VisionFlow Studio");
            Add(map, "工业视觉流程与设备通讯平台", "Industrial vision workflow and device communication platform");
            Add(map, "本机机器码：", "Machine code:");
        }
    }
}
