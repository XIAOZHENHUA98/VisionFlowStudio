using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using WinForms = System.Windows.Forms;

namespace VisionFlowStudio.Trainer
{
    public partial class MainWindow : Window
    {
        private static readonly Regex AnsiEscapePattern = new Regex(@"\x1B(?:\[[0-?]*[ -/]*[@-~]|\][^\x07]*(?:\x07|\x1B\\))", RegexOptions.Compiled);
        private Process _worker;
        private string _operation = string.Empty;
        private string _resultFile = string.Empty;
        private string _lastModelPath = string.Empty;
        private string _lastPackagePath = string.Empty;
        private bool _cancelRequested;

        public MainWindow()
        {
            TrainerLocalization.Initialize(Environment.GetCommandLineArgs());
            InitializeComponent();
            TrainerLocalization.Apply(this);
            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            OutputFolderBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VisionFlowModels");
            PythonPathBox.Text = FindPython();
            var defaultModel = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ultralytics-8.3.205", "yolo11n.pt");
            if (File.Exists(defaultModel)) BaseModelBox.Text = defaultModel;
            ApplyCommandLine(Environment.GetCommandLineArgs());
            TrainerLocalization.Apply(this);
            AppendLog("训练中心已启动。训练工作将在独立Python进程中运行，不影响VisionFlow Studio主程序。", false);
        }

        private void ApplyCommandLine(string[] args)
        {
            for (var index = 1; index + 1 < args.Length; index++)
            {
                var value = args[index + 1];
                if (string.Equals(args[index], "--dataset", StringComparison.OrdinalIgnoreCase)) DatasetPathBox.Text = value;
                else if (string.Equals(args[index], "--model", StringComparison.OrdinalIgnoreCase)) BaseModelBox.Text = value;
                else if (string.Equals(args[index], "--python", StringComparison.OrdinalIgnoreCase)) PythonPathBox.Text = value;
                else if (string.Equals(args[index], "--result-file", StringComparison.OrdinalIgnoreCase)) _resultFile = value;
                else if (string.Equals(args[index], "--task", StringComparison.OrdinalIgnoreCase)) TaskBox.SelectedValue = value;
                else continue;
                index++;
            }
        }

        private static string FindPython()
        {
            var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var candidates = new[]
            {
                Path.Combine(user, ".conda", "envs", "yolo", "python.exe"),
                @"D:\Anaconda3\envs\yolo26\python.exe",
                @"D:\Anaconda3\python.exe",
                @"C:\Python314\python.exe"
            };
            foreach (var candidate in candidates) if (File.Exists(candidate)) return candidate;
            return "python.exe";
        }

        private void BrowsePython_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = TrainerLocalization.T("Python解释器 (python.exe)|python.exe|可执行文件 (*.exe)|*.exe"), CheckFileExists = true };
            if (dialog.ShowDialog(this) == true) PythonPathBox.Text = dialog.FileName;
        }

        private void BrowseDataset_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedTag(TaskBox, "detect") == "classify")
            {
                using (var folder = new WinForms.FolderBrowserDialog { Description = TrainerLocalization.T("选择包含 train/val 类别子目录的分类数据集根目录"), ShowNewFolderButton = false })
                {
                    if (Directory.Exists(DatasetPathBox.Text)) folder.SelectedPath = DatasetPathBox.Text;
                    if (folder.ShowDialog() == WinForms.DialogResult.OK) { DatasetPathBox.Text = folder.SelectedPath; RunNameBox.Text = new DirectoryInfo(folder.SelectedPath).Name; }
                }
                return;
            }
            var dialog = new OpenFileDialog { Filter = TrainerLocalization.T("YOLO数据集配置 (data.yaml;data.yml)|data.yaml;data.yml|YAML文件 (*.yaml;*.yml)|*.yaml;*.yml|所有文件 (*.*)|*.*"), CheckFileExists = true };
            if (dialog.ShowDialog(this) == true)
            {
                DatasetPathBox.Text = dialog.FileName;
                if (string.Equals(RunNameBox.Text, "DefectModel", StringComparison.OrdinalIgnoreCase)) RunNameBox.Text = new DirectoryInfo(Path.GetDirectoryName(dialog.FileName)).Name;
            }
        }

        private void BrowseBaseModel_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = TrainerLocalization.T("YOLO训练模型 (*.pt)|*.pt|所有文件 (*.*)|*.*"), CheckFileExists = true };
            if (dialog.ShowDialog(this) == true) BaseModelBox.Text = dialog.FileName;
        }

        private void BrowseOutput_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new WinForms.FolderBrowserDialog { Description = TrainerLocalization.T("选择训练结果和模型包输出目录"), ShowNewFolderButton = true })
            {
                if (Directory.Exists(OutputFolderBox.Text)) dialog.SelectedPath = OutputFolderBox.Text;
                if (dialog.ShowDialog() == WinForms.DialogResult.OK) OutputFolderBox.Text = dialog.SelectedPath;
            }
        }

        private void CheckEnvironment_Click(object sender, RoutedEventArgs e)
        {
            if (IsRunning()) return;
            StartWorker("--check", "check");
        }

        private void StartTraining_Click(object sender, RoutedEventArgs e)
        {
            if (IsRunning() || !ValidateTrainingInputs()) return;
            Directory.CreateDirectory(OutputFolderBox.Text.Trim());
            _lastModelPath = string.Empty;
            _lastPackagePath = string.Empty;
            ReturnButton.IsEnabled = false;
            ResultText.Text = TrainerLocalization.T("训练进行中，请关注右侧日志。");
            var arguments = new StringBuilder();
            AddArgument(arguments, "--task", SelectedTag(TaskBox, "detect"));
            AddArgument(arguments, "--data", DatasetPathBox.Text.Trim());
            AddArgument(arguments, "--model", BaseModelBox.Text.Trim());
            AddArgument(arguments, "--output", OutputFolderBox.Text.Trim());
            AddArgument(arguments, "--name", SanitizeName(RunNameBox.Text));
            AddArgument(arguments, "--epochs", EpochsBox.Text.Trim());
            AddArgument(arguments, "--batch", BatchBox.Text.Trim());
            AddArgument(arguments, "--imgsz", ImageSizeBox.Text.Trim());
            AddArgument(arguments, "--workers", WorkersBox.Text.Trim());
            AddArgument(arguments, "--device", SelectedTag(DeviceBox, "auto"));
            AddArgument(arguments, "--optimizer", SelectedTag(OptimizerBox, "auto"));
            AddArgument(arguments, "--patience", PatienceBox.Text.Trim());
            AddArgument(arguments, "--seed", SeedBox.Text.Trim());
            if (AmpBox.IsChecked == true) arguments.Append(" --amp");
            if (CacheBox.IsChecked == true) arguments.Append(" --cache");
            if (DynamicBox.IsChecked == true) arguments.Append(" --dynamic");
            if (SimplifyBox.IsChecked == true) arguments.Append(" --simplify");
            if (IncludePtBox.IsChecked == true) arguments.Append(" --include-pt");
            StartWorker(arguments.ToString(), "train");
        }

        private bool ValidateTrainingInputs()
        {
            var task = SelectedTag(TaskBox, "detect");
            if (task == "classify")
            {
                if (!Directory.Exists(DatasetPathBox.Text.Trim()) || !Directory.Exists(Path.Combine(DatasetPathBox.Text.Trim(), "train")))
                    return ShowValidation("请选择包含train类别目录的分类数据集根目录。");
            }
            else if (!File.Exists(DatasetPathBox.Text.Trim())) return ShowValidation("请选择有效的data.yaml数据集配置。");
            if (string.IsNullOrWhiteSpace(BaseModelBox.Text)) return ShowValidation("请选择基础模型或填写模型名称。");
            if (string.IsNullOrWhiteSpace(OutputFolderBox.Text)) return ShowValidation("请选择模型输出目录。");
            int epochs, batch, imageSize, workers, patience, seed;
            if (!int.TryParse(EpochsBox.Text, out epochs) || epochs <= 0) return ShowValidation("epochs必须是正整数。");
            if (!int.TryParse(BatchBox.Text, out batch) || batch == 0) return ShowValidation("batch不能为0。");
            if (!int.TryParse(ImageSizeBox.Text, out imageSize) || imageSize <= 0) return ShowValidation("imgsz必须是正整数。");
            if (!int.TryParse(WorkersBox.Text, out workers) || workers < 0) return ShowValidation("workers不能小于0。");
            if (!int.TryParse(PatienceBox.Text, out patience) || patience < 0) return ShowValidation("patience不能小于0。");
            if (!int.TryParse(SeedBox.Text, out seed)) return ShowValidation("随机种子必须是整数。");
            return true;
        }

        private void TaskBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DatasetLabel == null || BaseModelBox == null) return;
            var task = SelectedTag(TaskBox, "detect");
            DatasetLabel.Text = TrainerLocalization.T(task == "classify" ? "分类数据集根目录（train/val/类别）" : "数据集配置 data.yaml");
            var current = (BaseModelBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(current) || Path.GetFileName(current).StartsWith("yolo11", StringComparison.OrdinalIgnoreCase))
            {
                var fileName = DefaultModelForTask(task);
                var sibling = string.IsNullOrWhiteSpace(current) ? string.Empty : Path.Combine(Path.GetDirectoryName(current) ?? string.Empty, fileName);
                BaseModelBox.Text = !string.IsNullOrWhiteSpace(sibling) && File.Exists(sibling) ? sibling : fileName;
            }
            if (task == "classify" && ImageSizeBox != null && ImageSizeBox.Text == "640") ImageSizeBox.Text = "224";
            else if (task != "classify" && ImageSizeBox != null && ImageSizeBox.Text == "224") ImageSizeBox.Text = "640";
        }

        private static string DefaultModelForTask(string task)
        {
            if (task == "segment") return "yolo11n-seg.pt";
            if (task == "classify") return "yolo11n-cls.pt";
            if (task == "pose") return "yolo11n-pose.pt";
            if (task == "obb") return "yolo11n-obb.pt";
            return "yolo11n.pt";
        }

        private bool ShowValidation(string message)
        {
            MessageBox.Show(this, TrainerLocalization.TDynamic(message), TrainerLocalization.T("训练参数"), MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }

        private void StartWorker(string arguments, string operation)
        {
            var python = PythonPathBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(python)) { ShowValidation("Python解释器为空。"); return; }
            if (Path.IsPathRooted(python) && !File.Exists(python)) { ShowValidation("Python解释器不存在：" + python); return; }
            var workerPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "trainer_worker.py");
            if (!File.Exists(workerPath)) { ShowValidation("训练工作文件缺失：" + workerPath); return; }

            _operation = operation;
            _cancelRequested = false;
            TrainingProgress.Value = 0;
            StatusText.Text = TrainerLocalization.T(operation == "check" ? "正在检查环境" : "正在启动训练");
            SetRunningState(true);
            AppendLog("启动：" + python + " " + Path.GetFileName(workerPath) + " " + arguments, false);
            var start = new ProcessStartInfo
            {
                FileName = python,
                Arguments = Quote(workerPath) + " " + arguments,
                WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            start.StandardOutputEncoding = new UTF8Encoding(false);
            start.StandardErrorEncoding = new UTF8Encoding(false);
            start.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            start.EnvironmentVariables["PYTHONUTF8"] = "1";
            start.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            if (File.Exists(python))
            {
                var pythonDirectory = Path.GetDirectoryName(Path.GetFullPath(python));
                var pythonScripts = Path.Combine(pythonDirectory ?? string.Empty, "Scripts");
                var currentPath = start.EnvironmentVariables["PATH"] ?? Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                start.EnvironmentVariables["PATH"] = pythonDirectory + Path.PathSeparator + pythonScripts + Path.PathSeparator + currentPath;
            }
            _worker = new Process { StartInfo = start, EnableRaisingEvents = true };
            _worker.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Dispatcher.BeginInvoke(new Action(() => HandleWorkerLine(e.Data, false))); };
            _worker.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) Dispatcher.BeginInvoke(new Action(() => HandleWorkerLine(e.Data, true))); };
            _worker.Exited += delegate
            {
                var process = _worker;
                try { if (process != null) process.WaitForExit(); } catch { }
                var exitCode = process == null ? -1 : process.ExitCode;
                Dispatcher.BeginInvoke(new Action(() => WorkerExited(exitCode)));
            };
            try
            {
                _worker.Start();
                _worker.BeginOutputReadLine();
                _worker.BeginErrorReadLine();
            }
            catch (Exception ex)
            {
                AppendLog("无法启动训练工作进程：" + ex.Message, true);
                DisposeWorker();
                SetRunningState(false);
            }
        }

        private void HandleWorkerLine(string line, bool error)
        {
            line = NormalizeWorkerLine(line);
            if (string.IsNullOrWhiteSpace(line)) return;
            const string prefix = "VFS_EVENT:";
            if (!line.StartsWith(prefix, StringComparison.Ordinal)) { AppendLog(line, ShouldMarkAsError(line, error)); return; }
            WorkerEvent evt;
            if (!TryReadEvent(line.Substring(prefix.Length), out evt)) { AppendLog(line, error); return; }
            if (!string.IsNullOrWhiteSpace(evt.Message)) AppendLog(evt.Message, string.Equals(evt.Type, "error", StringComparison.OrdinalIgnoreCase));
            if (evt.Progress >= 0) TrainingProgress.Value = Math.Max(0, Math.Min(100, evt.Progress));
            if (string.Equals(evt.Type, "environment", StringComparison.OrdinalIgnoreCase))
            {
                EnvironmentBadge.Text = TrainerLocalization.TDynamic(evt.Message);
                EnvironmentBadge.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(5, 150, 105));
            }
            else if (string.Equals(evt.Type, "phase", StringComparison.OrdinalIgnoreCase) || string.Equals(evt.Type, "progress", StringComparison.OrdinalIgnoreCase)) StatusText.Text = TrainerLocalization.TDynamic(evt.Message);
            else if (string.Equals(evt.Type, "completed", StringComparison.OrdinalIgnoreCase))
            {
                _lastModelPath = evt.ModelPath ?? string.Empty;
                _lastPackagePath = evt.PackagePath ?? string.Empty;
                ResultText.Text = TrainerLocalization.T("ONNX模型：") + _lastModelPath + Environment.NewLine
                    + TrainerLocalization.T("模型包：") + _lastPackagePath;
                ReturnButton.IsEnabled = File.Exists(_lastModelPath);
                WriteResultFile();
            }
        }

        internal static string NormalizeWorkerLine(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var normalized = AnsiEscapePattern.Replace(value, string.Empty).Replace("\b", string.Empty);
            // tqdm/Ultralytics refreshes one console row with carriage returns. A WPF TextBox
            // cannot interpret that terminal behavior, so retain only the latest row state.
            var parts = normalized.Split(new[] { '\r' }, StringSplitOptions.RemoveEmptyEntries);
            return (parts.Length == 0 ? normalized : parts[parts.Length - 1]).TrimEnd();
        }

        internal static bool ShouldMarkAsError(string line, bool fromStandardError)
        {
            if (!fromStandardError || string.IsNullOrWhiteSpace(line)) return false;
            var value = line.TrimStart();
            // PyTorch, tqdm and pip routinely write progress, warnings and notices to stderr.
            // Only exception signatures should receive the red ERROR marker.
            return value.StartsWith("Traceback", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("[ERROR]", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(value, @"\b(?:RuntimeError|ValueError|TypeError|ImportError|ModuleNotFoundError|FileNotFoundError|OSError|Exception):", RegexOptions.IgnoreCase);
        }

        private void WorkerExited(int exitCode)
        {
            var operation = _operation;
            DisposeWorker();
            SetRunningState(false);
            if (_cancelRequested)
            {
                StatusText.Text = TrainerLocalization.T("训练已停止");
                AppendLog("训练已由用户停止。", true);
                return;
            }
            if (exitCode == 0)
            {
                TrainingProgress.Value = 100;
                StatusText.Text = TrainerLocalization.T(operation == "check" ? "环境检查通过" : "训练和导出已完成");
            }
            else
            {
                StatusText.Text = TrainerLocalization.T(operation == "check" ? "环境检查失败" : "训练失败");
                AppendLog("工作进程退出，错误码：" + exitCode.ToString(CultureInfo.InvariantCulture), true);
            }
        }

        private void StopTraining_Click(object sender, RoutedEventArgs e)
        {
            if (!IsRunning()) return;
            _cancelRequested = true;
            try { _worker.Kill(); } catch (Exception ex) { AppendLog("停止训练失败：" + ex.Message, true); }
        }

        private void OpenOutput_Click(object sender, RoutedEventArgs e)
        {
            var folder = OutputFolderBox.Text.Trim();
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }

        private void Return_Click(object sender, RoutedEventArgs e)
        {
            WriteResultFile();
            Close();
        }

        private void WriteResultFile()
        {
            if (string.IsNullOrWhiteSpace(_resultFile) || !File.Exists(_lastModelPath)) return;
            try
            {
                var parent = Path.GetDirectoryName(_resultFile);
                if (!string.IsNullOrWhiteSpace(parent)) Directory.CreateDirectory(parent);
                File.WriteAllText(_resultFile, _lastModelPath, new UTF8Encoding(false));
            }
            catch (Exception ex) { AppendLog("无法写入主程序回传文件：" + ex.Message, true); }
        }

        private void SetRunningState(bool running)
        {
            StartButton.IsEnabled = !running;
            StopButton.IsEnabled = running;
        }

        private bool IsRunning() { return _worker != null && !_worker.HasExited; }

        private void DisposeWorker()
        {
            if (_worker == null) return;
            _worker.Dispose();
            _worker = null;
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!IsRunning()) return;
            if (MessageBox.Show(this, TrainerLocalization.T("训练仍在运行，关闭会停止本次训练。确定关闭吗？"), TrainerLocalization.T("停止训练"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) { e.Cancel = true; return; }
            _cancelRequested = true;
            try { _worker.Kill(); } catch { }
        }

        private void AppendLog(string message, bool error)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            message = TrainerLocalization.TDynamic(message);
            LogBox.AppendText(string.Format("[{0:HH:mm:ss}] {1}{2}{3}", DateTime.Now, error ? "[ERROR] " : string.Empty, message, Environment.NewLine));
            LogBox.ScrollToEnd();
        }

        private static string SelectedTag(ComboBox box, string fallback)
        {
            var item = box.SelectedItem as ComboBoxItem;
            return item == null || item.Tag == null ? fallback : Convert.ToString(item.Tag, CultureInfo.InvariantCulture);
        }

        private static string SanitizeName(string value)
        {
            var name = string.IsNullOrWhiteSpace(value) ? "DefectModel" : value.Trim();
            foreach (var invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
            return name;
        }

        private static void AddArgument(StringBuilder target, string name, string value)
        {
            target.Append(' ').Append(name).Append(' ').Append(Quote(value));
        }

        private static string Quote(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", "\\\"") + "\"";
        }

        private static bool TryReadEvent(string json, out WorkerEvent evt)
        {
            evt = null;
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(WorkerEvent));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json))) evt = serializer.ReadObject(stream) as WorkerEvent;
                return evt != null;
            }
            catch { return false; }
        }

        [DataContract]
        private sealed class WorkerEvent
        {
            [DataMember(Name = "type")] public string Type { get; set; }
            [DataMember(Name = "message")] public string Message { get; set; }
            [DataMember(Name = "progress")] public double Progress { get; set; } = -1;
            [DataMember(Name = "model_path")] public string ModelPath { get; set; }
            [DataMember(Name = "package_path")] public string PackagePath { get; set; }
        }
    }
}
