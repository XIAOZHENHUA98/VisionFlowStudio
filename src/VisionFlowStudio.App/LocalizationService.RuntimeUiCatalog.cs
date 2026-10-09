using System.Collections.Generic;

namespace VisionFlowStudio.App
{
    public static partial class LocalizationService
    {
        private static void AddRuntimeUiTranslations(IDictionary<string, string> map)
        {
            Add(map, "VisionFlow Studio - 运行界面设计器", "VisionFlow Studio - Runtime UI Designer");
            Add(map, "VisionFlow Studio - 生产运行", "VisionFlow Studio - Production Runtime");
            Add(map, "应用", "Apply");
            Add(map, "预览", "Preview");
            Add(map, "置于顶层", "Bring to Front");
            Add(map, "置于底层", "Send to Back");
            Add(map, "新增页面", "Add Page");
            Add(map, "删除页面", "Delete Page");
            Add(map, "设为主页", "Set as Home");
            Add(map, "重命名页面", "Rename Page");
            Add(map, "应用并关闭", "Apply and Close");
            Add(map, "页面（蓝色为当前编辑页）", "Pages (current page highlighted in blue)");
            Add(map, "控件工具箱（双击添加）", "Control Toolbox (double-click to add)");
            Add(map, "未选择控件", "No Control Selected");
            Add(map, "标题", "Title");
            Add(map, "文本 / 静态图片路径", "Text / Static Image Path");
            Add(map, "宽度", "Width");
            Add(map, "高度", "Height");
            Add(map, "层级", "Z-Order");
            Add(map, "数据绑定", "Data Binding");
            Add(map, "辅助绑定", "Secondary Binding");
            Add(map, "格式", "Format");
            Add(map, "选项（逗号分隔）", "Options (comma-separated)");
            Add(map, "按钮事件（按钮控件使用）", "Button Command (button controls)");
            Add(map, "无需编写代码：从列表选择运行事件或“跳转到：页面名”。", "No code required: select a runtime command or “Navigate to: Page Name”.");
            Add(map, "前景色", "Foreground");
            Add(map, "背景色", "Background");
            Add(map, "边框色", "Border Color");
            Add(map, "字体大小", "Font Size");
            Add(map, "最小值", "Minimum");
            Add(map, "最大值", "Maximum");
            Add(map, "最大行数/点数", "Maximum Rows / Points");
            Add(map, "显示标题", "Show Title");
            Add(map, "锁定控件", "Lock Control");
            Add(map, "更新选中控件", "Update Selected Control");
            Add(map, "控件错误：", "Control error: ");
            Add(map, "无事件", "No Command");
            Add(map, "停止运行", "Stop Runtime");
            Add(map, "清零生产统计", "Reset Production Statistics");
            Add(map, "返回主页", "Return Home");
            Add(map, "切换到上一页", "Previous Page");
            Add(map, "切换到下一页", "Next Page");
            Add(map, "跳转到：", "Navigate to: ");
            Add(map, "至少需要保留一个运行页面。", "At least one runtime page must remain.");
            Add(map, "不能删除页面", "Cannot Delete Page");
            Add(map, "当前页面是主页，不能直接删除。请先选择其他页面并点击“设为主页”，再删除此页面。",
                "The current page is the home page. Set another page as Home before deleting this page.");
            Add(map, "主页删除保护", "Home Page Protection");
            Add(map, "确定删除页面“", "Delete page “");
            Add(map, "”吗？此操作会同时删除该页面上的全部控件。", "”? This also deletes every control on the page.");
            Add(map, "确认删除页面", "Confirm Page Deletion");
            Add(map, "当前未选择页面", "No Page Selected");
            Add(map, "当前编辑页面：", "Current Page: ");
            Add(map, "  ·  主页", "  ·  Home");
            Add(map, "页面名称", "Page Name");
            Add(map, "返回编辑器", "Return to Editor");
            Add(map, "没有可显示的运行页面", "No runtime page is available");
            Add(map, "切换页面", "Switch Page");
            Add(map, "解锁后可修改生产参数并返回流程编辑器。", "Unlock to edit production parameters and return to the flow editor.");
            Add(map, "管理员", "Administrator");
            Add(map, "工程师", "Engineer");
            Add(map, "操作员", "Operator");
            Add(map, " · 点击锁定", " · Click to Lock");
            Add(map, "操作员 · 权限解锁", "Operator · Unlock");
            Add(map, "当前参数已解锁；点击恢复操作员只读模式。", "Parameters are unlocked. Click to restore Operator read-only mode.");
            Add(map, "当前参数只读；点击后以工程师或管理员身份解锁。", "Parameters are read-only. Click to unlock as Engineer or Administrator.");
            Add(map, "返回编辑器可能修改流程和参数，请验证工程师或管理员身份。", "Returning to the editor may change flows and parameters. Verify an Engineer or Administrator account.");
            Add(map, "操作员权限：参数只读，请使用右上角权限按钮解锁。", "Operator access: parameters are read-only. Use the access button at the top right to unlock.");
            Add(map, "总数 {0}\nOK {1}   NG {2}   Error {3}\n良率 {4:0.00}%", "Total {0}\nOK {1}   NG {2}   Error {3}\nYield {4:0.00}%");

            Add(map, "图像显示", "Image Viewer");
            Add(map, "静态图片 / Logo", "Static Image / Logo");
            Add(map, "文本标签", "Text Label");
            Add(map, "数据值", "Data Value");
            Add(map, "状态指示", "Status Indicator");
            Add(map, "OK / NG 结果", "OK / NG Result");
            Add(map, "操作按钮", "Action Button");
            Add(map, "数据表格", "Data Grid");
            Add(map, "日志表格", "Log Grid");
            Add(map, "实时日志", "Live Log");
            Add(map, "报警列表", "Alarm List");
            Add(map, "计数器", "Counter");
            Add(map, "生产统计", "Production Statistics");
            Add(map, "进度条", "Progress Bar");
            Add(map, "仪表 / 数值条", "Gauge / Value Bar");
            Add(map, "趋势曲线", "Trend");
            Add(map, "趋势图表", "Trend Chart");
            Add(map, "柱状图", "Bar Chart");
            Add(map, "文本输入", "Text Input");
            Add(map, "数值输入", "Numeric Input");
            Add(map, "开关", "Toggle");
            Add(map, "下拉选择", "Combo Box");
            Add(map, "配方选择", "Recipe Selector");
            Add(map, "工站选择", "Station Selector");
            Add(map, "日期时间", "Date and Time");
            Add(map, "时钟", "Clock");
            Add(map, "矩形", "Rectangle");
            Add(map, "椭圆", "Ellipse");
            Add(map, "直线", "Line");
            Add(map, "面板", "Panel");
            Add(map, "分组框", "Group Box");
            Add(map, "控件", "Control");
            Add(map, "标签", "Label");
            Add(map, "按钮", "Button");
            Add(map, "运行界面", "Runtime UI");
            Add(map, "主运行画面", "Main Runtime Page");
            Add(map, "运行画面", "Runtime Page");
            Add(map, "项目标题", "Project Title");
            Add(map, "VisionFlow Studio 运行监控", "VisionFlow Studio Runtime Monitor");
            Add(map, "主图像", "Main Image");
            Add(map, "检测图像", "Inspection Image");
            Add(map, "检测结果", "Inspection Result");
            Add(map, "节拍", "Cycle Time");
            Add(map, "运行节拍", "Cycle Time");
            Add(map, "良率", "Yield");
            Add(map, "最近日志", "Recent Logs");
        }
    }
}
