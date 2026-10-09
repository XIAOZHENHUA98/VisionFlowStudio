using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace VisionFlowStudio.App
{
    public sealed class AiFlowAssistantWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly ApplicationSettings _settings;
        private readonly ComboBox _provider;
        private readonly TextBox _baseUrl;
        private readonly ComboBox _model;
        private readonly PasswordBox _apiKey;
        private readonly ComboBox _mode;
        private readonly TextBlock _requestTitle;
        private readonly TextBox _request;
        private readonly TextBox _preview;
        private readonly TextBlock _status;
        private readonly Button _generate;
        private readonly Button _apply;
        private readonly Button _cancelRequest;
        private readonly CheckBox _remember;
        private CancellationTokenSource _cancellation;
        private AiFlowPlanCompilation _compilation;
        private AiHalconProcedureCompilation _halconCompilation;
        private string _activeProvider;

        public AiFlowAssistantWindow(MainViewModel viewModel)
        {
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            Title = "AI 工程助手"; Width = 1120; Height = 760; MinWidth = 900; MinHeight = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner; Background = new SolidColorBrush(Color.FromRgb(241, 245, 249));
            _settings = ApplicationSettingsStore.Load();
            _activeProvider = AiProviderCatalog.NormalizeId(_settings.AiProvider);

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(200) }); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new Border { Background = new SolidColorBrush(Color.FromRgb(15, 118, 110)), Padding = new Thickness(22, 16, 22, 16) };
            var headerStack = new StackPanel();
            headerStack.Children.Add(new TextBlock { Text = "AI 工程助手", Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeights.SemiBold });
            headerStack.Children.Add(new TextBlock { Text = "生成流程架构，或生成可由工程师审核的 HALCON HDVP 初稿；保存前在本机严格校验。", Foreground = new SolidColorBrush(Color.FromRgb(204, 251, 241)), Margin = new Thickness(0, 5, 0, 0) });
            header.Child = headerStack; Grid.SetRow(header, 0); root.Children.Add(header);

            var connection = new Grid { Margin = new Thickness(18, 14, 18, 8) };
            connection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) }); connection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); connection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) }); connection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            _provider = ProviderField(connection, 0, "AI 厂商", _activeProvider);
            var initialProvider = AiProviderCatalog.Get(_activeProvider);
            _baseUrl = Field(connection, 1, "API 地址", string.IsNullOrWhiteSpace(_settings.GetAiBaseUrl(_activeProvider)) ? initialProvider.DefaultBaseUrl : _settings.GetAiBaseUrl(_activeProvider));
            _model = EditableComboField(connection, 2, "模型 ID（可输入）", _settings.GetAiModel(_activeProvider), initialProvider.SuggestedModels);
            _apiKey = PasswordField(connection, 3, "API Key", _settings.GetAiApiKey(_activeProvider)); Grid.SetRow(connection, 1); root.Children.Add(connection);

            var requestBorder = Card(new Thickness(18, 6, 18, 8));
            var requestGrid = new Grid(); requestGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); requestGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); requestGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var modeBar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            _requestTitle = new TextBlock { Text = "告诉 AI 需要搭建或追加什么流程", FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)), VerticalAlignment = VerticalAlignment.Center };
            _mode = new ComboBox { Width = 190, HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(6, 3, 6, 3) };
            _mode.Items.Add("生成流程架构"); _mode.Items.Add("生成 HALCON HDVP"); _mode.SelectedIndex = 0; DockPanel.SetDock(_mode, Dock.Right); modeBar.Children.Add(_mode); modeBar.Children.Add(_requestTitle); requestGrid.Children.Add(modeBar);
            var safetyHint = new TextBlock { Text = "HDVP 模式只生成视觉算法草稿，不执行算法；通过 HDevEngine 加载校验后才允许保存。", Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)), Margin = new Thickness(0, 0, 0, 7) };
            Grid.SetRow(safetyHint, 1); requestGrid.Children.Add(safetyHint);
            _request = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(10), FontSize = 14 };
            Grid.SetRow(_request, 2); requestGrid.Children.Add(_request); requestBorder.Child = requestGrid; Grid.SetRow(requestBorder, 2); root.Children.Add(requestBorder);

            var commandBar = new DockPanel { Margin = new Thickness(18, 2, 18, 8) }; _status = new TextBlock { Text = "等待输入需求", VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)) }; commandBar.Children.Add(_status);
            var commandButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; DockPanel.SetDock(commandButtons, Dock.Right);
            _remember = new CheckBox { Content = "安全保存 API Key", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            _cancelRequest = Button("取消请求", CancelRequest_Click, false); _cancelRequest.IsEnabled = false; _generate = Button("生成并校验", Generate_Click, true);
            commandButtons.Children.Add(_remember); commandButtons.Children.Add(_cancelRequest); commandButtons.Children.Add(_generate); commandBar.Children.Add(commandButtons); Grid.SetRow(commandBar, 3); root.Children.Add(commandBar);

            var previewBorder = Card(new Thickness(18, 0, 18, 10)); var previewGrid = new Grid(); previewGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); previewGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            previewGrid.Children.Add(new TextBlock { Text = "生成结果预览", FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59)), Margin = new Thickness(0, 0, 0, 8) });
            _preview = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new FontFamily("Consolas"), Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)), Padding = new Thickness(10) };
            Grid.SetRow(_preview, 1); previewGrid.Children.Add(_preview); previewBorder.Child = previewGrid; Grid.SetRow(previewBorder, 4); root.Children.Add(previewBorder);

            var footer = new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(18, 12, 18, 12) };
            var footerButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var close = Button("关闭", delegate { Close(); }, false); _apply = Button("应用到当前流程", Apply_Click, true); _apply.IsEnabled = false;
            footerButtons.Children.Add(close); footerButtons.Children.Add(_apply); footer.Child = footerButtons; Grid.SetRow(footer, 5); root.Children.Add(footer); Content = root;
            _provider.SelectionChanged += Provider_SelectionChanged; _mode.SelectionChanged += Mode_SelectionChanged; Closed += delegate { if (_cancellation != null) _cancellation.Cancel(); };
        }

        private bool IsHalconMode { get { return _mode.SelectedIndex == 1; } }
        private AiProviderDefinition CurrentProvider { get { return AiProviderCatalog.Get(_activeProvider); } }

        private async void Generate_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_request.Text)) { MessageBox.Show(this, "请输入生成需求。", Title, MessageBoxButton.OK, MessageBoxImage.Information); return; }
            SaveSettings(); _compilation = null; _halconCompilation = null; _apply.IsEnabled = false; _preview.Clear(); SetBusy(true, "正在调用 " + CurrentProvider.DisplayName + " 并执行本地校验..."); _cancellation = new CancellationTokenSource();
            try
            {
                if (IsHalconMode) await GenerateHalconAsync(); else await GenerateFlowAsync();
            }
            catch (OperationCanceledException) { _status.Text = "请求已取消。"; }
            catch (Exception ex) { _status.Text = "生成失败"; _status.Foreground = new SolidColorBrush(Color.FromRgb(220, 38, 38)); _preview.Text = ex.Message; }
            finally { if (_cancellation != null) { _cancellation.Dispose(); _cancellation = null; } SetBusy(false, null); }
        }

        private async Task GenerateFlowAsync()
        {
            var client = new AiFlowClient(); var systemPrompt = AiFlowPromptBuilder.Build(_viewModel);
            var plan = await client.GenerateAsync(_activeProvider, _baseUrl.Text, _apiKey.Password, _model.Text, systemPrompt, _request.Text, _cancellation.Token);
            _compilation = AiFlowPlanCompiler.Compile(plan, _viewModel.Cameras, _viewModel.Communications, _viewModel.StationName);
            _viewModel.ValidateAndCompleteAiFlowPlan(_compilation);
            if (_compilation.Errors.Count > 0)
            {
                _status.Text = "首次方案未通过本地校验，正在让 " + CurrentProvider.DisplayName + " 自动修正一次..."; var first = _compilation;
                try { plan = await client.GenerateAsync(_activeProvider, _baseUrl.Text, _apiKey.Password, _model.Text, systemPrompt, BuildRepairRequest(_request.Text, _compilation.Errors, false), _cancellation.Token); _compilation = AiFlowPlanCompiler.Compile(plan, _viewModel.Cameras, _viewModel.Communications, _viewModel.StationName); _viewModel.ValidateAndCompleteAiFlowPlan(_compilation); if (_compilation.IsValid) _compilation.Warnings.Insert(0, "首次生成存在不兼容参数，已根据本地校验结果自动修正一次。"); }
                catch (OperationCanceledException) { throw; } catch (Exception ex) { _compilation = first; _compilation.Warnings.Insert(0, "自动纠正请求失败：" + ex.Message); }
            }
            _preview.Text = _compilation.ToPreviewText(); CompleteGeneration(_compilation.IsValid, "应用");
        }

        private async Task GenerateHalconAsync()
        {
            var client = new AiFlowClient(); var systemPrompt = AiHalconPromptBuilder.Build(_viewModel);
            var plan = await client.GenerateHalconAsync(_activeProvider, _baseUrl.Text, _apiKey.Password, _model.Text, systemPrompt, _request.Text, _cancellation.Token);
            _halconCompilation = AiHalconProcedureCompiler.Compile(plan); await ValidateHalconAsync(_halconCompilation);
            if (_halconCompilation.Errors.Count > 0)
            {
                _status.Text = "首次 HDVP 未通过本地或 HDevEngine 校验，正在让 " + CurrentProvider.DisplayName + " 自动修正一次..."; var first = _halconCompilation;
                try { plan = await client.GenerateHalconAsync(_activeProvider, _baseUrl.Text, _apiKey.Password, _model.Text, systemPrompt, BuildRepairRequest(_request.Text, _halconCompilation.Errors, true), _cancellation.Token); _halconCompilation = AiHalconProcedureCompiler.Compile(plan); await ValidateHalconAsync(_halconCompilation); if (_halconCompilation.IsValid) _halconCompilation.Warnings.Insert(0, "首次草稿未通过校验，已根据本机错误自动修正一次。"); }
                catch (OperationCanceledException) { throw; } catch (Exception ex) { _halconCompilation = first; _halconCompilation.Warnings.Insert(0, "自动纠正请求失败：" + ex.Message); }
            }
            _preview.Text = _halconCompilation.ToPreviewText(); CompleteGeneration(_halconCompilation.IsValid, "保存");
        }

        private async Task ValidateHalconAsync(AiHalconProcedureCompilation compilation)
        {
            if (compilation.Errors.Count > 0) return;
            var validation = await Task.Run(() => _viewModel.ValidateGeneratedHalconProcedure(compilation));
            compilation.HDevEngineValidated = validation.IsValid; if (!validation.IsValid) compilation.Errors.Add(validation.Message);
        }

        private void CompleteGeneration(bool valid, string action)
        {
            _apply.IsEnabled = valid; _status.Text = valid ? "生成完成，本地校验通过；请确认后" + action + "。" : "生成完成，但存在错误，未允许" + action + "。";
            _status.Foreground = valid ? new SolidColorBrush(Color.FromRgb(5, 150, 105)) : new SolidColorBrush(Color.FromRgb(220, 38, 38));
        }

        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            if (IsHalconMode) { SaveAndApplyHalcon(); return; }
            if (_compilation == null || !_compilation.IsValid) return;
            var action = _compilation.Operation == "append" ? "追加到当前流程" : "替换当前流程";
            _viewModel.ValidateAndCompleteAiFlowPlan(_compilation);
            if (!_compilation.IsValid) { _preview.Text = _compilation.ToPreviewText(); CompleteGeneration(false, "应用"); return; }
            var message = string.Format("即将{0}，共 {1} 个节点、{2} 个相机配置、{3} 个通信配置。\n\n关键运行参数、视觉工程接口、C# 编译和数据源映射均已通过本地校验。是否继续？", action, _compilation.Nodes.Count, _compilation.Cameras.Count, _compilation.Communications.Count);
            if (MessageBox.Show(this, message, "确认应用 AI 方案", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { _viewModel.ApplyAiFlowPlan(_compilation); DialogResult = true; } catch (Exception ex) { MessageBox.Show(this, ex.Message, "应用 AI 方案失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void SaveAndApplyHalcon()
        {
            if (_halconCompilation == null || !_halconCompilation.IsValid) return;
            var directory = _viewModel.ActiveVisionProgramDirectory; Directory.CreateDirectory(directory);
            var dialog = new SaveFileDialog { Filter = "HALCON Procedure (*.hdvp)|*.hdvp", DefaultExt = ".hdvp", AddExtension = true, OverwritePrompt = true, InitialDirectory = directory, FileName = _halconCompilation.ProcedureName + ".hdvp" };
            if (dialog.ShowDialog(this) != true) return;
            if (!string.Equals(Path.GetFileNameWithoutExtension(dialog.FileName), _halconCompilation.ProcedureName, StringComparison.OrdinalIgnoreCase)) { MessageBox.Show(this, "文件名必须与过程名一致：" + _halconCompilation.ProcedureName + ".hdvp", "保存 HDVP", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            string storedPath; if (!_viewModel.TryStoreVisionProgramPath(dialog.FileName, out storedPath)) { MessageBox.Show(this, "HDVP 必须保存在当前型号的视觉工程目录：\n" + directory, "保存 HDVP", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var message = "将保存已通过 HDevEngine 加载校验的 HDVP，并绑定到当前选中的 HALCON 节点；若当前未选中 HALCON 节点，将新建一个。\n\n视觉算法仍需工程师在 HDevelop 中审核、用现场图像调参。是否继续？";
            if (MessageBox.Show(this, message, "确认保存 AI HDVP", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { File.WriteAllText(dialog.FileName, _halconCompilation.Xml, new UTF8Encoding(false)); _viewModel.ApplyGeneratedHalconProcedure(dialog.FileName, _halconCompilation); DialogResult = true; }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存或绑定 HDVP 失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void Mode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_requestTitle == null || _apply == null) return; _compilation = null; _halconCompilation = null; _preview.Clear(); _apply.IsEnabled = false;
            _requestTitle.Text = IsHalconMode ? "描述需要生成的 HALCON 视觉算法" : "告诉 AI 需要搭建或追加什么流程";
            _apply.Content = IsHalconMode ? "保存 HDVP 并绑定节点" : "应用到当前流程"; _status.Text = "等待输入需求";
        }

        private void Provider_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var selected = _provider.SelectedItem as AiProviderDefinition;
            if (selected == null || string.Equals(selected.Id, _activeProvider, StringComparison.OrdinalIgnoreCase)) return;
            CaptureActiveProvider();
            _activeProvider = selected.Id; _settings.AiProvider = _activeProvider;
            var definition = CurrentProvider;
            _baseUrl.Text = string.IsNullOrWhiteSpace(_settings.GetAiBaseUrl(_activeProvider)) ? definition.DefaultBaseUrl : _settings.GetAiBaseUrl(_activeProvider);
            _model.Items.Clear(); foreach (var item in definition.SuggestedModels ?? new string[0]) _model.Items.Add(item);
            _model.Text = string.IsNullOrWhiteSpace(_settings.GetAiModel(_activeProvider)) ? definition.DefaultModel : _settings.GetAiModel(_activeProvider);
            _apiKey.Password = _settings.GetAiApiKey(_activeProvider);
            _compilation = null; _halconCompilation = null; _preview.Clear(); _apply.IsEnabled = false;
            _status.Text = "已切换到 " + definition.DisplayName + "，请输入该厂商对应的 API Key 和模型 ID。";
        }

        private void CancelRequest_Click(object sender, RoutedEventArgs e) { if (_cancellation != null) _cancellation.Cancel(); }
        private static string BuildRepairRequest(string originalRequest, System.Collections.Generic.IEnumerable<string> errors, bool halcon)
        {
            return (originalRequest ?? string.Empty).Trim() + "\n\n上一次生成的 JSON 未通过 VisionFlow Studio " + (halcon ? "HDVP/HDevEngine" : "流程") + " 校验。请重新生成完整 JSON，并严格修正以下错误：\n- " + string.Join("\n- ", errors ?? new string[0]);
        }
        private void SetBusy(bool busy, string status)
        {
            _generate.IsEnabled = !busy; _cancelRequest.IsEnabled = busy; _provider.IsEnabled = !busy; _baseUrl.IsEnabled = !busy; _model.IsEnabled = !busy; _apiKey.IsEnabled = !busy; _request.IsEnabled = !busy; _mode.IsEnabled = !busy;
            if (!string.IsNullOrWhiteSpace(status)) { _status.Text = status; _status.Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)); }
        }
        private void SaveSettings()
        {
            CaptureActiveProvider(); _settings.AiProvider = _activeProvider; ApplicationSettingsStore.Save(_settings);
        }
        private void CaptureActiveProvider()
        {
            if (string.IsNullOrWhiteSpace(_activeProvider) || _baseUrl == null || _model == null || _apiKey == null) return;
            _settings.SetAiProfile(_activeProvider, _baseUrl.Text, _model.Text, _remember != null && _remember.IsChecked == true ? _apiKey.Password : string.Empty);
        }
        private static Border Card(Thickness margin) { return new Border { Margin = margin, Padding = new Thickness(14), Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6) }; }
        private static ComboBox ProviderField(Grid parent, int column, string label, string selectedProvider)
        {
            var panel = new StackPanel(); panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 4), Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)) });
            var box = new ComboBox { Padding = new Thickness(8, 5, 8, 5) };
            foreach (var provider in AiProviderCatalog.All) box.Items.Add(provider);
            box.SelectedItem = AiProviderCatalog.Get(selectedProvider); panel.Children.Add(box); Grid.SetColumn(panel, column); parent.Children.Add(panel); return box;
        }
        private static TextBox Field(Grid parent, int column, string label, string value)
        {
            var panel = new StackPanel { Margin = new Thickness(column == 0 ? 0 : 10, 0, 0, 0) }; panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 4), Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)) });
            var box = new TextBox { Text = value ?? string.Empty, Padding = new Thickness(8, 6, 8, 6) }; panel.Children.Add(box); Grid.SetColumn(panel, column); parent.Children.Add(panel); return box;
        }
        private static ComboBox EditableComboField(Grid parent, int column, string label, string value, System.Collections.Generic.IEnumerable<string> items)
        {
            var panel = new StackPanel { Margin = new Thickness(column == 0 ? 0 : 10, 0, 0, 0) }; panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 4), Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)) });
            var box = new ComboBox { IsEditable = true, IsTextSearchEnabled = false, Padding = new Thickness(8, 5, 8, 5) };
            foreach (var item in items ?? new string[0]) box.Items.Add(item);
            box.Text = value ?? string.Empty; panel.Children.Add(box); Grid.SetColumn(panel, column); parent.Children.Add(panel); return box;
        }
        private static PasswordBox PasswordField(Grid parent, int column, string label, string value)
        {
            var panel = new StackPanel { Margin = new Thickness(10, 0, 0, 0) }; panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 4), Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)) });
            var box = new PasswordBox { Password = value ?? string.Empty, Padding = new Thickness(8, 6, 8, 6) }; panel.Children.Add(box); Grid.SetColumn(panel, column); parent.Children.Add(panel); return box;
        }
        private static Button Button(string text, RoutedEventHandler click, bool primary)
        {
            var button = new Button { Content = text, MinWidth = primary ? 116 : 86, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(8, 0, 0, 0), Background = primary ? new SolidColorBrush(Color.FromRgb(13, 148, 136)) : Brushes.White, Foreground = primary ? Brushes.White : new SolidColorBrush(Color.FromRgb(30, 41, 59)), BorderBrush = new SolidColorBrush(Color.FromRgb(148, 163, 184)) }; button.Click += click; return button;
        }
    }
}
