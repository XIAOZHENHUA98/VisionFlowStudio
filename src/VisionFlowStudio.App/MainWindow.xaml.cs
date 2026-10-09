using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Threading;
using VisionFlowStudio.Licensing;
using VisionFlowStudio.Core;
using WinForms = System.Windows.Forms;

namespace VisionFlowStudio.App
{
    public partial class MainWindow : Window
    {
        private const uint HhDisplayTopic = 0x0000;
        private const uint HhDisplayToc = 0x0001;

        [DllImport("hhctrl.ocx", CharSet = CharSet.Unicode, EntryPoint = "HtmlHelpW")]
        private static extern IntPtr HtmlHelp(IntPtr caller, string file, uint command, IntPtr data);

        private readonly MainViewModel _viewModel;
        private readonly DispatcherTimer _autoSaveTimer;
        private string _projectPassword = string.Empty;
        private bool _autoSaveInProgress;
        private RuntimeDashboardWindow _runtimeDashboardWindow;
        private RuntimeDashboardDesignerWindow _runtimeDesignerWindow;
        private readonly NodeEditorWindowManager _nodeEditorWindows = new NodeEditorWindowManager();
        private bool _exitConfirmed;

        public MainWindow(MainViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            _viewModel.ConfigureProjectSwitching(delegate { return _projectPassword; });
            _viewModel.DeleteNodeConfirmation = ConfirmDeleteNode;
            RegisterKeyboardShortcuts();
            Closing += MainWindow_Closing;
            _autoSaveTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
            {
                Interval = TimeSpan.FromMinutes(5)
            };
            _autoSaveTimer.Tick += AutoSaveTimer_Tick;
            Loaded += delegate { ApplyAutoSaveSettings(ApplicationSettingsStore.Load()); };
            Closed += delegate { _autoSaveTimer.Stop(); _viewModel.DeleteNodeConfirmation = null; _viewModel.ShutdownUiServices(); };
        }

        private void RegisterKeyboardShortcuts()
        {
            AddKeyboardShortcut(Key.N, ModifierKeys.Control, NewProject_Click);
            AddKeyboardShortcut(Key.O, ModifierKeys.Control, OpenProject_Click);
            AddKeyboardShortcut(Key.S, ModifierKeys.Control, SaveProject_Click);
            AddKeyboardShortcut(Key.N, ModifierKeys.Control | ModifierKeys.Shift, NewFlow_Click);
            AddKeyboardShortcut(Key.O, ModifierKeys.Control | ModifierKeys.Shift, OpenFlow_Click);
            AddKeyboardShortcut(Key.S, ModifierKeys.Control | ModifierKeys.Shift, SaveFlow_Click);
            InputBindings.Add(new KeyBinding(_viewModel.UndoDeleteNodeCommand, new KeyGesture(Key.Z, ModifierKeys.Control)));
            AddKeyboardShortcut(Key.F5, ModifierKeys.None, OpenRuntimeDashboard_Click);
            AddKeyboardShortcut(Key.F1, ModifierKeys.None, HelpContents_Click);
        }

        private void AddKeyboardShortcut(Key key, ModifierKeys modifiers, RoutedEventHandler handler)
        {
            var command = new RelayCommand(delegate { handler(this, new RoutedEventArgs()); });
            InputBindings.Add(new KeyBinding(command, new KeyGesture(key, modifiers)));
        }

        internal void SetProjectPassword(string password) { _projectPassword = password ?? string.Empty; }

        internal void ApplyAutomaticProjectLoadActions(ApplicationSettings settings)
        {
            if (settings == null) return;

            if (settings.AutoStartCommunicationTriggerAfterProjectLoad &&
                !_viewModel.IsCommunicationTriggerRunning &&
                _viewModel.RunCommunicationTriggerCommand.CanExecute(null))
            {
                _viewModel.ReportApplicationLog("INFO", "自动加载方案完成，正在启动通讯触发。");
                _viewModel.RunCommunicationTriggerCommand.Execute(null);
            }

            if (settings.AutoEnterProductionAfterProjectLoad)
            {
                _viewModel.ReportApplicationLog("INFO", "自动加载方案完成，正在进入生产运行界面。");
                OpenRuntimeDashboard(settings);
            }
        }

        private void BrowseSolution_Click(object sender, RoutedEventArgs e)
        {
            BrowseVisionProgramFile("VisionMaster Solution (*.sol)|*.sol|所有文件 (*.*)|*.*", x => _viewModel.SolutionPath = x);
        }

        private void BrowseImage_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "图像文件|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff|所有文件 (*.*)|*.*",
                CheckFileExists = true
            };
            if (dialog.ShowDialog(this) == true)
            {
                _viewModel.VisualImageInputMode = "SingleFile";
                _viewModel.ImagePath = dialog.FileName;
            }
        }

        private void BrowseVisualFolder_Click(object sender, RoutedEventArgs e)
        {
            var node = _viewModel.SelectedNode;
            if (node == null) return;
            using (var dialog = new WinForms.FolderBrowserDialog { Description = LocalizationService.T("选择需要依次处理的图像文件夹"), ShowNewFolderButton = false })
            {
                if (Directory.Exists(_viewModel.VisualImageFolder)) dialog.SelectedPath = _viewModel.VisualImageFolder;
                if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;
                _viewModel.VisualImageInputMode = "FolderSequence";
                _viewModel.VisualImageFolder = dialog.SelectedPath;
                _viewModel.ResetVisualFolderSequence(node);
            }
        }

        private void ResetVisualFolderSequence_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.ResetVisualFolderSequence(_viewModel.SelectedNode);
        }

        private void SolutionPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            _viewModel.SolutionPassword = SolutionPasswordBox.Password;
        }

        private void NewProject_Click(object sender, RoutedEventArgs e)
        {
            var confirm = MessageBox.Show(this, "确定要新建项目吗？当前未保存的修改将不会保留。", "新建项目", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;
            _viewModel.NewProject();
            _projectPassword = string.Empty;
        }

        private void NewFlow_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.NewStationRecipeFlow();
        }

        private void OpenFlow_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "视觉流程 (*.flow.json)|*.flow.json|JSON (*.json)|*.json",
                CheckFileExists = true
            };
            if (dialog.ShowDialog(this) != true)
                return;
            try { _viewModel.LoadFlow(dialog.FileName); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "打开流程失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void SaveFlow_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_viewModel.CurrentFlowPath))
                SaveAsFlow_Click(sender, e);
            else
                SaveTo(_viewModel.CurrentFlowPath);
        }

        private void SaveAsFlow_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "视觉流程 (*.flow.json)|*.flow.json",
                FileName = _viewModel.FlowName + ".flow.json"
            };
            if (dialog.ShowDialog(this) == true)
                SaveTo(dialog.FileName);
        }

        private void SaveTo(string path)
        {
            try { _viewModel.SaveFlow(path); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存流程失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void AddVisionMasterNode_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.AddVisionMasterNode();
        }

        private void OpenNodePicker_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new NodePickerWindow { Owner = this };
            if (dialog.ShowDialog() == true && dialog.SelectedDefinition != null)
                _viewModel.AddNode(dialog.SelectedDefinition.NodeType);
        }

        private void AddNodeMenuButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button == null || button.ContextMenu == null) return;
            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            button.ContextMenu.IsOpen = true;
        }

        private void AddVisionProNode_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.AddVisionProNode();
        }

        private void AddHalconNode_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.AddHalconNode();
        }

        private void AddYoloNode_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.AddNode("YoloDetectionNode");
        }

        private void AddYoloTaskNode_Click(object sender, RoutedEventArgs e)
        {
            var item = sender as MenuItem;
            var nodeType = item == null ? string.Empty : Convert.ToString(item.Tag);
            if (!MainViewModel.IsYoloNodeType(nodeType)) return;
            _viewModel.AddNode(nodeType);
        }

        private void AddScriptNode_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.AddNode("CSharpScriptNode");
        }

        private void OpenScriptEditor_Click(object sender, RoutedEventArgs e)
        {
            var node = _viewModel.SelectedNode;
            if (node == null || node.NodeType != "CSharpScriptNode")
            {
                MessageBox.Show(this, "请先选择一个 C# 高级脚本节点。", "脚本编辑器", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            OpenSelectedNodeEditor();
        }

        private void OpenSelectedNodeEditor_Click(object sender, RoutedEventArgs e)
        {
            OpenSelectedNodeEditor();
        }

        private void FlowGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || FindVisualParent<CheckBox>(e.OriginalSource as DependencyObject) != null) return;
            var row = FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject);
            var node = row == null ? null : row.Item as FlowNodeViewModel;
            if (node == null) return;
            _viewModel.SelectedNode = node;
            OpenSelectedNodeEditor();
            e.Handled = true;
        }

        private void OpenSelectedNodeEditor()
        {
            var node = _viewModel.SelectedNode;
            if (node == null)
            {
                MessageBox.Show(this, "请先选择一个流程节点。", "节点参数调试", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try
            {
                _viewModel.PrepareNodeEditor(node);
                _nodeEditorWindows.OpenOrActivate(node, this, CreateSpecializedNodeEditor, null,
                    _viewModel.PrepareNodeEditor, _viewModel.ResolveNodeParameterEditor, CreateNodeEditorActions(node),
                    _viewModel.SyncCameraDraftFromSelection);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.GetBaseException().Message, "打开节点参数调试失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private NodeParameterEditorAction[] CreateNodeEditorActions(FlowNodeViewModel node)
        {
            var actions = new List<NodeParameterEditorAction>
            {
                new NodeParameterEditorAction("run-node", "应用并运行此节点", delegate(FlowNodeViewModel target)
                {
                    ExecuteNodeCommand(target, _viewModel.RunSelectedCommand);
                })
            };
            var isClassicVisual = node != null && (string.Equals(node.NodeType, "VisionMasterProcedureNode", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(node.NodeType, "VisionProToolBlockNode", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(node.NodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase));
            if (isClassicVisual || (node != null && MainViewModel.IsYoloNodeType(node.NodeType)))
            {
                actions.Add(new NodeParameterEditorAction("reset-image-sequence", "重置文件夹图像序列", delegate(FlowNodeViewModel target)
                {
                    _viewModel.PrepareNodeEditor(target);
                    if (MainViewModel.IsYoloNodeType(target.NodeType)) _viewModel.ResetYoloFolderSequence(target);
                    else _viewModel.ResetVisualFolderSequence(target);
                }));
            }
            if (node != null && MainViewModel.IsYoloNodeType(node.NodeType))
            {
                actions.Add(new NodeParameterEditorAction("open-yolo-annotation", "打开数据集标注", delegate(FlowNodeViewModel target)
                {
                    _viewModel.PrepareNodeEditor(target);
                    OpenAnnotationTool(target);
                }));
                actions.Add(new NodeParameterEditorAction("open-yolo-training", "打开模型训练中心", delegate(FlowNodeViewModel target)
                {
                    _viewModel.PrepareNodeEditor(target);
                    OpenTrainingCenter(target);
                }));
            }
            if (node != null && string.Equals(node.NodeType, "VisionMasterProcedureNode", StringComparison.OrdinalIgnoreCase))
            {
                actions.Add(new NodeParameterEditorAction("load-vm-solution", "加载 VisionMaster Solution", delegate(FlowNodeViewModel target)
                {
                    ExecuteNodeCommand(target, _viewModel.LoadSolutionCommand);
                }));
                actions.Add(new NodeParameterEditorAction("close-vm-solution", "关闭 VisionMaster Solution", delegate(FlowNodeViewModel target)
                {
                    ExecuteNodeCommand(target, _viewModel.CloseSolutionCommand);
                }));
            }
            return actions.ToArray();
        }

        private void ExecuteNodeCommand(FlowNodeViewModel node, ICommand command)
        {
            _viewModel.PrepareNodeEditor(node);
            if (command != null && command.CanExecute(null)) command.Execute(null);
        }

        private Window CreateSpecializedNodeEditor(FlowNodeViewModel node, Window owner)
        {
            if (node == null) return null;
            _viewModel.PrepareNodeEditor(node);
            if (string.Equals(node.NodeType, "CommunicationWriteNode", StringComparison.OrdinalIgnoreCase))
                return new CommunicationNodeEditorWindow(_viewModel, node);
            if (string.Equals(node.NodeType, "CSharpScriptNode", StringComparison.OrdinalIgnoreCase))
                return new ScriptEditorWindow(_viewModel, node);
            if (string.Equals(node.NodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase))
            {
                var procedurePath = _viewModel.ResolveVisionProgramPath(node.Get("ProcedurePath", _viewModel.HalconProcedurePath));
                return string.IsNullOrWhiteSpace(procedurePath) || !File.Exists(procedurePath)
                    ? null
                    : new HalconScriptDebugWindow(_viewModel, node, procedurePath);
            }
            if (string.Equals(node.NodeType, "VisionProToolBlockNode", StringComparison.OrdinalIgnoreCase))
            {
                var toolBlockPath = _viewModel.ResolveVisionProgramPath(node.Get("ToolBlockPath", _viewModel.VisionProToolBlockPath));
                if (string.IsNullOrWhiteSpace(toolBlockPath) || !File.Exists(toolBlockPath)) return null;
                Window window;
                string error;
                if (OptionalVisionPlatformLoader.TryCreateVisionProDebug(owner, _viewModel.VisionProAdapter,
                    toolBlockPath, _viewModel.ResolveDebugImagePath(node), node.Get("ImageInputName", _viewModel.VisionProImageInputName),
                    out window, out error)) return window;
                MessageBox.Show(owner ?? this, error + Environment.NewLine + "请在节点参数窗口检查 ToolBlock 路径和平台状态。", "VisionPro 专用调试器不可用", MessageBoxButton.OK, MessageBoxImage.Warning);
                return null;
            }
            if (string.Equals(node.NodeType, "VisionMasterProcedureNode", StringComparison.OrdinalIgnoreCase))
            {
                var solutionPath = _viewModel.ResolveVisionProgramPath(node.Get("SolutionPath", _viewModel.SolutionPath));
                if (string.IsNullOrWhiteSpace(solutionPath) || !File.Exists(solutionPath)) return null;
                try { _viewModel.LoadVisionMasterForDebug(); }
                catch (Exception ex)
                {
                    MessageBox.Show(owner ?? this, ex.GetBaseException().Message + Environment.NewLine + "请在节点参数窗口检查 Solution 路径和平台状态。", "VisionMaster 专用调试器不可用", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
                var config = new VisionMasterRunConfig
                {
                    SolutionPath = solutionPath,
                    SolutionPassword = node.Get("SolutionPassword", _viewModel.SolutionPassword),
                    ProcedureName = node.Get("ProcedureName", _viewModel.SelectedProcedure),
                    ImagePath = _viewModel.ResolveDebugImagePath(node),
                    ImageInputName = node.Get("ImageInputName", _viewModel.ImageInputName),
                    OkOutputName = node.Get("OkOutputName", _viewModel.OkOutputName)
                };
                Window window;
                string error;
                if (!OptionalVisionPlatformLoader.TryCreateVisionMasterDebug(owner, _viewModel.VisionMasterAdapter, config, out window, out error))
                {
                    MessageBox.Show(owner ?? this, error + Environment.NewLine + "请在节点参数窗口检查 Solution 路径和平台状态。", "VisionMaster 专用调试器不可用", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return null;
                }
                window.Closed += delegate { _viewModel.ReloadVisionMasterOutputChoices(node); };
                return window;
            }
            return null;
        }

        private void AddCommunicationNode_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.AddNode("CommunicationWriteNode");
        }

        private void AddCommunicationWrite_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.AddCommunicationWrite();
        }

        private void RemoveCommunicationWrite_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.RemoveSelectedCommunicationWrite();
        }

        private void AddCommunicationTriggerField_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.AddCommunicationTriggerField();
        }

        private void RemoveCommunicationTriggerField_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.RemoveSelectedCommunicationTriggerField();
        }

        private void BrowseVpp_Click(object sender, RoutedEventArgs e)
        {
            BrowseVisionProgramFile("VisionPro ToolBlock (*.vpp)|*.vpp|所有文件 (*.*)|*.*", x => _viewModel.VisionProToolBlockPath = x);
        }

        private void BrowseHalconProcedure_Click(object sender, RoutedEventArgs e)
        {
            BrowseVisionProgramFile("HALCON Procedure (*.hdvp)|*.hdvp|HDevelop Program (*.hdev)|*.hdev|所有文件 (*.*)|*.*", x => _viewModel.HalconProcedurePath = x);
        }

        private void BrowseVisionProgramFile(string filter, Action<string> assign)
        {
            var directory = _viewModel.ActiveVisionProgramDirectory; Directory.CreateDirectory(directory);
            var dialog = new OpenFileDialog { Filter = filter, CheckFileExists = true, InitialDirectory = directory };
            if (dialog.ShowDialog(this) != true) return;
            string storedPath;
            if (!_viewModel.TryStoreVisionProgramPath(dialog.FileName, out storedPath))
            {
                MessageBox.Show(this, "视觉工程及其标定、模型等相关文件必须放在当前型号目录：\n" + directory, "视觉工程目录", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            assign(storedPath);
        }

        private void BrowseYoloModel_Click(object sender, RoutedEventArgs e)
        {
            var node = _viewModel.SelectedNode;
            if (node == null || !MainViewModel.IsYoloNodeType(node.NodeType))
            {
                MessageBox.Show(this, "请先选择一个 YOLO 节点。", "YOLO模型", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var dialog = new OpenFileDialog { Filter = "ONNX模型 (*.onnx)|*.onnx|所有文件 (*.*)|*.*", CheckFileExists = true };
            if (dialog.ShowDialog(this) == true) node.YoloModelPath = dialog.FileName;
        }

        private void BrowseYoloImage_Click(object sender, RoutedEventArgs e)
        {
            var node = _viewModel.SelectedNode;
            if (node == null || !MainViewModel.IsYoloNodeType(node.NodeType)) return;
            var dialog = new OpenFileDialog { Filter = "图像文件|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff|所有文件 (*.*)|*.*", CheckFileExists = true };
            if (dialog.ShowDialog(this) == true)
            {
                node.YoloImageInputMode = "SingleFile";
                node.YoloImagePath = dialog.FileName;
                _viewModel.ShowYoloImagePreview(dialog.FileName);
            }
        }

        private void BrowseYoloFolder_Click(object sender, RoutedEventArgs e)
        {
            var node = _viewModel.SelectedNode;
            if (node == null || !MainViewModel.IsYoloNodeType(node.NodeType)) return;
            using (var dialog = new WinForms.FolderBrowserDialog { Description = "选择需要依次检测的图像文件夹", ShowNewFolderButton = false })
            {
                if (Directory.Exists(node.YoloImageFolder)) dialog.SelectedPath = node.YoloImageFolder;
                if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;
                node.YoloImageInputMode = "FolderSequence";
                node.YoloImageFolder = dialog.SelectedPath;
                _viewModel.ResetYoloFolderSequence(node);
            }
        }

        private void ResetYoloFolderSequence_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.ResetYoloFolderSequence(_viewModel.SelectedNode);
        }

        private void ProjectSettings_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Window
            {
                Title = "项目属性", Owner = this, Width = 430, Height = 300,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize
            };
            var grid = new Grid { Margin = new Thickness(18) };
            for (var i = 0; i < 4; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var project = AddField(grid, 0, "项目名称", _viewModel.ProjectName);
            var recipe = AddField(grid, 1, "产品型号", _viewModel.RecipeName);
            var station = AddField(grid, 2, "工位名称", _viewModel.StationName);
            var flow = AddField(grid, 3, "流程名称", _viewModel.FlowName);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = new Button { Content = "确定", Width = 76, IsDefault = true };
            var cancel = new Button { Content = "取消", Width = 76, IsCancel = true };
            buttons.Children.Add(ok); buttons.Children.Add(cancel); Grid.SetRow(buttons, 5); Grid.SetColumnSpan(buttons, 2); grid.Children.Add(buttons);
            ok.Click += delegate { _viewModel.ProjectName = project.Text; _viewModel.RecipeName = recipe.Text; _viewModel.StationName = station.Text; _viewModel.FlowName = flow.Text; _viewModel.CommitProjectStructure(); dialog.DialogResult = true; };
            dialog.Content = grid; dialog.ShowDialog();
        }

        private static TextBox AddField(Grid grid, int row, string label, string value)
        {
            var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 5, 8, 5) };
            var box = new TextBox { Text = value, Margin = new Thickness(0, 5, 0, 5) };
            Grid.SetRow(text, row); Grid.SetColumn(text, 0); Grid.SetRow(box, row); Grid.SetColumn(box, 1);
            grid.Children.Add(text); grid.Children.Add(box); return box;
        }

        private void VisionMasterStatus_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(this, _viewModel.PlatformMessage + "\n相机 SDK：Basler pylon 6、海康 MVS、大华 MVSDK", "平台状态", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ProjectManagement_Click(object sender, RoutedEventArgs e) { new ProjectManagementWindow(_viewModel) { Owner = this }.ShowDialog(); }
        private void ProjectModeManagement_Click(object sender, RoutedEventArgs e) { new ProjectModeManagerWindow(_viewModel) { Owner = this }.ShowDialog(); }
        private void CameraManager_Click(object sender, RoutedEventArgs e) { OpenCameraManager(null); }
        private void OpenCameraManager(VisionFlowStudio.Core.CameraDefinition camera)
        {
            if (camera != null)
            {
                var station = _viewModel.Stations.FirstOrDefault(x => string.Equals(x.Name, camera.StationName, StringComparison.OrdinalIgnoreCase));
                if (station != null && !string.Equals(_viewModel.StationName, station.Name, StringComparison.OrdinalIgnoreCase)) _viewModel.ActivateStation(station);
            }
            new CameraManagerWindow(_viewModel, camera) { Owner = this }.ShowDialog();
        }
        private void LightControllerManager_Click(object sender, RoutedEventArgs e) { OpenLightControllerManager(null); }
        private void OpenLightControllerManager(VisionFlowStudio.Core.LightControllerDefinition light)
        {
            if (light != null)
            {
                var station = _viewModel.Stations.FirstOrDefault(x => string.Equals(x.Name, light.StationName, StringComparison.OrdinalIgnoreCase));
                if (station != null && !string.Equals(_viewModel.StationName, station.Name, StringComparison.OrdinalIgnoreCase)) _viewModel.ActivateStation(station);
            }
            new LightControllerManagerWindow(_viewModel, light) { Owner = this }.ShowDialog();
        }
        private void CommunicationManager_Click(object sender, RoutedEventArgs e) { new CommunicationManagerWindow(_viewModel) { Owner = this }.ShowDialog(); }
        private void OpenAnnotationTool_Click(object sender, RoutedEventArgs e)
        {
            OpenAnnotationTool(_viewModel.SelectedNode);
        }

        private void OpenAnnotationTool(FlowNodeViewModel node)
        {
            var task = node != null && MainViewModel.IsYoloNodeType(node.NodeType) ? node.Get("TaskType", YoloTaskTypes.Detection) : YoloTaskTypes.Detection;
            new DatasetAnnotationWindow(task) { Owner = this }.ShowDialog();
        }

        private void OpenTrainingCenter_Click(object sender, RoutedEventArgs e)
        {
            OpenTrainingCenter(_viewModel.SelectedNode);
        }

        private void OpenTrainingCenter(FlowNodeViewModel requestedNode)
        {
            var trainerPath = ResolveTrainerPath();
            if (!File.Exists(trainerPath))
            {
                MessageBox.Show(this, "模型训练中心未找到，请重新编译或安装完整的VisionFlow Studio。\n" + trainerPath, "模型训练中心", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var selectedYolo = requestedNode != null && MainViewModel.IsYoloNodeType(requestedNode.NodeType) ? requestedNode : null;
            var resultFile = Path.Combine(Path.GetTempPath(), "VisionFlowTrainer-" + Guid.NewGuid().ToString("N") + ".result");
            var arguments = "--result-file " + QuoteArgument(resultFile);
            arguments += " --language " + QuoteArgument(LocalizationService.CurrentLanguage);
            var task = selectedYolo == null ? YoloTaskTypes.Detection : selectedYolo.Get("TaskType", YoloTaskTypes.Detection);
            arguments += " --task " + QuoteArgument(task);
            var dataset = FindYoloDataset(selectedYolo == null ? string.Empty : selectedYolo.YoloImageFolder, task);
            if (!string.IsNullOrWhiteSpace(dataset)) arguments += " --dataset " + QuoteArgument(dataset);
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = trainerPath,
                    Arguments = arguments,
                    WorkingDirectory = Path.GetDirectoryName(trainerPath),
                    UseShellExecute = true
                },
                EnableRaisingEvents = true
            };
            process.Exited += delegate
            {
                Dispatcher.BeginInvoke(new Action(() => ImportTrainerResult(selectedYolo, resultFile)));
                process.Dispose();
            };
            try
            {
                process.Start();
                _viewModel.ReportApplicationLog("TRAIN", selectedYolo == null ? "已打开VisionFlow模型训练中心。" : "已为YOLO节点打开模型训练中心，完成并返回后将自动回填ONNX模型。");
            }
            catch (Exception ex)
            {
                process.Dispose();
                MessageBox.Show(this, "无法启动模型训练中心：" + ex.Message, "模型训练中心", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ImportTrainerResult(FlowNodeViewModel targetNode, string resultFile)
        {
            try
            {
                if (!File.Exists(resultFile)) return;
                var modelPath = File.ReadAllText(resultFile).Trim();
                if (targetNode == null || !_viewModel.FlowSteps.Contains(targetNode) || !File.Exists(modelPath)) return;
                targetNode.YoloModelPath = modelPath;
                _nodeEditorWindows.TryMergeExternalParameter(targetNode.NodeId, "ModelPath", modelPath);
                _viewModel.ReportApplicationLog("TRAIN", "训练模型已自动导入YOLO节点：" + modelPath);
                MessageBox.Show(this, "训练模型已自动导入当前YOLO节点：\n" + modelPath, "模型训练完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex) { _viewModel.ReportApplicationLog("WARN", "读取训练结果失败：" + ex.Message); }
            finally
            {
                try { if (File.Exists(resultFile)) File.Delete(resultFile); } catch { }
            }
        }

        private static string ResolveTrainerPath()
        {
            var deployed = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Trainer", "VisionFlowStudio.Trainer.exe");
            if (File.Exists(deployed)) return deployed;
            var outputDirectory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            var configuration = outputDirectory.Parent == null ? "Debug" : outputDirectory.Parent.Name;
            return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", "VisionFlowStudio.Trainer", "bin", "x64", configuration, "net48", "VisionFlowStudio.Trainer.exe"));
        }

        private static string FindYoloDataset(string folder, string task)
        {
            if (string.IsNullOrWhiteSpace(folder)) return string.Empty;
            var current = new DirectoryInfo(folder);
            for (var level = 0; current != null && level < 3; level++, current = current.Parent)
            {
                if (YoloTaskTypes.Normalize(task) == YoloTaskTypes.Classification &&
                    Directory.Exists(Path.Combine(current.FullName, "train")) && Directory.Exists(Path.Combine(current.FullName, "val"))) return current.FullName;
                foreach (var name in new[] { "data.yaml", "data.yml" })
                {
                    var candidate = Path.Combine(current.FullName, name);
                    if (File.Exists(candidate)) return candidate;
                }
            }
            return string.Empty;
        }

        private static string QuoteArgument(string value) { return "\"" + (value ?? string.Empty).Replace("\"", "\\\"") + "\""; }
        private void OpenAiFlowAssistant_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel.IsBusy)
            {
                MessageBox.Show(this, "请先停止当前流程，再使用 AI 流程助手。", "DeepSeek AI 流程助手", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var dialog = new AiFlowAssistantWindow(_viewModel) { Owner = this };
            dialog.ShowDialog();
        }
        private void SystemSettings_Click(object sender, RoutedEventArgs e)
        {
            var settings = ApplicationSettingsStore.Load();
            if (settings.RuntimeAccessControlEnabled && settings.HasConfiguredRuntimeAccess)
            {
                RuntimeAccessRole grantedRole;
                if (!RuntimeAccessDialog.Authenticate(this, settings, RuntimeAccessRole.Administrator,
                    "修改系统与权限设置需要管理员身份验证。", out grantedRole)) return;
            }
            var dialog = new SystemSettingsWindow(settings) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            var configuredProjectPassword = settings.GetProjectPassword();
            if (!string.IsNullOrEmpty(configuredProjectPassword)) _projectPassword = configuredProjectPassword;
            ApplyAutoSaveSettings(settings);
            if (settings.StartMaximized) WindowState = WindowState.Maximized;
        }
        private void ApplyAutoSaveSettings(ApplicationSettings settings)
        {
            _autoSaveTimer.Stop();
            if (settings == null || !settings.AutoSaveProject) return;
            var minutes = Math.Max(1, Math.Min(1440, settings.AutoSaveIntervalMinutes));
            _autoSaveTimer.Interval = TimeSpan.FromMinutes(minutes);
            _autoSaveTimer.Start();
        }

        private void AutoSaveTimer_Tick(object sender, EventArgs e)
        {
            if (_autoSaveInProgress || _viewModel.IsBusy) return;
            if (string.IsNullOrWhiteSpace(_viewModel.CurrentProjectPath) || string.IsNullOrEmpty(_projectPassword)) return;
            try
            {
                _autoSaveInProgress = true;
                _viewModel.SaveProject(_viewModel.CurrentProjectPath, _projectPassword, true);
            }
            catch (Exception ex)
            {
                _viewModel.ReportApplicationLog("ERROR", "自动保存项目失败：" + ex.Message);
            }
            finally { _autoSaveInProgress = false; }
        }

        private void OpenSelectedImageWindow_Click(object sender, RoutedEventArgs e)
        {
            var document = _viewModel.SelectedImageDocument;
            if (document == null)
            {
                MessageBox.Show(this, "当前没有可弹出的图像画面。", "图像窗口", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            new ImageDocumentWindow(document) { Owner = this }.Show();
        }

        private void OpenRuntimeDesigner_Click(object sender, RoutedEventArgs e)
        {
            if (_runtimeDesignerWindow != null && _runtimeDesignerWindow.IsLoaded)
            {
                _runtimeDesignerWindow.Activate();
                return;
            }

            _runtimeDesignerWindow = new RuntimeDashboardDesignerWindow(_viewModel) { Owner = this };
            _runtimeDesignerWindow.Closed += delegate { _runtimeDesignerWindow = null; };
            _runtimeDesignerWindow.Show();
        }

        private void OpenRuntimeDashboard_Click(object sender, RoutedEventArgs e)
        {
            OpenRuntimeDashboard(null);
        }

        private void OpenRuntimeDashboard(ApplicationSettings settings)
        {
            if (_runtimeDashboardWindow != null && _runtimeDashboardWindow.IsLoaded)
            {
                _runtimeDashboardWindow.Activate();
                return;
            }

            settings = settings ?? ApplicationSettingsStore.Load();
            if (settings.RuntimeAccessControlEnabled && !settings.HasRuntimePassword(RuntimeAccessRole.Administrator))
            {
                MessageBox.Show(this, "生产权限管理已启用，但尚未设置管理员密码。请先在系统设置的“权限设置”中完成配置。", "权限配置不完整", MessageBoxButton.OK, MessageBoxImage.Warning);
                var settingsDialog = new SystemSettingsWindow(settings) { Owner = this };
                if (settingsDialog.ShowDialog() == true) ApplyAutoSaveSettings(settings);
                return;
            }

            _runtimeDashboardWindow = new RuntimeDashboardWindow(_viewModel, settings);
            _runtimeDashboardWindow.Closed += delegate
            {
                _runtimeDashboardWindow = null;
                if (!IsVisible) Show();
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                Activate();
            };
            Hide();
            _runtimeDashboardWindow.Show();
        }
        private void ImageDocumentItem_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var item = sender as FrameworkElement;
            var document = item == null ? null : item.DataContext as ImageViewDocumentViewModel;
            if (document == null) return;
            _viewModel.SelectedImageDocument = document;
            _viewModel.ActivateImageDocument(document);
            WorkspaceTabs.SelectedItem = FlowEditorTab;
            e.Handled = true;
        }

        private void ProjectTree_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var node = ProjectTree.SelectedItem as ProjectTreeNodeViewModel;
            if (node == null) return;
            switch (node.Kind)
            {
                case "Project": ProjectSettings_Click(sender, e); break;
                case "Recipe": _viewModel.ActivateRecipe(node.Model as VisionFlowStudio.Core.RecipeDefinition); WorkspaceTabs.SelectedItem = FlowEditorTab; break;
                case "Station":
                    _viewModel.ActivateStation(node.Model as VisionFlowStudio.Core.StationDefinition); WorkspaceTabs.SelectedItem = FlowEditorTab; break;
                case "StationRecipe":
                case "StationFlow": _viewModel.ActivateStationRecipe(node.Model as VisionFlowStudio.Core.StationRecipeFlowDefinition); WorkspaceTabs.SelectedItem = FlowEditorTab; break;
                case "Camera": OpenCameraManager(node.Model as VisionFlowStudio.Core.CameraDefinition); break;
                case "LightController": OpenLightControllerManager(node.Model as VisionFlowStudio.Core.LightControllerDefinition); break;
                case "Communications":
                case "Communication": CommunicationManager_Click(sender, e); break;
            }
            e.Handled = true;
        }

        private void ProjectTreeItem_PreviewMouseRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // Preview events also pass through ancestor TreeViewItems. Always use
            // the deepest item under the mouse, otherwise a flow click is mistaken
            // for its parent station and only the station menu is shown.
            var item = FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject) ?? sender as TreeViewItem;
            if (item == null) return;
            item.IsSelected = true;
            item.Focus();
            var node = item.DataContext as ProjectTreeNodeViewModel;
            if (node == null)
            {
                item.ContextMenu = null;
                return;
            }

            var menu = new ContextMenu { PlacementTarget = item };
            if (string.Equals(node.Kind, "StationFlow", StringComparison.OrdinalIgnoreCase))
            {
                menu.Items.Add(CreateContextMenuItem("保存", ProjectTreeFlowSave_Click));
                menu.Items.Add(CreateContextMenuItem("重命名", ProjectTreeFlowRename_Click));
                menu.Items.Add(CreateContextMenuItem("复制", ProjectTreeFlowCopy_Click));
                menu.Items.Add(new Separator());
                menu.Items.Add(CreateContextMenuItem("删除", ProjectTreeFlowDelete_Click));
            }
            else if (string.Equals(node.Kind, "Station", StringComparison.OrdinalIgnoreCase))
            {
                menu.Items.Add(CreateContextMenuItem("重命名", ProjectTreeStationRename_Click));
                menu.Items.Add(CreateContextMenuItem("复制", ProjectTreeStationCopy_Click));
                menu.Items.Add(new Separator());
                menu.Items.Add(CreateContextMenuItem("删除", ProjectTreeStationDelete_Click));
            }
            else if (string.Equals(node.Kind, "Recipe", StringComparison.OrdinalIgnoreCase) || string.Equals(node.Kind, "StationRecipe", StringComparison.OrdinalIgnoreCase))
            {
                menu.Items.Add(CreateContextMenuItem("重命名", ProjectTreeRecipeRename_Click));
            }
            else
            {
                item.ContextMenu = null;
                return;
            }
            item.ContextMenu = menu;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private static MenuItem CreateContextMenuItem(string header, RoutedEventHandler click, bool enabled = true)
        {
            var item = new MenuItem { Header = LocalizationService.T(header), IsEnabled = enabled };
            item.Click += click;
            return item;
        }

        private void FlowGrid_MouseRightButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (FindVisualParent<DataGridRow>(e.OriginalSource as DependencyObject) != null) return;
            var menu = new ContextMenu { PlacementTarget = FlowGrid };
            menu.Items.Add(CreateContextMenuItem("粘贴节点", FlowGridPasteNode_Click, _viewModel.CanPasteNode));
            FlowGrid.ContextMenu = menu;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void FlowGridPasteNode_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.PasteNode();
        }

        private void ProjectTree_MouseRightButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (FindVisualParent<TreeViewItem>(e.OriginalSource as DependencyObject) != null) return;
            var kind = _viewModel.ProjectStructureClipboardKind;
            var header = string.Equals(kind, "Station", StringComparison.OrdinalIgnoreCase)
                ? "粘贴工站"
                : string.Equals(kind, "Flow", StringComparison.OrdinalIgnoreCase) ? "粘贴流程到当前工站/型号" : "粘贴（剪贴板为空）";
            var menu = new ContextMenu { PlacementTarget = ProjectTree };
            menu.Items.Add(CreateContextMenuItem(header, ProjectTreePaste_Click, _viewModel.CanPasteProjectStructure));
            ProjectTree.ContextMenu = menu;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private void ProjectTreePaste_Click(object sender, RoutedEventArgs e)
        {
            try { _viewModel.PasteProjectStructure(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "粘贴失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void ProjectTreeFlowSave_Click(object sender, RoutedEventArgs e)
        {
            var flow = GetSelectedStationFlow();
            if (flow == null) return;
            _viewModel.ActivateStationRecipe(flow);
            SaveProject_Click(sender, e);
        }

        private void ProjectTreeFlowRename_Click(object sender, RoutedEventArgs e)
        {
            var flow = GetSelectedStationFlow();
            if (flow == null) return;
            var name = PromptFlowName(flow.FlowName);
            if (string.IsNullOrWhiteSpace(name)) return;
            try { _viewModel.RenameStationFlow(flow, name); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "重命名流程失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void ProjectTreeFlowCopy_Click(object sender, RoutedEventArgs e)
        {
            var flow = GetSelectedStationFlow();
            if (flow != null) _viewModel.CopyStationFlow(flow);
        }

        private void ProjectTreeFlowDelete_Click(object sender, RoutedEventArgs e)
        {
            var flow = GetSelectedStationFlow();
            if (flow == null) return;
            var message = string.Format("确定要删除流程 {0} / {1} / {2} 吗？", flow.StationName, flow.RecipeName, flow.FlowName);
            if (MessageBox.Show(this, message, "删除流程", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            try { _viewModel.DeleteStationFlow(flow); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "删除流程失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void ProjectTreeStationRename_Click(object sender, RoutedEventArgs e)
        {
            var station = GetSelectedStation();
            if (station == null) return;
            var name = PromptName("重命名工站", "工站名称", station.Name, "Station_01");
            if (string.IsNullOrWhiteSpace(name)) return;
            try { _viewModel.RenameStation(station, name); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "重命名工站失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void ProjectTreeRecipeRename_Click(object sender, RoutedEventArgs e)
        {
            var recipe = GetSelectedRecipe();
            if (recipe == null) return;
            var name = PromptName("重命名型号", "型号名称", recipe.Name, "Model_A");
            if (string.IsNullOrWhiteSpace(name)) return;
            try { _viewModel.RenameRecipe(recipe, name); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "重命名型号失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void ProjectTreeStationCopy_Click(object sender, RoutedEventArgs e)
        {
            var station = GetSelectedStation();
            if (station != null) _viewModel.CopyStation(station);
        }

        private void ProjectTreeStationDelete_Click(object sender, RoutedEventArgs e)
        {
            var station = GetSelectedStation();
            if (station == null) return;
            if (_viewModel.Stations.Count <= 1)
            {
                MessageBox.Show(this, "项目中至少需要保留一个工站。", "删除工站", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (MessageBox.Show(this, "确定要删除工站 " + station.Name + " 及其全部相机和流程吗？", "删除工站", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            _viewModel.RemoveStation(station);
        }

        private VisionFlowStudio.Core.StationRecipeFlowDefinition GetSelectedStationFlow()
        {
            var node = ProjectTree.SelectedItem as ProjectTreeNodeViewModel;
            return node != null && string.Equals(node.Kind, "StationFlow", StringComparison.OrdinalIgnoreCase) ? node.Model as VisionFlowStudio.Core.StationRecipeFlowDefinition : null;
        }

        private VisionFlowStudio.Core.StationDefinition GetSelectedStation()
        {
            var node = ProjectTree.SelectedItem as ProjectTreeNodeViewModel;
            return node != null && string.Equals(node.Kind, "Station", StringComparison.OrdinalIgnoreCase) ? node.Model as VisionFlowStudio.Core.StationDefinition : null;
        }

        private VisionFlowStudio.Core.RecipeDefinition GetSelectedRecipe()
        {
            var node = ProjectTree.SelectedItem as ProjectTreeNodeViewModel;
            if (node == null) return null;
            if (string.Equals(node.Kind, "Recipe", StringComparison.OrdinalIgnoreCase)) return node.Model as VisionFlowStudio.Core.RecipeDefinition;
            if (!string.Equals(node.Kind, "StationRecipe", StringComparison.OrdinalIgnoreCase)) return null;
            var stationFlow = node.Model as VisionFlowStudio.Core.StationRecipeFlowDefinition;
            return stationFlow == null ? null : _viewModel.Recipes.FirstOrDefault(x => string.Equals(x.Name, stationFlow.RecipeName, StringComparison.OrdinalIgnoreCase));
        }

        private string PromptFlowName(string currentName)
        {
            return PromptName("重命名流程", "流程名称", currentName, "MainFlow");
        }

        private string PromptName(string title, string labelText, string currentName, string defaultName)
        {
            var dialog = new Window { Title = LocalizationService.T(title), Owner = this, Width = 420, Height = 165, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
            var root = new DockPanel { Margin = new Thickness(16) };
            var label = new TextBlock { Text = LocalizationService.T(labelText), Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(label, Dock.Top); root.Children.Add(label);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = "确定", Width = 78, IsDefault = true };
            var cancel = new Button { Content = "取消", Width = 78, IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
            buttons.Children.Add(ok); buttons.Children.Add(cancel); DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);
            var box = new TextBox { Text = string.IsNullOrWhiteSpace(currentName) ? defaultName : currentName, MinWidth = 340 };
            root.Children.Add(box);
            ok.Click += delegate { if (string.IsNullOrWhiteSpace(box.Text)) { MessageBox.Show(dialog, labelText + "不能为空。", title, MessageBoxButton.OK, MessageBoxImage.Information); return; } dialog.DialogResult = true; };
            dialog.Loaded += delegate { box.Focus(); box.SelectAll(); };
            dialog.Content = root;
            return dialog.ShowDialog() == true ? box.Text.Trim() : null;
        }

        private static T FindVisualParent<T>(DependencyObject source) where T : DependencyObject
        {
            while (source != null)
            {
                var typed = source as T;
                if (typed != null) return typed;
                source = System.Windows.Media.VisualTreeHelper.GetParent(source);
            }
            return null;
        }
        private void OpenVisionProDebug_Click(object sender, RoutedEventArgs e)
        {
            var node = _viewModel.SelectedNode;
            if (node == null || node.NodeType != "VisionProToolBlockNode") { MessageBox.Show(this, "请先选择 VisionPro ToolBlock 节点。", "VisionPro 调试", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            OpenSelectedNodeEditor();
        }

        private void OpenVisionMasterDebug_Click(object sender, RoutedEventArgs e)
        {
            var node = _viewModel.SelectedNode;
            if (node == null || node.NodeType != "VisionMasterProcedureNode") { MessageBox.Show(this, "请先选择 VisionMaster 流程节点。", "VisionMaster 调试", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            OpenSelectedNodeEditor();
        }

        private void OpenHalconDebug_Click(object sender, RoutedEventArgs e)
        {
            var node = _viewModel.SelectedNode;
            if (node == null || node.NodeType != "HalconProcedureNode") { MessageBox.Show(this, "请先选择 HALCON Procedure 节点。", "HALCON 调试", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            OpenSelectedNodeEditor();
        }

        private void OpenProject_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = "加密视觉方案 (*.vfsproj)|*.vfsproj|所有文件 (*.*)|*.*", CheckFileExists = true };
            if (dialog.ShowDialog(this) != true) return;
            var password = PromptProjectPassword(false);
            if (password == null) return;
            try { _viewModel.LoadProject(dialog.FileName, password); _projectPassword = password; }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "打开加密方案失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void SaveProject_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_viewModel.CurrentProjectPath))
            {
                SaveProjectAs_Click(sender, e);
                return;
            }
            if (string.IsNullOrEmpty(_projectPassword))
            {
                _projectPassword = PromptProjectPassword(true);
                if (_projectPassword == null) { _projectPassword = string.Empty; return; }
            }
            SaveProjectTo(_viewModel.CurrentProjectPath);
        }

        private void SaveProjectAs_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog { Filter = "加密视觉方案 (*.vfsproj)|*.vfsproj", FileName = _viewModel.ProjectName + ".vfsproj", AddExtension = true, DefaultExt = ".vfsproj" };
            if (dialog.ShowDialog(this) != true) return;
            var password = PromptProjectPassword(true);
            if (password == null) return;
            _projectPassword = password;
            SaveProjectTo(dialog.FileName);
        }

        private void SaveProjectTo(string path)
        {
            TrySaveProjectTo(path);
        }

        private bool TrySaveProjectTo(string path)
        {
            try
            {
                _viewModel.SaveProject(path, _projectPassword);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "保存加密方案失败", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private bool TrySaveProjectBeforeExit()
        {
            var path = _viewModel.CurrentProjectPath;
            if (string.IsNullOrWhiteSpace(path))
            {
                var dialog = new SaveFileDialog
                {
                    Filter = "加密视觉方案 (*.vfsproj)|*.vfsproj",
                    FileName = _viewModel.ProjectName + ".vfsproj",
                    AddExtension = true,
                    DefaultExt = ".vfsproj"
                };
                if (dialog.ShowDialog(this) != true) return false;
                path = dialog.FileName;
            }
            if (string.IsNullOrEmpty(_projectPassword))
            {
                var password = PromptProjectPassword(true);
                if (password == null) return false;
                _projectPassword = password;
            }
            return TrySaveProjectTo(path);
        }

        private string PromptProjectPassword(bool confirm)
        {
            var dialog = new Window
            {
                Title = confirm ? "设置方案密码" : "输入方案密码", Owner = this,
                Width = 440, Height = confirm ? 235 : 185, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(243, 248, 254))
            };
            var root = new Grid { Margin = new Thickness(20) };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) }); root.ColumnDefinitions.Add(new ColumnDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            if (confirm) root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var password = new PasswordBox { Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 5, 0, 5) };
            var passwordLabel = new TextBlock { Text = "方案密码", VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(password, 1); root.Children.Add(passwordLabel); root.Children.Add(password);
            PasswordBox repeated = null;
            if (confirm)
            {
                repeated = new PasswordBox { Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 5, 0, 5) };
                var repeatedLabel = new TextBlock { Text = "确认密码", VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(repeatedLabel, 1); Grid.SetRow(repeated, 1); Grid.SetColumn(repeated, 1); root.Children.Add(repeatedLabel); root.Children.Add(repeated);
            }
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            var ok = new Button { Content = "确定", Width = 82, IsDefault = true, Style = TryFindResource("PrimaryButton") as Style };
            var cancel = new Button { Content = "取消", Width = 82, IsCancel = true };
            buttons.Children.Add(cancel); buttons.Children.Add(ok); Grid.SetRow(buttons, confirm ? 2 : 1); Grid.SetColumnSpan(buttons, 2); root.Children.Add(buttons);
            ok.Click += delegate
            {
                if (string.IsNullOrEmpty(password.Password)) { MessageBox.Show(dialog, "方案密码不能为空。", dialog.Title, MessageBoxButton.OK, MessageBoxImage.Information); return; }
                if (confirm && password.Password.Length < 6) { MessageBox.Show(dialog, "方案密码至少需要 6 个字符。", dialog.Title, MessageBoxButton.OK, MessageBoxImage.Information); return; }
                if (confirm && !string.Equals(password.Password, repeated.Password, StringComparison.Ordinal)) { MessageBox.Show(dialog, "两次输入的密码不一致。", dialog.Title, MessageBoxButton.OK, MessageBoxImage.Information); return; }
                dialog.DialogResult = true;
            };
            dialog.Loaded += delegate { password.Focus(); };
            dialog.Content = root;
            return dialog.ShowDialog() == true ? password.Password : null;
        }

        private void OpenRunData_Click(object sender, RoutedEventArgs e)
        {
            var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RunData"); Directory.CreateDirectory(folder); Process.Start("explorer.exe", folder);
        }

        private void QuickStart_Click(object sender, RoutedEventArgs e)
        {
            OpenHelpTopic("quick-start");
        }

        private void HelpContents_Click(object sender, RoutedEventArgs e) { OpenHelpTopic(null); }

        private void OpenHelpTopic(string topic)
        {
            var helpPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Help", "VisionFlowStudio.chm");
            var fallbackPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Help", "manual.html");
            try
            {
                if (File.Exists(helpPath))
                {
                    var caller = new WindowInteropHelper(this).Handle;
                    var target = string.IsNullOrWhiteSpace(topic) ? helpPath : string.Format("{0}::/manual.html#{1}", helpPath, topic);
                    var result = HtmlHelp(caller, target, string.IsNullOrWhiteSpace(topic) ? HhDisplayToc : HhDisplayTopic, IntPtr.Zero);
                    if (result == IntPtr.Zero)
                        Process.Start(new ProcessStartInfo("hh.exe", string.Format("\"{0}\"", target)) { UseShellExecute = true });
                    return;
                }
                if (File.Exists(fallbackPath)) { Process.Start(fallbackPath + (string.IsNullOrWhiteSpace(topic) ? string.Empty : "#" + topic)); return; }
                MessageBox.Show(this, LocalizationService.T("未找到帮助文档，请重新编译或修复安装。"), LocalizationService.T("用户手册"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, LocalizationService.T("打开帮助文档失败"), MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void About_Click(object sender, RoutedEventArgs e)
        {
            new AboutWindow { Owner = this }.ShowDialog();
        }

        private void LicenseInformation_Click(object sender, RoutedEventArgs e)
        {
            var result = LicenseStore.ValidateInstalled();
            if (!result.IsValid || result.License == null)
            {
                MessageBox.Show(this, result.Message, LocalizationService.IsEnglish ? "License" : "软件授权", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var license = result.License;
            var expiration = license.ExpiresUtc.HasValue
                ? license.ExpiresUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
                : (LocalizationService.IsEnglish ? "Perpetual" : "永久授权");
            var message = string.Format(
                LocalizationService.IsEnglish
                    ? "Status: Activated\nCustomer: {0}\nEdition: {1}\nExpires: {2}\nLicense ID: {3}\nMachine code: {4}"
                    : "状态：已激活\n客户：{0}\n版本：{1}\n有效期：{2}\n许可证 ID：{3}\n机器码：{4}",
                license.Customer, license.Edition, expiration, license.LicenseId, MachineFingerprint.GetMachineCode());
            MessageBox.Show(this, message, LocalizationService.IsEnglish ? "License Information" : "软件授权", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private bool ConfirmDeleteNode(FlowNodeViewModel node)
        {
            if (node == null) return false;
            return IndustrialConfirmDialog.ShowDeleteNode(this, node.NodeName) == IndustrialDialogResult.Primary;
        }

        private void MainWindow_Closing(object sender, CancelEventArgs e)
        {
            if (_exitConfirmed) return;
            var choice = IndustrialConfirmDialog.ShowExit(this);
            if (choice == IndustrialDialogResult.Cancel)
            {
                e.Cancel = true;
                return;
            }
            if (choice == IndustrialDialogResult.Primary && !TrySaveProjectBeforeExit())
            {
                e.Cancel = true;
                return;
            }
            if (_viewModel.IsBusy && _viewModel.StopCommand.CanExecute(null))
                _viewModel.StopCommand.Execute(null);
            _exitConfirmed = true;
        }

        private void Exit_Click(object sender, RoutedEventArgs e) { Close(); }
    }
}
