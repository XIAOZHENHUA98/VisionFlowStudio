using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;

namespace VisionFlowStudio.App
{
    public delegate NodeParameterEditorDefinition NodeParameterEditorResolver(FlowNodeViewModel node, string key);
    public delegate bool NodeDraftParameterChangedHandler(FlowNodeViewModel draftNode, string parameterKey, string value);

    public sealed class NodeParameterEditorAction
    {
        public NodeParameterEditorAction(string id, string text, Action<FlowNodeViewModel> execute, bool applyBeforeExecute = true)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("操作 ID 不能为空。", "id");
            if (execute == null) throw new ArgumentNullException("execute");
            Id = id;
            Text = string.IsNullOrWhiteSpace(text) ? id : text;
            Execute = execute;
            ApplyBeforeExecute = applyBeforeExecute;
        }

        public string Id { get; private set; }
        public string Text { get; private set; }
        public Action<FlowNodeViewModel> Execute { get; private set; }
        public bool ApplyBeforeExecute { get; private set; }
    }

    /// <summary>
    /// Non-modal editor for node metadata and parameters. Controls edit an isolated
    /// draft; only Apply or OK writes the draft back to the source node.
    /// </summary>
    public sealed class NodeParameterEditorWindow : Window
    {
        private readonly NodeEditSession _session;
        private readonly DataGrid _parametersGrid;
        private readonly Func<Window> _specializedEditorFactory;
        private readonly Action<FlowNodeViewModel> _applied;
        private readonly NodeParameterEditorResolver _editorResolver;
        private readonly NodeDraftParameterChangedHandler _draftParameterChanged;
        private readonly IReadOnlyList<NodeParameterEditorAction> _quickActions;
        private readonly HashSet<NodeParameterViewModel> _editorParameters = new HashSet<NodeParameterViewModel>();
        private FlowNodeViewModel _editorDraft;
        private Window _specializedEditor;
        private TextBlock _status;
        private bool _closeAfterSuccessfulApply;
        private bool _handlingDraftParameterChange;

        public NodeParameterEditorWindow(
            FlowNodeViewModel node,
            INodeEditValidator validator = null,
            Func<Window> specializedEditorFactory = null,
            Action<FlowNodeViewModel> applied = null,
            NodeParameterEditorResolver editorResolver = null,
            IEnumerable<NodeParameterEditorAction> quickActions = null,
            NodeDraftParameterChangedHandler draftParameterChanged = null)
        {
            if (node == null) throw new ArgumentNullException("node");
            _specializedEditorFactory = SupportsSpecializedEditor(node.NodeType)
                ? specializedEditorFactory
                : null;
            _applied = applied;
            _editorResolver = editorResolver;
            _draftParameterChanged = draftParameterChanged;
            _quickActions = (quickActions ?? Enumerable.Empty<NodeParameterEditorAction>()).Where(x => x != null).ToArray();
            _session = new NodeEditSession(node, validator);
            _session.PropertyChanged += Session_PropertyChanged;
            AttachEditorMetadata();

            Width = 860;
            Height = 700;
            MinWidth = 680;
            MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249));
            DataContext = _session;

            var root = new Grid { Margin = new Thickness(14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var heading = BuildHeading();
            Grid.SetRow(heading, 0);
            root.Children.Add(heading);

            var common = BuildCommonProperties();
            Grid.SetRow(common, 1);
            root.Children.Add(common);

            var parameterPanel = new DockPanel { Margin = new Thickness(0, 12, 0, 10) };
            var parameterToolbar = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 6) };
            var parameterButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var add = CreateButton("新增参数", false);
            var remove = CreateButton("删除选中", false);
            if (_quickActions.Count > 0)
            {
                var actionsButton = CreateButton("节点操作 ▼", false);
                var actionsMenu = new ContextMenu();
                foreach (var action in _quickActions)
                {
                    var item = new MenuItem { Header = action.Text, Tag = action };
                    item.Click += QuickAction_Click;
                    actionsMenu.Items.Add(item);
                }
                actionsButton.ContextMenu = actionsMenu;
                actionsButton.Click += delegate
                {
                    actionsMenu.PlacementTarget = actionsButton;
                    actionsMenu.IsOpen = true;
                };
                parameterButtons.Children.Add(actionsButton);
            }
            if (_specializedEditorFactory != null)
            {
                var specialized = CreateButton(SpecializedEditorButtonText(node.NodeType), true);
                specialized.Click += OpenSpecializedEditor_Click;
                parameterButtons.Children.Add(specialized);
            }
            add.Click += AddParameter_Click;
            remove.Click += RemoveParameter_Click;
            parameterButtons.Children.Add(add);
            parameterButtons.Children.Add(remove);
            DockPanel.SetDock(parameterButtons, Dock.Right);
            parameterToolbar.Children.Add(parameterButtons);
            parameterToolbar.Children.Add(new TextBlock
            {
                Text = "节点参数",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(parameterToolbar, Dock.Top);
            parameterPanel.Children.Add(parameterToolbar);

            _parametersGrid = BuildParameterGrid();
            parameterPanel.Children.Add(_parametersGrid);
            Grid.SetRow(parameterPanel, 2);
            root.Children.Add(parameterPanel);

            var footer = BuildFooter();
            Grid.SetRow(footer, 3);
            root.Children.Add(footer);

            Content = root;
            Closing += Window_Closing;
            Closed += Window_Closed;
            UpdateWindowState();
        }

        public NodeEditSession EditSession { get { return _session; } }
        public FlowNodeViewModel SourceNode { get { return _session.SourceNode; } }
        public string NodeId { get { return _session.NodeId; } }
        public bool HasSpecializedEditorAction { get { return _specializedEditorFactory != null; } }
        public IReadOnlyList<string> QuickActionIds { get { return _quickActions.Select(x => x.Id).ToArray(); } }

        public bool MergeExternalParameter(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key) || _session.DraftNode == null) return false;
            _session.DraftNode.SetParameter(key, value ?? string.Empty);
            _status.Text = "外部操作已更新参数：" + key + "；请点击应用或确定保存。";
            _status.Foreground = new SolidColorBrush(Color.FromRgb(3, 105, 161));
            return true;
        }

        internal static bool SupportsSpecializedEditor(string nodeType)
        {
            return string.Equals(nodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(nodeType, "VisionProToolBlockNode", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(nodeType, "VisionMasterProcedureNode", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(nodeType, "CSharpScriptNode", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(nodeType, "CommunicationWriteNode", StringComparison.OrdinalIgnoreCase);
        }

        private FrameworkElement BuildHeading()
        {
            var panel = new StackPanel { Margin = new Thickness(2, 0, 2, 12) };
            panel.Children.Add(new TextBlock
            {
                Text = "节点参数调试",
                FontSize = 21,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42))
            });
            var detail = new TextBlock { Foreground = Brushes.SlateGray, Margin = new Thickness(0, 3, 0, 0) };
            detail.SetBinding(TextBlock.TextProperty, new Binding("DraftNode.NodeId")
            {
                StringFormat = "节点 ID：{0}  ·  参数修改先保存在草稿中，点击应用后才写入流程"
            });
            panel.Children.Add(detail);
            return panel;
        }

        private FrameworkElement BuildCommonProperties()
        {
            var border = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(12)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (var i = 0; i < 4; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddLabel(grid, 0, 0, "节点名称");
            AddBoundTextBox(grid, 0, 1, "DraftNode.NodeName");
            AddLabel(grid, 0, 3, "节点类型");
            var nodeType = new ComboBox
            {
                ItemsSource = NodeCatalog.All,
                DisplayMemberPath = "LocalizedDisplayName",
                SelectedValuePath = "NodeType",
                Margin = new Thickness(0, 3, 0, 7),
                MinHeight = 30
            };
            nodeType.SetBinding(ComboBox.SelectedValueProperty, TwoWay("DraftNode.NodeType"));
            Grid.SetRow(nodeType, 0);
            Grid.SetColumn(nodeType, 4);
            grid.Children.Add(nodeType);

            AddLabel(grid, 1, 0, "类别");
            AddBoundTextBox(grid, 1, 1, "DraftNode.Category");
            AddLabel(grid, 1, 3, "平台");
            AddBoundTextBox(grid, 1, 4, "DraftNode.Platform");
            AddLabel(grid, 2, 0, "超时 (ms)");
            AddBoundTextBox(grid, 2, 1, "DraftNode.TimeoutMs");
            AddLabel(grid, 2, 3, "错误策略");

            var onError = new ComboBox
            {
                ItemsSource = new[] { "StopFlow", "Continue" },
                Margin = new Thickness(0, 3, 0, 7),
                MinHeight = 30
            };
            onError.SetBinding(ComboBox.SelectedItemProperty, TwoWay("DraftNode.OnError"));
            Grid.SetRow(onError, 2);
            Grid.SetColumn(onError, 4);
            grid.Children.Add(onError);

            AddLabel(grid, 3, 0, "运行状态");
            var enabled = new CheckBox
            {
                Content = "启用此节点",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 3)
            };
            enabled.SetBinding(CheckBox.IsCheckedProperty, TwoWay("DraftNode.Enabled"));
            Grid.SetRow(enabled, 3);
            Grid.SetColumn(enabled, 1);
            grid.Children.Add(enabled);
            border.Child = grid;
            return border;
        }

        private DataGrid BuildParameterGrid()
        {
            var grid = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = true,
                CanUserDeleteRows = true,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                BorderThickness = new Thickness(1),
                RowHeight = 36
            };
            grid.SetBinding(ItemsControl.ItemsSourceProperty, new Binding("DraftNode.Parameters"));
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = "参数名",
                Width = new DataGridLength(230),
                Binding = TwoWay("Key")
            });
            var valueTemplate = new DataTemplate(typeof(NodeParameterViewModel));
            valueTemplate.VisualTree = new FrameworkElementFactory(typeof(NodeParameterValueEditor));
            grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = "值",
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                CellTemplate = valueTemplate,
                CellEditingTemplate = valueTemplate
            });
            return grid;
        }

        private FrameworkElement BuildFooter()
        {
            var footer = new DockPanel { Margin = new Thickness(0, 2, 0, 0), LastChildFill = true };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var restore = CreateButton("恢复打开时值", false);
            var apply = CreateButton("应用", true);
            var ok = CreateButton("确定", true);
            var cancel = CreateButton("取消", false);
            restore.Click += Restore_Click;
            apply.Click += Apply_Click;
            ok.Click += Ok_Click;
            cancel.Click += delegate { Close(); };
            buttons.Children.Add(restore);
            buttons.Children.Add(apply);
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            DockPanel.SetDock(buttons, Dock.Right);
            footer.Children.Add(buttons);

            _status = new TextBlock
            {
                Foreground = Brushes.SlateGray,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 0, 15, 0)
            };
            footer.Children.Add(_status);
            return footer;
        }

        private void AddParameter_Click(object sender, RoutedEventArgs e)
        {
            var parameter = new NodeParameterViewModel(_session.DraftNode.NodeType, string.Empty, string.Empty);
            _session.DraftNode.Parameters.Add(parameter);
            _parametersGrid.SelectedItem = parameter;
            _parametersGrid.ScrollIntoView(parameter);
            _parametersGrid.BeginEdit();
        }

        private void RemoveParameter_Click(object sender, RoutedEventArgs e)
        {
            var parameter = _parametersGrid.SelectedItem as NodeParameterViewModel;
            if (parameter != null) _session.DraftNode.Parameters.Remove(parameter);
        }

        private void QuickAction_Click(object sender, RoutedEventArgs e)
        {
            var action = (sender as MenuItem) == null ? null : (sender as MenuItem).Tag as NodeParameterEditorAction;
            if (action == null) return;
            if (action.ApplyBeforeExecute && !ApplyDraft(false)) return;
            try
            {
                action.Execute(_session.SourceNode);
                _status.Text = "已执行：" + action.Text;
                _status.Foreground = new SolidColorBrush(Color.FromRgb(21, 128, 61));
            }
            catch (Exception ex)
            {
                _status.Text = ex.GetBaseException().Message;
                _status.Foreground = Brushes.Firebrick;
                MessageBox.Show(this, _status.Text, "节点操作失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OpenSpecializedEditor_Click(object sender, RoutedEventArgs e)
        {
            if (_specializedEditor != null)
            {
                if (_specializedEditor.WindowState == WindowState.Minimized)
                    _specializedEditor.WindowState = WindowState.Normal;
                _specializedEditor.Activate();
                _specializedEditor.Focus();
                return;
            }

            // Platform/script editors must always receive the latest validated node configuration.
            if (_session.IsDirty && !ApplyDraft(false)) return;
            try
            {
                var window = _specializedEditorFactory();
                if (window == null)
                {
                    _status.Text = "专用调试器不可用，请先检查节点中的程序文件路径和平台 SDK 状态。";
                    _status.Foreground = Brushes.Firebrick;
                    return;
                }
                if (window.Owner == null) window.Owner = this;
                _specializedEditor = window;
                window.Closed += SpecializedEditor_Closed;
                if (window is CommunicationNodeEditorWindow)
                {
                    // This editor reuses the active flow's strongly typed collections. Keeping it
                    // modal prevents another node/flow selection from redirecting those bindings.
                    window.ShowDialog();
                    return;
                }
                window.Show();
                window.Activate();
            }
            catch (Exception ex)
            {
                _status.Text = ex.GetBaseException().Message;
                _status.Foreground = Brushes.Firebrick;
                MessageBox.Show(this, _status.Text, "打开专用调试器失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void SpecializedEditor_Closed(object sender, EventArgs e)
        {
            if (_specializedEditor != null)
                _specializedEditor.Closed -= SpecializedEditor_Closed;
            _specializedEditor = null;
            if (!_session.IsDirty) _session.ReloadFromSource();
        }

        private void Restore_Click(object sender, RoutedEventArgs e)
        {
            if (_session.IsDirty && MessageBox.Show(this,
                "将当前草稿恢复为打开窗口时的值，是否继续？", "恢复节点参数",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            _session.RestoreOpeningDraft();
            _status.Text = "已恢复打开窗口时的值；点击应用后才会写入流程。";
        }

        private void Apply_Click(object sender, RoutedEventArgs e) { ApplyDraft(false); }
        private void Ok_Click(object sender, RoutedEventArgs e) { ApplyDraft(true); }

        private bool ApplyDraft(bool closeAfterApply)
        {
            _parametersGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            _parametersGrid.CommitEdit(DataGridEditingUnit.Row, true);
            string error;
            if (!_session.Apply(out error))
            {
                _status.Text = error;
                _status.Foreground = Brushes.Firebrick;
                MessageBox.Show(this, error, "节点参数校验失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            _status.Text = "参数已应用到流程节点。";
            _status.Foreground = new SolidColorBrush(Color.FromRgb(21, 128, 61));
            if (_applied != null) _applied(_session.SourceNode);
            if (closeAfterApply)
            {
                _closeAfterSuccessfulApply = true;
                Close();
            }
            return true;
        }

        private void Session_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "DraftNode") AttachEditorMetadata();
            if (e.PropertyName == "IsDirty" || e.PropertyName == "DraftNode") UpdateWindowState();
        }

        private void AttachEditorMetadata()
        {
            DetachEditorMetadata();
            _editorDraft = _session.DraftNode;
            if (_editorDraft == null) return;
            _editorDraft.PropertyChanged += EditorDraft_PropertyChanged;
            _editorDraft.Parameters.CollectionChanged += EditorParameters_CollectionChanged;
            foreach (var parameter in _editorDraft.Parameters) AttachEditorParameter(parameter);
        }

        private void DetachEditorMetadata()
        {
            if (_editorDraft != null)
            {
                _editorDraft.PropertyChanged -= EditorDraft_PropertyChanged;
                _editorDraft.Parameters.CollectionChanged -= EditorParameters_CollectionChanged;
            }
            foreach (var parameter in _editorParameters.ToArray())
                parameter.PropertyChanged -= EditorParameter_PropertyChanged;
            _editorParameters.Clear();
            _editorDraft = null;
        }

        private void EditorDraft_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != "NodeType") return;
            foreach (var parameter in _editorParameters.ToArray()) ApplyEditorMetadata(parameter);
        }

        private void EditorParameters_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (var parameter in e.OldItems.OfType<NodeParameterViewModel>())
                {
                    parameter.PropertyChanged -= EditorParameter_PropertyChanged;
                    _editorParameters.Remove(parameter);
                }
            }
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                foreach (var parameter in _editorParameters.ToArray())
                    parameter.PropertyChanged -= EditorParameter_PropertyChanged;
                _editorParameters.Clear();
                foreach (var parameter in _editorDraft.Parameters) AttachEditorParameter(parameter);
            }
            else if (e.NewItems != null)
            {
                foreach (var parameter in e.NewItems.OfType<NodeParameterViewModel>()) AttachEditorParameter(parameter);
            }
        }

        private void AttachEditorParameter(NodeParameterViewModel parameter)
        {
            if (parameter == null || !_editorParameters.Add(parameter)) return;
            parameter.PropertyChanged += EditorParameter_PropertyChanged;
            ApplyEditorMetadata(parameter);
        }

        private void EditorParameter_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            var parameter = sender as NodeParameterViewModel;
            if (e.PropertyName == "Key") ApplyEditorMetadata(parameter);
            if (e.PropertyName != "Value" || parameter == null || _draftParameterChanged == null || _editorDraft == null || _handlingDraftParameterChange) return;
            try
            {
                _handlingDraftParameterChange = true;
                var synchronized = _draftParameterChanged(_editorDraft, parameter.Key, parameter.Value);
                if (synchronized && _status != null && string.Equals(_editorDraft.NodeType, "CameraGrabNode", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(parameter.Key, "CameraName", StringComparison.OrdinalIgnoreCase))
                {
                    _status.Text = "已从工站相机“" + parameter.Value + "”加载 UserSet、曝光、增益、触发和像素格式等参数；请点击应用或确定保存。";
                    _status.Foreground = new SolidColorBrush(Color.FromRgb(3, 105, 161));
                }
            }
            finally { _handlingDraftParameterChange = false; }
        }

        private void ApplyEditorMetadata(NodeParameterViewModel parameter)
        {
            if (parameter == null) return;
            var definition = _editorResolver == null || _editorDraft == null
                ? null
                : _editorResolver(_editorDraft, parameter.Key);
            parameter.SetEditorDefinitionOverride(definition);
        }

        private void UpdateWindowState()
        {
            Title = (_session.IsDirty ? "* " : string.Empty) + "节点参数调试 - " +
                (_session.DraftNode.NodeName ?? _session.NodeId);
            if (_status == null) return;
            _status.Foreground = Brushes.SlateGray;
            _status.Text = _session.IsDirty ? "草稿中有尚未应用的修改。" : "当前草稿与已应用参数一致。";
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (_closeAfterSuccessfulApply || !_session.IsDirty) return;
            if (MessageBox.Show(this,
                "当前草稿还有尚未应用的修改。关闭窗口将放弃这些修改，是否继续？",
                "放弃未应用修改", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                MessageBoxResult.No) != MessageBoxResult.Yes) e.Cancel = true;
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            DetachEditorMetadata();
            _session.PropertyChanged -= Session_PropertyChanged;
            _session.Dispose();
        }

        private static void AddLabel(Grid grid, int row, int column, string text)
        {
            var label = new TextBlock
            {
                Text = text,
                Foreground = Brushes.SlateGray,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 4)
            };
            Grid.SetRow(label, row);
            Grid.SetColumn(label, column);
            grid.Children.Add(label);
        }

        private static void AddBoundTextBox(Grid grid, int row, int column, string path)
        {
            var textBox = new TextBox { Margin = new Thickness(0, 3, 0, 7), MinHeight = 30 };
            textBox.SetBinding(TextBox.TextProperty, TwoWay(path));
            Grid.SetRow(textBox, row);
            Grid.SetColumn(textBox, column);
            grid.Children.Add(textBox);
        }

        private static Binding TwoWay(string path)
        {
            return new Binding(path)
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
                ValidatesOnExceptions = true,
                NotifyOnValidationError = true
            };
        }

        private static Button CreateButton(string text, bool primary)
        {
            return new Button
            {
                Content = text,
                MinWidth = 88,
                MinHeight = 32,
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(6, 0, 0, 0),
                FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal
            };
        }

        private static string SpecializedEditorButtonText(string nodeType)
        {
            if (string.Equals(nodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase))
                return "应用并打开 HDVP 调试";
            if (string.Equals(nodeType, "VisionProToolBlockNode", StringComparison.OrdinalIgnoreCase))
                return "应用并打开 VisionPro 调试";
            if (string.Equals(nodeType, "VisionMasterProcedureNode", StringComparison.OrdinalIgnoreCase))
                return "应用并打开 VisionMaster 调试";
            if (string.Equals(nodeType, "CSharpScriptNode", StringComparison.OrdinalIgnoreCase))
                return "应用并打开脚本编辑器";
            if (string.Equals(nodeType, "CommunicationWriteNode", StringComparison.OrdinalIgnoreCase))
                return "应用并打开通讯高级配置";
            return "应用并打开专用调试器";
        }
    }

    /// <summary>Chooses a compact editor for text, enum and Boolean node parameters.</summary>
    internal sealed class NodeParameterValueEditor : ContentControl
    {
        private NodeParameterViewModel _parameter;

        public NodeParameterValueEditor()
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            VerticalContentAlignment = VerticalAlignment.Center;
            DataContextChanged += Editor_DataContextChanged;
            Loaded += delegate
            {
                if (_parameter == null) return;
                _parameter.PropertyChanged -= Parameter_PropertyChanged;
                _parameter.PropertyChanged += Parameter_PropertyChanged;
            };
            Unloaded += delegate { if (_parameter != null) _parameter.PropertyChanged -= Parameter_PropertyChanged; };
        }

        private void Editor_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_parameter != null) _parameter.PropertyChanged -= Parameter_PropertyChanged;
            _parameter = e.NewValue as NodeParameterViewModel;
            if (_parameter != null) _parameter.PropertyChanged += Parameter_PropertyChanged;
            RebuildEditor();
        }

        private void Parameter_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "EditorKind" || e.PropertyName == "EnumOptions" ||
                e.PropertyName == "AllowCustomEnumValue") RebuildEditor();
        }

        private void RebuildEditor()
        {
            if (_parameter == null) { Content = null; return; }
            FrameworkElement editor;
            if (_parameter.EditorKind == NodeParameterEditorKind.Text && _parameter.IsPasswordParameter)
            {
                var passwordBox = new PasswordBox { Margin = new Thickness(2), MinHeight = 28, Password = _parameter.Value ?? string.Empty };
                passwordBox.PasswordChanged += delegate
                {
                    if (_parameter != null && !string.Equals(_parameter.Value, passwordBox.Password, StringComparison.Ordinal))
                        _parameter.Value = passwordBox.Password;
                };
                editor = passwordBox;
            }
            else if (_parameter.EditorKind == NodeParameterEditorKind.Boolean)
            {
                var checkBox = new CheckBox
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                checkBox.SetBinding(CheckBox.IsCheckedProperty, new Binding("BooleanValue")
                {
                    Mode = BindingMode.TwoWay,
                    UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
                });
                editor = checkBox;
            }
            else if (_parameter.EditorKind == NodeParameterEditorKind.Enum)
            {
                var comboBox = new ComboBox
                {
                    IsTextSearchEnabled = true,
                    IsEditable = _parameter.AllowCustomEnumValue,
                    Margin = new Thickness(2),
                    MinHeight = 28
                };
                comboBox.SetBinding(ItemsControl.ItemsSourceProperty, new Binding("EnumOptions"));
                comboBox.SetBinding(ComboBox.TextProperty, new Binding("Value")
                {
                    Mode = BindingMode.TwoWay,
                    UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
                });
                editor = comboBox;
            }
            else
            {
                var textBox = new TextBox { Margin = new Thickness(2), MinHeight = 28 };
                textBox.SetBinding(TextBox.TextProperty, new Binding("DisplayValue")
                {
                    Mode = BindingMode.TwoWay,
                    UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
                });
                if (_parameter.SupportsPathBrowse)
                {
                    var panel = new Grid();
                    panel.ColumnDefinitions.Add(new ColumnDefinition());
                    panel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    panel.Children.Add(textBox);
                    var browse = new Button
                    {
                        Content = _parameter.IsFolderPathParameter ? "选择文件夹" : "浏览",
                        MinWidth = _parameter.IsFolderPathParameter ? 88 : 58,
                        MinHeight = 28,
                        Padding = new Thickness(8, 2, 8, 2),
                        Margin = new Thickness(4, 2, 2, 2)
                    };
                    browse.Click += BrowsePath_Click;
                    Grid.SetColumn(browse, 1);
                    panel.Children.Add(browse);
                    editor = panel;
                }
                else editor = textBox;
            }
            editor.DataContext = _parameter;
            Content = editor;
        }

        private void BrowsePath_Click(object sender, RoutedEventArgs e)
        {
            if (_parameter == null || !_parameter.SupportsPathBrowse) return;
            if (_parameter.IsFolderPathParameter)
            {
                using (var dialog = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = "选择 " + (_parameter.Key ?? "目录"),
                    ShowNewFolderButton = true
                })
                {
                    if (Directory.Exists(_parameter.Value)) dialog.SelectedPath = _parameter.Value;
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        _parameter.Value = dialog.SelectedPath;
                }
                return;
            }

            var fileDialog = new OpenFileDialog
            {
                CheckFileExists = true,
                Multiselect = false,
                Filter = FileFilter(_parameter.Key)
            };
            try
            {
                if (File.Exists(_parameter.Value))
                {
                    fileDialog.InitialDirectory = Path.GetDirectoryName(_parameter.Value);
                    fileDialog.FileName = Path.GetFileName(_parameter.Value);
                }
            }
            catch { }
            if (fileDialog.ShowDialog() == true) _parameter.Value = fileDialog.FileName;
        }

        private static string FileFilter(string key)
        {
            if (string.Equals(key, "ModelPath", StringComparison.OrdinalIgnoreCase))
                return "ONNX 模型 (*.onnx)|*.onnx|所有文件 (*.*)|*.*";
            if (string.Equals(key, "SolutionPath", StringComparison.OrdinalIgnoreCase))
                return "VisionMaster Solution (*.sol)|*.sol|所有文件 (*.*)|*.*";
            if (string.Equals(key, "ToolBlockPath", StringComparison.OrdinalIgnoreCase))
                return "VisionPro ToolBlock (*.vpp)|*.vpp|所有文件 (*.*)|*.*";
            if (string.Equals(key, "ProcedurePath", StringComparison.OrdinalIgnoreCase))
                return "HALCON Procedure (*.hdvp;*.hdev)|*.hdvp;*.hdev|所有文件 (*.*)|*.*";
            if (string.Equals(key, "ScriptFile", StringComparison.OrdinalIgnoreCase))
                return "C# 脚本 (*.cs)|*.cs|所有文件 (*.*)|*.*";
            if ((key ?? string.Empty).IndexOf("Image", StringComparison.OrdinalIgnoreCase) >= 0)
                return "图像文件|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff|所有文件 (*.*)|*.*";
            return "所有文件 (*.*)|*.*";
        }
    }
}
