using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO.Ports;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using VisionFlowStudio.Core;
using VisionFlowStudio.Communications;

namespace VisionFlowStudio.App
{
    public sealed class ProjectManagementWindow : Window
    {
        public ProjectManagementWindow(MainViewModel vm)
        {
            Title = "型号 / 工位 / 相机 / 光源 / 通信配置管理"; Width = 1180; Height = 680; MinWidth = 900; MinHeight = 500; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var tabs = new TabControl { Margin = new Thickness(10) };
            tabs.Items.Add(CreateRecipeTab(vm));
            tabs.Items.Add(CreateStationTab(vm));
            tabs.Items.Add(CreateCameraTab(vm));
            tabs.Items.Add(CreateLightControllerTab(vm));
            tabs.Items.Add(CreateTab("通信配置", vm.Communications, vm.AddCommunication, vm.RemoveCommunication));
            var root = new DockPanel(); var close = new Button { Content = "完成", Width = 90, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(10), IsDefault = true };
            close.Click += delegate { vm.CommitProjectStructure(); Close(); }; Closed += delegate { vm.CommitProjectStructure(); };
            DockPanel.SetDock(close, Dock.Bottom); root.Children.Add(close); root.Children.Add(tabs); Content = root;
        }

        private static TabItem CreateRecipeTab(MainViewModel vm)
        {
            var grid = CreateBaseGrid(vm.Recipes);
            grid.Columns.Add(new DataGridTextColumn { Header = "型号名称", Binding = new System.Windows.Data.Binding("Name"), Width = 180 });
            grid.Columns.Add(new DataGridTextColumn { Header = "产品编码", Binding = new System.Windows.Data.Binding("ProductCode"), Width = 160 });
            grid.Columns.Add(new DataGridCheckBoxColumn { Header = "启用", Binding = new System.Windows.Data.Binding("Enabled"), Width = 70 });
            return CreatePanelTab("型号管理", grid, vm.AddRecipe, vm.RemoveRecipe);
        }

        private static TabItem CreateStationTab(MainViewModel vm)
        {
            var grid = CreateBaseGrid(vm.Stations);
            grid.Columns.Add(new DataGridTextColumn { Header = "工站名称", Binding = new System.Windows.Data.Binding("Name"), Width = 180 });
            grid.Columns.Add(new DataGridCheckBoxColumn { Header = "启用", Binding = new System.Windows.Data.Binding("Enabled"), Width = 70 });
            return CreatePanelTab("工位管理", grid, vm.AddStationForActiveRecipe, vm.RemoveStation);
        }

        private static TabItem CreateCameraTab(MainViewModel vm)
        {
            var grid = CreateBaseGrid(vm.Cameras);
            grid.Columns.Add(new DataGridTextColumn { Header = "相机名称", Binding = new System.Windows.Data.Binding("Name"), Width = 140 });
            grid.Columns.Add(new DataGridTextColumn { Header = "所属工站", Binding = new System.Windows.Data.Binding("StationName"), Width = 140 });
            grid.Columns.Add(new DataGridComboBoxColumn { Header = "厂商", ItemsSource = new[] { "Hikrobot", "Basler", "Dahua" }, SelectedItemBinding = new System.Windows.Data.Binding("Vendor"), Width = 110 });
            grid.Columns.Add(new DataGridTextColumn { Header = "设备ID/序列号", Binding = new System.Windows.Data.Binding("DeviceId"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            grid.Columns.Add(new DataGridTextColumn { Header = "光源控制器", Binding = new System.Windows.Data.Binding("LightControllerName"), Width = 105 });
            grid.Columns.Add(new DataGridTextColumn { Header = "通道=亮度", Binding = new System.Windows.Data.Binding("LightChannels"), Width = 125 });
            grid.Columns.Add(new DataGridTextColumn { Header = "亮灯等待ms", Binding = new System.Windows.Data.Binding("LightWarmupMs"), Width = 90 });
            grid.Columns.Add(new DataGridCheckBoxColumn { Header = "采图后关灯", Binding = new System.Windows.Data.Binding("TurnLightOffAfterGrab"), Width = 85 });
            grid.Columns.Add(new DataGridCheckBoxColumn { Header = "启用", Binding = new System.Windows.Data.Binding("Enabled"), Width = 70 });
            return CreatePanelTab("相机配置", grid, vm.AddCameraForActiveStation, vm.RemoveCamera);
        }

        private static TabItem CreateLightControllerTab(MainViewModel vm)
        {
            var grid = CreateBaseGrid(vm.LightControllers);
            grid.Columns.Add(new DataGridTextColumn { Header = "名称", Binding = new System.Windows.Data.Binding("Name"), Width = 110 });
            grid.Columns.Add(new DataGridTextColumn { Header = "所属工站", Binding = new System.Windows.Data.Binding("StationName"), Width = 120 });
            grid.Columns.Add(new DataGridComboBoxColumn { Header = "连接方式", ItemsSource = new[] { "Ethernet", "Serial" }, SelectedItemBinding = new System.Windows.Data.Binding("ConnectionMode"), Width = 100 });
            grid.Columns.Add(new DataGridTextColumn { Header = "IP地址", Binding = new System.Windows.Data.Binding("Host"), Width = 140 });
            grid.Columns.Add(new DataGridTextColumn { Header = "超时(s)", Binding = new System.Windows.Data.Binding("ConnectTimeoutSeconds"), Width = 70 });
            grid.Columns.Add(new DataGridTextColumn { Header = "串口号", Binding = new System.Windows.Data.Binding("SerialPortNumber"), Width = 70 });
            grid.Columns.Add(new DataGridTextColumn { Header = "波特率", Binding = new System.Windows.Data.Binding("BaudRate"), Width = 90 });
            grid.Columns.Add(new DataGridCheckBoxColumn { Header = "启用", Binding = new System.Windows.Data.Binding("Enabled"), Width = 60 });
            return CreatePanelTab("光源控制器", grid, vm.AddLightControllerForActiveStation, vm.RemoveLightController);
        }

        private static DataGrid CreateBaseGrid<T>(ObservableCollection<T> source)
        {
            return new DataGrid { ItemsSource = source, AutoGenerateColumns = false, CanUserAddRows = false, Margin = new Thickness(4), SelectionMode = DataGridSelectionMode.Single };
        }

        private static TabItem CreatePanelTab<T>(string title, DataGrid grid, Func<T> addItem, Action<T> removeItem)
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4) };
            var add = new Button { Content = "＋ 新增" }; var delete = new Button { Content = "删除" };
            add.Click += delegate { var item = addItem(); grid.SelectedItem = item; grid.ScrollIntoView(item); };
            delete.Click += delegate { var item = grid.SelectedItem; if (item != null) removeItem((T)item); };
            buttons.Children.Add(add); buttons.Children.Add(delete); DockPanel.SetDock(buttons, Dock.Top);
            var panel = new DockPanel(); panel.Children.Add(buttons); panel.Children.Add(grid); return new TabItem { Header = title, Content = panel };
        }

        private static TabItem CreateTab<T>(string title, ObservableCollection<T> source, Func<T> addItem, Action<T> removeItem)
        {
            var grid = new DataGrid { ItemsSource = source, AutoGenerateColumns = true, CanUserAddRows = false, Margin = new Thickness(4), SelectionMode = DataGridSelectionMode.Single };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4) };
            var add = new Button { Content = "＋ 新增" }; var delete = new Button { Content = "删除" };
            add.Click += delegate { var item = addItem(); grid.SelectedItem = item; grid.ScrollIntoView(item); };
            delete.Click += delegate { var item = grid.SelectedItem; if (item != null) removeItem((T)item); };
            buttons.Children.Add(add); buttons.Children.Add(delete); DockPanel.SetDock(buttons, Dock.Top);
            var panel = new DockPanel(); panel.Children.Add(buttons); panel.Children.Add(grid); return new TabItem { Header = title, Content = panel };
        }
    }

    public sealed class ProjectModeManagerWindow : Window
    {
        private readonly MainViewModel _vm;
        private readonly DataGrid _grid;
        private readonly TextBlock _status;

        public ProjectModeManagerWindow(MainViewModel vm)
        {
            _vm = vm ?? throw new ArgumentNullException("vm");
            DataContext = _vm;
            _vm.ReloadProjectModes();
            Title = "工程模式映射";
            Width = 920; Height = 700; MinWidth = 760; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var root = new DockPanel { Margin = new Thickness(12) };
            var note = new TextBlock
            {
                Text = "外部模式值映射到完整 .vfsproj。TCP/IP 使用 SetMode / RecipeMode；S7、三菱、Modbus、欧姆龙、AB 等协议统一读取指定地址的模式值。映射文件不保存密码。",
                TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(3, 0, 3, 10)
            };
            DockPanel.SetDock(note, Dock.Top); root.Children.Add(note);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            var add = new Button { Content = "＋ 新增映射" };
            var current = new Button { Content = "添加当前工程" };
            var browse = new Button { Content = "选择工程..." };
            var remove = new Button { Content = "删除" };
            var reload = new Button { Content = "重新加载" };
            var save = new Button { Content = "保存", IsDefault = true };
            var close = new Button { Content = "关闭", IsCancel = true };
            foreach (var button in new[] { add, current, browse, remove, reload, save, close })
            {
                button.Margin = new Thickness(0, 0, 8, 0); button.Padding = new Thickness(12, 5, 12, 5); buttons.Children.Add(button);
            }
            DockPanel.SetDock(buttons, Dock.Top); root.Children.Add(buttons);

            var triggerGroup = new GroupBox { Header = "全局工程切换触发器", Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(10, 7, 10, 8) };
            var triggerGrid = new Grid();
            triggerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(125) });
            triggerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            triggerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(125) });
            triggerGrid.ColumnDefinitions.Add(new ColumnDefinition());
            for (var row = 0; row < 4; row++) triggerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var enabled = new CheckBox { Content = "启用独立监听", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3) };
            enabled.SetBinding(ToggleButton.IsCheckedProperty, new System.Windows.Data.Binding("ProjectModeTriggerEnabled") { Mode = System.Windows.Data.BindingMode.TwoWay });
            Grid.SetColumnSpan(enabled, 2); triggerGrid.Children.Add(enabled);
            var status = new TextBlock { Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 3, 3, 3) };
            status.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("ProjectModeTriggerStatusDisplay"));
            Grid.SetColumn(status, 2); Grid.SetColumnSpan(status, 2); triggerGrid.Children.Add(status);

            AddTriggerLabel(triggerGrid, 1, 0, "通信通道");
            var channel = new ComboBox { ItemsSource = _vm.AvailableCommunicationChannels, IsEditable = true, Margin = new Thickness(3) };
            channel.SetBinding(ComboBox.TextProperty, new System.Windows.Data.Binding("ProjectModeTriggerChannel") { Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
            Grid.SetRow(channel, 1); Grid.SetColumn(channel, 1); triggerGrid.Children.Add(channel);
            AddTriggerLabel(triggerGrid, 1, 2, "读取地址");
            var address = new TextBox { Margin = new Thickness(3), ToolTip = "例如 Siemens S7：DB7.0；TCP/IP 使用 SetMode 时忽略此项。" };
            address.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding("ProjectModeTriggerAddress") { Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged });
            Grid.SetRow(address, 1); Grid.SetColumn(address, 3); triggerGrid.Children.Add(address);

            AddTriggerLabel(triggerGrid, 2, 0, "数据类型");
            var dataType = new ComboBox { ItemsSource = _vm.AvailableTriggerDataTypes, Margin = new Thickness(3) };
            dataType.SetBinding(Selector.SelectedItemProperty, new System.Windows.Data.Binding("ProjectModeTriggerDataType") { Mode = System.Windows.Data.BindingMode.TwoWay });
            Grid.SetRow(dataType, 2); Grid.SetColumn(dataType, 1); triggerGrid.Children.Add(dataType);
            AddTriggerLabel(triggerGrid, 2, 2, "轮询周期 (ms)");
            var interval = new TextBox { Margin = new Thickness(3) };
            interval.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding("ProjectModeTriggerPollIntervalMs") { Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.LostFocus });
            Grid.SetRow(interval, 2); Grid.SetColumn(interval, 3); triggerGrid.Children.Add(interval);

            var triggerHelp = new TextBlock
            {
                Text = "地址型协议会把读取值直接作为工程模式 ID：例如 Siemens S7 通道读取 DB7.0 (Int16)，PLC 写入 1 即切换到模式 1。TCP/IP 仍发送 JSON：{\"CmdId\":1,\"Command\":\"SetMode\",\"RecipeMode\":1}。切换前会检查流程状态、未保存修改、密码和目标工程文件。",
                Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(3, 5, 3, 0)
            };
            Grid.SetRow(triggerHelp, 3); Grid.SetColumnSpan(triggerHelp, 4); triggerGrid.Children.Add(triggerHelp);
            triggerGroup.Content = triggerGrid;
            DockPanel.SetDock(triggerGroup, Dock.Top); root.Children.Add(triggerGroup);

            _status = new TextBlock { Margin = new Thickness(3, 8, 3, 0), Foreground = Brushes.DimGray, Text = _vm.ProjectModeCatalogPath };
            DockPanel.SetDock(_status, Dock.Bottom); root.Children.Add(_status);

            _grid = new DataGrid { ItemsSource = _vm.ProjectModes, AutoGenerateColumns = false, CanUserAddRows = false, SelectionMode = DataGridSelectionMode.Single };
            _grid.Columns.Add(new DataGridTextColumn { Header = "模式编号", Binding = new System.Windows.Data.Binding("ModeId"), Width = 100 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "显示名称", Binding = new System.Windows.Data.Binding("DisplayName"), Width = 180 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "工程路径（相对 VisionPrograms）", Binding = new System.Windows.Data.Binding("ProjectPath"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "启用", Binding = new System.Windows.Data.Binding("Enabled"), Width = 70 });
            root.Children.Add(_grid);

            add.Click += delegate { Select(_vm.AddProjectMode()); };
            current.Click += delegate
            {
                if (string.IsNullOrWhiteSpace(_vm.CurrentProjectPath)) { SetStatus("当前工程尚未保存，不能加入映射。", true); return; }
                var item = _vm.AddProjectMode();
                if (string.IsNullOrWhiteSpace(item.ProjectPath)) { _vm.RemoveProjectMode(item); SetStatus("当前工程必须先保存到 VisionPrograms 下的独立文件夹。", true); return; }
                Select(item); SetStatus("已加入当前工程，请确认模式编号后保存。", false);
            };
            browse.Click += BrowseProject;
            remove.Click += delegate { var item = _grid.SelectedItem as ProjectModeDefinition; if (item != null) _vm.RemoveProjectMode(item); };
            reload.Click += delegate { TryAction(_vm.ReloadProjectModes, "已重新加载映射文件。"); };
            save.Click += delegate
            {
                CommitGrid();
                UpdateBindingSource(enabled, ToggleButton.IsCheckedProperty);
                UpdateBindingSource(channel, ComboBox.TextProperty);
                UpdateBindingSource(address, TextBox.TextProperty);
                UpdateBindingSource(dataType, Selector.SelectedItemProperty);
                UpdateBindingSource(interval, TextBox.TextProperty);
                TryAction(_vm.SaveProjectModes, "工程模式映射已保存。");
            };
            close.Click += delegate { Close(); };
            Content = root;
        }

        private void BrowseProject(object sender, RoutedEventArgs e)
        {
            var item = _grid.SelectedItem as ProjectModeDefinition;
            if (item == null) { SetStatus("请先新增或选择一条映射。", true); return; }
            var dialog = new OpenFileDialog { Filter = "加密视觉方案 (*.vfsproj)|*.vfsproj", CheckFileExists = true, InitialDirectory = System.IO.Path.GetDirectoryName(_vm.ProjectModeCatalogPath) };
            if (dialog.ShowDialog(this) != true) return;
            string stored;
            if (!ProjectModeCatalog.TryCreateStoredProjectPath(_vm.ProjectModeCatalogPath, dialog.FileName, out stored))
            {
                SetStatus("工程必须是 VisionPrograms 下独立文件夹中的 .vfsproj 文件。", true); return;
            }
            item.ProjectPath = stored;
            if (string.IsNullOrWhiteSpace(item.DisplayName)) item.DisplayName = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);
            _grid.Items.Refresh(); SetStatus("已选择：" + stored, false);
        }

        private void CommitGrid()
        {
            _grid.CommitEdit(DataGridEditingUnit.Cell, true);
            _grid.CommitEdit(DataGridEditingUnit.Row, true);
        }

        private static void UpdateBindingSource(DependencyObject target, DependencyProperty property)
        {
            var expression = System.Windows.Data.BindingOperations.GetBindingExpression(target, property);
            if (expression != null) expression.UpdateSource();
        }

        private static void AddTriggerLabel(Grid grid, int row, int column, string text)
        {
            var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3) };
            Grid.SetRow(label, row); Grid.SetColumn(label, column); grid.Children.Add(label);
        }

        private void Select(ProjectModeDefinition item)
        {
            _grid.SelectedItem = item; _grid.ScrollIntoView(item); _grid.BeginEdit();
        }

        private void TryAction(Action action, string success)
        {
            try { action(); SetStatus(success, false); }
            catch (Exception ex) { SetStatus(ex.Message, true); }
        }

        private void SetStatus(string message, bool error)
        {
            _status.Text = message; _status.Foreground = error ? Brushes.Firebrick : Brushes.SeaGreen;
        }
    }

    public sealed class CommunicationManagerWindow : Window
    {
        private sealed class AutoResponseRow
        {
            public bool Enabled { get; set; } = true;
            public string MatchPath { get; set; } = "Command";
            public string MatchMode { get; set; } = "Equals";
            public string ExpectedValue { get; set; } = "Heartbeat";
            public string ResponseTemplate { get; set; } = "{\"CmdId\":{{CmdId}},\"Command\":\"HeartbeatAck\"}";
            public bool ConsumeMessage { get; set; } = true;
            public CommunicationAutoResponseDefinition ToDefinition() { return new CommunicationAutoResponseDefinition { Enabled = Enabled, MatchPath = MatchPath ?? string.Empty, MatchMode = MatchMode ?? "Equals", ExpectedValue = ExpectedValue ?? string.Empty, ResponseTemplate = ResponseTemplate ?? string.Empty, ConsumeMessage = ConsumeMessage }; }
        }

        private readonly MainViewModel _vm;
        private readonly DataGrid _grid;
        private readonly DataGrid _responseGrid;
        private readonly ObservableCollection<AutoResponseRow> _responses = new ObservableCollection<AutoResponseRow>();
        private CommunicationDefinition _responseOwner;
        private readonly TextBlock _status;
        private bool _testingConnections;

        public CommunicationManagerWindow(MainViewModel vm)
        {
            _vm = vm; Title = "通信配置"; Width = 1280; Height = 720; MinWidth = 900; MinHeight = 520; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var root = new DockPanel { Margin = new Thickness(10) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var add = new Button { Content = "＋ 新增通道" }; var delete = new Button { Content = "删除" }; var test = new Button { Content = "测试连接" }; var close = new Button { Content = "完成" };
            add.Click += delegate { var item = _vm.AddCommunication(); _grid.SelectedItem = item; _grid.ScrollIntoView(item); };
            delete.Click += delegate { _vm.RemoveCommunication(_grid.SelectedItem as CommunicationDefinition); };
            test.Click += delegate { TestSelected(); };
            close.Click += delegate { SaveAutoResponses(); _vm.CommitProjectStructure(); Close(); };
            buttons.Children.Add(add); buttons.Children.Add(delete); buttons.Children.Add(test); buttons.Children.Add(close); DockPanel.SetDock(buttons, Dock.Top); root.Children.Add(buttons);
            _status = new TextBlock { Text = "TCP/IP 支持结束符和长度头分帧；Payload 可选文本字段或 JSON。长度头模式会按字节长度循环拼包。", Margin = new Thickness(5, 10, 5, 4), Foreground = System.Windows.Media.Brushes.SlateGray, TextWrapping = TextWrapping.Wrap }; DockPanel.SetDock(_status, Dock.Bottom); root.Children.Add(_status);
            _grid = new DataGrid { ItemsSource = vm.Communications, AutoGenerateColumns = false, CanUserAddRows = false, SelectionMode = DataGridSelectionMode.Single, Margin = new Thickness(0, 8, 0, 0) };
            _grid.Columns.Add(new DataGridTextColumn { Header = "名称", Binding = new System.Windows.Data.Binding("Name"), Width = 100 });
            _grid.Columns.Add(new DataGridComboBoxColumn { Header = "协议", ItemsSource = CommunicationRegistry.Protocols, SelectedItemBinding = new System.Windows.Data.Binding("Protocol"), Width = 170 });
            _grid.Columns.Add(new DataGridComboBoxColumn { Header = "PLC型号", ItemsSource = new[] { "S1200", "S1500", "S300", "S400", "S200Smart", "S200" }, SelectedItemBinding = new System.Windows.Data.Binding("PlcModel"), Width = 100 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "IP/主机", Binding = new System.Windows.Data.Binding("Host"), Width = 130 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "端口", Binding = new System.Windows.Data.Binding("Port"), Width = 65 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "站号", Binding = new System.Windows.Data.Binding("Station"), Width = 55 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "Rack", Binding = new System.Windows.Data.Binding("Rack"), Width = 55 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "Slot", Binding = new System.Windows.Data.Binding("Slot"), Width = 55 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "串口", Binding = new System.Windows.Data.Binding("SerialPort"), Width = 65 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "波特率", Binding = new System.Windows.Data.Binding("BaudRate"), Width = 75 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "数据位", Binding = new System.Windows.Data.Binding("DataBits"), Width = 60 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "校验", Binding = new System.Windows.Data.Binding("Parity"), Width = 65 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "停止位", Binding = new System.Windows.Data.Binding("StopBits"), Width = 65 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "文本编码", Binding = new System.Windows.Data.Binding("TextEncoding"), Width = 85 });
            _grid.Columns.Add(new DataGridComboBoxColumn { Header = "帧格式", ItemsSource = new[] { "Terminator", "LengthPrefix" }, SelectedItemBinding = new System.Windows.Data.Binding("FrameMode"), Width = 105 });
            _grid.Columns.Add(new DataGridComboBoxColumn { Header = "负载格式", ItemsSource = new[] { "TextFields", "Json" }, SelectedItemBinding = new System.Windows.Data.Binding("PayloadFormat"), Width = 95 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "长度头字节", Binding = new System.Windows.Data.Binding("LengthPrefixBytes"), Width = 78 });
            _grid.Columns.Add(new DataGridComboBoxColumn { Header = "字节序", ItemsSource = new[] { "BigEndian", "LittleEndian" }, SelectedItemBinding = new System.Windows.Data.Binding("LengthByteOrder"), Width = 95 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "最大帧字节", Binding = new System.Windows.Data.Binding("MaxFrameBytes"), Width = 90 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "重连回传窗口(ms)", Binding = new System.Windows.Data.Binding("ReconnectResultGraceMs"), Width = 120 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "字段分隔符", Binding = new System.Windows.Data.Binding("FieldSeparator"), Width = 85 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "发送结束符", Binding = new System.Windows.Data.Binding("SendTerminator"), Width = 85 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "接收结束符", Binding = new System.Windows.Data.Binding("ReceiveTerminator"), Width = 85 });
            _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "启用", Binding = new System.Windows.Data.Binding("Enabled"), Width = 50 });
            var responsePanel = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var responseHeader = new StackPanel { Orientation = Orientation.Horizontal };
            responseHeader.Children.Add(new TextBlock { Text = "TCP JSON 自动应答", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) });
            var addResponse = new Button { Content = "＋ 添加规则" }; var deleteResponse = new Button { Content = "删除规则" };
            addResponse.Click += delegate { _responses.Add(new AutoResponseRow()); _responseGrid.SelectedItem = _responses.Last(); };
            deleteResponse.Click += delegate { var row = _responseGrid.SelectedItem as AutoResponseRow; if (row != null) _responses.Remove(row); };
            responseHeader.Children.Add(addResponse); responseHeader.Children.Add(deleteResponse); DockPanel.SetDock(responseHeader, Dock.Top); responsePanel.Children.Add(responseHeader);
            _responseGrid = new DataGrid { ItemsSource = _responses, AutoGenerateColumns = false, CanUserAddRows = false, MinHeight = 145, Margin = new Thickness(0, 6, 0, 0) };
            _responseGrid.Columns.Add(new DataGridCheckBoxColumn { Header = "启用", Binding = new System.Windows.Data.Binding("Enabled"), Width = 48 });
            _responseGrid.Columns.Add(new DataGridTextColumn { Header = "匹配JSON路径", Binding = new System.Windows.Data.Binding("MatchPath"), Width = 130 });
            _responseGrid.Columns.Add(new DataGridComboBoxColumn { Header = "方式", ItemsSource = new[] { "Equals", "Contains" }, SelectedItemBinding = new System.Windows.Data.Binding("MatchMode"), Width = 90 });
            _responseGrid.Columns.Add(new DataGridTextColumn { Header = "目标值", Binding = new System.Windows.Data.Binding("ExpectedValue"), Width = 110 });
            _responseGrid.Columns.Add(new DataGridTextColumn { Header = "应答JSON模板（{{路径}}引用请求）", Binding = new System.Windows.Data.Binding("ResponseTemplate"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            _responseGrid.Columns.Add(new DataGridCheckBoxColumn { Header = "应答后消费", Binding = new System.Windows.Data.Binding("ConsumeMessage"), Width = 88 });
            responsePanel.Children.Add(_responseGrid); DockPanel.SetDock(responsePanel, Dock.Bottom); root.Children.Add(responsePanel);
            root.Children.Add(_grid); Content = root; Closed += delegate { SaveAutoResponses(); _vm.CommitProjectStructure(); };
            _grid.SelectionChanged += delegate { LoadAutoResponses(); };
            Loaded += async delegate { await TestEnabledOnOpenAsync(); };
        }

        private void LoadAutoResponses()
        {
            SaveAutoResponses();
            _responses.Clear(); var selected = _grid.SelectedItem as CommunicationDefinition; _responseOwner = selected;
            if (selected == null) return;
            foreach (var item in selected.AutoResponses ?? new List<CommunicationAutoResponseDefinition>())
                _responses.Add(new AutoResponseRow { Enabled = item.Enabled, MatchPath = item.MatchPath, MatchMode = item.MatchMode, ExpectedValue = item.ExpectedValue, ResponseTemplate = item.ResponseTemplate, ConsumeMessage = item.ConsumeMessage });
        }

        private void SaveAutoResponses()
        {
            if (_responseOwner == null) return;
            _responseOwner.AutoResponses = _responses.Select(x => x.ToDefinition()).ToList();
        }

        private void TestSelected()
        {
            if (_testingConnections) return;
            SaveAutoResponses();
            var item = _grid.SelectedItem as CommunicationDefinition;
            if (item == null) { _status.Text = "请先选择通信通道。"; return; }
            var result = _vm.CommunicationRegistry.TestConnection(item); _status.Text = result.Message;
        }

        private async Task TestEnabledOnOpenAsync()
        {
            if (_testingConnections) return;
            var items = _vm.Communications.Where(x => x.Enabled)
                .OrderBy(x => string.Equals(x.Protocol, "TCP/IP Server", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ToArray();
            if (items.Length == 0) { _status.Text = "没有启用的通信通道。"; return; }
            if (_grid.SelectedItem == null) _grid.SelectedItem = items[0];
            _testingConnections = true;
            _status.Text = "正在测试 " + items.Length + " 个通信通道...";
            try
            {
                var results = await Task.Run(() => items.Select(x => _vm.CommunicationRegistry.TestConnection(x)).ToArray());
                var okCount = results.Count(x => x.Success);
                _status.Text = string.Format("通信自检完成：{0}/{1} 成功。{2}", okCount, results.Length, string.Join("；", results.Select(x => x.Message)));
            }
            finally { _testingConnections = false; }
        }
    }

    public sealed class CameraManagerWindow : Window
    {
        private readonly MainViewModel _vm;
        private readonly CameraDefinition _targetCamera;
        private readonly ObservableCollection<CameraDeviceInfo> _devices = new ObservableCollection<CameraDeviceInfo>();
        private readonly DataGrid _grid;
        private readonly TextBlock _status;
        private readonly TextBox _exposure;
        private readonly TextBox _gain;
        private readonly TextBox _frameRate;
        private readonly ComboBox _triggerMode;
        private readonly ComboBox _triggerSource;
        private readonly ComboBox _pixelFormat;
        private readonly ComboBox _userSet;
        private readonly CheckBox _frameRateEnabled;
        private readonly VisionImageViewer _preview;
        private readonly Button _liveButton;
        private CancellationTokenSource _liveCancellation;

        public CameraManagerWindow(MainViewModel vm, CameraDefinition targetCamera = null)
        {
            _vm = vm; _targetCamera = targetCamera; Title = targetCamera == null ? "工业相机管理" : "工业相机管理 - " + targetCamera.StationName + " / " + targetCamera.Name; Width = 1180; Height = 720; MinWidth = 900; MinHeight = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var root = new DockPanel { Margin = new Thickness(10) };
            var tools = new StackPanel { Orientation = Orientation.Horizontal };
            var refresh = new Button { Content = "刷新设备" }; var connect = new Button { Content = "连接" }; var grab = new Button { Content = "采集一帧" }; _liveButton = new Button { Content = "实时显示" }; var disconnect = new Button { Content = "断开" }; var apply = new Button { Content = "应用并绑定" }; var loadSet = new Button { Content = "加载 UserSet" }; var saveSet = new Button { Content = "保存到相机 UserSet" };
            refresh.Click += delegate { RefreshDevices(); }; connect.Click += delegate { Connect(); }; grab.Click += delegate { Grab(); }; _liveButton.Click += delegate { ToggleLive(); }; disconnect.Click += delegate { Disconnect(); }; apply.Click += delegate { ApplySettings(false); }; loadSet.Click += delegate { LoadUserSet(); }; saveSet.Click += delegate { ApplySettings(true); };
            tools.Children.Add(refresh); tools.Children.Add(connect); tools.Children.Add(grab); tools.Children.Add(_liveButton); tools.Children.Add(disconnect); tools.Children.Add(apply); tools.Children.Add(loadSet); tools.Children.Add(saveSet); DockPanel.SetDock(tools, Dock.Top); root.Children.Add(tools);
            _status = new TextBlock { Text = "点击“刷新设备”枚举 Basler、海康和大华相机。", Margin = new Thickness(6), Foreground = System.Windows.Media.Brushes.SlateGray }; DockPanel.SetDock(_status, Dock.Bottom); root.Children.Add(_status);
            _grid = new DataGrid { ItemsSource = _devices, AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single };
            _grid.Columns.Add(new DataGridTextColumn { Header = "厂商", Binding = new System.Windows.Data.Binding("Vendor"), Width = 100 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "设备", Binding = new System.Windows.Data.Binding("DisplayName"), Width = 220 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "序列号", Binding = new System.Windows.Data.Binding("SerialNumber"), Width = 180 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "IP", Binding = new System.Windows.Data.Binding("IpAddress"), Width = 130 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "设备ID", Binding = new System.Windows.Data.Binding("DeviceId"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            var content = new Grid(); content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            var left = new Grid();
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(190) });
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(_grid, 0); left.Children.Add(_grid);
            _preview = new VisionImageViewer();
            var previewPanel = new Border { Background = Brushes.Black, BorderBrush = Brushes.LightSteelBlue, BorderThickness = new Thickness(1), Child = _preview };
            Grid.SetRow(previewPanel, 2); left.Children.Add(previewPanel);
            Grid.SetColumn(left, 0); content.Children.Add(left);
            var editor = new StackPanel { Margin = new Thickness(12, 0, 0, 0) };
            editor.Children.Add(new TextBlock { Text = "相机参数", FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 0, 0, 8) });
            _exposure = AddEditor(editor, "曝光时间 (μs)", "10000"); _gain = AddEditor(editor, "增益", "0");
            _triggerMode = AddCombo(editor, "触发模式", new[] { "Off", "On" }, "Off"); _triggerSource = AddCombo(editor, "触发源", new[] { "Software", "Line0", "Line1", "Line2" }, "Software");
            _pixelFormat = AddCombo(editor, "像素格式", new[] { "Mono8", "BayerRG8", "BayerBG8", "RGB8Packed", "BGR8" }, "Mono8");
            _frameRateEnabled = new CheckBox { Content = "启用采集帧率", Margin = new Thickness(0, 6, 0, 4) }; editor.Children.Add(_frameRateEnabled); _frameRate = AddEditor(editor, "采集帧率 (fps)", "10");
            _userSet = AddCombo(editor, "相机用户配置", new[] { "UserSet1", "UserSet2", "UserSet3" }, "UserSet1");
            Grid.SetColumn(editor, 1); content.Children.Add(editor); root.Children.Add(content); Content = root;
            Loaded += delegate { if (_targetCamera != null) SetEditor(ToCameraSettings(_targetCamera)); Dispatcher.BeginInvoke(new Action(RefreshDevices), DispatcherPriority.Background); };
            Closed += delegate { StopLive(); };
        }

        private CameraDeviceInfo Selected { get { return _grid.SelectedItem as CameraDeviceInfo; } }
        private void RefreshDevices()
        {
            _devices.Clear();
            try
            {
                foreach (var item in _vm.CameraRegistry.EnumerateAll()) _devices.Add(item);
                if (_targetCamera != null && !string.IsNullOrWhiteSpace(_targetCamera.DeviceId))
                    _grid.SelectedItem = _devices.FirstOrDefault(x => string.Equals(x.Vendor, _targetCamera.Vendor, StringComparison.OrdinalIgnoreCase) && string.Equals(x.DeviceId, _targetCamera.DeviceId, StringComparison.OrdinalIgnoreCase));
                else if (_targetCamera == null && _grid.SelectedItem == null)
                    _grid.SelectedItem = _devices.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.DeviceId));
                var targetText = _targetCamera == null ? string.Empty : " 正在配置 " + _targetCamera.StationName + " / " + _targetCamera.Name + "。";
                _status.Text = "发现 " + _devices.Count(x => !string.IsNullOrWhiteSpace(x.DeviceId)) + " 台相机。" + targetText;
            }
            catch (Exception ex) { ShowError(ex); }
        }
        private void Connect() { try { if (Selected == null || string.IsNullOrWhiteSpace(Selected.DeviceId)) return; var provider = _vm.ConnectCamera(Selected.Vendor, Selected.DeviceId); SetEditor(provider.GetSettings()); var actual = provider.ConnectedDevice; _status.Text = string.Format("{0} 已连接：{1} [{2}]{3}", actual.Vendor, actual.DisplayName, string.IsNullOrWhiteSpace(actual.SerialNumber) ? actual.DeviceId : actual.SerialNumber, string.IsNullOrWhiteSpace(actual.IpAddress) ? string.Empty : " @ " + actual.IpAddress); } catch (Exception ex) { ShowError(ex); } }
        private void Grab()
        {
            ICameraProvider provider = null;
            try
            {
                if (Selected == null) return;
                provider = _vm.ConnectCamera(Selected.Vendor, Selected.DeviceId); provider.ApplySettings(ReadEditor());
                var frame = provider.Acquire(3000); DisplayFrame(frame, Selected); var actual = provider.ConnectedDevice;
                _status.Text = string.Format("采集成功：{0} [{1}]，{2}×{3}", actual.DisplayName, string.IsNullOrWhiteSpace(actual.SerialNumber) ? actual.DeviceId : actual.SerialNumber, frame.Width, frame.Height);
            }
            catch (Exception ex) { ShowError(ex); }
            finally { StopIdleAcquisition(provider); }
        }
        private void Disconnect() { try { StopLive(); if (Selected != null) _vm.CameraRegistry.Disconnect(Selected.Vendor, Selected.DeviceId); _status.Text = "相机已断开。"; } catch (Exception ex) { ShowError(ex); } }
        private void ShowError(Exception ex) { _status.Text = ex.Message; MessageBox.Show(this, ex.Message, "相机操作失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        private void ToggleLive()
        {
            if (_liveCancellation != null) { StopLive(); return; }
            StartLive();
        }
        private void StartLive()
        {
            try
            {
                if (Selected == null || string.IsNullOrWhiteSpace(Selected.DeviceId)) return;
                var device = Selected;
                var provider = _vm.ConnectCamera(device.Vendor, device.DeviceId);
                provider.ApplySettings(ReadEditor());
                var cts = new CancellationTokenSource();
                _liveCancellation = cts;
                _liveButton.Content = "停止实时";
                _status.Text = device.Vendor + " 实时显示中：" + device.DisplayName;
                RunLiveLoopAsync(provider, device, cts.Token);
            }
            catch (Exception ex) { StopLive(); ShowError(ex); }
        }
        private async void RunLiveLoopAsync(ICameraProvider provider, CameraDeviceInfo device, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        var frame = await Task.Run(() => provider.Acquire(3000), token);
                        if (token.IsCancellationRequested) break;
                        DisplayFrame(frame, device);
                        _status.Text = string.Format("{0} 实时：{1}×{2}  {3:HH:mm:ss.fff}", device.DisplayName, frame.Width, frame.Height, frame.Timestamp);
                        await Task.Delay(10, token);
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex)
                    {
                        StopLive();
                        ShowError(ex);
                        break;
                    }
                }
            }
            finally { StopIdleAcquisition(provider); }
        }
        private void StopLive()
        {
            var cts = _liveCancellation;
            _liveCancellation = null;
            if (cts != null) cts.Cancel();
            if (_liveButton != null) _liveButton.Content = "实时显示";
        }
        private void DisplayFrame(CameraFrameData frame, CameraDeviceInfo device)
        {
            if (frame == null || frame.BgrPixels == null) return;
            var bitmap = BitmapSource.Create(frame.Width, frame.Height, 96, 96, PixelFormats.Bgr24, null, frame.BgrPixels, frame.Stride);
            bitmap.Freeze();
            _preview.Source = bitmap;
        }
        private void ApplySettings(bool saveUserSet)
        {
            try
            {
                if (Selected == null) return; var provider = _vm.ConnectCamera(Selected.Vendor, Selected.DeviceId); var settings = ReadEditor(); provider.ApplySettings(settings); if (saveUserSet) provider.SaveUserSet(settings.UserSet); SaveCameraDefinition(settings);
                _status.Text = saveUserSet ? "参数已应用并保存到相机 " + settings.UserSet : "相机参数已应用。";
            }
            catch (Exception ex) { ShowError(ex); }
        }
        private void LoadUserSet() { try { if (Selected == null) return; var provider = _vm.ConnectCamera(Selected.Vendor, Selected.DeviceId); provider.LoadUserSet(Convert.ToString(_userSet.SelectedItem)); SetEditor(provider.GetSettings()); _status.Text = "已从相机加载 " + _userSet.SelectedItem; } catch (Exception ex) { ShowError(ex); } }
        private CameraSettings ReadEditor() { double exposure, gain, rate; double.TryParse(_exposure.Text, out exposure); double.TryParse(_gain.Text, out gain); double.TryParse(_frameRate.Text, out rate); return new CameraSettings { ExposureUs = exposure, Gain = gain, TriggerMode = Convert.ToString(_triggerMode.SelectedItem), TriggerSource = Convert.ToString(_triggerSource.SelectedItem), PixelFormat = Convert.ToString(_pixelFormat.SelectedItem), FrameRateEnabled = _frameRateEnabled.IsChecked == true, FrameRate = rate, UserSet = Convert.ToString(_userSet.SelectedItem) }; }
        private void SetEditor(CameraSettings value) { _exposure.Text = value.ExposureUs.ToString("0.###"); _gain.Text = value.Gain.ToString("0.###"); _triggerMode.SelectedItem = value.TriggerMode; _triggerSource.SelectedItem = value.TriggerSource; _pixelFormat.SelectedItem = value.PixelFormat; _frameRateEnabled.IsChecked = value.FrameRateEnabled; _frameRate.Text = value.FrameRate.ToString("0.###"); _userSet.SelectedItem = value.UserSet; }
        private void SaveCameraDefinition(CameraSettings s)
        {
            if (Selected == null || string.IsNullOrWhiteSpace(Selected.DeviceId)) throw new InvalidOperationException("请先选择一台物理相机。");
            var item = _targetCamera;
            if (item == null)
            {
                item = _vm.Cameras.FirstOrDefault(x => string.Equals(x.StationName, _vm.StationName, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Vendor, Selected.Vendor, StringComparison.OrdinalIgnoreCase) && string.Equals(x.DeviceId, Selected.DeviceId, StringComparison.OrdinalIgnoreCase));
                if (item == null) item = _vm.Cameras.FirstOrDefault(x => string.Equals(x.StationName, _vm.StationName, StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(x.DeviceId));
                if (item == null) item = _vm.AddCameraForActiveStation();
            }
            item.RecipeName = string.Empty; item.StationName = _targetCamera == null ? _vm.StationName : item.StationName;
            item.Vendor = Selected.Vendor; item.DeviceId = Selected.DeviceId;
            item.ExposureUs = s.ExposureUs; item.Gain = s.Gain; item.TriggerMode = s.TriggerMode; item.TriggerSource = s.TriggerSource; item.PixelFormat = s.PixelFormat; item.FrameRateEnabled = s.FrameRateEnabled; item.FrameRate = s.FrameRate; item.UserSet = s.UserSet;
            _vm.BindCameraToSelectedNode(item); _vm.CommitProjectStructure();
            _status.Text = string.Format("已绑定：{0} / {1} → {2} [{3}]", item.StationName, item.Name, Selected.DisplayName, Selected.DeviceId);
        }
        private static CameraSettings ToCameraSettings(CameraDefinition value)
        {
            return new CameraSettings { ExposureUs = value.ExposureUs, Gain = value.Gain, TriggerMode = value.TriggerMode, TriggerSource = value.TriggerSource, PixelFormat = value.PixelFormat, FrameRateEnabled = value.FrameRateEnabled, FrameRate = value.FrameRate, UserSet = value.UserSet };
        }
        private static void StopIdleAcquisition(ICameraProvider provider)
        {
            var control = provider as ICameraAcquisitionControl;
            if (control != null) control.StopAcquisition();
        }
        private static TextBox AddEditor(Panel panel, string label, string value) { panel.Children.Add(new TextBlock { Text = label, Foreground = System.Windows.Media.Brushes.SlateGray, Margin = new Thickness(0, 4, 0, 2) }); var box = new TextBox { Text = value }; panel.Children.Add(box); return box; }
        private static ComboBox AddCombo(Panel panel, string label, object source, string value) { panel.Children.Add(new TextBlock { Text = label, Foreground = System.Windows.Media.Brushes.SlateGray, Margin = new Thickness(0, 4, 0, 2) }); var box = new ComboBox { ItemsSource = source as System.Collections.IEnumerable, IsEditable = true, SelectedItem = value }; panel.Children.Add(box); return box; }
    }
}
