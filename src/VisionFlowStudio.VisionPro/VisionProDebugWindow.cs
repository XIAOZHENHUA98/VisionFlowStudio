using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms.Integration;
using Cognex.VisionPro;
using Cognex.VisionPro.ToolBlock;

namespace VisionFlowStudio.VisionPro
{
    public sealed class VisionProDebugWindow : Window
    {
        private readonly string _path;
        private readonly CogToolBlockEditV2 _editor;
        private readonly TextBlock _status;
        private string _imagePath;
        private readonly string _imageInputName;
        private IDisposable _inputImage;

        public VisionProDebugWindow(string path, string imagePath, string imageInputName)
        {
            _path = Path.GetFullPath(path ?? string.Empty);
            if (!File.Exists(_path)) throw new FileNotFoundException("找不到 VisionPro VPP", _path);
            _imagePath = imagePath ?? string.Empty;
            _imageInputName = string.IsNullOrWhiteSpace(imageInputName) ? "InputImage" : imageInputName.Trim();
            var toolBlock = CogSerializer.LoadObjectFromFile(_path) as CogToolBlock;
            if (toolBlock == null) throw new InvalidOperationException("VPP 中不包含 CogToolBlock");

            Title = "VisionPro ToolBlock 调试 - " + Path.GetFileName(_path); Width = 1280; Height = 820; MinWidth = 900; MinHeight = 600; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var root = new DockPanel();
            var top = new DockPanel { Margin = new Thickness(8) };
            var save = new Button { Content = "保存 VPP", Width = 100 }; var reload = new Button { Content = "重新载入", Width = 100 };
            var inject = new Button { Content = "重新注入图像", Width = 110 }; var choose = new Button { Content = "选择图像", Width = 90 };
            _status = new TextBlock { Text = _path, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            save.Click += delegate { Save(); }; reload.Click += delegate { Reload(); }; inject.Click += delegate { InjectInputImage(true); }; choose.Click += delegate { ChooseImage(); };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal }; buttons.Children.Add(save); buttons.Children.Add(reload); buttons.Children.Add(inject); buttons.Children.Add(choose);
            DockPanel.SetDock(buttons, Dock.Left); top.Children.Add(buttons); top.Children.Add(_status); DockPanel.SetDock(top, Dock.Top); root.Children.Add(top);

            _editor = new CogToolBlockEditV2 { Dock = System.Windows.Forms.DockStyle.Fill, Subject = toolBlock };
            var host = new WindowsFormsHost { Child = _editor }; root.Children.Add(host); Content = root;
            Loaded += delegate { InjectInputImage(false); };
            Closed += delegate { _editor.Subject = null; if (_inputImage != null) _inputImage.Dispose(); _editor.Dispose(); };
        }

        private void Save()
        {
            try { CogSerializer.SaveObjectToFile(_editor.Subject, _path); _status.Text = "已保存：" + _path; }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存 VPP 失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void Reload()
        {
            try
            {
                var loaded = CogSerializer.LoadObjectFromFile(_path) as CogToolBlock;
                if (loaded == null) throw new InvalidOperationException("VPP 中不包含 CogToolBlock");
                if (_inputImage != null) { _inputImage.Dispose(); _inputImage = null; }
                _editor.Subject = loaded; InjectInputImage(false);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "重新载入失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void ChooseImage()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "图像|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff|所有文件|*.*", CheckFileExists = true };
            if (dialog.ShowDialog(this) != true) return; _imagePath = dialog.FileName; InjectInputImage(true);
        }

        private void InjectInputImage(bool showError)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_imagePath) || !File.Exists(_imagePath)) { _status.Text = "未找到调试图像，请点击“选择图像”。"; return; }
                var toolBlock = _editor.Subject as CogToolBlock; if (toolBlock == null) throw new InvalidOperationException("当前编辑器没有 CogToolBlock");
                using (var source = new System.Drawing.Bitmap(_imagePath))
                using (var normalized = new System.Drawing.Bitmap(source.Width, source.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                {
                    using (var graphics = System.Drawing.Graphics.FromImage(normalized)) graphics.DrawImage(source, 0, 0, source.Width, source.Height);
                    var image = new CogImage24PlanarColor(normalized); toolBlock.Inputs[_imageInputName].Value = image;
                    if (_inputImage != null) _inputImage.Dispose(); _inputImage = image as IDisposable;
                }
                _editor.Subject = toolBlock;
                _status.Text = string.Format("已注入 {0} → {1}（{2}）", Path.GetFileName(_imagePath), _imageInputName, _imagePath);
            }
            catch (Exception ex) { _status.Text = "图像注入失败：" + ex.Message; if (showError) MessageBox.Show(this, ex.Message, "VisionPro 图像注入失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }
}
