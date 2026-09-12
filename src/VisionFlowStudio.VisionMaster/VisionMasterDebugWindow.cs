using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using VM.Core;
using VMControls.WPF.Release;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.VisionMaster
{
    public sealed class VisionMasterDebugWindow : Window
    {
        private readonly IVisionMasterAdapter _adapter;
        private readonly VisionMasterRunConfig _config;
        private readonly TextBlock _status;
        private readonly VmMainViewConfigControl _procedureControl;
        private string _imagePath;

        public VisionMasterDebugWindow(IVisionMasterAdapter adapter, VisionMasterRunConfig config)
        {
            _adapter = adapter ?? throw new ArgumentNullException("adapter");
            if (config == null) throw new ArgumentNullException("config");
            _config = new VisionMasterRunConfig
            {
                SolutionPath = config.SolutionPath ?? string.Empty,
                SolutionPassword = config.SolutionPassword ?? string.Empty,
                ProcedureName = config.ProcedureName ?? string.Empty,
                ImagePath = config.ImagePath ?? string.Empty,
                ImageInputName = string.IsNullOrWhiteSpace(config.ImageInputName) ? "InputImage" : config.ImageInputName.Trim(),
                OkOutputName = config.OkOutputName ?? string.Empty,
                Variables = config.Variables
            };
            _imagePath = _config.ImagePath;
            Title = "VisionMaster Solution 调试 - " + Path.GetFileName(_config.SolutionPath); Width = 1100; Height = 760; MinWidth = 820; MinHeight = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var root = new DockPanel(); var top = new DockPanel { Margin = new Thickness(8) };
            var save = new Button { Content = "保存 Solution", Width = 110 }; var injectRun = new Button { Content = "注入图像并运行", Width = 125 }; var choose = new Button { Content = "选择图像", Width = 90 };
            _status = new TextBlock { Text = _config.SolutionPath, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            save.Click += delegate { try { VmSolution.Save(); _status.Text = "Solution 已保存。"; } catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存失败", MessageBoxButton.OK, MessageBoxImage.Error); } };
            injectRun.Click += delegate { InjectImageAndRun(true); }; choose.Click += delegate { ChooseImage(); };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal }; buttons.Children.Add(save); buttons.Children.Add(injectRun); buttons.Children.Add(choose);
            DockPanel.SetDock(buttons, Dock.Left); top.Children.Add(buttons); top.Children.Add(_status); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);
            var workspace = new Grid();
            workspace.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _procedureControl = new VmMainViewConfigControl { IsOpenParams = true };
            Grid.SetColumn(_procedureControl, 0); workspace.Children.Add(_procedureControl);
            root.Children.Add(workspace); Content = root;
            Loaded += delegate { BindAndInitialize(); };
            Closed += delegate { _procedureControl.Dispose(); };
        }

        private void BindAndInitialize()
        {
            try { _procedureControl.BindSingleProcedure(_config.ProcedureName); InjectImageAndRun(false); }
            catch (Exception ex) { _status.Text = "调试控件初始化失败：" + ex.Message; MessageBox.Show(this, ex.Message, "VisionMaster 调试初始化失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void ChooseImage()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "图像|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff|所有文件|*.*", CheckFileExists = true };
            if (dialog.ShowDialog(this) != true) return; _imagePath = dialog.FileName; InjectImageAndRun(true);
        }

        private void InjectImageAndRun(bool showError)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_imagePath) || !File.Exists(_imagePath)) { _status.Text = "流程已绑定，但未找到调试图像；请点击“选择图像”。"; return; }
                _config.ImagePath = _imagePath;
                var result = _adapter.Run(_config, new VisionContext());
                if (result.Status == NodeRunStatus.Error) throw new InvalidOperationException(result.Message);
                _procedureControl.BindSingleProcedure(_config.ProcedureName);
                _status.Text = string.Format("已注入 {0} → {1}，{2}（{3:0.0} ms）", Path.GetFileName(_imagePath), _config.ImageInputName, result.Status, result.CostMs);
            }
            catch (Exception ex) { _status.Text = "图像注入/运行失败：" + ex.Message; if (showError) MessageBox.Show(this, ex.Message, "VisionMaster 图像注入失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }
}
