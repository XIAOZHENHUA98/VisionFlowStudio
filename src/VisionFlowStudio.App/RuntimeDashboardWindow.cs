using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.App
{
    public sealed class RuntimeDashboardWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly RuntimeUiDefinition _definition;
        private readonly ApplicationSettings _accessSettings;
        private readonly bool _accessControlEnabled;
        private readonly ComboBox _pageSelector;
        private readonly TextBlock _stateText;
        private readonly Viewbox _viewbox;
        private readonly DispatcherTimer _refreshTimer;
        private readonly Button _singleRunButton;
        private readonly Button _continuousRunButton;
        private readonly Button _communicationRunButton;
        private readonly Button _stopButton;
        private readonly Button _accessButton;
        private string _pressedCommandMode;
        private DateTime _pressedCommandHighlightUntilUtc;
        private readonly List<RuntimeControlPresenter> _presenters = new List<RuntimeControlPresenter>();
        private RuntimePageDefinition _selectedPage;
        private bool _refreshQueued;
        private bool _fullScreen;
        private RuntimeAccessRole _currentRole = RuntimeAccessRole.Operator;
        private bool _closeAuthorized;
        private bool _closePromptQueued;
        private WindowStyle _savedStyle;
        private ResizeMode _savedResizeMode;
        private WindowState _savedState;

        public RuntimePageDefinition SelectedPage { get { return _selectedPage; } }

        public RuntimeDashboardWindow(MainViewModel viewModel)
            : this(viewModel, ApplicationSettingsStore.Load())
        {
        }

        public RuntimeDashboardWindow(MainViewModel viewModel, ApplicationSettings accessSettings)
        {
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _accessSettings = accessSettings ?? new ApplicationSettings();
            _accessControlEnabled = _accessSettings.RuntimeAccessControlEnabled && _accessSettings.HasConfiguredRuntimeAccess;
            _definition = (_viewModel.RuntimeUi ?? RuntimeUiDefaults.CreateDefault()).Clone();
            _definition.Normalize();

            Title = "VisionFlow Studio - 生产运行";
            Width = 1280;
            Height = 820;
            MinWidth = 800;
            MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(2, 6, 23));
            if (Application.Current != null && Application.Current.MainWindow != null)
                Icon = Application.Current.MainWindow.Icon;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var top = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(10, 6, 10, 6)
            };
            var bar = new DockPanel();
            var identity = new TextBlock
            {
                Text = _viewModel.ProjectName,
                Foreground = Brushes.White,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 16, 0)
            };
            DockPanel.SetDock(identity, Dock.Left);
            bar.Children.Add(identity);

            var commands = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _singleRunButton = CommandButton("单次运行", _viewModel.RunProductionOnceCommand, "Single");
            _continuousRunButton = CommandButton("连续运行", _viewModel.RunContinuousCommand, "Continuous");
            _communicationRunButton = CommandButton("通讯触发", _viewModel.RunCommunicationTriggerCommand, "Communication");
            _stopButton = CommandButton("停止", _viewModel.StopCommand, "Stop");
            commands.Children.Add(_singleRunButton);
            commands.Children.Add(_continuousRunButton);
            commands.Children.Add(_communicationRunButton);
            commands.Children.Add(_stopButton);
            _accessButton = new Button { Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 2, 2, 2) };
            _accessButton.Click += AccessButton_Click;
            _accessButton.Visibility = _accessControlEnabled ? Visibility.Visible : Visibility.Collapsed;
            commands.Children.Add(_accessButton);
            var full = new Button { Content = "F11", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(2) };
            full.Click += delegate { ToggleFullScreen(); };
            commands.Children.Add(full);
            var back = new Button { Content = "返回编辑器", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(2) };
            back.Click += delegate { RequestReturnToEditor(); };
            commands.Children.Add(back);
            DockPanel.SetDock(commands, Dock.Right);
            bar.Children.Add(commands);

            _stateText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(125, 211, 252)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 12, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            DockPanel.SetDock(_stateText, Dock.Right);
            bar.Children.Add(_stateText);

            _pageSelector = new ComboBox
            {
                ItemsSource = _definition.Pages,
                ItemTemplate = LocalizedNameTemplate(),
                Width = 180,
                Margin = new Thickness(3),
                VerticalAlignment = VerticalAlignment.Center
            };
            _pageSelector.SelectionChanged += PageSelector_SelectionChanged;
            DockPanel.SetDock(_pageSelector, Dock.Right);
            bar.Children.Add(_pageSelector);
            top.Child = bar;
            root.Children.Add(top);

            _viewbox = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, Margin = new Thickness(8) };
            Grid.SetRow(_viewbox, 1);
            root.Children.Add(_viewbox);
            Content = root;

            _selectedPage = _definition.Pages.FirstOrDefault(x => string.Equals(x.Id, _definition.StartPageId, StringComparison.OrdinalIgnoreCase)) ?? _definition.Pages.FirstOrDefault();
            _pageSelector.SelectedItem = _selectedPage;
            RenderSelectedPage();
            RefreshAccessState();
            RefreshControls();

            _viewModel.RuntimeDataChanged += ViewModel_RuntimeDataChanged;
            _refreshTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
            _refreshTimer.Tick += delegate { RefreshControls(); };
            _refreshTimer.Start();
            KeyDown += Dashboard_KeyDown;
            Closing += Dashboard_Closing;
            Closed += Dashboard_Closed;
            LocalizationService.LanguageChanged += LanguageChanged;
        }

        private Button CommandButton(string text, ICommand command, string mode)
        {
            var button = new Button { Content = text, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(2) };
            button.Click += delegate
            {
                _pressedCommandMode = mode ?? string.Empty;
                _pressedCommandHighlightUntilUtc = DateTime.UtcNow.AddMilliseconds(700);
                RefreshCommandButtonStates();
                if (command != null && command.CanExecute(null)) command.Execute(null);
            };
            return button;
        }

        public bool NavigateToPage(string pageIdOrName)
        {
            if (string.IsNullOrWhiteSpace(pageIdOrName)) return false;
            var target = pageIdOrName.Trim();
            var page = _definition.Pages.FirstOrDefault(x => string.Equals(x.Id, target, StringComparison.OrdinalIgnoreCase))
                ?? _definition.Pages.FirstOrDefault(x => string.Equals(x.Name, target, StringComparison.OrdinalIgnoreCase));
            if (page == null) return false;
            if (ReferenceEquals(_selectedPage, page)) return true;
            _pageSelector.SelectedItem = page;
            return true;
        }

        public bool ExecuteRuntimeCommand(string command)
        {
            command = (command ?? string.Empty).Trim();
            if (command.Length == 0) return false;
            if (string.Equals(command, "NavigateHome", StringComparison.OrdinalIgnoreCase) || string.Equals(command, "Home", StringComparison.OrdinalIgnoreCase))
                return NavigateToPage(_definition.StartPageId);
            if (string.Equals(command, "NextPage", StringComparison.OrdinalIgnoreCase)) return NavigateByOffset(1);
            if (string.Equals(command, "PreviousPage", StringComparison.OrdinalIgnoreCase)) return NavigateByOffset(-1);
            var separator = command.IndexOf(':');
            if (separator > 0)
            {
                var verb = command.Substring(0, separator).Trim();
                if (string.Equals(verb, "Navigate", StringComparison.OrdinalIgnoreCase) || string.Equals(verb, "Page", StringComparison.OrdinalIgnoreCase) || string.Equals(verb, "切换页面", StringComparison.OrdinalIgnoreCase))
                    return NavigateToPage(command.Substring(separator + 1));
            }
            return false;
        }

        private bool NavigateByOffset(int offset)
        {
            if (_definition.Pages.Count == 0) return false;
            var index = _selectedPage == null ? 0 : _definition.Pages.IndexOf(_selectedPage);
            if (index < 0) index = 0;
            index = (index + offset + _definition.Pages.Count) % _definition.Pages.Count;
            return NavigateToPage(_definition.Pages[index].Id);
        }

        private void PageSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selectedPage = _pageSelector.SelectedItem as RuntimePageDefinition;
            RenderSelectedPage();
            RefreshAccessState();
            RefreshControls();
        }

        private void RenderSelectedPage()
        {
            _presenters.Clear();
            var page = _selectedPage;
            if (page == null)
            {
                _viewbox.Child = new TextBlock { Text = "没有可显示的运行页面", Foreground = Brushes.White, FontSize = 24 };
                return;
            }

            page.Normalize();
            var canvas = new Canvas
            {
                Width = Math.Max(320, page.DesignWidth),
                Height = Math.Max(240, page.DesignHeight),
                Background = ParseBrush(page.Background, "#020617"),
                ClipToBounds = true
            };
            foreach (var definition in page.Controls.OrderBy(x => x.ZIndex))
            {
                try
                {
                    definition.Normalize();
                    var presenter = new RuntimeControlPresenter(definition, _viewModel, false, ExecuteRuntimeCommand, CanEditRuntimeParameters)
                    {
                        Width = Math.Max(10, definition.Width),
                        Height = Math.Max(10, definition.Height)
                    };
                    Canvas.SetLeft(presenter, definition.X);
                    Canvas.SetTop(presenter, definition.Y);
                    Panel.SetZIndex(presenter, definition.ZIndex);
                    canvas.Children.Add(presenter);
                    _presenters.Add(presenter);
                }
                catch (Exception ex)
                {
                    var placeholder = new Border
                    {
                        Width = Math.Max(80, definition.Width),
                        Height = Math.Max(40, definition.Height),
                        Background = Brushes.DarkRed,
                        BorderBrush = Brushes.OrangeRed,
                        BorderThickness = new Thickness(1),
                        Child = new TextBlock { Text = "控件错误：" + ex.Message, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap }
                    };
                    Canvas.SetLeft(placeholder, definition.X);
                    Canvas.SetTop(placeholder, definition.Y);
                    canvas.Children.Add(placeholder);
                }
            }
            _viewbox.Child = canvas;
        }

        private void ViewModel_RuntimeDataChanged(object sender, EventArgs e)
        {
            if (_refreshQueued) return;
            _refreshQueued = true;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _refreshQueued = false;
                RefreshControls();
            }), DispatcherPriority.DataBind);
        }

        private void RefreshControls()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(RefreshControls), DispatcherPriority.DataBind);
                return;
            }
            _stateText.Text = string.Format("{0} / {1}   {2}   {3}", _viewModel.StationName, _viewModel.RecipeName, _viewModel.ResultState, _viewModel.CycleTime);
            RefreshCommandButtonStates();
            RefreshAccessButton();
            foreach (var presenter in _presenters.ToArray())
            {
                try { presenter.Refresh(); }
                catch { }
            }
        }

        private void RefreshCommandButtonStates()
        {
            var pulseActive = DateTime.UtcNow <= _pressedCommandHighlightUntilUtc;
            if (!pulseActive) _pressedCommandMode = string.Empty;
            var singleRunning = (_viewModel.IsBusy && !_viewModel.IsContinuousRunning && !_viewModel.IsCommunicationTriggerRunning) ||
                (pulseActive && string.Equals(_pressedCommandMode, "Single", StringComparison.OrdinalIgnoreCase));
            var continuousRunning = _viewModel.IsContinuousRunning || (pulseActive && string.Equals(_pressedCommandMode, "Continuous", StringComparison.OrdinalIgnoreCase));
            var communicationRunning = _viewModel.IsCommunicationTriggerRunning || (pulseActive && string.Equals(_pressedCommandMode, "Communication", StringComparison.OrdinalIgnoreCase));
            var stopping = _viewModel.IsBusy || (pulseActive && string.Equals(_pressedCommandMode, "Stop", StringComparison.OrdinalIgnoreCase));
            SetCommandButtonState(_singleRunButton, singleRunning, "#0284C7", "#38BDF8");
            SetCommandButtonState(_continuousRunButton, continuousRunning, "#059669", "#34D399");
            SetCommandButtonState(_communicationRunButton, communicationRunning, "#D97706", "#FBBF24");
            SetCommandButtonState(_stopButton, stopping, "#DC2626", "#FB7185");
        }

        private static void SetCommandButtonState(Button button, bool active, string activeBackground, string activeBorder)
        {
            if (button == null) return;
            button.Background = ParseBrush(active ? activeBackground : "#E2E8F0", "#E2E8F0");
            button.Foreground = ParseBrush(active ? "#FFFFFF" : "#0F172A", "#0F172A");
            button.BorderBrush = ParseBrush(active ? activeBorder : "#94A3B8", "#94A3B8");
            button.BorderThickness = new Thickness(active ? 2 : 1);
            button.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }

        private bool CanEditRuntimeParameters()
        {
            return !_accessControlEnabled || _currentRole >= RuntimeAccessRole.Engineer;
        }

        private void AccessButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_accessControlEnabled) return;
            if (_currentRole >= RuntimeAccessRole.Engineer)
            {
                _currentRole = RuntimeAccessRole.Operator;
                RefreshAccessState();
                return;
            }

            RuntimeAccessRole grantedRole;
            if (!RuntimeAccessDialog.Authenticate(this, _accessSettings, RuntimeAccessRole.Engineer,
                "解锁后可修改生产参数并返回流程编辑器。", out grantedRole)) return;
            _currentRole = grantedRole;
            RefreshAccessState();
        }

        private void RefreshAccessState()
        {
            RefreshAccessButton();
            foreach (var presenter in _presenters.ToArray())
            {
                try { presenter.RefreshAccessState(); }
                catch { }
            }
        }

        private void RefreshAccessButton()
        {
            if (_accessButton == null) return;
            var elevated = _currentRole >= RuntimeAccessRole.Engineer;
            var roleName = _currentRole == RuntimeAccessRole.Administrator ? LocalizationService.T("管理员") :
                _currentRole == RuntimeAccessRole.Engineer ? LocalizationService.T("工程师") : LocalizationService.T("操作员");
            _accessButton.Content = elevated ? roleName + LocalizationService.T(" · 点击锁定") : LocalizationService.T("操作员 · 权限解锁");
            _accessButton.Background = ParseBrush(elevated ? "#059669" : "#F59E0B", "#F59E0B");
            _accessButton.Foreground = Brushes.White;
            _accessButton.BorderBrush = ParseBrush(elevated ? "#34D399" : "#FBBF24", "#FBBF24");
            _accessButton.FontWeight = FontWeights.SemiBold;
            _accessButton.ToolTip = elevated
                ? LocalizationService.T("当前参数已解锁；点击恢复操作员只读模式。")
                : LocalizationService.T("当前参数只读；点击后以工程师或管理员身份解锁。");
        }

        private void RequestReturnToEditor()
        {
            if (!EnsureEditorAccess()) return;
            _closeAuthorized = true;
            Close();
        }

        private bool EnsureEditorAccess()
        {
            if (!_accessControlEnabled || _currentRole >= RuntimeAccessRole.Engineer) return true;
            RuntimeAccessRole grantedRole;
            if (!RuntimeAccessDialog.Authenticate(this, _accessSettings, RuntimeAccessRole.Engineer,
                "返回编辑器可能修改流程和参数，请验证工程师或管理员身份。", out grantedRole)) return false;
            _currentRole = grantedRole;
            RefreshAccessState();
            return true;
        }

        private void Dashboard_Closing(object sender, CancelEventArgs e)
        {
            if (_closeAuthorized || !_accessControlEnabled || _currentRole >= RuntimeAccessRole.Engineer) return;
            e.Cancel = true;
            if (_closePromptQueued) return;
            _closePromptQueued = true;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _closePromptQueued = false;
                RequestReturnToEditor();
            }), DispatcherPriority.Normal);
        }
        private void Dashboard_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F11) { ToggleFullScreen(); e.Handled = true; }
            else if (e.Key == Key.Escape && _fullScreen) { ToggleFullScreen(); e.Handled = true; }
        }

        private void ToggleFullScreen()
        {
            if (!_fullScreen)
            {
                _savedStyle = WindowStyle;
                _savedResizeMode = ResizeMode;
                _savedState = WindowState;
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                WindowState = WindowState.Maximized;
                Topmost = true;
                _fullScreen = true;
            }
            else
            {
                Topmost = false;
                WindowStyle = _savedStyle;
                ResizeMode = _savedResizeMode;
                WindowState = _savedState;
                _fullScreen = false;
            }
        }

        private void Dashboard_Closed(object sender, EventArgs e)
        {
            _refreshTimer.Stop();
            _viewModel.RuntimeDataChanged -= ViewModel_RuntimeDataChanged;
            LocalizationService.LanguageChanged -= LanguageChanged;
        }

        private void LanguageChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _pageSelector.Items.Refresh();
                RenderSelectedPage();
                RefreshAccessState();
                RefreshControls();
                LocalizationService.Apply(this);
            }));
        }

        private static DataTemplate LocalizedNameTemplate()
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding("Name") { Converter = LocalizedTextConverter.Instance });
            var template = new DataTemplate();
            template.VisualTree = text;
            return template;
        }

        private static Brush ParseBrush(string value, string fallback)
        {
            try { return new BrushConverter().ConvertFromString(string.IsNullOrWhiteSpace(value) ? fallback : value) as Brush ?? Brushes.Transparent; }
            catch { return new BrushConverter().ConvertFromString(fallback) as Brush ?? Brushes.Transparent; }
        }
    }
}
