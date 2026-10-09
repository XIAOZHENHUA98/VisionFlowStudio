using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.App
{
    public sealed class RuntimeControlPresenter : ContentControl
    {
        private readonly MainViewModel _viewModel;
        private readonly RuntimeControlDefinition _definition;
        private readonly bool _designMode;
        private readonly Func<string, bool> _externalCommandHandler;
        private readonly Func<bool> _canEditParameters;
        private TextBlock _valueText;
        private Border _statusBorder;
        private DataGrid _grid;
        private ProgressBar _progress;
        private RuntimeTrendControl _trend;
        private VisionImageViewer _imageViewer;
        private Image _staticImage;
        private TextBox _textInput;
        private CheckBox _toggle;
        private ComboBox _combo;
        private bool _refreshing;
        private string _lastImagePath;
        private long _lastTrendCycleId = -1;

        public RuntimeControlPresenter(RuntimeControlDefinition definition, MainViewModel viewModel, bool designMode)
            : this(definition, viewModel, designMode, null, null)
        {
        }

        public RuntimeControlPresenter(RuntimeControlDefinition definition, MainViewModel viewModel, bool designMode, Func<string, bool> externalCommandHandler)
            : this(definition, viewModel, designMode, externalCommandHandler, null)
        {
        }

        public RuntimeControlPresenter(RuntimeControlDefinition definition, MainViewModel viewModel, bool designMode, Func<string, bool> externalCommandHandler, Func<bool> canEditParameters)
        {
            _definition = definition ?? throw new ArgumentNullException(nameof(definition));
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _designMode = designMode;
            _externalCommandHandler = externalCommandHandler;
            _canEditParameters = canEditParameters;
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            VerticalContentAlignment = VerticalAlignment.Stretch;
            Content = BuildControl();
            RefreshAccessState();
            Refresh();
        }

        public RuntimeControlDefinition Definition { get { return _definition; } }

        public static FrameworkElement Create(RuntimeControlDefinition definition, MainViewModel viewModel, bool designMode = false)
        {
            return new RuntimeControlPresenter(definition, viewModel, designMode);
        }

        public void Refresh()
        {
            _refreshing = true;
            try
            {
                var type = (_definition.Type ?? string.Empty).Trim();
                var value = string.IsNullOrWhiteSpace(_definition.BindingKey) ? null : _viewModel.ResolveRuntimeValue(_definition.BindingKey);
                if (Is(type, RuntimeControlTypes.Image, "ImageViewer"))
                {
                    RefreshImage(value);
                    return;
                }
                if (Is(type, "StaticImage"))
                {
                    RefreshStaticImage(value);
                    return;
                }
                if (Is(type, RuntimeControlTypes.DateTime, "Clock"))
                {
                    if (_valueText != null) _valueText.Text = DateTime.Now.ToString(string.IsNullOrWhiteSpace(_definition.Format) ? "yyyy-MM-dd HH:mm:ss" : _definition.Format, CultureInfo.CurrentCulture);
                    return;
                }
                if (Is(type, RuntimeControlTypes.Label))
                {
                    if (_valueText != null && !string.IsNullOrWhiteSpace(_definition.BindingKey))
                        _valueText.Text = value == null ? MissingBindingText() : FormatValue(value);
                    return;
                }                if (Is(type, RuntimeControlTypes.Statistics))
                {
                    if (_valueText != null)
                        _valueText.Text = string.Format(CultureInfo.CurrentCulture, LocalizationService.T("总数 {0}\nOK {1}   NG {2}   Error {3}\n良率 {4:0.00}%"),
                            _viewModel.RuntimeTotalCount, _viewModel.RuntimeOkCount, _viewModel.RuntimeNgCount, _viewModel.RuntimeErrorCount, _viewModel.RuntimeYieldRate);
                    return;
                }
                if (Is(type, "Counter"))
                {
                    if (_valueText != null) _valueText.Text = FormatValue(value);
                    return;
                }
                if (Is(type, RuntimeControlTypes.Status, "ResultIndicator"))
                {
                    RefreshStatus(value);
                    return;
                }
                if (Is(type, RuntimeControlTypes.DataGrid, RuntimeControlTypes.LogGrid, RuntimeControlTypes.Log, RuntimeControlTypes.AlarmList))
                {
                    RefreshGrid(type);
                    return;
                }
                if (Is(type, RuntimeControlTypes.ProgressBar, RuntimeControlTypes.Gauge))
                {
                    var number = ToDouble(value);
                    if (_progress != null) _progress.Value = Clamp(number, _progress.Minimum, _progress.Maximum);
                    if (_valueText != null) _valueText.Text = FormatValue(number);
                    return;
                }
                if (Is(type, RuntimeControlTypes.Trend, "TrendChart", "BarChart"))
                {
                    if (_trend != null && _lastTrendCycleId != _viewModel.RuntimeCycleId) { _lastTrendCycleId = _viewModel.RuntimeCycleId; _trend.Append(ToDouble(value)); }
                    return;
                }
                if (Is(type, "TextInput", "NumericInput"))
                {
                    if (_textInput != null && !_textInput.IsKeyboardFocusWithin) _textInput.Text = value == null ? (_definition.Text ?? string.Empty) : FormatValue(value);
                    return;
                }
                if (Is(type, "Toggle"))
                {
                    if (_toggle != null) _toggle.IsChecked = ToBoolean(value);
                    return;
                }
                if (Is(type, "ComboBox"))
                {
                    if (_combo != null) _combo.SelectedItem = value == null ? null : Convert.ToString(value, CultureInfo.CurrentCulture);
                    return;
                }
                if (Is(type, "RecipeSelector"))
                {
                    if (_combo != null) _combo.SelectedItem = _viewModel.Recipes.FirstOrDefault(x => string.Equals(x.Name, _viewModel.RecipeName, StringComparison.OrdinalIgnoreCase));
                    return;
                }
                if (Is(type, "StationSelector"))
                {
                    if (_combo != null) _combo.SelectedItem = _viewModel.Stations.FirstOrDefault(x => string.Equals(x.Name, _viewModel.StationName, StringComparison.OrdinalIgnoreCase));
                    return;
                }
                if (_valueText != null && !Is(type, RuntimeControlTypes.Label, RuntimeControlTypes.GroupBox, "Panel"))
                    _valueText.Text = value == null ? MissingBindingText() : FormatValue(value);
            }
            finally { _refreshing = false; }
        }

        public void RefreshAccessState()
        {
            var canEdit = CanEditParameters();
            var type = (_definition.Type ?? string.Empty).Trim();
            if (Is(type, "TextInput", "NumericInput") && _textInput != null)
            {
                _textInput.IsReadOnly = !canEdit;
                _textInput.ToolTip = canEdit ? null : LocalizationService.T("操作员权限：参数只读，请使用右上角权限按钮解锁。");
            }
            if (Is(type, "Toggle") && _toggle != null)
            {
                _toggle.IsEnabled = canEdit;
                _toggle.ToolTip = canEdit ? null : LocalizationService.T("操作员权限：参数只读，请使用右上角权限按钮解锁。");
            }
            if (Is(type, "ComboBox") && _combo != null)
            {
                _combo.IsEnabled = canEdit;
                _combo.ToolTip = canEdit ? null : LocalizationService.T("操作员权限：参数只读，请使用右上角权限按钮解锁。");
            }
        }

        private bool CanEditParameters()
        {
            return _designMode || _canEditParameters == null || _canEditParameters();
        }
        private FrameworkElement BuildControl()
        {
            var type = (_definition.Type ?? string.Empty).Trim();
            FrameworkElement body;
            if (Is(type, RuntimeControlTypes.Image, "ImageViewer"))
            {
                _imageViewer = new VisionImageViewer();
                body = _imageViewer;
            }
            else if (Is(type, "StaticImage"))
            {
                _staticImage = new Image { Stretch = Stretch.Uniform };
                body = _staticImage;
            }
            else if (Is(type, RuntimeControlTypes.Status, "ResultIndicator"))
            {
                _valueText = Text(_definition.Text);
                _valueText.HorizontalAlignment = HorizontalAlignment.Center;
                _valueText.VerticalAlignment = VerticalAlignment.Center;
                _valueText.FontWeight = FontWeights.Bold;
                _statusBorder = Panel(AdaptiveText(_valueText));
                body = _statusBorder;
            }
            else if (Is(type, RuntimeControlTypes.DataGrid, RuntimeControlTypes.LogGrid, RuntimeControlTypes.Log, RuntimeControlTypes.AlarmList))
            {
                _grid = new DataGrid
                {
                    IsReadOnly = true, AutoGenerateColumns = true, CanUserAddRows = false,
                    HeadersVisibility = DataGridHeadersVisibility.Column, EnableRowVirtualization = true,
                    EnableColumnVirtualization = true, Background = Brushes.White, Foreground = Brushes.Black
                };
                body = _grid;
            }
            else if (Is(type, RuntimeControlTypes.ProgressBar))
            {
                _progress = new ProgressBar { Minimum = _definition.Minimum, Maximum = EffectiveMaximum(), Value = _definition.Minimum };
                body = _progress;
            }
            else if (Is(type, RuntimeControlTypes.Gauge))
            {
                var grid = new Grid();
                _progress = new ProgressBar { Minimum = _definition.Minimum, Maximum = EffectiveMaximum(), Value = _definition.Minimum, Height = 20, VerticalAlignment = VerticalAlignment.Bottom };
                _valueText = Text("--");
                _valueText.HorizontalAlignment = HorizontalAlignment.Center;
                _valueText.VerticalAlignment = VerticalAlignment.Center;
                _valueText.FontWeight = FontWeights.Bold;
                grid.Children.Add(_progress);
                grid.Children.Add(AdaptiveText(_valueText));
                body = grid;
            }
            else if (Is(type, RuntimeControlTypes.Trend, "TrendChart", "BarChart"))
            {
                _trend = new RuntimeTrendControl { Minimum = _definition.Minimum, Maximum = EffectiveMaximum(), MaxPoints = Math.Max(10, _definition.MaxRows) };
                body = _trend;
            }
            else if (Is(type, RuntimeControlTypes.Button))
            {
                var buttonText = Text(string.IsNullOrWhiteSpace(_definition.Text) ? (_definition.Title ?? "Button") : _definition.Text);
                buttonText.HorizontalAlignment = HorizontalAlignment.Center;
                var button = new Button { Content = AdaptiveText(buttonText) };
                button.Click += delegate { if (!_designMode) ExecuteButtonCommand(); };
                body = button;
            }
            else if (Is(type, "TextInput", "NumericInput"))
            {
                _textInput = new TextBox { Text = _definition.Text ?? string.Empty, VerticalContentAlignment = VerticalAlignment.Center };
                _textInput.LostKeyboardFocus += delegate { CommitTextInput(type); };
                body = _textInput;
            }
            else if (Is(type, "Toggle"))
            {
                var toggleText = Text(_definition.Text ?? _definition.Title);
                _toggle = new CheckBox { Content = AdaptiveText(toggleText), VerticalAlignment = VerticalAlignment.Stretch };
                _toggle.Checked += delegate { CommitOperatorValue(true); };
                _toggle.Unchecked += delegate { CommitOperatorValue(false); };
                body = _toggle;
            }
            else if (Is(type, "ComboBox"))
            {
                _combo = new ComboBox { ItemsSource = ParseOptions(_definition.Options), IsEditable = false };
                _combo.SelectionChanged += delegate { if (!_refreshing) CommitOperatorValue(_combo.SelectedItem); };
                body = _combo;
            }
            else if (Is(type, "RecipeSelector"))
            {
                _combo = new ComboBox { ItemsSource = _viewModel.Recipes, DisplayMemberPath = "Name" };
                _combo.SelectionChanged += delegate
                {
                    if (_refreshing || _designMode) return;
                    var recipe = _combo.SelectedItem as RecipeDefinition;
                    if (recipe != null) _viewModel.ActivateRecipe(recipe);
                };
                body = _combo;
            }
            else if (Is(type, "StationSelector"))
            {
                _combo = new ComboBox { ItemsSource = _viewModel.Stations, DisplayMemberPath = "Name" };
                _combo.SelectionChanged += delegate
                {
                    if (_refreshing || _designMode) return;
                    var station = _combo.SelectedItem as StationDefinition;
                    if (station != null) _viewModel.ActivateStation(station);
                };
                body = _combo;
            }
            else if (Is(type, RuntimeControlTypes.Rectangle))
            {
                body = new Rectangle { Fill = Brush(_definition.Background, "#1E293B"), Stroke = Brush(_definition.BorderBrush, "#38BDF8"), StrokeThickness = 1 };
            }
            else if (Is(type, RuntimeControlTypes.Ellipse))
            {
                body = new Ellipse { Fill = Brush(_definition.Background, "#1E293B"), Stroke = Brush(_definition.BorderBrush, "#38BDF8"), StrokeThickness = 1 };
            }
            else if (Is(type, RuntimeControlTypes.Line))
            {
                body = new Line { X1 = 0, Y1 = 0, X2 = Math.Max(1, _definition.Width), Y2 = Math.Max(1, _definition.Height), Stroke = Brush(_definition.Foreground, "#38BDF8"), StrokeThickness = 2, Stretch = Stretch.Fill };
            }
            else if (Is(type, RuntimeControlTypes.GroupBox))
            {
                body = new GroupBox { Header = LocalizationService.TDynamic(_definition.Title), Content = AdaptiveText(Text(_definition.Text)) };
            }
            else if (Is(type, "Panel"))
            {
                body = Panel(AdaptiveText(Text(_definition.Text)));
            }
            else
            {
                _valueText = Text(Is(type, RuntimeControlTypes.Label) ? (_definition.Text ?? _definition.Title) : "--");
                body = AdaptiveText(_valueText);
            }

            ApplyElementStyle(body);
            if (IsKnown(type)) return WrapTitle(body);
            return Placeholder("Unsupported control: " + (string.IsNullOrWhiteSpace(type) ? "<empty>" : type));
        }

        private void RefreshImage(object value)
        {
            if (_imageViewer == null) return;
            var document = _viewModel.ResolveRuntimeImageDocument(_definition.BindingKey);
            if (document != null)
            {
                _imageViewer.Source = document.Source;
                _imageViewer.Detections = document.Detections;
                _imageViewer.Overlays = document.Overlays;
                return;
            }
            var source = value as BitmapSource;
            if (source != null)
            {
                _imageViewer.Source = source;
                var overlays = _viewModel.ResolveRuntimeItems(_definition.SecondaryBindingKey);
                if (overlays != null) _imageViewer.Overlays = overlays;
                return;
            }
            var path = value as string;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path) && !string.Equals(path, _lastImagePath, StringComparison.OrdinalIgnoreCase))
            {
                _lastImagePath = path;
                _imageViewer.Source = LoadBitmap(path);
            }
            if (_designMode && _imageViewer.Source == null)
                ToolTip = "Image binding: " + (_definition.BindingKey ?? "<none>");
        }

        private void RefreshStaticImage(object value)
        {
            if (_staticImage == null) return;
            var bitmap = value as BitmapSource;
            if (bitmap != null) { _staticImage.Source = bitmap; return; }
            var path = value as string;
            if (string.IsNullOrWhiteSpace(path)) path = _definition.Text;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
            if (string.Equals(path, _lastImagePath, StringComparison.OrdinalIgnoreCase)) return;
            _lastImagePath = path;
            _staticImage.Source = LoadBitmap(path);
        }
        private void RefreshStatus(object value)
        {
            if (_statusBorder == null || _valueText == null) return;
            var text = value == null ? (_definition.Text ?? "READY") : Convert.ToString(value, CultureInfo.CurrentCulture);
            var normalized = (text ?? string.Empty).Trim().ToUpperInvariant();
            var ok = value is bool ? (bool)value : normalized == "OK" || normalized == "TRUE" || normalized == "1";
            var error = normalized.Contains("ERR") || normalized == "ERROR";
            var ng = !ok && (normalized == "NG" || normalized == "FALSE" || normalized == "0");
            _statusBorder.Background = error ? Brush("#DC2626", "#DC2626") : ng ? Brush("#EA580C", "#EA580C") : ok ? Brush("#059669", "#059669") : Brush("#334155", "#334155");
            var detail = string.IsNullOrWhiteSpace(_definition.SecondaryBindingKey) ? null : _viewModel.ResolveRuntimeValue(_definition.SecondaryBindingKey);
            _valueText.Text = string.IsNullOrWhiteSpace(text) ? "READY" : LocalizationService.TDynamic(text);
            if (detail != null && !string.IsNullOrWhiteSpace(Convert.ToString(detail, CultureInfo.CurrentCulture)))
                _valueText.Text += Environment.NewLine + LocalizationService.TDynamic(Convert.ToString(detail, CultureInfo.CurrentCulture));
        }

        private void RefreshGrid(string type)
        {
            if (_grid == null) return;
            var items = _viewModel.ResolveRuntimeItems(_definition.BindingKey);
            var list = items == null ? new List<object>() : items.Cast<object>();
            if (Is(type, "AlarmList"))
                list = list.Where(IsAlarmItem);
            _grid.ItemsSource = list.Take(Math.Max(1, _definition.MaxRows)).ToList();
        }

        private static bool IsAlarmItem(object item)
        {
            if (item == null) return false;
            var property = item.GetType().GetProperty("Level", BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            var level = property == null ? Convert.ToString(item, CultureInfo.CurrentCulture) : Convert.ToString(property.GetValue(item, null), CultureInfo.CurrentCulture);
            return !string.IsNullOrWhiteSpace(level) && (level.IndexOf("NG", StringComparison.OrdinalIgnoreCase) >= 0 || level.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0 || level.IndexOf("WARN", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void CommitTextInput(string type)
        {
            if (_designMode || !CanEditParameters() || !CanWriteOperator()) return;
            if (Is(type, "NumericInput"))
            {
                double number;
                if (double.TryParse(_textInput.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out number)) _viewModel.SetRuntimeOperatorValue(_definition.BindingKey, number);
                return;
            }
            _viewModel.SetRuntimeOperatorValue(_definition.BindingKey, _textInput.Text);
        }

        private void CommitOperatorValue(object value)
        {
            if (_refreshing || _designMode || !CanEditParameters() || !CanWriteOperator()) return;
            _viewModel.SetRuntimeOperatorValue(_definition.BindingKey, value);
        }

        private bool CanWriteOperator()
        {
            return !string.IsNullOrWhiteSpace(_definition.BindingKey) && _definition.BindingKey.StartsWith("$Operator.", StringComparison.OrdinalIgnoreCase);
        }

        private void ExecuteButtonCommand()
        {
            var command = (_definition.Command ?? string.Empty).Trim();
            if (_externalCommandHandler != null && _externalCommandHandler(command)) return;
            if (Is(command, "Run", "RunOnce", "SingleRun")) Execute(_viewModel.RunAllCommand);
            else if (Is(command, "RunContinuous", "Continuous")) Execute(_viewModel.RunContinuousCommand);
            else if (Is(command, "RunCommunication", "CommunicationTrigger")) Execute(_viewModel.RunCommunicationTriggerCommand);
            else if (Is(command, "Stop")) Execute(_viewModel.StopCommand);
            else if (Is(command, "ResetStatistics", "ResetCounter") && CanEditParameters()) _viewModel.ResetRuntimeStatistics();
        }

        private static void Execute(ICommand command)
        {
            if (command != null && command.CanExecute(null)) command.Execute(null);
        }

        private string FormatValue(object value)
        {
            if (value == null) return MissingBindingText();
            if (!string.IsNullOrWhiteSpace(_definition.Format))
            {
                try
                {
                    if (_definition.Format.IndexOf("{0", StringComparison.Ordinal) >= 0)
                        return string.Format(CultureInfo.CurrentCulture, _definition.Format, value);
                    if (value is IFormattable)
                        return ((IFormattable)value).ToString(_definition.Format, CultureInfo.CurrentCulture);
                }
                catch { }
            }
            return Convert.ToString(value, CultureInfo.CurrentCulture);
        }

        private string MissingBindingText()
        {
            return _designMode ? "[" + (string.IsNullOrWhiteSpace(_definition.BindingKey) ? "No binding" : _definition.BindingKey) + "]" : "--";
        }

        private FrameworkElement WrapTitle(FrameworkElement body)
        {
            if (!_definition.ShowTitle || Is(_definition.Type, RuntimeControlTypes.GroupBox)) return body;
            var panel = new DockPanel();
            var title = Text(string.IsNullOrWhiteSpace(_definition.Title) ? _definition.Type : _definition.Title);
            title.FontSize = Math.Max(10, Math.Min(16, _definition.FontSize));
            title.FontWeight = FontWeights.SemiBold;
            title.Padding = new Thickness(5, 2, 5, 2);
            title.Background = Brush("#E20F172A", "#E20F172A");
            title.Foreground = Brushes.White;
            title.TextWrapping = TextWrapping.NoWrap;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            DockPanel.SetDock(title, Dock.Top);
            panel.Children.Add(title);
            panel.Children.Add(body);
            return panel;
        }

        private void ApplyElementStyle(FrameworkElement element)
        {
            if (element == null) return;
            if (element is Control)
            {
                var control = (Control)element;
                control.FontSize = EffectiveFontSize();
                control.Foreground = Brush(_definition.Foreground, "#E2E8F0");
                if (!(control is DataGrid) && !(control is ProgressBar)) control.Background = Brush(_definition.Background, "#1E293B");
                control.BorderBrush = Brush(_definition.BorderBrush, "#475569");
            }
        }

        private TextBlock Text(string text)
        {
            return new TextBlock
            {
                Text = LocalizationService.TDynamic(text ?? string.Empty),
                Foreground = Brush(_definition.Foreground, "#E2E8F0"),
                FontSize = EffectiveFontSize(),
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private FrameworkElement AdaptiveText(TextBlock text)
        {
            if (text == null) return new Grid();
            text.TextWrapping = TextWrapping.NoWrap;
            text.TextTrimming = TextTrimming.None;
            return new Viewbox
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(2),
                Child = text
            };
        }

        private double EffectiveFontSize()
        {
            var titleHeight = _definition.ShowTitle && !Is(_definition.Type, RuntimeControlTypes.GroupBox) ? 24d : 0d;
            var availableHeight = Math.Max(10d, _definition.Height - titleHeight - 12d);
            return Math.Max(6d, Math.Min(_definition.FontSize, availableHeight * 0.72d));
        }

        private Border Panel(UIElement child)
        {
            return new Border
            {
                Background = Brush(_definition.Background, "#1E293B"),
                BorderBrush = Brush(_definition.BorderBrush, "#475569"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6),
                Child = child
            };
        }

        private static Border Placeholder(string message)
        {
            return new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(71, 22, 27)),
                BorderBrush = Brushes.OrangeRed,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8),
                Child = new TextBlock { Text = message, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center }
            };
        }

        private bool IsKnown(string type)
        {
            return Is(type, RuntimeControlTypes.Image, "ImageViewer", "StaticImage", RuntimeControlTypes.Status, "ResultIndicator",
                RuntimeControlTypes.Label, RuntimeControlTypes.Value, RuntimeControlTypes.Button, RuntimeControlTypes.DataGrid,
                RuntimeControlTypes.LogGrid, RuntimeControlTypes.Log, RuntimeControlTypes.AlarmList, RuntimeControlTypes.ProgressBar, RuntimeControlTypes.Gauge,
                RuntimeControlTypes.Trend, "TrendChart", "BarChart", RuntimeControlTypes.GroupBox, "Panel",
                RuntimeControlTypes.Rectangle, RuntimeControlTypes.Ellipse, RuntimeControlTypes.Line,
                RuntimeControlTypes.DateTime, "Clock", RuntimeControlTypes.Statistics, "Counter",
                "TextInput", "NumericInput", "Toggle", "ComboBox", "RecipeSelector", "StationSelector");
        }

        private static bool Is(string value, params string[] candidates)
        {
            return candidates.Any(x => string.Equals(value, x, StringComparison.OrdinalIgnoreCase));
        }

        private static IList<string> ParseOptions(string options)
        {
            return (options ?? string.Empty).Split(new[] { ',', ';', '|', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }

        private static double ToDouble(object value)
        {
            if (value == null) return 0;
            double number;
            return double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out number) ? number : 0;
        }

        private static bool ToBoolean(object value)
        {
            if (value is bool) return (bool)value;
            var text = Convert.ToString(value, CultureInfo.InvariantCulture);
            bool boolean;
            if (bool.TryParse(text, out boolean)) return boolean;
            double number;
            return double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out number) && Math.Abs(number) > double.Epsilon;
        }

        private double EffectiveMaximum()
        {
            return _definition.Maximum > _definition.Minimum ? _definition.Maximum : _definition.Minimum + 100;
        }

        private static double Clamp(double value, double min, double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        private static Brush Brush(string value, string fallback)
        {
            try
            {
                var brush = new BrushConverter().ConvertFromString(string.IsNullOrWhiteSpace(value) ? fallback : value) as Brush;
                if (brush != null && brush.CanFreeze) brush.Freeze();
                return brush ?? Brushes.Transparent;
            }
            catch
            {
                return new BrushConverter().ConvertFromString(fallback) as Brush ?? Brushes.Transparent;
            }
        }

        private static BitmapSource LoadBitmap(string path)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(System.IO.Path.GetFullPath(path), UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch { return null; }
        }
    }
}
