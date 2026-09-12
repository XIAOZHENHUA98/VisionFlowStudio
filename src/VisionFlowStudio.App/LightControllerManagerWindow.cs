using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VisionFlowStudio.Core;
using VisionFlowStudio.Lighting;

namespace VisionFlowStudio.App
{
    public sealed class LightControllerManagerWindow : Window
    {
        private readonly MainViewModel _vm;
        private readonly DataGrid _grid;
        private readonly TextBox _channels;
        private readonly TextBlock _status;

        public LightControllerManagerWindow(MainViewModel vm, LightControllerDefinition target = null)
        {
            _vm = vm;
            Title = target == null ? "光源控制器管理" : "光源控制器管理 - " + target.StationName + " / " + target.Name;
            Width = 1120; Height = 620; MinWidth = 880; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var root = new DockPanel { Margin = new Thickness(10) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var add = new Button { Content = "＋ 新增控制器" };
            var delete = new Button { Content = "删除" };
            var test = new Button { Content = "测试连接" };
            var on = new Button { Content = "点亮通道" };
            var off = new Button { Content = "关闭通道" };
            var disconnect = new Button { Content = "断开连接" };
            var close = new Button { Content = "完成", IsDefault = true };
            _channels = new TextBox { Text = "1=100;2=100", Width = 180, Margin = new Thickness(8, 0, 8, 0), ToolTip = "格式：通道=亮度；多个通道用分号分隔，例如 1=100;2=200" };
            buttons.Children.Add(add); buttons.Children.Add(delete);
            buttons.Children.Add(new TextBlock { Text = "测试通道：", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) });
            buttons.Children.Add(_channels); buttons.Children.Add(test); buttons.Children.Add(on); buttons.Children.Add(off); buttons.Children.Add(disconnect); buttons.Children.Add(close);
            DockPanel.SetDock(buttons, Dock.Top); root.Children.Add(buttons);

            _status = new TextBlock
            {
                Text = "每个工站可配置多个控制器；相机的“通道=亮度”支持 1=100;2=200。采图节点默认点亮后等待 300 ms。",
                Margin = new Thickness(4, 10, 4, 2), Foreground = Brushes.SlateGray, TextWrapping = TextWrapping.Wrap
            };
            DockPanel.SetDock(_status, Dock.Bottom); root.Children.Add(_status);

            _grid = new DataGrid { ItemsSource = vm.LightControllers, AutoGenerateColumns = false, CanUserAddRows = false, Margin = new Thickness(0, 8, 0, 0), SelectionMode = DataGridSelectionMode.Single };
            _grid.Columns.Add(new DataGridTextColumn { Header = "名称", Binding = new System.Windows.Data.Binding("Name"), Width = 110 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "所属工站", Binding = new System.Windows.Data.Binding("StationName"), Width = 130 });
            _grid.Columns.Add(new DataGridComboBoxColumn { Header = "连接方式", ItemsSource = new[] { "Ethernet", "Serial" }, SelectedItemBinding = new System.Windows.Data.Binding("ConnectionMode"), Width = 100 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "IP 地址", Binding = new System.Windows.Data.Binding("Host"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            _grid.Columns.Add(new DataGridTextColumn { Header = "连接超时(s)", Binding = new System.Windows.Data.Binding("ConnectTimeoutSeconds"), Width = 90 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "串口号", Binding = new System.Windows.Data.Binding("SerialPortNumber"), Width = 75 });
            _grid.Columns.Add(new DataGridTextColumn { Header = "波特率", Binding = new System.Windows.Data.Binding("BaudRate"), Width = 90 });
            _grid.Columns.Add(new DataGridCheckBoxColumn { Header = "启用", Binding = new System.Windows.Data.Binding("Enabled"), Width = 60 });
            root.Children.Add(_grid);
            Content = root;

            add.Click += delegate { var item = _vm.AddLightControllerForActiveStation(); _grid.SelectedItem = item; _grid.ScrollIntoView(item); };
            delete.Click += delegate { _vm.RemoveLightController(Selected); };
            test.Click += async delegate { await TestSelectedAsync(); };
            on.Click += delegate { SetPower(true); };
            off.Click += delegate { SetPower(false); };
            disconnect.Click += delegate { if (Selected != null) { _vm.LightControllerRegistry.Disconnect(Selected); _status.Text = Selected.Name + " 已断开。"; } };
            close.Click += delegate { _vm.CommitProjectStructure(); Close(); };
            Closed += delegate { _vm.CommitProjectStructure(); };
            Loaded += delegate { _grid.SelectedItem = target ?? vm.LightControllers.FirstOrDefault(); };
        }

        private LightControllerDefinition Selected { get { return _grid.SelectedItem as LightControllerDefinition; } }

        private async Task TestSelectedAsync()
        {
            CommitGrid();
            var item = Selected;
            if (item == null) { _status.Text = "请先选择光源控制器。"; return; }
            _status.Text = "正在连接 " + item.Name + "...";
            var result = await Task.Run(() => _vm.LightControllerRegistry.TestConnection(item));
            _status.Text = result.Message;
        }

        private void SetPower(bool on)
        {
            try
            {
                CommitGrid();
                var item = Selected;
                if (item == null) throw new InvalidOperationException("请先选择光源控制器。");
                var channels = LightControllerRegistry.ParseChannels(_channels.Text);
                if (on) _vm.LightControllerRegistry.TurnOn(item, channels);
                else _vm.LightControllerRegistry.TurnOff(item, channels.Select(x => x.Channel));
                _status.Text = item.Name + (on ? " 已点亮：" : " 已关闭：") + string.Join(",", channels.Select(x => x.Channel));
            }
            catch (Exception ex) { _status.Text = ex.Message; }
        }

        private void CommitGrid()
        {
            _grid.CommitEdit(DataGridEditingUnit.Cell, true);
            _grid.CommitEdit(DataGridEditingUnit.Row, true);
        }
    }
}
