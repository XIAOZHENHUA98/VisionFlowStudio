using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using System.IO;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.App
{
    public partial class VisionImageViewer : UserControl
    {
        public static readonly DependencyProperty SourceProperty = DependencyProperty.Register("Source", typeof(BitmapSource), typeof(VisionImageViewer), new PropertyMetadata(null, OnSourceChanged));
        public static readonly DependencyProperty DetectionsProperty = DependencyProperty.Register("Detections", typeof(IEnumerable), typeof(VisionImageViewer), new PropertyMetadata(null));
        public static readonly DependencyProperty OverlaysProperty = DependencyProperty.Register("Overlays", typeof(IEnumerable), typeof(VisionImageViewer), new PropertyMetadata(null, OnOverlaysChanged));
        private bool _dragging; private bool _fitMode = true; private Point _dragStart; private double _offsetX; private double _offsetY; private double _startX; private double _startY;
        public BitmapSource Source { get { return (BitmapSource)GetValue(SourceProperty); } set { SetValue(SourceProperty, value); } }
        public IEnumerable Detections { get { return (IEnumerable)GetValue(DetectionsProperty); } set { SetValue(DetectionsProperty, value); } }
        public IEnumerable Overlays { get { return (IEnumerable)GetValue(OverlaysProperty); } set { SetValue(OverlaysProperty, value); } }
        public VisionImageViewer() { InitializeComponent(); }
        private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var viewer = (VisionImageViewer)d;
            var source = e.NewValue as BitmapSource;

            // WPF normally lays out a bitmap in device-independent units based on
            // its embedded DPI. Industrial images often carry non-96 DPI metadata,
            // while our zoom math intentionally uses pixel dimensions. Giving the
            // image an explicit pixel-sized layout keeps fitting and cursor sampling
            // correct regardless of the file's DPI metadata.
            viewer.ImageElement.Width = source == null ? double.NaN : source.PixelWidth;
            viewer.ImageElement.Height = source == null ? double.NaN : source.PixelHeight;
            viewer.Scene.Width = source == null ? double.NaN : source.PixelWidth;
            viewer.Scene.Height = source == null ? double.NaN : source.PixelHeight;
            viewer.RedrawTaskOverlays();
            viewer.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(viewer.Fit));
        }
        private static void OnOverlaysChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((VisionImageViewer)d).RedrawTaskOverlays();
        }

        private void RedrawTaskOverlays()
        {
            if (TaskOverlay == null) return;
            TaskOverlay.Children.Clear();
            var overlays = Overlays == null ? new List<VisionOverlay>() : Overlays.Cast<object>().OfType<VisionOverlay>().ToList();
            foreach (var overlay in overlays.Where(x => !string.Equals(x.Kind, "Box", StringComparison.OrdinalIgnoreCase)))
            {
                if (string.Equals(overlay.Kind, "Classification", StringComparison.OrdinalIgnoreCase))
                {
                    var label = BuildLabel(overlay.Label, overlay.Score, Brushes.DarkCyan);
                    Canvas.SetLeft(label, 12); Canvas.SetTop(label, 12); TaskOverlay.Children.Add(label);
                    continue;
                }
                if (string.Equals(overlay.Kind, "Pose", StringComparison.OrdinalIgnoreCase))
                {
                    var box = new Rectangle { Width = overlay.Width, Height = overlay.Height, Stroke = Brushes.DeepSkyBlue, StrokeThickness = 2, Fill = new SolidColorBrush(Color.FromArgb(20, 0, 191, 255)) };
                    Canvas.SetLeft(box, overlay.X); Canvas.SetTop(box, overlay.Y); TaskOverlay.Children.Add(box);
                    AddOverlayLabel(overlay, overlay.X, overlay.Y, Brushes.DarkBlue);
                    foreach (var point in (overlay.Points ?? new List<VisionPointResult>()).Where(x => x.Visible))
                    {
                        var dot = new Ellipse { Width = 7, Height = 7, Fill = Brushes.Lime, Stroke = Brushes.Black, StrokeThickness = 1 };
                        Canvas.SetLeft(dot, point.X - 3.5); Canvas.SetTop(dot, point.Y - 3.5); TaskOverlay.Children.Add(dot);
                    }
                    continue;
                }
                var visiblePoints = (overlay.Points ?? new List<VisionPointResult>()).Where(x => x.Visible).ToList();
                if (visiblePoints.Count < 2) continue;
                var polygon = new Polygon
                {
                    Stroke = string.Equals(overlay.Kind, "OBB", StringComparison.OrdinalIgnoreCase) ? Brushes.Orange : Brushes.LimeGreen,
                    StrokeThickness = 2,
                    Fill = new SolidColorBrush(Color.FromArgb(32, 50, 205, 50)),
                    Points = new PointCollection(visiblePoints.Select(x => new Point(x.X, x.Y)))
                };
                TaskOverlay.Children.Add(polygon);
                AddOverlayLabel(overlay, visiblePoints.Min(x => x.X), visiblePoints.Min(x => x.Y), Brushes.DarkGreen);
            }
        }

        private void AddOverlayLabel(VisionOverlay overlay, double x, double y, Brush background)
        {
            var label = BuildLabel(overlay.Label, overlay.Score, background);
            Canvas.SetLeft(label, x); Canvas.SetTop(label, Math.Max(0, y - 24)); TaskOverlay.Children.Add(label);
        }

        private static Border BuildLabel(string name, float score, Brush background)
        {
            return new Border
            {
                Background = background, Padding = new Thickness(5, 2, 5, 2), CornerRadius = new CornerRadius(2),
                Child = new TextBlock { Text = string.Format("{0} {1:0.000}", name, score), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold }
            };
        }
        private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (Source != null && _fitMode)
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(Fit));
        }
        private void Viewport_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Source == null) return; _fitMode = false; var cursor = e.GetPosition(Viewport); var old = Scale.ScaleX; var next = Math.Max(0.02, Math.Min(64, old * (e.Delta > 0 ? 1.2 : 1 / 1.2)));
            var imageX = (cursor.X - _offsetX) / old; var imageY = (cursor.Y - _offsetY) / old; Scale.ScaleX = Scale.ScaleY = next; SetOffset(cursor.X - imageX * next, cursor.Y - imageY * next); UpdateInfo(cursor); e.Handled = true;
        }
        private void Viewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (Source == null) return; if (e.ClickCount == 2) { Fit(); e.Handled = true; return; } _fitMode = false; _dragging = true; _dragStart = e.GetPosition(Viewport); _startX = _offsetX; _startY = _offsetY; Viewport.CaptureMouse(); }
        private void Viewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) { _dragging = false; Viewport.ReleaseMouseCapture(); }
        private void Viewport_MouseMove(object sender, MouseEventArgs e)
        {
            var current = e.GetPosition(Viewport); if (_dragging) SetOffset(_startX + current.X - _dragStart.X, _startY + current.Y - _dragStart.Y);
            UpdateInfo(current);
        }
        private void Viewport_MouseLeave(object sender, MouseEventArgs e) { if (!_dragging) UpdateInfo(null); }
        private void Fit_Click(object sender, RoutedEventArgs e) { Fit(); }
        private void Actual_Click(object sender, RoutedEventArgs e) { if (Source == null) return; _fitMode = false; Scale.ScaleX = Scale.ScaleY = 1; SetOffset((Viewport.ActualWidth - Source.PixelWidth) / 2, (Viewport.ActualHeight - Source.PixelHeight) / 2); UpdateInfo(null); }
        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (Source == null)
            {
                MessageBox.Show(Window.GetWindow(this), "当前没有可保存的图像。", "保存图像", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            var dialog = new SaveFileDialog
            {
                Title = "保存图像",
                FileName = "Image_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"),
                DefaultExt = ".png",
                AddExtension = true,
                Filter = "PNG 图像 (*.png)|*.png|BMP 图像 (*.bmp)|*.bmp|JPEG 图像 (*.jpg;*.jpeg)|*.jpg;*.jpeg|TIFF 图像 (*.tif;*.tiff)|*.tif;*.tiff"
            };
            if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
            try
            {
                BitmapEncoder encoder;
                switch ((System.IO.Path.GetExtension(dialog.FileName) ?? string.Empty).ToLowerInvariant())
                {
                    case ".bmp": encoder = new BmpBitmapEncoder(); break;
                    case ".jpg":
                    case ".jpeg": encoder = new JpegBitmapEncoder { QualityLevel = 95 }; break;
                    case ".tif":
                    case ".tiff": encoder = new TiffBitmapEncoder(); break;
                    default: encoder = new PngBitmapEncoder(); break;
                }
                encoder.Frames.Add(BitmapFrame.Create(Source));
                using (var stream = File.Create(dialog.FileName)) encoder.Save(stream);
            }
            catch (Exception ex)
            {
                MessageBox.Show(Window.GetWindow(this), ex.Message, "保存图像失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void Fit()
        {
            if (Source == null || Viewport.ActualWidth <= 0 || Viewport.ActualHeight <= 0) return;
            _fitMode = true; var scale = Math.Min(Viewport.ActualWidth / Source.PixelWidth, Viewport.ActualHeight / Source.PixelHeight); Scale.ScaleX = Scale.ScaleY = Math.Max(0.02, scale); SetOffset((Viewport.ActualWidth - Source.PixelWidth * Scale.ScaleX) / 2, (Viewport.ActualHeight - Source.PixelHeight * Scale.ScaleY) / 2); UpdateInfo(null);
        }
        private void UpdateInfo(Point? point)
        {
            var prefix = string.Format("Zoom: {0:0.0}%", Scale.ScaleX * 100); if (Source == null || point == null) { PixelInfo.Text = "X: --  Y: --  Gray: --  " + prefix; return; }
            var x = (int)Math.Floor((point.Value.X - _offsetX) / Scale.ScaleX); var y = (int)Math.Floor((point.Value.Y - _offsetY) / Scale.ScaleY);
            if (x < 0 || y < 0 || x >= Source.PixelWidth || y >= Source.PixelHeight) { PixelInfo.Text = "X: --  Y: --  Gray: --  " + prefix; return; }
            try
            {
                var bpp = Source.Format.BitsPerPixel; var bytes = Math.Max(1, (bpp + 7) / 8); var pixel = new byte[bytes]; Source.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, bytes, 0);
                var gray = bytes >= 3 ? (int)Math.Round(pixel[2] * 0.299 + pixel[1] * 0.587 + pixel[0] * 0.114) : pixel[0]; PixelInfo.Text = string.Format("X: {0}  Y: {1}  Gray: {2}  {3}", x, y, gray, prefix);
            }
            catch { PixelInfo.Text = string.Format("X: {0}  Y: {1}  Gray: --  {2}", x, y, prefix); }
        }

        private void SetOffset(double x, double y)
        {
            _offsetX = x; _offsetY = y; Canvas.SetLeft(Scene, x); Canvas.SetTop(Scene, y);
        }
    }
}
