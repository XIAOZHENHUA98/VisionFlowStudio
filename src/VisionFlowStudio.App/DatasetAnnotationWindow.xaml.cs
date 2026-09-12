using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rectangle = System.Windows.Shapes.Rectangle;
using Polygon = System.Windows.Shapes.Polygon;
using Ellipse = System.Windows.Shapes.Ellipse;
using VisionFlowStudio.Core;
using VisionFlowStudio.DeepLearning;
using WinForms = System.Windows.Forms;

namespace VisionFlowStudio.App
{
    public partial class DatasetAnnotationWindow : Window
    {
        private readonly ObservableCollection<AnnotationImageItem> _images = new ObservableCollection<AnnotationImageItem>();
        private readonly ObservableCollection<string> _classes = new ObservableCollection<string>();
        private readonly Stack<AnnotationSnapshot> _undo = new Stack<AnnotationSnapshot>();
        private readonly Stack<AnnotationSnapshot> _redo = new Stack<AnnotationSnapshot>();
        private string _rootDirectory;
        private AnnotationImageItem _currentItem;
        private AnnotationImage _document;
        private AnnotationBox _selectedBox;
        private AnnotationBox _editingBox;
        private AnnotationBox _editingStart;
        private Point _startPoint;
        private EditMode _editMode;
        private double _zoom = 1;
        private bool _dirty;
        private bool _loading;
        private string _taskType = YoloTaskTypes.Detection;
        private readonly List<AnnotationPoint> _draftPoints = new List<AnnotationPoint>();
        private object _selectedAnnotation;
        private AnnotationPose _activePose;
        private bool _drawingPoseBox;
        private bool _isPanning;
        private Point _panStart;
        private double _panHorizontalOffset;
        private double _panVerticalOffset;

        public DatasetAnnotationWindow() : this(YoloTaskTypes.Detection) { }

        public DatasetAnnotationWindow(string initialTask)
        {
            InitializeComponent();
            ImageList.ItemsSource = _images;
            ClassList.ItemsSource = _classes;
            BoxList.ItemsSource = null;
            _taskType = YoloTaskTypes.Normalize(initialTask);
            if (_taskType == YoloTaskTypes.Auto) _taskType = YoloTaskTypes.Detection;
            TaskCombo.SelectedValue = _taskType;
            Closing += delegate { if (!_loading) SaveCurrent(false); };
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new WinForms.FolderBrowserDialog { Description = "选择需要标注的图片文件夹", ShowNewFolderButton = false })
            {
                if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;
                SaveCurrent(false);
                LoadFolder(dialog.SelectedPath);
            }
        }

        private void LoadFolder(string directory)
        {
            _loading = true;
            try
            {
                _rootDirectory = directory;
                _images.Clear(); _classes.Clear();
                var classFile = Path.Combine(directory, "classes.txt");
                if (File.Exists(classFile)) foreach (var line in File.ReadAllLines(classFile).Where(x => !string.IsNullOrWhiteSpace(x))) _classes.Add(line.Trim());
                if (_classes.Count == 0) _classes.Add("defect");
                ClassList.SelectedIndex = 0;

                var extensions = new HashSet<string>(new[] { ".bmp", ".png", ".jpg", ".jpeg", ".tif", ".tiff" }, StringComparer.OrdinalIgnoreCase);
                foreach (var path in Directory.EnumerateFiles(directory).Where(x => extensions.Contains(Path.GetExtension(x))).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    var item = new AnnotationImageItem { ImagePath = path, AnnotationPath = FindAnnotationPath(directory, path) };
                    item.UpdateStatus(ReadStatus(item.AnnotationPath));
                    _images.Add(item);
                }
                StatusText.Text = _images.Count == 0 ? "文件夹中没有支持的图片" : "共 " + _images.Count + " 张图片";
            }
            finally { _loading = false; }
            if (_images.Count > 0) ImageList.SelectedIndex = 0;
        }

        private void ImageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loading) return;
            var next = ImageList.SelectedItem as AnnotationImageItem;
            if (next == null || object.ReferenceEquals(next, _currentItem)) return;
            SaveCurrent(false);
            LoadImage(next);
        }

        private void LoadImage(AnnotationImageItem item)
        {
            _loading = true;
            try
            {
                _currentItem = item;
                var bitmap = LoadBitmap(item.ImagePath);
                ImageElement.Source = bitmap;
                var hasAnnotation = File.Exists(item.AnnotationPath);
                _document = AnnotationStore.LoadLabelMe(item.AnnotationPath, item.ImagePath);
                if (!hasAnnotation || YoloTaskTypes.Normalize(_document.TaskType) == YoloTaskTypes.Auto) _document.TaskType = _taskType;
                else _taskType = YoloTaskTypes.Normalize(_document.TaskType);
                _document.ImagePath = item.ImagePath;
                if (_document.Width <= 0) _document.Width = bitmap.PixelWidth;
                if (_document.Height <= 0) _document.Height = bitmap.PixelHeight;
                _selectedBox = null; _selectedAnnotation = null; _editingBox = null; _activePose = null; _draftPoints.Clear(); _undo.Clear(); _redo.Clear(); _dirty = false; _zoom = 1;
                NegativeCheck.IsChecked = _document.IsNegative;
                TaskCombo.SelectedValue = _taskType;
                KeypointNamesText.Text = string.Join(",", _document.KeypointNames ?? new List<string>());
                RefreshAnnotationList();
                FitImage();
                Redraw();
                UpdateStatus();
            }
            catch (Exception ex) { _document = null; _currentItem = null; MessageBox.Show(this, ex.Message, "打开图片失败", MessageBoxButton.OK, MessageBoxImage.Error); }
            finally { _loading = false; }
        }

        private void Save_Click(object sender, RoutedEventArgs e) { SaveCurrent(true); }

        private void SaveCurrent(bool markReviewed)
        {
            if (_document == null || _currentItem == null || string.IsNullOrWhiteSpace(_rootDirectory)) return;
            if (!_dirty && !markReviewed) return;
            try
            {
                if (markReviewed || _dirty) _document.IsReviewed = true;
                _document.TaskType = _taskType;
                _document.KeypointNames = ParseKeypointNames();
                Directory.CreateDirectory(Path.GetDirectoryName(_currentItem.AnnotationPath));
                AnnotationStore.SaveLabelMe(_currentItem.AnnotationPath, _document);
                if (_taskType != YoloTaskTypes.Classification)
                {
                    var labelPath = Path.Combine(_rootDirectory, "labels", Path.GetFileNameWithoutExtension(_currentItem.ImagePath) + ".txt");
                    AnnotationStore.SaveYoloTaskLabel(labelPath, _document, _classes, _taskType, _document.KeypointNames);
                }
                File.WriteAllLines(Path.Combine(_rootDirectory, "classes.txt"), _classes);
                _dirty = false;
                _currentItem.UpdateStatus(_document.IsNegative ? AnnotationStatus.Negative : AnnotationStatus.Reviewed);
                ImageList.Items.Refresh();
                UpdateStatus();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "保存标注失败", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void Previous_Click(object sender, RoutedEventArgs e) { if (ImageList.SelectedIndex > 0) ImageList.SelectedIndex--; }
        private void Next_Click(object sender, RoutedEventArgs e) { if (ImageList.SelectedIndex >= 0 && ImageList.SelectedIndex + 1 < _images.Count) ImageList.SelectedIndex++; }

        private void Scene_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_document == null || _document.IsNegative) return;
            Scene.Focus();
            var point = ToImagePoint(e.GetPosition(Scene));
            if (_taskType == YoloTaskTypes.Classification)
            {
                AssignSelectedClass(); e.Handled = true; return;
            }
            if (_taskType == YoloTaskTypes.Segmentation || _taskType == YoloTaskTypes.OrientedBoundingBox)
            {
                PushUndo();
                _draftPoints.Add(new AnnotationPoint { X = point.X, Y = point.Y });
                var complete = _taskType == YoloTaskTypes.OrientedBoundingBox ? _draftPoints.Count == 4 : e.ClickCount >= 2 && _draftPoints.Count >= 3;
                if (complete)
                {
                    var label = SelectedClass();
                    if (_taskType == YoloTaskTypes.OrientedBoundingBox)
                        _document.OrientedBoxes.Add(new AnnotationObb { Label = label, Points = _draftPoints.Select(x => x.Clone()).ToList() });
                    else
                        _document.Polygons.Add(new AnnotationPolygon { Label = label, Points = _draftPoints.Select(x => x.Clone()).ToList() });
                    _draftPoints.Clear(); RefreshAnnotationList();
                }
                _dirty = true; Redraw(); UpdateStatus(); e.Handled = true; return;
            }
            if (_taskType == YoloTaskTypes.Pose && _activePose != null)
            {
                var names = ParseKeypointNames();
                if (names.Count == 0) { MessageBox.Show(this, "请先填写关键点名称。", "关键点标注", MessageBoxButton.OK, MessageBoxImage.Information); return; }
                PushUndo();
                var index = _activePose.Keypoints.Count;
                _activePose.Keypoints.Add(new AnnotationPoint { X = point.X, Y = point.Y, Name = index < names.Count ? names[index] : "point_" + index, Visibility = 2 });
                if (_activePose.Keypoints.Count >= names.Count) _activePose = null;
                _dirty = true; RefreshAnnotationList(); Redraw(); UpdateStatus(); e.Handled = true; return;
            }
            var hit = HitTestBox(point);
            PushUndo();
            _startPoint = point;
            if (hit != null)
            {
                _selectedBox = hit; _editingBox = hit; _editingStart = hit.Clone();
                _editMode = IsResizeHit(hit, point) ? EditMode.Resize : EditMode.Move;
            }
            else
            {
                var label = ClassList.SelectedItem as string ?? _classes.FirstOrDefault();
                if (string.IsNullOrWhiteSpace(label)) { MessageBox.Show(this, "请先添加并选择缺陷类别。"); return; }
                _editingBox = new AnnotationBox { Label = label, X = point.X, Y = point.Y };
                _drawingPoseBox = _taskType == YoloTaskTypes.Pose;
                if (!_drawingPoseBox) _document.Boxes.Add(_editingBox);
                _selectedBox = _editingBox; _editingStart = _editingBox.Clone(); _editMode = EditMode.Draw;
            }
            _dirty = true;
            Scene.CaptureMouse();
            Redraw();
            e.Handled = true;
        }

        private void Scene_MouseMove(object sender, MouseEventArgs e)
        {
            if (_document == null) return;
            var point = ToImagePoint(e.GetPosition(Scene));
            CoordinateText.Text = string.Format("X: {0:0.0}  Y: {1:0.0}  Zoom: {2:0}%", point.X, point.Y, _zoom * 100);
            if (_editingBox == null || e.LeftButton != MouseButtonState.Pressed) return;
            if (_editMode == EditMode.Draw)
            {
                _editingBox.X = Math.Min(_startPoint.X, point.X); _editingBox.Y = Math.Min(_startPoint.Y, point.Y);
                _editingBox.Width = Math.Abs(point.X - _startPoint.X); _editingBox.Height = Math.Abs(point.Y - _startPoint.Y);
            }
            else if (_editMode == EditMode.Move)
            {
                _editingBox.X = Clamp(_editingStart.X + point.X - _startPoint.X, 0, _document.Width - _editingStart.Width);
                _editingBox.Y = Clamp(_editingStart.Y + point.Y - _startPoint.Y, 0, _document.Height - _editingStart.Height);
            }
            else if (_editMode == EditMode.Resize)
            {
                _editingBox.Width = Math.Max(1, Math.Min(_document.Width - _editingBox.X, point.X - _editingBox.X));
                _editingBox.Height = Math.Max(1, Math.Min(_document.Height - _editingBox.Y, point.Y - _editingBox.Y));
            }
            Redraw();
        }

        private void Scene_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_drawingPoseBox)
            {
                if (_editingBox != null && _editingBox.Width >= 2 && _editingBox.Height >= 2)
                {
                    _activePose = new AnnotationPose { Label = _editingBox.Label, Box = _editingBox.Clone() };
                    _document.Poses.Add(_activePose); _selectedAnnotation = _activePose;
                    StatusText.Text = "对象框已建立，请按关键点名称顺序依次点击。";
                }
                _drawingPoseBox = false; _editingBox = null; _editingStart = null; _editMode = EditMode.None;
                Scene.ReleaseMouseCapture(); RefreshAnnotationList(); Redraw(); return;
            }
            if (_editingBox != null && (_editingBox.Width < 2 || _editingBox.Height < 2))
            {
                _document.Boxes.Remove(_editingBox); _selectedBox = null;
            }
            _editingBox = null; _editingStart = null; _editMode = EditMode.None;
            Scene.ReleaseMouseCapture();
            RefreshBoxList(); Redraw(); UpdateStatus();
        }

        private void ImageScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (_document == null) return;
            var scenePoint = e.GetPosition(Scene);
            var viewportPoint = e.GetPosition(ImageScroll);
            ZoomAroundPoint(_zoom * (e.Delta > 0 ? 1.15 : 1 / 1.15), scenePoint, viewportPoint);
            e.Handled = true;
        }

        private void ImageScroll_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_document == null || e.LeftButton == MouseButtonState.Pressed) return;
            _isPanning = true;
            _panStart = e.GetPosition(ImageScroll);
            _panHorizontalOffset = ImageScroll.HorizontalOffset;
            _panVerticalOffset = ImageScroll.VerticalOffset;
            ImageScroll.Cursor = Cursors.SizeAll;
            ImageScroll.CaptureMouse();
            e.Handled = true;
        }

        private void ImageScroll_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isPanning) return;
            if (e.RightButton != MouseButtonState.Pressed) { EndPan(); return; }
            var point = e.GetPosition(ImageScroll);
            ImageScroll.ScrollToHorizontalOffset(_panHorizontalOffset + _panStart.X - point.X);
            ImageScroll.ScrollToVerticalOffset(_panVerticalOffset + _panStart.Y - point.Y);
            e.Handled = true;
        }

        private void ImageScroll_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isPanning) return;
            EndPan();
            e.Handled = true;
        }

        private void ImageScroll_LostMouseCapture(object sender, MouseEventArgs e)
        {
            if (!_isPanning) return;
            _isPanning = false;
            ImageScroll.Cursor = Cursors.Arrow;
        }

        private void EndPan()
        {
            _isPanning = false;
            ImageScroll.Cursor = Cursors.Arrow;
            if (ImageScroll.IsMouseCaptured) ImageScroll.ReleaseMouseCapture();
        }

        private void ZoomAroundPoint(double targetZoom, Point scenePoint, Point viewportPoint)
        {
            var oldZoom = _zoom;
            _zoom = Clamp(targetZoom, 0.05, 12);
            if (Math.Abs(_zoom - oldZoom) < 0.000001) return;
            var scale = _zoom / oldZoom;
            ApplyZoom();
            Redraw();
            ImageScroll.UpdateLayout();
            ImageScroll.ScrollToHorizontalOffset(scenePoint.X * scale - viewportPoint.X);
            ImageScroll.ScrollToVerticalOffset(scenePoint.Y * scale - viewportPoint.Y);
        }

        private void FitImage_Click(object sender, RoutedEventArgs e)
        {
            FitImage();
            Redraw();
        }

        private void ActualSize_Click(object sender, RoutedEventArgs e)
        {
            if (_document == null) return;
            var viewportPoint = new Point(ImageScroll.ViewportWidth / 2, ImageScroll.ViewportHeight / 2);
            var scenePoint = ImageScroll.TranslatePoint(viewportPoint, Scene);
            ZoomAroundPoint(1, scenePoint, viewportPoint);
        }

        private void FitImage()
        {
            if (_document == null) return;
            var availableWidth = Math.Max(100, ImageScroll.ViewportWidth - 20);
            var availableHeight = Math.Max(100, ImageScroll.ViewportHeight - 20);
            if (double.IsNaN(availableWidth) || availableWidth <= 100) availableWidth = 760;
            if (double.IsNaN(availableHeight) || availableHeight <= 100) availableHeight = 560;
            _zoom = Math.Min(1, Math.Min(availableWidth / _document.Width, availableHeight / _document.Height));
            ApplyZoom();
            ImageScroll.UpdateLayout();
            ImageScroll.ScrollToHorizontalOffset(0);
            ImageScroll.ScrollToVerticalOffset(0);
        }

        private void ApplyZoom()
        {
            if (_document == null) return;
            Scene.Width = _document.Width * _zoom; Scene.Height = _document.Height * _zoom;
            ImageElement.Width = Scene.Width; ImageElement.Height = Scene.Height;
            Overlay.Width = Scene.Width; Overlay.Height = Scene.Height;
            CoordinateText.Text = string.Format("X: --  Y: --  Zoom: {0:0}%", _zoom * 100);
        }

        private void Redraw()
        {
            Overlay.Children.Clear();
            if (_document == null) return;
            foreach (var box in _document.Boxes)
            {
                var selected = object.ReferenceEquals(box, _selectedBox);
                var rectangle = new Rectangle
                {
                    Width = Math.Max(1, box.Width * _zoom), Height = Math.Max(1, box.Height * _zoom),
                    Stroke = selected ? Brushes.Yellow : Brushes.LimeGreen, StrokeThickness = selected ? 3 : 2,
                    Fill = selected ? new SolidColorBrush(Color.FromArgb(28, 255, 235, 59)) : Brushes.Transparent
                };
                Canvas.SetLeft(rectangle, box.X * _zoom); Canvas.SetTop(rectangle, box.Y * _zoom); Overlay.Children.Add(rectangle);
                var tag = new Border { Background = selected ? Brushes.Goldenrod : Brushes.SeaGreen, Padding = new Thickness(4, 1, 4, 1), Child = new TextBlock { Text = box.Label, Foreground = Brushes.White, FontSize = 12 } };
                Canvas.SetLeft(tag, box.X * _zoom); Canvas.SetTop(tag, Math.Max(0, box.Y * _zoom - 20)); Overlay.Children.Add(tag);
                if (selected)
                {
                    var handle = new Rectangle { Width = 10, Height = 10, Fill = Brushes.Yellow };
                    Canvas.SetLeft(handle, (box.X + box.Width) * _zoom - 5); Canvas.SetTop(handle, (box.Y + box.Height) * _zoom - 5); Overlay.Children.Add(handle);
                }
            }
            foreach (var polygon in _document.Polygons) DrawPolygon(polygon.Points, Brushes.LimeGreen, polygon.Label, object.ReferenceEquals(polygon, _selectedAnnotation));
            foreach (var obb in _document.OrientedBoxes) DrawPolygon(obb.Points, Brushes.Orange, obb.Label, object.ReferenceEquals(obb, _selectedAnnotation));
            foreach (var pose in _document.Poses)
            {
                DrawBox(pose.Box, Brushes.DeepSkyBlue, pose.Label, object.ReferenceEquals(pose, _selectedAnnotation));
                foreach (var point in pose.Keypoints)
                {
                    var dot = new Ellipse { Width = 9, Height = 9, Fill = Brushes.Yellow, Stroke = Brushes.Black, StrokeThickness = 1 };
                    Canvas.SetLeft(dot, point.X * _zoom - 4.5); Canvas.SetTop(dot, point.Y * _zoom - 4.5); Overlay.Children.Add(dot);
                    var name = new TextBlock { Text = point.Name, Foreground = Brushes.Yellow, FontSize = 11 };
                    Canvas.SetLeft(name, point.X * _zoom + 5); Canvas.SetTop(name, point.Y * _zoom - 8); Overlay.Children.Add(name);
                }
            }
            if (_drawingPoseBox && _editingBox != null) DrawBox(_editingBox, Brushes.DeepSkyBlue, _editingBox.Label, true);
            if (_draftPoints.Count > 0) DrawPolyline(_draftPoints, Brushes.Yellow);
            if (_taskType == YoloTaskTypes.Classification && !string.IsNullOrWhiteSpace(_document.ImageClassLabel))
            {
                var tag = new Border { Background = Brushes.DarkCyan, Padding = new Thickness(8, 4, 8, 4), Child = new TextBlock { Text = "分类：" + _document.ImageClassLabel, Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeights.SemiBold } };
                Canvas.SetLeft(tag, 12); Canvas.SetTop(tag, 12); Overlay.Children.Add(tag);
            }
        }

        private void DrawBox(AnnotationBox box, Brush stroke, string label, bool selected)
        {
            if (box == null) return;
            var rectangle = new Rectangle { Width = Math.Max(1, box.Width * _zoom), Height = Math.Max(1, box.Height * _zoom), Stroke = selected ? Brushes.Yellow : stroke, StrokeThickness = selected ? 3 : 2, Fill = Brushes.Transparent };
            Canvas.SetLeft(rectangle, box.X * _zoom); Canvas.SetTop(rectangle, box.Y * _zoom); Overlay.Children.Add(rectangle);
            var tag = new TextBlock { Text = label, Foreground = stroke, FontWeight = FontWeights.SemiBold };
            Canvas.SetLeft(tag, box.X * _zoom); Canvas.SetTop(tag, Math.Max(0, box.Y * _zoom - 18)); Overlay.Children.Add(tag);
        }

        private void DrawPolygon(IList<AnnotationPoint> points, Brush stroke, string label, bool selected)
        {
            if (points == null || points.Count < 2) return;
            var polygon = new Polygon { Stroke = selected ? Brushes.Yellow : stroke, StrokeThickness = selected ? 3 : 2, Fill = new SolidColorBrush(Color.FromArgb(24, 50, 205, 50)), Points = new PointCollection(points.Select(x => new Point(x.X * _zoom, x.Y * _zoom))) };
            Overlay.Children.Add(polygon);
            var tag = new TextBlock { Text = label, Foreground = stroke, FontWeight = FontWeights.SemiBold };
            Canvas.SetLeft(tag, points.Min(x => x.X) * _zoom); Canvas.SetTop(tag, Math.Max(0, points.Min(x => x.Y) * _zoom - 18)); Overlay.Children.Add(tag);
        }

        private void DrawPolyline(IList<AnnotationPoint> points, Brush stroke)
        {
            var line = new System.Windows.Shapes.Polyline { Stroke = stroke, StrokeThickness = 2, Points = new PointCollection(points.Select(x => new Point(x.X * _zoom, x.Y * _zoom))) };
            Overlay.Children.Add(line);
            foreach (var point in points)
            {
                var dot = new Ellipse { Width = 7, Height = 7, Fill = stroke };
                Canvas.SetLeft(dot, point.X * _zoom - 3.5); Canvas.SetTop(dot, point.Y * _zoom - 3.5); Overlay.Children.Add(dot);
            }
        }

        private AnnotationBox HitTestBox(Point point)
        {
            if (_taskType != YoloTaskTypes.Detection) return null;
            var tolerance = 5 / Math.Max(0.05, _zoom);
            return _document.Boxes.Reverse().FirstOrDefault(x => point.X >= x.X - tolerance && point.X <= x.X + x.Width + tolerance && point.Y >= x.Y - tolerance && point.Y <= x.Y + x.Height + tolerance);
        }

        private bool IsResizeHit(AnnotationBox box, Point point)
        {
            var tolerance = 12 / Math.Max(0.05, _zoom);
            return Math.Abs(point.X - (box.X + box.Width)) <= tolerance && Math.Abs(point.Y - (box.Y + box.Height)) <= tolerance;
        }

        private void BoxList_SelectionChanged(object sender, SelectionChangedEventArgs e) { _selectedAnnotation = BoxList.SelectedItem; _selectedBox = _selectedAnnotation as AnnotationBox; Redraw(); }
        private void DeleteBox_Click(object sender, RoutedEventArgs e) { DeleteSelectedBox(); }
        private void DeleteSelectedBox()
        {
            if (_document == null || _selectedAnnotation == null) return;
            PushUndo();
            if (_taskType == YoloTaskTypes.Classification) _document.ImageClassLabel = string.Empty;
            var box = _selectedAnnotation as AnnotationBox; if (box != null) _document.Boxes.Remove(box);
            var polygon = _selectedAnnotation as AnnotationPolygon; if (polygon != null) _document.Polygons.Remove(polygon);
            var pose = _selectedAnnotation as AnnotationPose; if (pose != null) _document.Poses.Remove(pose);
            var obb = _selectedAnnotation as AnnotationObb; if (obb != null) _document.OrientedBoxes.Remove(obb);
            _selectedBox = null; _selectedAnnotation = null; _activePose = null; _dirty = true; RefreshAnnotationList(); Redraw(); UpdateStatus();
        }

        private void AddClass_Click(object sender, RoutedEventArgs e)
        {
            var value = (NewClassText.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(value) || _classes.Any(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase))) return;
            _classes.Add(value); ClassList.SelectedItem = value; NewClassText.Clear(); SaveClasses();
        }

        private void DeleteClass_Click(object sender, RoutedEventArgs e)
        {
            var value = ClassList.SelectedItem as string;
            if (value == null) return;
            if (_document != null && (_document.Boxes.Any(x => string.Equals(x.Label, value, StringComparison.OrdinalIgnoreCase)) ||
                _document.Polygons.Any(x => string.Equals(x.Label, value, StringComparison.OrdinalIgnoreCase)) ||
                _document.Poses.Any(x => string.Equals(x.Label, value, StringComparison.OrdinalIgnoreCase)) ||
                _document.OrientedBoxes.Any(x => string.Equals(x.Label, value, StringComparison.OrdinalIgnoreCase))))
            {
                MessageBox.Show(this, "当前图片仍有该类别的标注，不能删除。", "删除类别", MessageBoxButton.OK, MessageBoxImage.Information); return;
            }
            _classes.Remove(value); if (_classes.Count == 0) _classes.Add("defect"); ClassList.SelectedIndex = 0; SaveClasses();
        }

        private void SaveClasses() { if (!string.IsNullOrWhiteSpace(_rootDirectory)) File.WriteAllLines(Path.Combine(_rootDirectory, "classes.txt"), _classes); }

        private void NegativeCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading || _document == null) return;
            var isNegative = NegativeCheck.IsChecked == true;
            var annotationCount = _document.Boxes.Count + _document.Polygons.Count + _document.Poses.Count + _document.OrientedBoxes.Count;
            if (isNegative && annotationCount > 0 && MessageBox.Show(this, "标记为负样本会清空当前图片的全部标注，是否继续？", "负样本", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                _loading = true; NegativeCheck.IsChecked = false; _loading = false; return;
            }
            PushUndo(); if (isNegative) { _document.Boxes.Clear(); _document.Polygons.Clear(); _document.Poses.Clear(); _document.OrientedBoxes.Clear(); }
            _document.IsNegative = isNegative; _dirty = true; _selectedBox = null; _selectedAnnotation = null; RefreshAnnotationList(); Redraw(); UpdateStatus();
        }

        private void Undo_Click(object sender, RoutedEventArgs e) { Undo(); }
        private void Redo_Click(object sender, RoutedEventArgs e) { Redo(); }
        private void Undo()
        {
            if (_document == null || _undo.Count == 0) return;
            _redo.Push(CaptureSnapshot()); ApplySnapshot(_undo.Pop());
        }
        private void Redo()
        {
            if (_document == null || _redo.Count == 0) return;
            _undo.Push(CaptureSnapshot()); ApplySnapshot(_redo.Pop());
        }
        private void PushUndo() { if (_document == null) return; _undo.Push(CaptureSnapshot()); _redo.Clear(); while (_undo.Count > 50) TrimOldest(_undo); }
        private AnnotationSnapshot CaptureSnapshot() { return new AnnotationSnapshot
        {
            Boxes = CloneBoxes(_document.Boxes), Polygons = _document.Polygons.Select(x => x.Clone()).ToList(), Poses = _document.Poses.Select(x => x.Clone()).ToList(),
            OrientedBoxes = _document.OrientedBoxes.Select(x => x.Clone()).ToList(), ImageClassLabel = _document.ImageClassLabel, IsNegative = _document.IsNegative
        }; }
        private void ApplySnapshot(AnnotationSnapshot snapshot)
        {
            _document.Boxes = snapshot.Boxes; _document.Polygons = snapshot.Polygons; _document.Poses = snapshot.Poses; _document.OrientedBoxes = snapshot.OrientedBoxes;
            _document.ImageClassLabel = snapshot.ImageClassLabel; _document.IsNegative = snapshot.IsNegative; _selectedBox = null; _selectedAnnotation = null; _activePose = null; _dirty = true;
            _loading = true; NegativeCheck.IsChecked = snapshot.IsNegative; _loading = false; RefreshAnnotationList(); Redraw(); UpdateStatus();
        }
        private static List<AnnotationBox> CloneBoxes(IEnumerable<AnnotationBox> source) { return source.Select(x => x.Clone()).ToList(); }
        private static void TrimOldest(Stack<AnnotationSnapshot> stack) { var values = stack.Reverse().Skip(1).ToArray(); stack.Clear(); foreach (var value in values) stack.Push(value); }

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_rootDirectory)) return;
            SaveCurrent(true);
            using (var dialog = new WinForms.FolderBrowserDialog { Description = "选择YOLO数据集输出目录", ShowNewFolderButton = true })
            {
                if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;
                try
                {
                    var documents = _images.Where(x => File.Exists(x.AnnotationPath)).Select(x => AnnotationStore.LoadLabelMe(x.AnnotationPath, x.ImagePath)).ToList();
                    AnnotationStore.ExportYoloDataset(documents, _classes, dialog.SelectedPath, 0.2, _taskType, ParseKeypointNames());
                    var structure = _taskType == YoloTaskTypes.Classification ? "train/val 类别目录" : "images、labels、classes.txt 和 data.yaml";
                    MessageBox.Show(this, "YOLO " + _taskType + " 数据集导出完成。已生成 " + structure + "。", "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error); }
            }
        }

        private void TaskCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var next = YoloTaskTypes.Normalize(TaskCombo == null ? null : TaskCombo.SelectedValue as string);
            if (next == YoloTaskTypes.Auto) return;
            _taskType = next; _draftPoints.Clear(); _activePose = null; _selectedAnnotation = null; _selectedBox = null;
            if (_document != null) { _document.TaskType = next; _dirty = true; }
            if (AssignClassButton != null) AssignClassButton.Visibility = next == YoloTaskTypes.Classification ? Visibility.Visible : Visibility.Collapsed;
            if (KeypointNamesText != null) KeypointNamesText.Visibility = next == YoloTaskTypes.Pose ? Visibility.Visible : Visibility.Collapsed;
            if (AnnotationListTitle != null) AnnotationListTitle.Text = next == YoloTaskTypes.Detection ? "矩形标注" : next == YoloTaskTypes.Segmentation ? "分割多边形（双击结束）" : next == YoloTaskTypes.Classification ? "图片分类" : next == YoloTaskTypes.Pose ? "关键点对象" : "旋转框（依次点4角）";
            RefreshAnnotationList(); Redraw(); UpdateStatus();
        }

        private void AssignClass_Click(object sender, RoutedEventArgs e) { AssignSelectedClass(); }
        private void AssignSelectedClass()
        {
            if (_document == null) return;
            PushUndo(); _document.ImageClassLabel = SelectedClass(); _document.IsNegative = false; NegativeCheck.IsChecked = false; _dirty = true; RefreshAnnotationList(); Redraw(); UpdateStatus();
        }

        private void KeypointNamesText_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_document == null) return;
            _document.KeypointNames = ParseKeypointNames(); _dirty = true;
        }

        private List<string> ParseKeypointNames()
        {
            return (KeypointNamesText == null ? string.Empty : KeypointNamesText.Text ?? string.Empty)
                .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private string SelectedClass()
        {
            var value = ClassList.SelectedItem as string ?? _classes.FirstOrDefault();
            if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("请先添加并选择类别。");
            return value;
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.S) { SaveCurrent(true); e.Handled = true; }
            else if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.Z) { Undo(); e.Handled = true; }
            else if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.Y) { Redo(); e.Handled = true; }
            else if (e.Key == Key.Delete) { DeleteSelectedBox(); e.Handled = true; }
            else if (e.Key == Key.F && !(Keyboard.FocusedElement is TextBox)) { FitImage_Click(sender, e); e.Handled = true; }
            else if (e.Key == Key.A && !(Keyboard.FocusedElement is TextBox)) { Previous_Click(sender, e); e.Handled = true; }
            else if (e.Key == Key.D && !(Keyboard.FocusedElement is TextBox)) { Next_Click(sender, e); e.Handled = true; }
        }

        private void RefreshBoxList() { RefreshAnnotationList(); }
        private void RefreshAnnotationList()
        {
            if (_document == null || BoxList == null) return;
            BoxList.ItemsSource = null;
            if (_taskType == YoloTaskTypes.Detection) BoxList.ItemsSource = _document.Boxes;
            else if (_taskType == YoloTaskTypes.Segmentation) BoxList.ItemsSource = _document.Polygons;
            else if (_taskType == YoloTaskTypes.Pose) BoxList.ItemsSource = _document.Poses;
            else if (_taskType == YoloTaskTypes.OrientedBoundingBox) BoxList.ItemsSource = _document.OrientedBoxes;
            else if (string.IsNullOrWhiteSpace(_document.ImageClassLabel)) BoxList.ItemsSource = new List<string>();
            else BoxList.ItemsSource = new[] { _document.ImageClassLabel };
            BoxList.SelectedItem = _selectedAnnotation;
        }
        private void UpdateStatus()
        {
            if (_document == null || StatusText == null) return;
            var count = _taskType == YoloTaskTypes.Detection ? _document.Boxes.Count : _taskType == YoloTaskTypes.Segmentation ? _document.Polygons.Count :
                _taskType == YoloTaskTypes.Pose ? _document.Poses.Count : _taskType == YoloTaskTypes.OrientedBoundingBox ? _document.OrientedBoxes.Count : (string.IsNullOrWhiteSpace(_document.ImageClassLabel) ? 0 : 1);
            StatusText.Text = string.Format("{0}  |  {1}×{2}  |  {3}  {4}个标注  |  {5}", Path.GetFileName(_document.ImagePath), _document.Width, _document.Height, _taskType, count, _document.IsNegative ? "负样本" : (_document.IsReviewed ? "已标注" : "未标注"));
        }
        private Point ToImagePoint(Point point) { return new Point(Clamp(point.X / _zoom, 0, _document.Width), Clamp(point.Y / _zoom, 0, _document.Height)); }
        private static double Clamp(double value, double min, double max) { return Math.Max(min, Math.Min(max, value)); }
        private static BitmapImage LoadBitmap(string path) { var image = new BitmapImage(); using (var stream = File.OpenRead(path)) { image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = stream; image.EndInit(); image.Freeze(); } return image; }
        private static string FindAnnotationPath(string root, string imagePath) { var adjacent = Path.ChangeExtension(imagePath, ".json"); return File.Exists(adjacent) ? adjacent : Path.Combine(root, "annotations", Path.GetFileNameWithoutExtension(imagePath) + ".json"); }
        private static AnnotationStatus ReadStatus(string path) { if (!File.Exists(path)) return AnnotationStatus.Unreviewed; try { var value = AnnotationStore.LoadLabelMe(path, string.Empty); return value.IsNegative ? AnnotationStatus.Negative : AnnotationStatus.Reviewed; } catch { return AnnotationStatus.Invalid; } }

        private enum EditMode { None, Draw, Move, Resize }
        private enum AnnotationStatus { Unreviewed, Reviewed, Negative, Invalid }
        private sealed class AnnotationSnapshot
        {
            public List<AnnotationBox> Boxes { get; set; }
            public List<AnnotationPolygon> Polygons { get; set; }
            public List<AnnotationPose> Poses { get; set; }
            public List<AnnotationObb> OrientedBoxes { get; set; }
            public string ImageClassLabel { get; set; }
            public bool IsNegative { get; set; }
        }
        private sealed class AnnotationImageItem
        {
            public string ImagePath { get; set; }
            public string AnnotationPath { get; set; }
            public string DisplayText { get; private set; }
            public void UpdateStatus(AnnotationStatus status)
            {
                var prefix = status == AnnotationStatus.Negative ? "[负样本] " : status == AnnotationStatus.Reviewed ? "[已标注] " : status == AnnotationStatus.Invalid ? "[异常] " : "[未标注] ";
                DisplayText = prefix + Path.GetFileName(ImagePath);
            }
        }
    }
}

