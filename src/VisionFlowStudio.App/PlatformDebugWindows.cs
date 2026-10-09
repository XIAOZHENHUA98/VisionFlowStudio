using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using VisionFlowStudio.Core;
using VisionFlowStudio.Halcon;

namespace VisionFlowStudio.App
{
    public sealed class HalconScriptDebugWindow : Window
    {
        private static readonly string[] InterfaceGroups = { "图形输入", "图形输出", "控制输入", "控制输出" };
        private readonly MainViewModel _vm;
        private readonly FlowNodeViewModel _node;
        private readonly string _path;
        private readonly TextBox _editor;
        private readonly TextBlock _status;
        private readonly DataGrid _interfaceGrid;
        private readonly DataGrid _iconicGrid;
        private readonly Image _iconicPreview;
        private readonly TextBox _intervalBox;
        private readonly Button _runOnceButton;
        private readonly Button _continuousButton;
        private readonly Button _stopButton;
        private readonly Button _remoteDebugButton;
        private readonly ObservableCollection<HalconInterfaceParameter> _interfaceParameters = new ObservableCollection<HalconInterfaceParameter>();
        private readonly ObservableCollection<HalconDebugDataVariable> _dataVariables = new ObservableCollection<HalconDebugDataVariable>();
        private readonly ObservableCollection<HalconDebugIconicVariable> _iconicVariables = new ObservableCollection<HalconDebugIconicVariable>();
        private readonly ObservableCollection<HalconDebugRunHistory> _runHistory = new ObservableCollection<HalconDebugRunHistory>();
        private CancellationTokenSource _runCancellation;
        private IHalconDebugSession _remoteDebugSession;
        private bool _isRunning;
        private bool _isClosing;
        private XDocument _document;
        private XElement _procedure;
        private XElement _interface;
        private XElement _body;

        public HalconScriptDebugWindow(MainViewModel vm, FlowNodeViewModel node, string path)
        {
            _vm = vm; _node = node; _path = Path.GetFullPath(_vm.ResolveVisionProgramPath(path));
            if (!File.Exists(_path)) throw new FileNotFoundException("找不到 HALCON Procedure", _path);
            Title = "HALCON HDVP 脚本调试 - " + Path.GetFileName(_path); Width = 1180; Height = 780; MinWidth = 820; MinHeight = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var root = new DockPanel(); var top = new DockPanel { Margin = new Thickness(8) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var save = CreateToolbarButton("保存脚本", 82); var reload = CreateToolbarButton("重新载入", 82); var hdevelop = CreateToolbarButton("HDevelop 打开", 105);
            _runOnceButton = CreateToolbarButton("单次观察", 82); _continuousButton = CreateToolbarButton("连续观察", 82); _stopButton = CreateToolbarButton("停止", 64); _remoteDebugButton = CreateToolbarButton("HDevelop 单步调试", 132);
            _intervalBox = new TextBox { Text = "500", Width = 54, Height = 25, Margin = new Thickness(3, 0, 3, 0), VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "连续观察间隔（毫秒）" };
            _stopButton.IsEnabled = false;
            save.Click += delegate { Save(); }; reload.Click += delegate { LoadText(); }; hdevelop.Click += delegate { OpenHDevelop(); };
            _runOnceButton.Click += async delegate { await RunOnceAsync(); };
            _continuousButton.Click += async delegate { await RunContinuousAsync(); };
            _stopButton.Click += delegate { StopRunning(); };
            _remoteDebugButton.Click += async delegate { await RunRemoteDebugAsync(); };
            buttons.Children.Add(save); buttons.Children.Add(reload); buttons.Children.Add(_runOnceButton); buttons.Children.Add(_continuousButton);
            buttons.Children.Add(new TextBlock { Text = "间隔", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) }); buttons.Children.Add(_intervalBox);
            buttons.Children.Add(_stopButton); buttons.Children.Add(hdevelop); buttons.Children.Add(_remoteDebugButton);
            _status = new TextBlock { Text = _path, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = "应用内观察显示一次完整过程的输出；逐行单步由 HDevelop 官方调试器完成。" };
            DockPanel.SetDock(buttons, Dock.Left); top.Children.Add(buttons); top.Children.Add(_status); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);

            var split = new Grid(); split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) }); split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) }); split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            _editor = new TextBox { AcceptsReturn = true, AcceptsTab = true, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 14, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.NoWrap, Margin = new Thickness(8) };
            Grid.SetColumn(_editor, 0); split.Children.Add(_editor); var splitter = new GridSplitter { Width = 5, HorizontalAlignment = HorizontalAlignment.Stretch }; Grid.SetColumn(splitter, 1); split.Children.Add(splitter);
            var right = new TabControl { Margin = new Thickness(8) };
            var interfacePanel = new DockPanel();
            var interfaceTools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4) };
            var groupPicker = new ComboBox { ItemsSource = InterfaceGroups, SelectedIndex = 0, Width = 100 };
            var addParameter = new Button { Content = "＋ 新增" }; var deleteParameter = new Button { Content = "删除" }; var moveUp = new Button { Content = "上移" }; var moveDown = new Button { Content = "下移" }; var toggleVector = new Button { Content = "标量/向量" };
            addParameter.Click += delegate { AddInterfaceParameter((string)groupPicker.SelectedItem); };
            deleteParameter.Click += delegate { var item = _interfaceGrid.SelectedItem as HalconInterfaceParameter; if (item != null) _interfaceParameters.Remove(item); };
            moveUp.Click += delegate { MoveInterfaceParameter(-1); }; moveDown.Click += delegate { MoveInterfaceParameter(1); };
            toggleVector.Click += delegate { var item = _interfaceGrid.SelectedItem as HalconInterfaceParameter; if (item != null) { item.Dimension = item.Dimension == 0 ? 1 : 0; _interfaceGrid.Items.Refresh(); } };
            interfaceTools.Children.Add(groupPicker); interfaceTools.Children.Add(addParameter); interfaceTools.Children.Add(deleteParameter); interfaceTools.Children.Add(moveUp); interfaceTools.Children.Add(moveDown); interfaceTools.Children.Add(toggleVector);
            DockPanel.SetDock(interfaceTools, Dock.Top); interfacePanel.Children.Add(interfaceTools);
            _interfaceGrid = new DataGrid { ItemsSource = _interfaceParameters, AutoGenerateColumns = false, CanUserAddRows = false, SelectionMode = DataGridSelectionMode.Single };
            _interfaceGrid.Columns.Add(new DataGridComboBoxColumn { Header = "参数类别", ItemsSource = InterfaceGroups, SelectedItemBinding = new System.Windows.Data.Binding("Group") { Mode = System.Windows.Data.BindingMode.TwoWay }, Width = 105 });
            _interfaceGrid.Columns.Add(new DataGridTextColumn { Header = "参数名称", Binding = new System.Windows.Data.Binding("Name") { Mode = System.Windows.Data.BindingMode.TwoWay, UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged }, Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            _interfaceGrid.Columns.Add(new DataGridComboBoxColumn { Header = "维度", ItemsSource = new[] { 0, 1 }, SelectedItemBinding = new System.Windows.Data.Binding("Dimension") { Mode = System.Windows.Data.BindingMode.TwoWay }, Width = 60 });
            interfacePanel.Children.Add(_interfaceGrid); right.Items.Add(new TabItem { Header = "函数接口", Content = interfacePanel });

            var callPanel = new DockPanel(); var hint = new TextBlock { Text = "调用参数（Input.参数名 会作为控制输入）", FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 6, 4, 8) }; DockPanel.SetDock(hint, Dock.Top); callPanel.Children.Add(hint);
            var parameters = new DataGrid { ItemsSource = node.Parameters, AutoGenerateColumns = false, CanUserAddRows = true, CanUserDeleteRows = true };
            parameters.Columns.Add(new DataGridTextColumn { Header = "参数名", Binding = new System.Windows.Data.Binding("Key"), Width = 170 }); parameters.Columns.Add(new DataGridTextColumn { Header = "值", Binding = new System.Windows.Data.Binding("Value"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            callPanel.Children.Add(parameters); right.Items.Add(new TabItem { Header = "调用参数", Content = callPanel });

            var dataGrid = new DataGrid { ItemsSource = _dataVariables, AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false };
            dataGrid.Columns.Add(new DataGridTextColumn { Header = "变量", Binding = new System.Windows.Data.Binding("Name"), Width = 140 });
            dataGrid.Columns.Add(new DataGridTextColumn { Header = "类型", Binding = new System.Windows.Data.Binding("Type"), Width = 95 });
            dataGrid.Columns.Add(new DataGridTextColumn { Header = "值", Binding = new System.Windows.Data.Binding("Value"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            right.Items.Add(new TabItem { Header = "数据变量", Content = dataGrid });

            var iconicPanel = new Grid(); iconicPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(170) }); iconicPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) }); iconicPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _iconicGrid = new DataGrid { ItemsSource = _iconicVariables, AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, SelectionMode = DataGridSelectionMode.Single };
            _iconicGrid.Columns.Add(new DataGridTextColumn { Header = "变量", Binding = new System.Windows.Data.Binding("Name"), Width = 130 });
            _iconicGrid.Columns.Add(new DataGridTextColumn { Header = "类型", Binding = new System.Windows.Data.Binding("Type"), Width = 85 });
            _iconicGrid.Columns.Add(new DataGridTextColumn { Header = "说明", Binding = new System.Windows.Data.Binding("Summary"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            _iconicGrid.SelectionChanged += delegate { var selected = _iconicGrid.SelectedItem as HalconDebugIconicVariable; _iconicPreview.Source = selected == null ? null : selected.Preview; };
            iconicPanel.Children.Add(_iconicGrid); var iconicSplitter = new GridSplitter { Height = 5, HorizontalAlignment = HorizontalAlignment.Stretch }; Grid.SetRow(iconicSplitter, 1); iconicPanel.Children.Add(iconicSplitter);
            _iconicPreview = new Image { Stretch = Stretch.Uniform, SnapsToDevicePixels = true };
            var previewBorder = new Border { Background = new SolidColorBrush(Color.FromRgb(10, 17, 31)), BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1), Child = _iconicPreview }; Grid.SetRow(previewBorder, 2); iconicPanel.Children.Add(previewBorder);
            right.Items.Add(new TabItem { Header = "图形变量", Content = iconicPanel });

            var historyGrid = new DataGrid { ItemsSource = _runHistory, AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false };
            historyGrid.Columns.Add(new DataGridTextColumn { Header = "时间", Binding = new System.Windows.Data.Binding("Time"), Width = 82 });
            historyGrid.Columns.Add(new DataGridTextColumn { Header = "方式", Binding = new System.Windows.Data.Binding("Mode"), Width = 90 });
            historyGrid.Columns.Add(new DataGridTextColumn { Header = "结果", Binding = new System.Windows.Data.Binding("Status"), Width = 70 });
            historyGrid.Columns.Add(new DataGridTextColumn { Header = "耗时", Binding = new System.Windows.Data.Binding("Cost"), Width = 75 });
            historyGrid.Columns.Add(new DataGridTextColumn { Header = "信息", Binding = new System.Windows.Data.Binding("Message"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            right.Items.Add(new TabItem { Header = "运行历史", Content = historyGrid });

            Grid.SetColumn(right, 2); split.Children.Add(right); root.Children.Add(split); Content = root;
            Closing += delegate { _isClosing = true; StopRunning(); };
            LoadText();
        }

        private static Button CreateToolbarButton(string text, double width)
        {
            return new Button { Content = text, Width = width, Height = 27, Margin = new Thickness(2, 0, 2, 0) };
        }

        private bool BeginRun()
        {
            if (_isRunning) return false;
            if (!Save()) return false;
            _isRunning = true;
            _runCancellation = new CancellationTokenSource();
            _runOnceButton.IsEnabled = false;
            _continuousButton.IsEnabled = false;
            _remoteDebugButton.IsEnabled = false;
            _stopButton.IsEnabled = true;
            return true;
        }

        private void EndRun()
        {
            if (_runCancellation != null) _runCancellation.Dispose();
            _runCancellation = null;
            _isRunning = false;
            if (_isClosing) return;
            _runOnceButton.IsEnabled = true;
            _continuousButton.IsEnabled = true;
            _remoteDebugButton.IsEnabled = true;
            _stopButton.IsEnabled = false;
        }

        private async Task RunOnceAsync()
        {
            if (!BeginRun()) return;
            try
            {
                _status.Text = "正在执行一次完整 HALCON Procedure 并采集输出变量……";
                var result = await _vm.RunHalconObserverAsync(_node, _runCancellation.Token);
                CaptureResult("单次观察", result);
            }
            catch (OperationCanceledException) { if (!_isClosing) _status.Text = "已停止；HALCON 当前算子无法强制中断时，会在本次运行结束后停止。"; }
            catch (Exception ex) { ShowRunError("HALCON 单次观察失败", ex); }
            finally { EndRun(); }
        }

        private async Task RunContinuousAsync()
        {
            if (!BeginRun()) return;
            try
            {
                int interval;
                if (!int.TryParse(_intervalBox.Text, out interval)) interval = 500;
                interval = Math.Max(0, Math.Min(60000, interval));
                _intervalBox.Text = interval.ToString();
                while (!_runCancellation.IsCancellationRequested)
                {
                    _status.Text = "连续观察中：每次完整执行后刷新图形变量和数据变量……";
                    var result = await _vm.RunHalconObserverAsync(_node, _runCancellation.Token);
                    CaptureResult("连续观察", result);
                    if (_runCancellation.IsCancellationRequested) break;
                    await Task.Delay(interval, _runCancellation.Token);
                }
            }
            catch (OperationCanceledException) { if (!_isClosing) _status.Text = "连续观察已停止。"; }
            catch (Exception ex) { ShowRunError("HALCON 连续观察失败", ex); }
            finally { EndRun(); }
        }

        private async Task RunRemoteDebugAsync()
        {
            if (!BeginRun()) return;
            try
            {
                var imagePath = _vm.ResolveDebugImagePath(_node);
                var options = new HalconDebugSessionOptions { Port = FindAvailablePort(), Password = "VisionFlow-" + Guid.NewGuid().ToString("N").Substring(0, 8) };
                _remoteDebugSession = _vm.CreateHalconDebugSession(options);
                var config = _vm.CreateHalconDebugConfig(_node, imagePath);
                var context = _vm.CreateHalconDebugContext();
                _status.Text = "正在启动 HDevelop 调试服务器；调试结束前，生产 HALCON 节点会等待。";
                var executeTask = _remoteDebugSession.ExecuteAsync(config, context);
                for (var index = 0; index < 60 && !_remoteDebugSession.IsServerRunning && !executeTask.IsCompleted; index++)
                    await Task.Delay(50);
                if (!executeTask.IsCompleted)
                {
                    OpenHDevelop();
                    ShowRemoteDebugConnectionDialog(options);
                    _status.Text = "等待 HDevelop 连接/调试：localhost:" + options.Port + "；可用“停止”结束会话。";
                }
                var result = await executeTask;
                if (!result.Outputs.ContainsKey("InputImagePath")) result.Outputs["InputImagePath"] = imagePath ?? string.Empty;
                _vm.ApplyHalconDebugResult(_node, result);
                CaptureResult("HDevelop 单步", result);
            }
            catch (Exception ex) { ShowRunError("HDevelop 远程调试失败", ex); }
            finally
            {
                if (_remoteDebugSession != null) _remoteDebugSession.Dispose();
                _remoteDebugSession = null;
                EndRun();
            }
        }

        private void StopRunning()
        {
            if (_runCancellation != null) _runCancellation.Cancel();
            if (_remoteDebugSession != null) _remoteDebugSession.Stop();
            if (!_isClosing && _isRunning) _status.Text = _remoteDebugSession == null
                ? "已请求停止；本次 HALCON 调用完成后不再继续。"
                : "已请求停止 HDevelop 调试会话。";
        }

        private void ShowRemoteDebugConnectionDialog(HalconDebugSessionOptions options)
        {
            var dialog = new Window
            {
                Owner = this,
                Title = "HDevelop 远程调试连接信息",
                Width = 560,
                Height = 360,
                MinWidth = 500,
                MinHeight = 330,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.CanResizeWithGrip
            };
            var root = new DockPanel { Margin = new Thickness(16) };
            var title = new TextBlock
            {
                Text = "HDevelop 已打开，请选择“执行 → 附加到进程”并填写以下信息。",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            };
            DockPanel.SetDock(title, Dock.Top); root.Children.Add(title);

            var fields = new Grid();
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
            for (var index = 0; index < 3; index++) fields.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var copyStatus = new TextBlock { Foreground = Brushes.SeaGreen, Margin = new Thickness(0, 10, 0, 4) };
            AddConnectionField(fields, 0, "主机", "localhost", "复制主机", copyStatus);
            AddConnectionField(fields, 1, "端口", options.Port.ToString(), "复制端口", copyStatus);
            AddConnectionField(fields, 2, "密码", options.Password, "复制密码", copyStatus);
            DockPanel.SetDock(fields, Dock.Top); root.Children.Add(fields);

            var allText = "主机: localhost" + Environment.NewLine + "端口: " + options.Port + Environment.NewLine + "密码: " + options.Password;
            var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var copyAll = new Button { Content = "复制全部连接信息", MinWidth = 130, Height = 30, Margin = new Thickness(4) };
            var close = new Button { Content = "我已连接 / 关闭", MinWidth = 115, Height = 30, Margin = new Thickness(4), IsDefault = true };
            copyAll.Click += delegate { CopyDebugText(allText, copyStatus); };
            close.Click += delegate { dialog.Close(); };
            actions.Children.Add(copyAll); actions.Children.Add(close);
            DockPanel.SetDock(actions, Dock.Bottom); root.Children.Add(actions);
            DockPanel.SetDock(copyStatus, Dock.Bottom); root.Children.Add(copyStatus);

            var note = new TextBlock
            {
                Text = "上面的内容可以直接选中并按 Ctrl+C，也可以使用右侧复制按钮。连接后可在 HDevelop 中使用断点、单步、继续和变量窗口。调试期间本软件中的生产 HALCON 节点会等待。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.DimGray,
                Margin = new Thickness(0, 14, 0, 0)
            };
            root.Children.Add(note);
            dialog.Content = root;
            dialog.ShowDialog();
        }

        private void AddConnectionField(Grid grid, int row, string label, string value, string copyText, TextBlock copyStatus)
        {
            var caption = new TextBlock { Text = label + "：", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 5, 8, 5) };
            Grid.SetRow(caption, row); Grid.SetColumn(caption, 0); grid.Children.Add(caption);
            var textBox = new TextBox { Text = value, IsReadOnly = true, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 8, 4), Padding = new Thickness(6, 3, 6, 3) };
            Grid.SetRow(textBox, row); Grid.SetColumn(textBox, 1); grid.Children.Add(textBox);
            var copy = new Button { Content = copyText, Height = 27, Margin = new Thickness(0, 4, 0, 4) };
            copy.Click += delegate { CopyDebugText(value, copyStatus); textBox.Focus(); textBox.SelectAll(); };
            Grid.SetRow(copy, row); Grid.SetColumn(copy, 2); grid.Children.Add(copy);
        }

        private void CopyDebugText(string value, TextBlock copyStatus)
        {
            try
            {
                Clipboard.SetText(value ?? string.Empty);
                copyStatus.Text = "已复制到剪贴板";
            }
            catch (Exception ex) { copyStatus.Text = "复制失败：" + ex.Message; copyStatus.Foreground = Brushes.IndianRed; }
        }

        private void CaptureResult(string mode, NodeRunResult result)
        {
            if (result == null) return;
            _dataVariables.Clear();
            _iconicVariables.Clear();
            foreach (var pair in result.Outputs.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                var frame = pair.Value as CameraFrameData;
                var snapshot = pair.Value as VisionIconicSnapshot;
                if (frame != null)
                {
                    _iconicVariables.Add(new HalconDebugIconicVariable { Name = pair.Key, Type = "Image", Summary = frame.Width + " × " + frame.Height, Preview = CreateBitmap(frame) });
                }
                else if (snapshot != null)
                {
                    _iconicVariables.Add(new HalconDebugIconicVariable { Name = pair.Key, Type = snapshot.ObjectType, Summary = snapshot.Summary, Preview = CreateBitmap(snapshot.Preview) });
                }
                else
                {
                    _dataVariables.Add(new HalconDebugDataVariable { Name = pair.Key, Type = GetValueType(pair.Value), Value = FormatValue(pair.Value) });
                }
            }
            var graphicalOutputCount = _iconicVariables.Count;
            object inputPathValue;
            var inputPath = result.Outputs.TryGetValue("InputImagePath", out inputPathValue) ? inputPathValue as string : string.Empty;
            var inputPreview = LoadBitmapFromPath(inputPath);
            if (inputPreview != null)
            {
                var inputName = _node.Get("ImageInputName", "InputImage") + "（输入）";
                var summary = inputPreview.PixelWidth + " × " + inputPreview.PixelHeight;
                if (graphicalOutputCount == 0)
                    summary += "；当前 HDVP 未声明图形输出，SymbolXLDs 等局部图形变量需添加到“函数接口 → 图形输出”";
                var inputVariable = new HalconDebugIconicVariable { Name = inputName, Type = "Input Image", Summary = summary, Preview = inputPreview };
                if (graphicalOutputCount == 0) _iconicVariables.Insert(0, inputVariable);
                else _iconicVariables.Add(inputVariable);
            }
            if (_iconicVariables.Count > 0) _iconicGrid.SelectedItem = _iconicVariables[0];
            else _iconicPreview.Source = null;
            _runHistory.Insert(0, new HalconDebugRunHistory
            {
                Time = DateTime.Now.ToString("HH:mm:ss"), Mode = mode, Status = result.Status.ToString(),
                Cost = result.CostMs.ToString("0.0 ms"), Message = result.Message ?? string.Empty
            });
            while (_runHistory.Count > 100) _runHistory.RemoveAt(_runHistory.Count - 1);
            _status.Text = string.Format("{0}：{1}，{2:0.0} ms；数据变量 {3}，图形变量 {4}{5}", mode, result.Status, result.CostMs, _dataVariables.Count, _iconicVariables.Count,
                graphicalOutputCount == 0 ? "（仅输入图像；HDVP 未声明图形输出）" : string.Empty);
        }

        private static BitmapSource CreateBitmap(CameraFrameData frame)
        {
            if (frame == null || frame.BgrPixels == null || frame.Width <= 0 || frame.Height <= 0 || frame.Stride <= 0) return null;
            var bitmap = BitmapSource.Create(frame.Width, frame.Height, 96, 96, PixelFormats.Bgr24, null, frame.BgrPixels, frame.Stride);
            bitmap.Freeze();
            return bitmap;
        }

        private static BitmapSource LoadBitmapFromPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            try
            {
                var image = new BitmapImage();
                using (var stream = File.OpenRead(path))
                {
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                }
                return image;
            }
            catch { return null; }
        }

        private static string GetValueType(object value)
        {
            if (value == null) return "null";
            var array = value as Array;
            return array == null ? value.GetType().Name : (value.GetType().GetElementType() == null ? "Array" : value.GetType().GetElementType().Name + "[]");
        }

        private static string FormatValue(object value)
        {
            if (value == null) return "<null>";
            var array = value as Array;
            if (array == null) return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
            var values = array.Cast<object>().Take(100).Select(x => Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture));
            return "[" + string.Join(", ", values) + (array.Length > 100 ? ", …" : string.Empty) + "]";
        }

        private void ShowRunError(string title, Exception ex)
        {
            if (_isClosing) return;
            _status.Text = ex.Message;
            MessageBox.Show(this, ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Error);
        }

        private static int FindAvailablePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            try { listener.Start(); return ((IPEndPoint)listener.LocalEndpoint).Port; }
            finally { listener.Stop(); }
        }

        private void LoadText()
        {
            try
            {
                _document = XDocument.Load(_path, LoadOptions.PreserveWhitespace);
                _procedure = _document.Descendants("procedure").FirstOrDefault();
                if (_procedure == null) throw new InvalidDataException("HDVP 中找不到 procedure 节点");
                _interface = _procedure.Element("interface");
                if (_interface == null) { _interface = new XElement("interface"); _procedure.AddFirst(_interface); }
                _body = _procedure.Element("body");
                if (_body == null) throw new InvalidDataException("HDVP 中找不到 procedure/body 节点");
                _editor.Text = HalconScriptBodyCodec.Read(_body);
                LoadInterfaceParameters();
                _status.Text = "已载入过程 " + (string)_procedure.Attribute("name") + "：" + _path;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "载入 HDVP 失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private bool Save()
        {
            try
            {
                if (_document == null || _body == null || _interface == null) throw new InvalidOperationException("HDVP 尚未正确载入");
                ValidateInterfaceParameters();
                HalconScriptBodyCodec.Write(_body, _editor.Text);
                SaveInterfaceParameters();
                var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false, NewLineHandling = NewLineHandling.None };
                using (var writer = XmlWriter.Create(_path, settings)) _document.Save(writer);
                SyncNodeInvocationParameters();
                _vm.ReloadHalconProcedure(_path);
                _status.Text = "函数体和接口参数已写回 HDVP：" + _path; return true;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存 HDVP 失败", MessageBoxButton.OK, MessageBoxImage.Error); return false; }
        }

        private void LoadInterfaceParameters()
        {
            _interfaceParameters.Clear();
            foreach (var mapping in GetGroupMappings())
                foreach (var parameter in _interface.Elements(mapping.Value).Elements("par"))
                    _interfaceParameters.Add(new HalconInterfaceParameter { Group = mapping.Key, Name = (string)parameter.Attribute("name") ?? string.Empty, Dimension = (int?)parameter.Attribute("dimension") ?? 0 });
        }

        private void SaveInterfaceParameters()
        {
            foreach (var mapping in GetGroupMappings()) _interface.Elements(mapping.Value).Remove();
            foreach (var mapping in GetGroupMappings())
            {
                var items = _interfaceParameters.Where(x => x.Group == mapping.Key).ToList(); if (items.Count == 0) continue;
                var group = new XElement(mapping.Value);
                foreach (var item in items) group.Add(new XElement("par", new XAttribute("name", item.Name), new XAttribute("base_type", mapping.Value == "io" || mapping.Value == "oo" ? "iconic" : "ctrl"), new XAttribute("dimension", item.Dimension)));
                _interface.Add(group);
            }
            SyncParameterDocumentation();
        }

        private void SyncParameterDocumentation()
        {
            var docu = _procedure.Element("docu"); if (docu == null) return;
            var parameters = docu.Element("parameters"); if (parameters == null) { parameters = new XElement("parameters"); docu.AddFirst(parameters); }
            var existing = parameters.Elements("parameter").Where(x => x.Attribute("id") != null).GroupBy(x => (string)x.Attribute("id"), StringComparer.Ordinal).ToDictionary(x => x.Key, x => new XElement(x.First()), StringComparer.Ordinal);
            parameters.Elements("parameter").Remove();
            foreach (var item in _interfaceParameters) { XElement old; parameters.Add(existing.TryGetValue(item.Name, out old) ? old : new XElement("parameter", new XAttribute("id", item.Name))); }
        }

        private void ValidateInterfaceParameters()
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in _interfaceParameters)
            {
                if (string.IsNullOrWhiteSpace(item.Name) || !Regex.IsMatch(item.Name, "^[A-Za-z_][A-Za-z0-9_]*$")) throw new InvalidOperationException("参数名必须是合法的 HDevelop 标识符：" + item.Name);
                if (!InterfaceGroups.Contains(item.Group)) throw new InvalidOperationException("未知参数类别：" + item.Group);
                if (item.Dimension != 0 && item.Dimension != 1) throw new InvalidOperationException("参数维度只能是 0（标量）或 1（向量）");
                if (!names.Add(item.Name)) throw new InvalidOperationException("函数接口参数名重复：" + item.Name);
            }
        }

        private void SyncNodeInvocationParameters()
        {
            _vm.SelectedNode = _node;
            var imageInput = _interfaceParameters.FirstOrDefault(x => x.Group == "图形输入"); if (imageInput != null) _vm.HalconImageInputName = imageInput.Name;
            var controlOutputs = _interfaceParameters.Where(x => x.Group == "控制输出").ToList();
            var okOutput = controlOutputs.FirstOrDefault(x => string.Equals(x.Name, "IsOK", StringComparison.OrdinalIgnoreCase)) ?? controlOutputs.FirstOrDefault(); if (okOutput != null) _vm.HalconOkOutputName = okOutput.Name;
            var controlInputNames = new HashSet<string>(_interfaceParameters.Where(x => x.Group == "控制输入").Select(x => x.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var old in _node.Parameters.Where(x => x.Key != null && x.Key.StartsWith("Input.", StringComparison.OrdinalIgnoreCase) && !controlInputNames.Contains(x.Key.Substring(6))).ToList()) _node.Parameters.Remove(old);
            foreach (var name in controlInputNames) if (!_node.Parameters.Any(x => string.Equals(x.Key, "Input." + name, StringComparison.OrdinalIgnoreCase))) _node.SetParameter("Input." + name, "0");
        }

        private void AddInterfaceParameter(string group)
        {
            if (string.IsNullOrWhiteSpace(group)) group = InterfaceGroups[0];
            var prefix = group == "图形输入" ? "Image" : group == "图形输出" ? "ResultImage" : group == "控制输入" ? "Param" : "Result";
            var index = 1; var name = prefix; while (_interfaceParameters.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) name = prefix + index++;
            var item = new HalconInterfaceParameter { Group = group, Name = name, Dimension = 0 }; _interfaceParameters.Add(item); _interfaceGrid.SelectedItem = item; _interfaceGrid.ScrollIntoView(item);
        }

        private void MoveInterfaceParameter(int direction)
        {
            var item = _interfaceGrid.SelectedItem as HalconInterfaceParameter; if (item == null) return;
            var sameGroup = _interfaceParameters.Where(x => x.Group == item.Group).ToList(); var position = sameGroup.IndexOf(item); var targetPosition = position + direction;
            if (targetPosition < 0 || targetPosition >= sameGroup.Count) return;
            _interfaceParameters.Move(_interfaceParameters.IndexOf(item), _interfaceParameters.IndexOf(sameGroup[targetPosition])); _interfaceGrid.SelectedItem = item;
        }

        private static IEnumerable<KeyValuePair<string, string>> GetGroupMappings()
        {
            yield return new KeyValuePair<string, string>("图形输入", "io"); yield return new KeyValuePair<string, string>("图形输出", "oo"); yield return new KeyValuePair<string, string>("控制输入", "ic"); yield return new KeyValuePair<string, string>("控制输出", "oc");
        }
        private void OpenHDevelop()
        {
            try
            {
                var exe = Path.Combine(HalconAdapter.RootDirectory, "bin", "x64-win64", "hdevelop.exe");
                if (!File.Exists(exe)) throw new FileNotFoundException("找不到 HDevelop", exe);
                Process.Start(exe, "\"" + _path + "\"");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "打开 HDevelop 失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }

    public sealed class HalconInterfaceParameter
    {
        public string Group { get; set; }
        public string Name { get; set; }
        public int Dimension { get; set; }
    }

    public sealed class HalconDebugDataVariable
    {
        public string Name { get; set; }
        public string Type { get; set; }
        public string Value { get; set; }
    }

    public sealed class HalconDebugIconicVariable
    {
        public string Name { get; set; }
        public string Type { get; set; }
        public string Summary { get; set; }
        public BitmapSource Preview { get; set; }
    }

    public sealed class HalconDebugRunHistory
    {
        public string Time { get; set; }
        public string Mode { get; set; }
        public string Status { get; set; }
        public string Cost { get; set; }
        public string Message { get; set; }
    }
}
