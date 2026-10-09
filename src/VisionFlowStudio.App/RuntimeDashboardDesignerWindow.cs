using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.App
{
    public sealed class RuntimeDashboardDesignerWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly RuntimeUiDefinition _working;
        private readonly ObservableCollection<RuntimePageDefinition> _pageItems;
        private readonly ListBox _pageList;
        private readonly ListBox _toolbox;
        private readonly Canvas _canvas;
        private readonly ScrollViewer _canvasScroll;
        private readonly TextBlock _selectionTitle;
        private readonly Dictionary<string, TextBox> _editors = new Dictionary<string, TextBox>(StringComparer.OrdinalIgnoreCase);
        private ComboBox _bindingEditor;
        private ComboBox _commandEditor;
        private CheckBox _showTitleEditor;
        private CheckBox _lockedEditor;
        private bool _loadingEditor;
        private FrameworkElement _dragItem;
        private Point _dragStart;
        private double _dragX;
        private double _dragY;
        private TextBlock _currentPageTitle;

        public RuntimeDashboardDesignerWindow(MainViewModel viewModel)
        {
            _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _working = (_viewModel.RuntimeUi ?? RuntimeUiDefaults.CreateDefault()).Clone();
            _working.Normalize();
            _pageItems = new ObservableCollection<RuntimePageDefinition>(_working.Pages);
            Title = "VisionFlow Studio - 运行界面设计器";
            Width = 1500; Height = 900; MinWidth = 1100; MinHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(234, 244, 255));
            if (Application.Current != null && Application.Current.MainWindow != null) Icon = Application.Current.MainWindow.Icon;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.Children.Add(BuildToolbar());
            var body = new Grid { Margin = new Thickness(8) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });

            var left = BuildLeftPane(out _pageList, out _toolbox);
            Grid.SetColumn(left, 0); body.Children.Add(left);
            var splitter1 = new GridSplitter { Width = 5, HorizontalAlignment = HorizontalAlignment.Stretch };
            Grid.SetColumn(splitter1, 1); body.Children.Add(splitter1);
            _canvas = new Canvas { Background = Brushes.White, ClipToBounds = true };
            _canvasScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                Padding = new Thickness(20), Content = _canvas
            };
            var canvasHost = new Grid();
            canvasHost.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            canvasHost.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _currentPageTitle = new TextBlock
            {
                Margin = new Thickness(8, 4, 8, 7), Padding = new Thickness(10, 6, 10, 6),
                FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                Background = new SolidColorBrush(Color.FromRgb(224, 242, 254)),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            canvasHost.Children.Add(_currentPageTitle);
            Grid.SetRow(_canvasScroll, 1); canvasHost.Children.Add(_canvasScroll);
            Grid.SetColumn(canvasHost, 2); body.Children.Add(canvasHost);
            var splitter2 = new GridSplitter { Width = 5, HorizontalAlignment = HorizontalAlignment.Stretch };
            Grid.SetColumn(splitter2, 3); body.Children.Add(splitter2);
            var right = BuildPropertyPane(out _selectionTitle);
            Grid.SetColumn(right, 4); body.Children.Add(right);
            Grid.SetRow(body, 1); root.Children.Add(body);
            Content = root;

            _pageList.SelectionChanged += delegate
            {
                SelectedPage = _pageList.SelectedItem as RuntimePageDefinition;
                SelectedControl = null;
                UpdatePageSelectionHeader();
                RefreshCanvas();
                LoadPropertyEditor();
            };
            _toolbox.MouseDoubleClick += delegate
            {
                var selected = _toolbox.SelectedItem;
                var type = selected is KeyValuePair<string, string>
                    ? ((KeyValuePair<string, string>)selected).Key
                    : selected as string;
                if (!string.IsNullOrWhiteSpace(type)) AddControl(type);
            };
            SelectedPage = _working.Pages.FirstOrDefault(x => string.Equals(x.Id, _working.StartPageId, StringComparison.OrdinalIgnoreCase)) ?? _working.Pages.FirstOrDefault();
            _pageList.ItemsSource = _pageItems;
            _pageList.ItemTemplate = LocalizedNameTemplate();
            _pageList.SelectedItem = SelectedPage;
            RefreshCanvas();
            LoadPropertyEditor();
            Closing += delegate { ApplyChanges(); };
            Closed += delegate { LocalizationService.LanguageChanged -= LanguageChanged; };
            LocalizationService.LanguageChanged += LanguageChanged;
        }

        public event EventHandler PreviewRequested;
        public RuntimeUiDefinition WorkingDefinition { get { return _working; } }
        public RuntimePageDefinition SelectedPage { get; private set; }
        public RuntimeControlDefinition SelectedControl { get; private set; }

        public RuntimeControlDefinition AddControl(string type)
        {
            if (SelectedPage == null || string.IsNullOrWhiteSpace(type)) return null;
            CommitPropertyEditor();
            var index = SelectedPage.Controls.Count;
            var definition = new RuntimeControlDefinition
            {
                Type = type, Title = FriendlyName(type), Text = DefaultText(type),
                X = 30 + (index % 8) * 18, Y = 30 + (index % 8) * 18,
                Width = DefaultWidth(type), Height = DefaultHeight(type),
                ZIndex = SelectedPage.Controls.Count == 0 ? 0 : SelectedPage.Controls.Max(x => x.ZIndex) + 1,
                FontSize = 16, Minimum = 0, Maximum = 100, MaxRows = 50,
                ShowTitle = ShouldShowTitle(type), Foreground = "#E2E8F0",
                Background = "#1E293B", BorderBrush = "#475569"
            };
            definition.Normalize();
            SelectedPage.Controls.Add(definition);
            SelectControl(definition);
            RefreshCanvas();
            return definition;
        }

        public void DeleteSelectedControl()
        {
            if (SelectedPage == null || SelectedControl == null) return;
            SelectedPage.Controls.Remove(SelectedControl);
            SelectedControl = null;
            RefreshCanvas();
            LoadPropertyEditor();
        }

        public RuntimeControlDefinition DuplicateSelectedControl()
        {
            if (SelectedPage == null || SelectedControl == null) return null;
            CommitPropertyEditor();
            var copy = SelectedControl.Clone();
            copy.Id = string.Empty;
            copy.X += 20; copy.Y += 20;
            copy.ZIndex = SelectedPage.Controls.Count == 0 ? 0 : SelectedPage.Controls.Max(x => x.ZIndex) + 1;
            copy.Normalize();
            SelectedPage.Controls.Add(copy);
            SelectControl(copy);
            RefreshCanvas();
            return copy;
        }

        public void BringSelectedToFront()
        {
            if (SelectedPage == null || SelectedControl == null) return;
            SelectedControl.ZIndex = SelectedPage.Controls.Count == 0 ? 0 : SelectedPage.Controls.Max(x => x.ZIndex) + 1;
            RefreshCanvas();
        }

        public void SendSelectedToBack()
        {
            if (SelectedPage == null || SelectedControl == null) return;
            SelectedControl.ZIndex = SelectedPage.Controls.Count == 0 ? 0 : SelectedPage.Controls.Min(x => x.ZIndex) - 1;
            RefreshCanvas();
        }

        public void MoveSelected(double deltaX, double deltaY)
        {
            if (SelectedControl == null || SelectedControl.Locked || SelectedPage == null) return;
            SelectedControl.X = Clamp(SelectedControl.X + deltaX, 0, Math.Max(0, SelectedPage.DesignWidth - SelectedControl.Width));
            SelectedControl.Y = Clamp(SelectedControl.Y + deltaY, 0, Math.Max(0, SelectedPage.DesignHeight - SelectedControl.Height));
            RefreshCanvas();
            LoadPropertyEditor();
        }

        public void ResizeSelected(double deltaWidth, double deltaHeight)
        {
            if (SelectedControl == null || SelectedControl.Locked || SelectedPage == null) return;
            SelectedControl.Width = Clamp(SelectedControl.Width + deltaWidth, 20, Math.Max(20, SelectedPage.DesignWidth - SelectedControl.X));
            SelectedControl.Height = Clamp(SelectedControl.Height + deltaHeight, 20, Math.Max(20, SelectedPage.DesignHeight - SelectedControl.Y));
            RefreshCanvas();
            LoadPropertyEditor();
        }

        public void ApplyChanges()
        {
            CommitPropertyEditor();
            _working.Normalize();
            _viewModel.SetRuntimeUi(_working.Clone());
        }

        private FrameworkElement BuildToolbar()
        {
            var border = new Border { Background = new SolidColorBrush(Color.FromRgb(239, 248, 255)), BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254)), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(7, 4, 7, 4) };
            var panel = new WrapPanel();
            panel.Children.Add(ActionButton("应用", delegate { ApplyChanges(); }));
            panel.Children.Add(ActionButton("预览", Preview));
            panel.Children.Add(ActionButton("复制", delegate { DuplicateSelectedControl(); }));
            panel.Children.Add(ActionButton("删除", DeleteSelectedControl));
            panel.Children.Add(ActionButton("置于顶层", BringSelectedToFront));
            panel.Children.Add(ActionButton("置于底层", SendSelectedToBack));
            panel.Children.Add(ActionButton("新增页面", delegate { AddPage(); }));
            panel.Children.Add(ActionButton("删除页面", DeletePage));
            panel.Children.Add(ActionButton("设为主页", SetStartPage));
            panel.Children.Add(ActionButton("重命名页面", RenamePage));
            panel.Children.Add(ActionButton("应用并关闭", delegate { ApplyChanges(); Close(); }));
            border.Child = panel;
            return border;
        }
        private Border BuildLeftPane(out ListBox pages, out ListBox tools)
        {
            var border = Card();
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(150) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(Heading("页面（蓝色为当前编辑页）"));
            pages = new ListBox { Margin = new Thickness(6), BorderThickness = new Thickness(0), SelectionMode = SelectionMode.Single };
            var pageItemStyle = new Style(typeof(ListBoxItem));
            pageItemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 6, 8, 6)));
            pageItemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            var selectedTrigger = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
            selectedTrigger.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(2, 132, 199))));
            selectedTrigger.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            selectedTrigger.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
            pageItemStyle.Triggers.Add(selectedTrigger);
            pages.ItemContainerStyle = pageItemStyle;
            Grid.SetRow(pages, 1); grid.Children.Add(pages);
            var hint = Heading("控件工具箱（双击添加）");
            Grid.SetRow(hint, 2); grid.Children.Add(hint);
            tools = new ListBox { Margin = new Thickness(6), BorderThickness = new Thickness(0), ItemsSource = ToolboxTypes(), DisplayMemberPath = "Value" };
            Grid.SetRow(tools, 3); grid.Children.Add(tools);
            border.Child = grid;
            return border;
        }

        private Border BuildPropertyPane(out TextBlock title)
        {
            var border = Card();
            var dock = new DockPanel();
            title = Heading("未选择控件");
            DockPanel.SetDock(title, Dock.Top); dock.Children.Add(title);
            var stack = new StackPanel { Margin = new Thickness(9) };
            AddReadOnlyRow(stack, "类型", "Type");
            AddEditorRow(stack, "标题", "Title");
            AddEditorRow(stack, "文本 / 静态图片路径", "Text");
            AddEditorRow(stack, "X", "X");
            AddEditorRow(stack, "Y", "Y");
            AddEditorRow(stack, "宽度", "Width");
            AddEditorRow(stack, "高度", "Height");
            AddEditorRow(stack, "层级", "ZIndex");
            stack.Children.Add(PropertyLabel("数据绑定"));
            _bindingEditor = new ComboBox { IsEditable = true, IsTextSearchEnabled = true, Margin = new Thickness(0, 2, 0, 6) };
            _bindingEditor.LostKeyboardFocus += delegate { CommitPropertyEditor(); RefreshCanvas(); };
            stack.Children.Add(_bindingEditor);
            AddEditorRow(stack, "辅助绑定", "SecondaryBindingKey");
            AddEditorRow(stack, "格式", "Format");
            AddEditorRow(stack, "选项（逗号分隔）", "Options");
            stack.Children.Add(PropertyLabel("按钮事件（按钮控件使用）"));
            _commandEditor = new ComboBox { IsEditable = true, DisplayMemberPath = "Display", SelectedValuePath = "Code", Margin = new Thickness(0, 2, 0, 3) };
            _commandEditor.LostKeyboardFocus += delegate { CommitPropertyEditor(); };
            stack.Children.Add(_commandEditor);
            stack.Children.Add(new TextBlock
            {
                Text = "无需编写代码：从列表选择运行事件或“跳转到：页面名”。",
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6)
            });
            AddEditorRow(stack, "前景色", "Foreground");
            AddEditorRow(stack, "背景色", "Background");
            AddEditorRow(stack, "边框色", "BorderBrush");
            AddEditorRow(stack, "字体大小", "FontSize");
            AddEditorRow(stack, "最小值", "Minimum");
            AddEditorRow(stack, "最大值", "Maximum");
            AddEditorRow(stack, "最大行数/点数", "MaxRows");
            _showTitleEditor = new CheckBox { Content = "显示标题", Margin = new Thickness(0, 5, 0, 5) };
            _showTitleEditor.Click += delegate { CommitPropertyEditor(); RefreshCanvas(); };
            stack.Children.Add(_showTitleEditor);
            _lockedEditor = new CheckBox { Content = "锁定控件", Margin = new Thickness(0, 5, 0, 5) };
            _lockedEditor.Click += delegate { CommitPropertyEditor(); RefreshCanvas(); };
            stack.Children.Add(_lockedEditor);
            stack.Children.Add(ActionButton("更新选中控件", delegate { CommitPropertyEditor(); RefreshCanvas(); }));
            dock.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = stack });
            border.Child = dock;
            return border;
        }

        private void RefreshCanvas()
        {
            if (_canvas == null) return;
            _canvas.Children.Clear();
            if (SelectedPage == null) return;
            SelectedPage.Normalize();
            _canvas.Width = Math.Max(320, SelectedPage.DesignWidth);
            _canvas.Height = Math.Max(240, SelectedPage.DesignHeight);
            _canvas.Background = ParseBrush(SelectedPage.Background, "#FFFFFF");
            foreach (var definition in SelectedPage.Controls.OrderBy(x => x.ZIndex).ToArray())
            {
                definition.Normalize();
                var frame = BuildDesignItem(definition);
                Canvas.SetLeft(frame, definition.X);
                Canvas.SetTop(frame, definition.Y);
                Panel.SetZIndex(frame, definition.ZIndex);
                _canvas.Children.Add(frame);
            }
        }

        private FrameworkElement BuildDesignItem(RuntimeControlDefinition definition)
        {
            var grid = new Grid
            {
                Width = Math.Max(20, definition.Width),
                Height = Math.Max(20, definition.Height),
                Tag = definition,
                Cursor = definition.Locked ? Cursors.Arrow : Cursors.SizeAll,
                Background = Brushes.Transparent
            };
            try { grid.Children.Add(new RuntimeControlPresenter(definition, _viewModel, true) { IsHitTestVisible = false }); }
            catch (Exception ex) { grid.Children.Add(new TextBlock { Text = "控件错误：" + ex.Message, Background = Brushes.DarkRed, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap }); }
            var selected = ReferenceEquals(SelectedControl, definition);
            grid.Children.Add(new Border
            {
                Tag = "SelectionBorder",
                BorderBrush = selected ? Brushes.DeepSkyBlue : Brushes.Transparent,
                BorderThickness = new Thickness(selected ? 2 : 1),
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            });
            if (!definition.Locked)
            {
                var resize = new Thumb
                {
                    Tag = "ResizeThumb", Width = 16, Height = 16,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Background = Brushes.DeepSkyBlue,
                    BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
                    Cursor = Cursors.SizeNWSE,
                    Visibility = selected ? Visibility.Visible : Visibility.Collapsed
                };
                resize.DragDelta += delegate(object sender, DragDeltaEventArgs e)
                {
                    if (SelectedPage == null || !ReferenceEquals(SelectedControl, definition)) return;
                    definition.Width = Clamp(definition.Width + e.HorizontalChange, 20, Math.Max(20, SelectedPage.DesignWidth - definition.X));
                    definition.Height = Clamp(definition.Height + e.VerticalChange, 20, Math.Max(20, SelectedPage.DesignHeight - definition.Y));
                    grid.Width = definition.Width;
                    grid.Height = definition.Height;
                    e.Handled = true;
                };
                resize.DragCompleted += delegate { LoadPropertyEditor(); };
                grid.Children.Add(resize);
            }
            grid.PreviewMouseLeftButtonDown += DesignItem_MouseLeftButtonDown;
            grid.PreviewMouseMove += DesignItem_MouseMove;
            grid.PreviewMouseLeftButtonUp += DesignItem_MouseLeftButtonUp;
            return grid;
        }

        private void DesignItem_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var item = sender as FrameworkElement;
            var definition = item == null ? null : item.Tag as RuntimeControlDefinition;
            if (definition == null) return;
            if (FindVisualParent<Thumb>(e.OriginalSource as DependencyObject) != null) return;
            SelectControl(definition);
            UpdateSelectionVisuals();
            if (definition.Locked) return;
            _dragItem = item;
            _dragStart = e.GetPosition(_canvas);
            _dragX = definition.X;
            _dragY = definition.Y;
            Mouse.Capture(item, CaptureMode.Element);
            e.Handled = true;
        }

        private void DesignItem_MouseMove(object sender, MouseEventArgs e)
        {
            if (_dragItem == null || e.LeftButton != MouseButtonState.Pressed || SelectedControl == null || SelectedPage == null) return;
            var current = e.GetPosition(_canvas);
            SelectedControl.X = Clamp(_dragX + current.X - _dragStart.X, 0, Math.Max(0, SelectedPage.DesignWidth - SelectedControl.Width));
            SelectedControl.Y = Clamp(_dragY + current.Y - _dragStart.Y, 0, Math.Max(0, SelectedPage.DesignHeight - SelectedControl.Height));
            Canvas.SetLeft(_dragItem, SelectedControl.X);
            Canvas.SetTop(_dragItem, SelectedControl.Y);
        }

        private void DesignItem_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_dragItem == null) return;
            Mouse.Capture(null);
            _dragItem = null;
            LoadPropertyEditor();
            e.Handled = true;
        }

        private FrameworkElement FindItem(RuntimeControlDefinition definition)
        {
            return _canvas.Children.Cast<UIElement>().OfType<FrameworkElement>().FirstOrDefault(x => ReferenceEquals(x.Tag, definition));
        }

        private void UpdateSelectionVisuals()
        {
            foreach (var item in _canvas.Children.Cast<UIElement>().OfType<Grid>())
            {
                var selected = ReferenceEquals(item.Tag, SelectedControl);
                var border = item.Children.OfType<Border>().FirstOrDefault(x => string.Equals(x.Tag as string, "SelectionBorder", StringComparison.Ordinal));
                if (border != null)
                {
                    border.BorderBrush = selected ? Brushes.DeepSkyBlue : Brushes.Transparent;
                    border.BorderThickness = new Thickness(selected ? 2 : 1);
                }
                var thumb = item.Children.OfType<Thumb>().FirstOrDefault(x => string.Equals(x.Tag as string, "ResizeThumb", StringComparison.Ordinal));
                if (thumb != null) thumb.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private static T FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            while (child != null)
            {
                var match = child as T;
                if (match != null) return match;
                child = VisualTreeHelper.GetParent(child);
            }
            return null;
        }

        private void SelectControl(RuntimeControlDefinition definition)
        {
            CommitPropertyEditor();
            SelectedControl = definition;
            LoadPropertyEditor();
        }

        private void LoadPropertyEditor()
        {
            _loadingEditor = true;
            try
            {
                _selectionTitle.Text = SelectedControl == null
                    ? LocalizationService.T("未选择控件")
                    : (LocalizationService.TDynamic(SelectedControl.Title) + " / " + SelectedControl.Type);
                foreach (var pair in _editors) pair.Value.Text = GetPropertyText(pair.Key);
                RefreshBindingOptions();
                RefreshButtonCommandOptions();
                _showTitleEditor.IsChecked = SelectedControl != null && SelectedControl.ShowTitle;
                _lockedEditor.IsChecked = SelectedControl != null && SelectedControl.Locked;
            }
            finally { _loadingEditor = false; }
        }
        private void CommitPropertyEditor()
        {
            if (_loadingEditor || SelectedControl == null) return;
            SelectedControl.Title = Editor("Title");
            SelectedControl.Text = Editor("Text");
            SelectedControl.SecondaryBindingKey = Editor("SecondaryBindingKey");
            SelectedControl.Format = Editor("Format");
            SelectedControl.Options = Editor("Options");
            SelectedControl.Command = SelectedButtonCommand();
            SelectedControl.Foreground = Editor("Foreground");
            SelectedControl.Background = Editor("Background");
            SelectedControl.BorderBrush = Editor("BorderBrush");
            SelectedControl.BindingKey = SelectedBindingKey();
            SelectedControl.X = Number("X", SelectedControl.X);
            SelectedControl.Y = Number("Y", SelectedControl.Y);
            SelectedControl.Width = Number("Width", SelectedControl.Width);
            SelectedControl.Height = Number("Height", SelectedControl.Height);
            SelectedControl.FontSize = Number("FontSize", SelectedControl.FontSize);
            SelectedControl.Minimum = Number("Minimum", SelectedControl.Minimum);
            SelectedControl.Maximum = Number("Maximum", SelectedControl.Maximum);
            SelectedControl.ZIndex = Integer("ZIndex", SelectedControl.ZIndex);
            SelectedControl.MaxRows = Integer("MaxRows", SelectedControl.MaxRows);
            SelectedControl.ShowTitle = _showTitleEditor.IsChecked == true;
            SelectedControl.Locked = _lockedEditor.IsChecked == true;
            SelectedControl.Normalize();
        }

        private void RefreshBindingOptions()
        {
            if (_bindingEditor == null) return;
            var current = SelectedControl == null ? string.Empty : (SelectedControl.BindingKey ?? string.Empty);
            _bindingEditor.SelectedItem = null;
            _bindingEditor.ItemsSource = null;
            if (UsesImageBinding(SelectedControl))
            {
                _bindingEditor.DisplayMemberPath = "Display";
                _bindingEditor.SelectedValuePath = "Key";
                _bindingEditor.ItemsSource = _viewModel.AvailableRuntimeImageBindings;
                var selected = _viewModel.AvailableRuntimeImageBindings.FirstOrDefault(x => string.Equals(x.Key, current, StringComparison.OrdinalIgnoreCase));
                _bindingEditor.SelectedItem = selected;
                if (selected == null) _bindingEditor.Text = current;
            }
            else
            {
                _bindingEditor.DisplayMemberPath = string.Empty;
                _bindingEditor.SelectedValuePath = string.Empty;
                _bindingEditor.ItemsSource = _viewModel.AvailableRuntimeBindings;
                var selected = _viewModel.AvailableRuntimeBindings.FirstOrDefault(x => string.Equals(x, current, StringComparison.OrdinalIgnoreCase));
                _bindingEditor.SelectedItem = selected;
                if (selected == null) _bindingEditor.Text = current;
            }
        }

        private string SelectedBindingKey()
        {
            var imageOption = _bindingEditor == null ? null : _bindingEditor.SelectedItem as RuntimeBindingOption;
            return imageOption == null ? ((_bindingEditor == null ? string.Empty : _bindingEditor.Text) ?? string.Empty).Trim() : imageOption.Key;
        }

        private static bool UsesImageBinding(RuntimeControlDefinition definition)
        {
            if (definition == null) return false;
            return string.Equals(definition.Type, RuntimeControlTypes.Image, StringComparison.OrdinalIgnoreCase)
                || string.Equals(definition.Type, "ImageViewer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(definition.Type, RuntimeControlTypes.StaticImage, StringComparison.OrdinalIgnoreCase);
        }

        private void RefreshButtonCommandOptions()
        {
            if (_commandEditor == null) return;
            var current = SelectedControl == null ? string.Empty : (SelectedControl.Command ?? string.Empty);
            var options = new List<ButtonCommandOption>
            {
                new ButtonCommandOption(string.Empty, LocalizationService.T("无事件")),
                new ButtonCommandOption("Run", LocalizationService.T("单次运行")),
                new ButtonCommandOption("RunContinuous", LocalizationService.T("连续运行")),
                new ButtonCommandOption("RunCommunication", LocalizationService.T("通讯触发")),
                new ButtonCommandOption("Stop", LocalizationService.T("停止运行")),
                new ButtonCommandOption("ResetStatistics", LocalizationService.T("清零生产统计")),
                new ButtonCommandOption("NavigateHome", LocalizationService.T("返回主页")),
                new ButtonCommandOption("PreviousPage", LocalizationService.T("切换到上一页")),
                new ButtonCommandOption("NextPage", LocalizationService.T("切换到下一页"))
            };
            options.AddRange(_working.Pages.Select(x => new ButtonCommandOption(
                "Navigate:" + x.Id,
                LocalizationService.T("跳转到：") + LocalizationService.TDynamic(x.Name))));
            _commandEditor.ItemsSource = options;
            var selected = options.FirstOrDefault(x => string.Equals(x.Code, current, StringComparison.OrdinalIgnoreCase));
            _commandEditor.SelectedItem = selected;
            if (selected == null) _commandEditor.Text = current;
        }

        private string SelectedButtonCommand()
        {
            if (_commandEditor == null) return SelectedControl == null ? string.Empty : SelectedControl.Command;
            var selected = _commandEditor.SelectedItem as ButtonCommandOption;
            return selected == null ? (_commandEditor.Text ?? string.Empty).Trim() : selected.Code;
        }

        private sealed class ButtonCommandOption
        {
            public ButtonCommandOption(string code, string display) { Code = code ?? string.Empty; Display = display ?? string.Empty; }
            public string Code { get; private set; }
            public string Display { get; private set; }
        }

        private void Preview()
        {
            ApplyChanges();
            var handler = PreviewRequested;
            if (handler != null) handler(this, EventArgs.Empty);
            else new RuntimeDashboardWindow(_viewModel, new ApplicationSettings()) { Owner = this }.Show();
        }

        public RuntimePageDefinition AddPage()
        {
            CommitPropertyEditor();
            var page = new RuntimePageDefinition { Name = "页面 " + (_working.Pages.Count + 1), DesignWidth = 1920, DesignHeight = 1080, Background = "#020617" };
            page.Normalize();
            _working.Pages.Add(page);
            _pageItems.Add(page);
            SelectedPage = page;
            SelectedControl = null;
            _pageList.SelectedItem = page;
            _pageList.ScrollIntoView(page);
            _pageList.Focus();
            UpdatePageSelectionHeader();
            RefreshCanvas();
            LoadPropertyEditor();
            return page;
        }

        private void DeletePage()
        {
            var page = _pageList.SelectedItem as RuntimePageDefinition ?? SelectedPage;
            if (page == null) return;
            if (_working.Pages.Count <= 1)
            {
                MessageBox.Show(this, "至少需要保留一个运行页面。", "不能删除页面", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (string.Equals(_working.StartPageId, page.Id, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "当前页面是主页，不能直接删除。请先选择其他页面并点击“设为主页”，再删除此页面。", "主页删除保护", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (MessageBox.Show(this, "确定删除页面“" + page.Name + "”吗？此操作会同时删除该页面上的全部控件。", "确认删除页面", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            var index = _working.Pages.IndexOf(page);
            _working.Pages.Remove(page);
            _pageItems.Remove(page);
            var next = _pageItems[Math.Max(0, Math.Min(index, _pageItems.Count - 1))];
            SelectedPage = next;
            SelectedControl = null;
            _pageList.SelectedItem = next;
            _pageList.ScrollIntoView(next);
            UpdatePageSelectionHeader();
            RefreshCanvas();
            LoadPropertyEditor();
        }

        private void SetStartPage()
        {
            var page = _pageList.SelectedItem as RuntimePageDefinition ?? SelectedPage;
            if (page == null) return;
            _working.StartPageId = page.Id;
            UpdatePageSelectionHeader();
        }

        private void UpdatePageSelectionHeader()
        {
            if (_currentPageTitle == null) return;
            if (SelectedPage == null)
            {
                _currentPageTitle.Text = LocalizationService.T("当前未选择页面");
                return;
            }
            var isStart = string.Equals(_working.StartPageId, SelectedPage.Id, StringComparison.OrdinalIgnoreCase);
            _currentPageTitle.Text = LocalizationService.T("当前编辑页面：") + LocalizationService.TDynamic(SelectedPage.Name)
                + (isStart ? LocalizationService.T("  ·  主页") : string.Empty);
            _pageList.ToolTip = LocalizationService.T("当前编辑页面：") + LocalizationService.TDynamic(SelectedPage.Name);
            RefreshButtonCommandOptions();
        }

        private void RenamePage()
        {
            if (SelectedPage == null) return;
            var value = Prompt("重命名页面", "页面名称", SelectedPage.Name);
            if (string.IsNullOrWhiteSpace(value)) return;
            SelectedPage.Name = value.Trim();
            _pageList.Items.Refresh();
            UpdatePageSelectionHeader();
        }

        private string Prompt(string title, string label, string value)
        {
            var window = new Window { Title = title, Owner = this, Width = 400, Height = 160, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
            if (Icon != null) window.Icon = Icon;
            var grid = new Grid { Margin = new Thickness(12) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.Children.Add(new TextBlock { Text = label });
            var box = new TextBox { Text = value ?? string.Empty, Margin = new Thickness(0, 7, 0, 7) };
            Grid.SetRow(box, 1); grid.Children.Add(box);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = new Button { Content = "确定", MinWidth = 80, IsDefault = true };
            ok.Click += delegate { window.DialogResult = true; };
            buttons.Children.Add(ok);
            buttons.Children.Add(new Button { Content = "取消", MinWidth = 80, IsCancel = true });
            Grid.SetRow(buttons, 2); grid.Children.Add(buttons);
            window.Content = grid;
            return window.ShowDialog() == true ? box.Text : null;
        }

        private void AddReadOnlyRow(Panel panel, string label, string key)
        {
            panel.Children.Add(PropertyLabel(label));
            var box = new TextBox { IsReadOnly = true, Margin = new Thickness(0, 2, 0, 6) };
            _editors[key] = box;
            panel.Children.Add(box);
        }

        private void AddEditorRow(Panel panel, string label, string key)
        {
            panel.Children.Add(PropertyLabel(label));
            var box = new TextBox { Margin = new Thickness(0, 2, 0, 6) };
            box.LostKeyboardFocus += delegate { CommitPropertyEditor(); };
            _editors[key] = box;
            panel.Children.Add(box);
        }

        private string GetPropertyText(string key)
        {
            if (SelectedControl == null) return string.Empty;
            switch (key)
            {
                case "Type": return SelectedControl.Type;
                case "Title": return SelectedControl.Title;
                case "Text": return SelectedControl.Text;
                case "SecondaryBindingKey": return SelectedControl.SecondaryBindingKey;
                case "Format": return SelectedControl.Format;
                case "Options": return SelectedControl.Options;
                case "Command": return SelectedControl.Command;
                case "Foreground": return SelectedControl.Foreground;
                case "Background": return SelectedControl.Background;
                case "BorderBrush": return SelectedControl.BorderBrush;
                case "X": return SelectedControl.X.ToString("0.##", CultureInfo.CurrentCulture);
                case "Y": return SelectedControl.Y.ToString("0.##", CultureInfo.CurrentCulture);
                case "Width": return SelectedControl.Width.ToString("0.##", CultureInfo.CurrentCulture);
                case "Height": return SelectedControl.Height.ToString("0.##", CultureInfo.CurrentCulture);
                case "ZIndex": return SelectedControl.ZIndex.ToString(CultureInfo.CurrentCulture);
                case "FontSize": return SelectedControl.FontSize.ToString("0.##", CultureInfo.CurrentCulture);
                case "Minimum": return SelectedControl.Minimum.ToString("0.###", CultureInfo.CurrentCulture);
                case "Maximum": return SelectedControl.Maximum.ToString("0.###", CultureInfo.CurrentCulture);
                case "MaxRows": return SelectedControl.MaxRows.ToString(CultureInfo.CurrentCulture);
                default: return string.Empty;
            }
        }

        private string Editor(string key)
        {
            TextBox box;
            return _editors.TryGetValue(key, out box) ? (box.Text ?? string.Empty) : string.Empty;
        }

        private double Number(string key, double fallback)
        {
            double value;
            return double.TryParse(Editor(key), NumberStyles.Any, CultureInfo.CurrentCulture, out value) ? value : fallback;
        }

        private int Integer(string key, int fallback)
        {
            int value;
            return int.TryParse(Editor(key), NumberStyles.Integer, CultureInfo.CurrentCulture, out value) ? value : fallback;
        }
        private static IEnumerable<KeyValuePair<string, string>> ToolboxTypes()
        {
            var types = new[]
            {
                RuntimeControlTypes.Image, RuntimeControlTypes.StaticImage, RuntimeControlTypes.Label,
                RuntimeControlTypes.Value, RuntimeControlTypes.Status, RuntimeControlTypes.ResultIndicator,
                RuntimeControlTypes.Button, RuntimeControlTypes.DataGrid, RuntimeControlTypes.LogGrid,
                RuntimeControlTypes.Log, RuntimeControlTypes.AlarmList, RuntimeControlTypes.Counter,
                RuntimeControlTypes.Statistics, RuntimeControlTypes.ProgressBar, RuntimeControlTypes.Gauge,
                RuntimeControlTypes.Trend, RuntimeControlTypes.TrendChart, RuntimeControlTypes.BarChart,
                RuntimeControlTypes.TextInput, RuntimeControlTypes.NumericInput, RuntimeControlTypes.Toggle,
                RuntimeControlTypes.ComboBox, RuntimeControlTypes.RecipeSelector, RuntimeControlTypes.StationSelector,
                RuntimeControlTypes.DateTime, RuntimeControlTypes.Clock, RuntimeControlTypes.Rectangle,
                RuntimeControlTypes.Ellipse, RuntimeControlTypes.Line, RuntimeControlTypes.Panel,
                RuntimeControlTypes.GroupBox
            };
            return types.Select(type => new KeyValuePair<string, string>(type, LocalizationService.TDynamic(FriendlyName(type))));
        }

        private void LanguageChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _pageList.Items.Refresh();
                _toolbox.ItemsSource = ToolboxTypes().ToArray();
                RefreshButtonCommandOptions();
                UpdatePageSelectionHeader();
                LoadPropertyEditor();
                RefreshCanvas();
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

        private static string FriendlyName(string type)
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { RuntimeControlTypes.Image, "图像显示" },
                { RuntimeControlTypes.StaticImage, "静态图片 / Logo" },
                { RuntimeControlTypes.Label, "文本标签" },
                { RuntimeControlTypes.Value, "数据值" },
                { RuntimeControlTypes.Status, "状态指示" },
                { RuntimeControlTypes.ResultIndicator, "OK / NG 结果" },
                { RuntimeControlTypes.Button, "操作按钮" },
                { RuntimeControlTypes.DataGrid, "数据表格" },
                { RuntimeControlTypes.LogGrid, "日志表格" },
                { RuntimeControlTypes.Log, "实时日志" },
                { RuntimeControlTypes.AlarmList, "报警列表" },
                { RuntimeControlTypes.Counter, "计数器" },
                { RuntimeControlTypes.Statistics, "生产统计" },
                { RuntimeControlTypes.ProgressBar, "进度条" },
                { RuntimeControlTypes.Gauge, "仪表 / 数值条" },
                { RuntimeControlTypes.Trend, "趋势曲线" },
                { RuntimeControlTypes.TrendChart, "趋势图表" },
                { RuntimeControlTypes.BarChart, "柱状图" },
                { RuntimeControlTypes.TextInput, "文本输入" },
                { RuntimeControlTypes.NumericInput, "数值输入" },
                { RuntimeControlTypes.Toggle, "开关" },
                { RuntimeControlTypes.ComboBox, "下拉选择" },
                { RuntimeControlTypes.RecipeSelector, "配方选择" },
                { RuntimeControlTypes.StationSelector, "工站选择" },
                { RuntimeControlTypes.DateTime, "日期时间" },
                { RuntimeControlTypes.Clock, "时钟" },
                { RuntimeControlTypes.Rectangle, "矩形" },
                { RuntimeControlTypes.Ellipse, "椭圆" },
                { RuntimeControlTypes.Line, "直线" },
                { RuntimeControlTypes.Panel, "面板" },
                { RuntimeControlTypes.GroupBox, "分组框" }
            };
            string name;
            return names.TryGetValue(type ?? string.Empty, out name) ? name : (type ?? "控件");
        }
        private static string DefaultText(string type)
        {
            if (string.Equals(type, RuntimeControlTypes.Label, StringComparison.OrdinalIgnoreCase)) return "标签";
            if (string.Equals(type, RuntimeControlTypes.Button, StringComparison.OrdinalIgnoreCase)) return "按钮";
            if (string.Equals(type, RuntimeControlTypes.Status, StringComparison.OrdinalIgnoreCase)) return "READY";
            return string.Empty;
        }

        private static double DefaultWidth(string type)
        {
            if (string.Equals(type, RuntimeControlTypes.Image, StringComparison.OrdinalIgnoreCase)) return 640;
            if (string.Equals(type, RuntimeControlTypes.DataGrid, StringComparison.OrdinalIgnoreCase) || string.Equals(type, RuntimeControlTypes.LogGrid, StringComparison.OrdinalIgnoreCase) || string.Equals(type, "AlarmList", StringComparison.OrdinalIgnoreCase)) return 520;
            if (string.Equals(type, RuntimeControlTypes.Trend, StringComparison.OrdinalIgnoreCase) || string.Equals(type, "BarChart", StringComparison.OrdinalIgnoreCase)) return 420;
            return 220;
        }

        private static double DefaultHeight(string type)
        {
            if (string.Equals(type, RuntimeControlTypes.Image, StringComparison.OrdinalIgnoreCase)) return 360;
            if (string.Equals(type, RuntimeControlTypes.DataGrid, StringComparison.OrdinalIgnoreCase) || string.Equals(type, RuntimeControlTypes.LogGrid, StringComparison.OrdinalIgnoreCase) || string.Equals(type, "AlarmList", StringComparison.OrdinalIgnoreCase)) return 240;
            if (string.Equals(type, RuntimeControlTypes.Trend, StringComparison.OrdinalIgnoreCase) || string.Equals(type, "BarChart", StringComparison.OrdinalIgnoreCase)) return 220;
            if (string.Equals(type, RuntimeControlTypes.Label, StringComparison.OrdinalIgnoreCase) || string.Equals(type, RuntimeControlTypes.Value, StringComparison.OrdinalIgnoreCase) || string.Equals(type, RuntimeControlTypes.Button, StringComparison.OrdinalIgnoreCase)) return 60;
            return 100;
        }

        private static bool ShouldShowTitle(string type)
        {
            return string.Equals(type, RuntimeControlTypes.Image, StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, RuntimeControlTypes.DataGrid, StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, RuntimeControlTypes.LogGrid, StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, RuntimeControlTypes.Trend, StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, RuntimeControlTypes.Gauge, StringComparison.OrdinalIgnoreCase);
        }

        private static Border Card()
        {
            return new Border { Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(191, 219, 254)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5) };
        }

        private static TextBlock Heading(string text)
        {
            return new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, FontSize = 13, Padding = new Thickness(10, 8, 10, 8), Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42)) };
        }

        private static TextBlock PropertyLabel(string text)
        {
            return new TextBlock { Text = text, Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)), Margin = new Thickness(0, 3, 0, 0) };
        }

        private static Button ActionButton(string text, Action action)
        {
            var button = new Button { Content = text, Padding = new Thickness(11, 5, 11, 5), Margin = new Thickness(2) };
            button.Click += delegate { action(); };
            return button;
        }

        private static Brush ParseBrush(string value, string fallback)
        {
            try { return new BrushConverter().ConvertFromString(string.IsNullOrWhiteSpace(value) ? fallback : value) as Brush ?? Brushes.Transparent; }
            catch { return new BrushConverter().ConvertFromString(fallback) as Brush ?? Brushes.Transparent; }
        }

        private static double Clamp(double value, double min, double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }
    }
}
