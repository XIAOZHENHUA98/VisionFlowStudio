using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using VisionFlowStudio.Core;
using VisionFlowStudio.Cameras;
using VisionFlowStudio.Lighting;
using VisionFlowStudio.Communications;
using VisionFlowStudio.DeepLearning;
using VisionFlowStudio.Scripting;
using System.Windows.Media;

namespace VisionFlowStudio.App
{
    public sealed class MainViewModel : ObservableObject, ICommunicationCommandProcessor
    {
        private readonly IVisionMasterAdapter _visionMaster;
        private readonly IVisionProAdapter _visionPro;
        private readonly IHalconAdapter _halcon;
        private readonly IDeepLearningAdapter _deepLearning;
        private readonly CameraRegistry _cameras;
        private readonly LightControllerRegistry _lights;
        private readonly CommunicationRegistry _communications;
        private readonly CSharpScriptEngine _scriptEngine = new CSharpScriptEngine();
        private readonly Dictionary<string, ImageFolderSequenceReader> _yoloFolderSequences = new Dictionary<string, ImageFolderSequenceReader>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ImageFolderSequenceReader> _visualFolderSequences = new Dictionary<string, ImageFolderSequenceReader>(StringComparer.OrdinalIgnoreCase);
        private FlowNodeViewModel _selectedNode;
        private CommunicationWriteItemViewModel _selectedCommunicationWrite;
        private CommunicationFieldExtractionViewModel _selectedTriggerField;
        private ImageViewDocumentViewModel _selectedImageDocument;
        private bool _loadingCommunicationWrites;
        private bool _loadingCommunicationTriggerFields;
        private bool _refreshingRouteChoices;
        private FlowNodeConfig _nodeClipboard;
        private StationClipboardSnapshot _stationClipboard;
        private StationRecipeFlowDefinition _flowClipboard;
        private string _projectStructureClipboardKind = string.Empty;
        private CancellationTokenSource _runCancellation;
        private string _projectName = "VisionFlowStudio";
        private string _recipeName = "Model_A";
        private string _stationName = "Station_01";
        private string _flowName = "MainFlow";
        private string _currentFlowId = "MainFlow";
        private string _currentProjectPath;
        private string _currentFlowPath;
        private string _currentTimeText;
        private double _cpuUsagePercent;
        private double _memoryUsagePercent;
        private DateTime _nextSystemResourceSampleUtc;
        private DateTime _nextDeviceHealthRefreshUtc;
        private string _solutionPath;
        private string _solutionPassword = string.Empty;
        private string _selectedProcedure = "流程1";
        private string _imagePath = string.Empty;
        private string _imageInputName = "InputImage";
        private string _okOutputName = "IsOK";
        private string _visionProToolBlockPath = string.Empty;
        private string _visionProImageInputName = "InputImage";
        private string _visionProOkOutputName = "IsOK";
        private string _halconProcedurePath = string.Empty;
        private string _halconImageInputName = "Image";
        private string _halconOkOutputName = "IsOK";
        private string _selectedImageSourceKey = "CameraImagePath";
        private string _visualImageInputMode = "SingleFile";
        private string _visualImageFolder = string.Empty;
        private bool _visualIncludeSubfolders;
        private bool _visualLoopFolder = true;
        private string _visualFolderSort = "NameAscending";
        private string _communicationChannel = "PLC_01";
        private string _communicationAddress = "DB1.0";
        private string _communicationSourceKey = string.Empty;
        private string _communicationDataType = "Bool";
        private int _continuousIntervalMs = 100;
        private string _triggerChannel = "PLC_01";
        private string _triggerAddress = "DB1.0";
        private string _triggerDataType = "Bool";
        private string _triggerMode = "RisingEdge";
        private string _triggerExpectedValue = "True";
        private string _triggerMatchField = string.Empty;
        private string _recipeSwitchCommandField = string.Empty;
        private string _recipeSwitchCommandValue = "SetMode";
        private string _recipeSwitchValueField = string.Empty;
        private int _triggerPollIntervalMs = 100;
        private bool _isContinuousRunning;
        private bool _isCommunicationTriggerRunning;
        private string _activeRunMode = "Idle";
        private string _platformMessage;
        private string _runState = "就绪";
        private string _resultState = "READY";
        private string _resultMessage = "等待运行";
        private string _cycleTime = "--";
        private bool _isBusy;
        private BitmapSource _previewImage;
        private readonly DispatcherTimer _clockTimer;
        private readonly DeviceHealthService _deviceHealth;
        private readonly object _deviceReconnectSync = new object();
        private readonly Dictionary<string, DeviceReconnectState> _deviceReconnectStates = new Dictionary<string, DeviceReconnectState>(StringComparer.OrdinalIgnoreCase);
        private readonly CancellationTokenSource _deviceReconnectCancellation = new CancellationTokenSource();
        private long _deviceReconnectGeneration;
        private bool _automaticReconnectEnabled;
        private readonly SystemResourceMonitor _systemResourceMonitor = new SystemResourceMonitor();
        private bool _uiServicesStopped;
        private readonly object _runtimeDataSync = new object();
        private readonly object _communicationStatusSync = new object();
        private Dictionary<string, object> _runtimeSnapshot = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, object> _runtimeOperatorValues = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ImageViewDocumentViewModel> _runtimeNodeImages = new Dictionary<string, ImageViewDocumentViewModel>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, object> _runtimeNodeImageValues = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        private readonly Stack<DeletedNodeRecord> _deletedNodes = new Stack<DeletedNodeRecord>();
        private Func<string> _projectSwitchPasswordProvider = delegate { return string.Empty; };
        private string _projectModeCatalogPath;
        private long? _activeProjectModeId;
        private bool _projectModeTriggerEnabled;
        private string _projectModeTriggerChannel = string.Empty;
        private string _projectModeTriggerAddress = "DB7.0";
        private string _projectModeTriggerDataType = "Int16";
        private int _projectModeTriggerPollIntervalMs = 200;
        private string _projectModeTriggerStatus = "工程切换监听未启用";
        private bool _projectSwitchingConfigured;
        private readonly object _projectModeTriggerSync = new object();
        private CancellationTokenSource _projectModeTriggerCancellation;
        private Task _projectModeTriggerTask;
        private int _projectModeTriggerApplyPending;
        private long? _projectModeTriggerFailedMode;
        private DateTime _projectModeTriggerRetryUtc;
        private bool _communicationStatusBusy;
        private string _communicationStatusProjectName = "VisionFlowStudio";
        private long? _communicationStatusModeId;
        private string _savedProjectFingerprint;
        private RuntimeUiDefinition _runtimeUi = RuntimeUiDefaults.CreateDefault();
        private long _runtimeTotalCount;
        private long _runtimeOkCount;
        private long _runtimeNgCount;
        private long _runtimeErrorCount;
        private long _runtimeCycleId;

        public MainViewModel(IVisionMasterAdapter visionMaster, IVisionProAdapter visionPro, IHalconAdapter halcon, CameraRegistry cameras, CommunicationRegistry communications, IDeepLearningAdapter deepLearning = null, LightControllerRegistry lights = null)
        {
            _visionMaster = visionMaster;
            _visionPro = visionPro;
            _halcon = halcon;
            _deepLearning = deepLearning ?? new NullDeepLearningAdapter();
            _cameras = cameras;
            _lights = lights ?? new LightControllerRegistry();
            _communications = communications;
            _communications.RuntimeValueProvider = ResolveCommunicationRuntimeValue;
            _communications.CommandProcessor = this;
            Procedures = new ObservableCollection<string>();
            FlowSteps = new ObservableCollection<FlowNodeViewModel>();
            Logs = new ObservableCollection<LogEntryViewModel>();
            Recipes = new ObservableCollection<RecipeDefinition> { new RecipeDefinition() };
            Stations = new ObservableCollection<StationDefinition> { new StationDefinition() };
            StationFlows = new ObservableCollection<StationRecipeFlowDefinition>();
            Cameras = new ObservableCollection<CameraDefinition> { new CameraDefinition() };
            LightControllers = new ObservableCollection<LightControllerDefinition>();
            Communications = new ObservableCollection<CommunicationDefinition> { new CommunicationDefinition() };
            CommunicationWrites = new ObservableCollection<CommunicationWriteItemViewModel>();
            CommunicationTriggerFields = new ObservableCollection<CommunicationFieldExtractionViewModel>();
            ImageDocuments = new ObservableCollection<ImageViewDocumentViewModel>();
            ProjectTree = new ObservableCollection<ProjectTreeNodeViewModel>();
            _deviceHealth = new DeviceHealthService();
            _projectModeCatalogPath = ProjectModeCatalog.GetDefaultPath(AppDomain.CurrentDomain.BaseDirectory);
            ProjectModes = new ObservableCollection<ProjectModeDefinition>();
            ReloadProjectModes();
            AvailableNodeTypes = new ObservableCollection<string>(NodeCatalog.All.Select(x => x.NodeType));
            AvailablePlatforms = new ObservableCollection<string>(new[] { "Common", "Camera", "Light", "VisionMaster", "VisionPro", "HALCON", "DeepLearning", "Communication", "CSharp" });
            AvailableImageSources = new ObservableCollection<string>(); AvailableDataSources = new ObservableCollection<string>(); AvailableJudgeDataSources = new ObservableCollection<string>();
            AvailableStationCameras = new ObservableCollection<string>();
            AvailableRuntimeBindings = new ObservableCollection<string>();
            AvailableRuntimeImageBindings = new ObservableCollection<RuntimeBindingOption>();
            AvailableCommunicationChannels = new ObservableCollection<string>(); AvailableCommunicationDataTypes = new ObservableCollection<string>(CommunicationRegistry.DataTypes);
            AvailableTriggerDataTypes = new ObservableCollection<string>(new[] { "Bool", "Byte", "Int16", "UInt16", "Int32", "UInt32", "Int64", "UInt64", "Float", "Double", "String" });
            AvailableTriggerModes = new ObservableCollection<string>(new[] { "RisingEdge", "ValueEquals", "AnyChange", "TextEquals", "TextContains" });
            AvailableCommunicationFieldModes = new ObservableCollection<string>(new[] { "Delimited", "Position", "JsonPath" });
            AvailableTriggerMatchFields = new ObservableCollection<string>(new[] { string.Empty });

            LoadSolutionCommand = new AsyncRelayCommand(LoadSolutionAsync, CanUseVisionMaster);
            RunCommand = new AsyncRelayCommand(RunVisionMasterAsync, CanRunVisionMaster);
            CloseSolutionCommand = new AsyncRelayCommand(CloseSolutionAsync, CanUseVisionMaster);
            AddNodeCommand = new RelayCommand(AddNode, () => !IsBusy);
            DeleteNodeCommand = new RelayCommand(DeleteNode, HasSelection);
            UndoDeleteNodeCommand = new RelayCommand(UndoDeleteNode, CanUndoDeleteNode);
            CopyNodeCommand = new RelayCommand(CopyNode, HasSelection);
            PasteNodeCommand = new RelayCommand(PasteNode, () => !IsBusy && _nodeClipboard != null);
            MoveUpCommand = new RelayCommand(() => MoveNode(-1), () => CanMove(-1));
            MoveDownCommand = new RelayCommand(() => MoveNode(1), () => CanMove(1));
            ToggleNodeCommand = new RelayCommand(ToggleNode, HasSelection);
            RunAllCommand = new AsyncRelayCommand(() => RunFlowAsync(0, FlowSteps.Count - 1), CanRunFlow);
            RunProductionOnceCommand = new AsyncRelayCommand(RunProductionOnceAsync, CanRunProductionOnce);
            RunContinuousCommand = new AsyncRelayCommand(RunContinuousAsync, CanRunFlow);
            RunCommunicationTriggerCommand = new AsyncRelayCommand(RunCommunicationTriggerAsync, CanRunFlow);
            RunSelectedCommand = new AsyncRelayCommand(RunSelectedAsync, HasSelection);
            RunFromSelectedCommand = new AsyncRelayCommand(RunFromSelectedAsync, HasSelection);
            StopCommand = new RelayCommand(Stop, () => _runCancellation != null);
            CurrentTimeText = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            UpdateSystemResourceUsage();
            _nextSystemResourceSampleUtc = DateTime.UtcNow.AddSeconds(1);
            _nextDeviceHealthRefreshUtc = DateTime.UtcNow;
            _clockTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(250) };
            _clockTimer.Tick += delegate
            {
                var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                if (!string.Equals(CurrentTimeText, now, StringComparison.Ordinal)) CurrentTimeText = now;
                if (DateTime.UtcNow >= _nextSystemResourceSampleUtc)
                {
                    _nextSystemResourceSampleUtc = DateTime.UtcNow.AddSeconds(1);
                    UpdateSystemResourceUsage();
                }
                if (DateTime.UtcNow >= _nextDeviceHealthRefreshUtc)
                {
                    _nextDeviceHealthRefreshUtc = DateTime.UtcNow.AddSeconds(1);
                    RefreshDeviceHealthStatus();
                }
            };
            _clockTimer.Start();

            LocalizationService.LanguageChanged += OnLanguageChanged;

            var defaultSolution = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VisionPrograms", "2DInspection.sol");
            _solutionPath = File.Exists(defaultSolution) ? defaultSolution : string.Empty;
            var defaultVpp = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VisionPrograms", "2DInspection.vpp");
            _visionProToolBlockPath = File.Exists(defaultVpp) ? defaultVpp : string.Empty;
            var defaultHalcon = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VisionPrograms", "VisionFlowSmoke.hdvp");
            _halconProcedurePath = File.Exists(defaultHalcon) ? defaultHalcon : string.Empty;
            NewFlow();
            NormalizeProjectStructure();
            RefreshImageDocuments();
            CaptureCurrentStationFlow();
            RefreshDeviceHealthStatus();
            RefreshProjectTree();
            RefreshPlatformStatus();
            AddLog("INFO", "工程已启动。VisionMaster 是流程节点之一，可编辑并组合通用节点。");
        }

        public ObservableCollection<string> Procedures { get; private set; }
        public ObservableCollection<FlowNodeViewModel> FlowSteps { get; private set; }
        public ObservableCollection<LogEntryViewModel> Logs { get; private set; }
        public ObservableCollection<RecipeDefinition> Recipes { get; private set; }
        public ObservableCollection<StationDefinition> Stations { get; private set; }
        public ObservableCollection<StationRecipeFlowDefinition> StationFlows { get; private set; }
        public ObservableCollection<CameraDefinition> Cameras { get; private set; }
        public ObservableCollection<LightControllerDefinition> LightControllers { get; private set; }
        public ObservableCollection<CommunicationDefinition> Communications { get; private set; }
        public ObservableCollection<CommunicationWriteItemViewModel> CommunicationWrites { get; private set; }
        public ObservableCollection<CommunicationFieldExtractionViewModel> CommunicationTriggerFields { get; private set; }
        public ObservableCollection<ImageViewDocumentViewModel> ImageDocuments { get; private set; }
        public ObservableCollection<ProjectTreeNodeViewModel> ProjectTree { get; private set; }
        public DeviceHealthService DeviceHealth { get { return _deviceHealth; } }
        public ObservableCollection<ProjectModeDefinition> ProjectModes { get; private set; }
        public string ProjectModeCatalogPath { get { return _projectModeCatalogPath; } }
        public long? ActiveProjectModeId { get { return _activeProjectModeId; } private set { if (_activeProjectModeId != value) { _activeProjectModeId = value; OnPropertyChanged(); RefreshCommunicationStatusSnapshot(); } } }
        public bool ProjectModeTriggerEnabled { get { return _projectModeTriggerEnabled; } set { Set(ref _projectModeTriggerEnabled, value); } }
        public string ProjectModeTriggerChannel { get { return _projectModeTriggerChannel; } set { if (Set(ref _projectModeTriggerChannel, value ?? string.Empty)) OnPropertyChanged("ProjectModeTriggerUsesTcp"); } }
        public string ProjectModeTriggerAddress { get { return _projectModeTriggerAddress; } set { Set(ref _projectModeTriggerAddress, value ?? string.Empty); } }
        public string ProjectModeTriggerDataType { get { return _projectModeTriggerDataType; } set { Set(ref _projectModeTriggerDataType, value ?? "Int16"); } }
        public int ProjectModeTriggerPollIntervalMs { get { return _projectModeTriggerPollIntervalMs; } set { Set(ref _projectModeTriggerPollIntervalMs, Math.Max(20, value)); } }
        public string ProjectModeTriggerStatus { get { return _projectModeTriggerStatus; } private set { if (Set(ref _projectModeTriggerStatus, value ?? string.Empty)) OnPropertyChanged("ProjectModeTriggerStatusDisplay"); } }
        public string ProjectModeTriggerStatusDisplay { get { return LocalizationService.TDynamic(ProjectModeTriggerStatus); } }
        public bool ProjectModeTriggerUsesTcp
        {
            get
            {
                var channel = Communications == null ? null : Communications.FirstOrDefault(x => string.Equals(x.Name, ProjectModeTriggerChannel, StringComparison.OrdinalIgnoreCase));
                return channel != null && CommunicationRegistry.IsTcpProtocol(channel.Protocol);
            }
        }
        public string ActiveVisionProgramDirectory
        {
            get
            {
                return ProjectModeCatalog.GetProjectDirectory(AppDomain.CurrentDomain.BaseDirectory, CurrentProjectPath, ProjectName);
            }
        }
        public bool TryStoreVisionProgramPath(string fullPath, out string storedPath)
        {
            return ProjectModeCatalog.TryCreateStoredProgramPath(AppDomain.CurrentDomain.BaseDirectory, CurrentProjectPath, ProjectName, fullPath, out storedPath);
        }
        public string ResolveVisionProgramPath(string configuredPath)
        {
            return ResolveActiveProgramPath(configuredPath);
        }
        public CameraRegistry CameraRegistry { get { return _cameras; } }
        internal IVisionMasterAdapter VisionMasterAdapter { get { return _visionMaster; } }
        internal IVisionProAdapter VisionProAdapter { get { return _visionPro; } }
        internal IHalconAdapter HalconAdapter { get { return _halcon; } }
        public ScriptNodeConfig GetScriptConfig(FlowNodeViewModel node)
        {
            if (node == null) throw new ArgumentNullException("node");
            return new ScriptNodeConfig
            {
                Code = node.Get("Code", string.Empty), ScriptFile = node.Get("ScriptFile", string.Empty),
                References = CSharpScriptEngine.ParseList(node.Get("References", string.Empty)), Imports = CSharpScriptEngine.ParseList(node.Get("Imports", string.Empty)),
                DeclaredOutputs = CSharpScriptEngine.ParseList(node.Get("OutputNames", string.Empty))
            };
        }
        public void SaveScriptConfig(FlowNodeViewModel node, ScriptNodeConfig config)
        {
            if (node == null || config == null) return;
            node.SetParameter("Code", config.Code ?? string.Empty); node.SetParameter("ScriptFile", config.ScriptFile ?? string.Empty);
            node.SetParameter("References", string.Join(";", config.References ?? new List<string>())); node.SetParameter("Imports", string.Join(";", config.Imports ?? new List<string>()));
            node.SetParameter("OutputNames", string.Join(";", config.DeclaredOutputs ?? new List<string>())); RefreshScriptOutputChoices(node, config.DeclaredOutputs);
        }
        private void RefreshScriptOutputChoices(FlowNodeViewModel node, IEnumerable<string> outputs)
        {
            if (node == null || AvailableDataSources == null) return;
            var prefix = node.NodeName + ".";
            var desired = new HashSet<string>((outputs ?? Enumerable.Empty<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => prefix + x.Trim()), StringComparer.OrdinalIgnoreCase);
            foreach (var existing in AvailableDataSources.Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !desired.Contains(x)).ToArray()) AvailableDataSources.Remove(existing);
            foreach (var key in desired) if (!AvailableDataSources.Any(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase))) AvailableDataSources.Add(key);
        }
        public ScriptCompileResult CompileScript(FlowNodeViewModel node, ScriptNodeConfig config) { return _scriptEngine.Compile(config ?? GetScriptConfig(node)); }
        public IReadOnlyList<ScriptCompletionItem> GetScriptCompletions(ScriptNodeConfig config, int position) { return _scriptEngine.GetCompletions(config, position); }
        public ScriptSignatureHelp GetScriptSignatureHelp(ScriptNodeConfig config, int position) { return _scriptEngine.GetSignatureHelp(config, position); }
        public ICameraProvider ConnectCamera(string vendor, string deviceId)
        {
            // VisionMaster keeps the Hikrobot transport layer reserved while a
            // Solution is resident. Camera access owns the transport first; the
            // vision node will load the Solution again when it runs.
            _visionMaster.CloseSolution();
            RefreshPlatformStatus();
            foreach (var camera in Cameras.Where(x => string.Equals(x.Vendor, vendor, StringComparison.OrdinalIgnoreCase) && string.Equals(x.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase)))
                _deviceHealth.Report(CameraHealthDescriptor(camera), new DeviceHealthProbeResult(DeviceHealthState.Connecting, "正在连接相机"));
            try
            {
                var provider = _cameras.Connect(vendor, deviceId);
                RefreshDeviceHealthStatus();
                return provider;
            }
            catch
            {
                RefreshDeviceHealthStatus();
                throw;
            }
        }
        private static void StopIdleCameraAcquisition(ICameraProvider provider)
        {
            var control = provider as ICameraAcquisitionControl;
            if (control != null) control.StopAcquisition();
        }
        public void RefreshStationCameraChoices()
        {
            if (AvailableStationCameras == null) return;
            var names = Cameras.Where(x => x.Enabled && string.Equals(x.StationName, StationName, StringComparison.OrdinalIgnoreCase)).Select(x => x.Name).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            AvailableStationCameras.Clear();
            foreach (var name in names) AvailableStationCameras.Add(name);
        }
        public void BindCameraToSelectedNode(CameraDefinition camera)
        {
            if (camera == null || SelectedNode == null || SelectedNode.NodeType != "CameraGrabNode" || !string.Equals(camera.StationName, StationName, StringComparison.OrdinalIgnoreCase)) return;
            SyncCameraNodeParameters(SelectedNode, camera);
        }
        public bool SyncCameraDraftFromSelection(FlowNodeViewModel draftNode, string parameterKey, string value)
        {
            if (draftNode == null || !string.Equals(draftNode.NodeType, "CameraGrabNode", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(parameterKey, "CameraName", StringComparison.OrdinalIgnoreCase)) return false;
            return TrySyncCameraNodeParameters(draftNode, value);
        }
        private bool TrySyncCameraNodeParameters(FlowNodeViewModel node, string cameraName)
        {
            if (node == null || string.IsNullOrWhiteSpace(cameraName)) return false;
            var camera = Cameras.FirstOrDefault(x => x != null && x.Enabled &&
                string.Equals(x.StationName, StationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.Name, cameraName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (camera == null) return false;
            SyncCameraNodeParameters(node, camera);
            return true;
        }
        private CameraDefinition ResolveCameraDefinition(FlowNodeViewModel node, string stationName)
        {
            var cameras = Cameras.Where(x => x.Enabled && string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase)).ToList();
            var cameraName = node.Get("CameraName", string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(cameraName))
            {
                var named = cameras.FirstOrDefault(x => string.Equals(x.Name, cameraName, StringComparison.OrdinalIgnoreCase));
                if (named == null) throw new InvalidOperationException(string.Format("工站 {0} 中找不到相机“{1}”，请重新选择节点的工站相机。", stationName, cameraName));
                if (string.IsNullOrWhiteSpace(named.DeviceId)) throw new InvalidOperationException(string.Format("工站 {0} 的相机“{1}”尚未绑定物理设备，请双击项目树中的相机完成配置。", stationName, named.Name));
                return named;
            }
            var legacyVendor = node.Get("Vendor", string.Empty);
            var legacyDeviceId = node.Get("DeviceId", string.Empty);
            if (!string.IsNullOrWhiteSpace(legacyDeviceId))
            {
                var legacy = cameras.FirstOrDefault(x => string.Equals(x.Vendor, legacyVendor, StringComparison.OrdinalIgnoreCase) && string.Equals(x.DeviceId, legacyDeviceId, StringComparison.OrdinalIgnoreCase));
                if (legacy != null) { SyncCameraNodeParameters(node, legacy); return legacy; }
            }
            var configured = cameras.Where(x => !string.IsNullOrWhiteSpace(x.DeviceId)).ToList();
            if (configured.Count == 1) { SyncCameraNodeParameters(node, configured[0]); return configured[0]; }
            if (configured.Count == 0) throw new InvalidOperationException(string.Format("工站 {0} 没有已绑定物理设备的相机，请双击项目树中的 Camera_01 进行配置。", stationName));
            throw new InvalidOperationException(string.Format("工站 {0} 有 {1} 台可用相机，请在相机采集节点的“工站相机”中明确选择。", stationName, configured.Count));
        }
        private static void SyncCameraNodeParameters(FlowNodeViewModel node, CameraDefinition camera)
        {
            node.SetParameter("CameraName", camera.Name ?? string.Empty);
            node.SetParameter("Vendor", camera.Vendor ?? string.Empty);
            node.SetParameter("DeviceId", camera.DeviceId ?? string.Empty);
            node.SetParameter("ExposureUs", camera.ExposureUs.ToString(CultureInfo.InvariantCulture));
            node.SetParameter("Gain", camera.Gain.ToString(CultureInfo.InvariantCulture));
            node.SetParameter("TriggerMode", camera.TriggerMode ?? "Off");
            node.SetParameter("TriggerSource", camera.TriggerSource ?? "Software");
            node.SetParameter("PixelFormat", camera.PixelFormat ?? "Mono8");
            node.SetParameter("FrameRateEnabled", camera.FrameRateEnabled.ToString());
            node.SetParameter("FrameRate", camera.FrameRate.ToString(CultureInfo.InvariantCulture));
            node.SetParameter("UserSet", camera.UserSet ?? "UserSet1");
            node.SetParameter("LightControllerName", camera.LightControllerName ?? string.Empty);
            node.SetParameter("LightChannels", camera.LightChannels ?? string.Empty);
            node.SetParameter("LightWarmupMs", camera.LightWarmupMs.ToString(CultureInfo.InvariantCulture));
            node.SetParameter("TurnLightOffAfterGrab", camera.TurnLightOffAfterGrab.ToString());
        }
        private LightControllerDefinition ResolveLightController(string controllerName, string stationName)
        {
            var controllers = LightControllers.Where(x =>
                x.Enabled &&
                string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase)).ToList();
            if (string.IsNullOrWhiteSpace(controllerName))
            {
                if (controllers.Count == 0) return null;
                if (controllers.Count == 1) return controllers[0];
                throw new InvalidOperationException("工站 " + stationName + " 有多个光源控制器，请明确配置控制器名称。");
            }
            var controller = controllers.FirstOrDefault(x => string.Equals(x.Name, controllerName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (controller == null)
                throw new InvalidOperationException(string.Format("工站 {0} 中找不到已启用的光源控制器“{1}”。", stationName, controllerName));
            return controller;
        }
        public ObservableCollection<string> AvailableNodeTypes { get; private set; }
        public ObservableCollection<string> AvailablePlatforms { get; private set; }
        public ObservableCollection<string> AvailableImageSources { get; private set; }
        public ObservableCollection<string> AvailableDataSources { get; private set; }
        public ObservableCollection<string> AvailableJudgeDataSources { get; private set; }
        public ObservableCollection<string> AvailableStationCameras { get; private set; }
        public ObservableCollection<string> AvailableRuntimeBindings { get; private set; }
        public ObservableCollection<RuntimeBindingOption> AvailableRuntimeImageBindings { get; private set; }
        public ObservableCollection<string> AvailableCommunicationChannels { get; private set; }
        public ObservableCollection<string> AvailableCommunicationDataTypes { get; private set; }
        public ObservableCollection<string> AvailableTriggerDataTypes { get; private set; }
        public ObservableCollection<string> AvailableTriggerModes { get; private set; }
        public ObservableCollection<string> AvailableCommunicationFieldModes { get; private set; }
        public ObservableCollection<string> AvailableTriggerMatchFields { get; private set; }
        public LightControllerRegistry LightControllerRegistry { get { return _lights; } }
        public CommunicationRegistry CommunicationRegistry { get { return _communications; } }
        public CommunicationWriteItemViewModel SelectedCommunicationWrite { get { return _selectedCommunicationWrite; } set { Set(ref _selectedCommunicationWrite, value); } }
        public CommunicationFieldExtractionViewModel SelectedTriggerField { get { return _selectedTriggerField; } set { Set(ref _selectedTriggerField, value); } }
        public ImageViewDocumentViewModel SelectedImageDocument
        {
            get { return _selectedImageDocument; }
            set
            {
                if (Set(ref _selectedImageDocument, value) && value != null)
                {
                    _previewImage = value.Source;
                    OnPropertyChanged("PreviewImage");
                }
            }
        }
        public AsyncRelayCommand LoadSolutionCommand { get; private set; }
        public AsyncRelayCommand RunCommand { get; private set; }
        public AsyncRelayCommand CloseSolutionCommand { get; private set; }
        public RelayCommand AddNodeCommand { get; private set; }
        public RelayCommand DeleteNodeCommand { get; private set; }
        public RelayCommand UndoDeleteNodeCommand { get; private set; }
        public Func<FlowNodeViewModel, bool> DeleteNodeConfirmation { get; set; }
        public RelayCommand CopyNodeCommand { get; private set; }
        public RelayCommand PasteNodeCommand { get; private set; }
        public RelayCommand MoveUpCommand { get; private set; }
        public RelayCommand MoveDownCommand { get; private set; }
        public RelayCommand ToggleNodeCommand { get; private set; }
        public AsyncRelayCommand RunAllCommand { get; private set; }
        public AsyncRelayCommand RunProductionOnceCommand { get; private set; }
        public AsyncRelayCommand RunContinuousCommand { get; private set; }
        public AsyncRelayCommand RunCommunicationTriggerCommand { get; private set; }
        public AsyncRelayCommand RunSelectedCommand { get; private set; }
        public AsyncRelayCommand RunFromSelectedCommand { get; private set; }
        public RelayCommand StopCommand { get; private set; }

        public string ProjectName { get { return _projectName; } set { if (Set(ref _projectName, value)) { OnPropertyChanged("ProjectStatusText"); RefreshCommunicationStatusSnapshot(); } } }
        public string RecipeName { get { return _recipeName; } set { Set(ref _recipeName, value); } }
        public string StationName { get { return _stationName; } set { Set(ref _stationName, value); } }
        public string FlowName { get { return _flowName; } set { Set(ref _flowName, value); } }
        public string CurrentProjectPath { get { return _currentProjectPath; } private set { Set(ref _currentProjectPath, value); } }
        public string CurrentFlowPath { get { return _currentFlowPath; } private set { if (Set(ref _currentFlowPath, value)) OnPropertyChanged("CurrentFlowStatusText"); } }
        public string ProjectStatusText { get { return LocalizationService.T("项目") + (LocalizationService.IsEnglish ? ": " : "：") + ProjectName; } }
        public string CurrentFlowStatusText { get { return string.IsNullOrWhiteSpace(CurrentFlowPath) ? LocalizationService.T("流程尚未保存") : CurrentFlowPath; } }
        public string ImageDocumentCountText { get { return string.Format(LocalizationService.T("共 {0} 个画面"), ImageDocuments == null ? 0 : ImageDocuments.Count); } }

        public FlowNodeViewModel SelectedNode
        {
            get { return _selectedNode; }
            set
            {
                if (Set(ref _selectedNode, value))
                {
                    if (value != null)
                        ApplyNodeToPlatformEditors(value);
                    RaiseCommands();
                }
            }
        }

        public string SolutionPath { get { return _solutionPath; } set { if (Set(ref _solutionPath, value)) { SetSelectedParameterFor("VisionMasterProcedureNode", "SolutionPath", value); RefreshRouteChoices(); RaiseCommands(); } } }
        public string SolutionPassword { get { return _solutionPassword; } set { if (Set(ref _solutionPassword, value)) SetSelectedParameterFor("VisionMasterProcedureNode", "SolutionPassword", value); } }
        public string SelectedProcedure { get { return _selectedProcedure; } set { if (Set(ref _selectedProcedure, value)) { SetSelectedParameterFor("VisionMasterProcedureNode", "ProcedureName", value); RefreshRouteChoices(); RaiseCommands(); } } }
        public string ImagePath { get { return _imagePath; } set { if (Set(ref _imagePath, value)) { SetSelectedVisualParameter("ImagePath", value); LoadPreview(value); } } }
        public string ImageInputName { get { return _imageInputName; } set { if (Set(ref _imageInputName, value)) SetSelectedParameterFor("VisionMasterProcedureNode", "ImageInputName", value); } }
        public string OkOutputName { get { return _okOutputName; } set { if (Set(ref _okOutputName, value)) SetSelectedParameterFor("VisionMasterProcedureNode", "OkOutputName", value); } }
        public string VisionProToolBlockPath { get { return _visionProToolBlockPath; } set { if (Set(ref _visionProToolBlockPath, value)) { SetSelectedParameterFor("VisionProToolBlockNode", "ToolBlockPath", value); RefreshRouteChoices(); } } }
        public string VisionProImageInputName { get { return _visionProImageInputName; } set { if (Set(ref _visionProImageInputName, value)) SetSelectedParameterFor("VisionProToolBlockNode", "ImageInputName", value); } }
        public string VisionProOkOutputName { get { return _visionProOkOutputName; } set { if (Set(ref _visionProOkOutputName, value)) SetSelectedParameterFor("VisionProToolBlockNode", "OkOutputName", value); } }
        public string HalconProcedurePath { get { return _halconProcedurePath; } set { if (Set(ref _halconProcedurePath, value)) { SetSelectedParameterFor("HalconProcedureNode", "ProcedurePath", value); RefreshRouteChoices(); } } }
        public string HalconImageInputName { get { return _halconImageInputName; } set { if (Set(ref _halconImageInputName, value)) SetSelectedParameterFor("HalconProcedureNode", "ImageInputName", value); } }
        public string HalconOkOutputName { get { return _halconOkOutputName; } set { if (Set(ref _halconOkOutputName, value)) SetSelectedParameterFor("HalconProcedureNode", "OkOutputName", value); } }
        public string SelectedImageSourceKey { get { return _selectedImageSourceKey; } set { if (Set(ref _selectedImageSourceKey, value)) SetSelectedVisualParameter("ImageSourceKey", value); } }
        public string VisualImageInputMode { get { return _visualImageInputMode; } set { if (Set(ref _visualImageInputMode, value ?? "SingleFile")) SetSelectedVisualParameter("ImageInputMode", value ?? "SingleFile"); } }
        public string VisualImageFolder { get { return _visualImageFolder; } set { if (Set(ref _visualImageFolder, value ?? string.Empty)) SetSelectedVisualParameter("ImageFolder", value ?? string.Empty); } }
        public bool VisualIncludeSubfolders { get { return _visualIncludeSubfolders; } set { if (Set(ref _visualIncludeSubfolders, value)) SetSelectedVisualParameter("IncludeSubfolders", value.ToString()); } }
        public bool VisualLoopFolder { get { return _visualLoopFolder; } set { if (Set(ref _visualLoopFolder, value)) SetSelectedVisualParameter("LoopFolder", value.ToString()); } }
        public string VisualFolderSort { get { return _visualFolderSort; } set { if (Set(ref _visualFolderSort, value ?? "NameAscending")) SetSelectedVisualParameter("FolderSort", value ?? "NameAscending"); } }
        public string CommunicationChannel { get { return _communicationChannel; } set { if (Set(ref _communicationChannel, value)) SetSelectedParameterFor("CommunicationWriteNode", "Channel", value); } }
        public string CommunicationAddress { get { return _communicationAddress; } set { if (Set(ref _communicationAddress, value)) SetSelectedParameterFor("CommunicationWriteNode", "Address", value); } }
        public string CommunicationSourceKey { get { return _communicationSourceKey; } set { if (Set(ref _communicationSourceKey, value)) SetSelectedParameterFor("CommunicationWriteNode", "SourceKey", value); } }
        public string CommunicationDataType { get { return _communicationDataType; } set { if (Set(ref _communicationDataType, value)) SetSelectedParameterFor("CommunicationWriteNode", "DataType", value); } }
        public int ContinuousIntervalMs { get { return _continuousIntervalMs; } set { Set(ref _continuousIntervalMs, Math.Max(0, value)); } }
        public string TriggerChannel
        {
            get { return _triggerChannel; }
            set
            {
                if (!Set(ref _triggerChannel, value)) return;
                RefreshCommunicationTriggerUi(true);
            }
        }
        public string TriggerAddress { get { return _triggerAddress; } set { Set(ref _triggerAddress, value); } }
        public string TriggerDataType { get { return _triggerDataType; } set { Set(ref _triggerDataType, value); } }
        public string TriggerMode { get { return _triggerMode; } set { Set(ref _triggerMode, value); } }
        public string TriggerExpectedValue { get { return _triggerExpectedValue; } set { Set(ref _triggerExpectedValue, value); } }
        public string TriggerMatchField { get { return _triggerMatchField; } set { SetTriggerFieldSelection(ref _triggerMatchField, value, "TriggerMatchField"); } }
        public string RecipeSwitchCommandField { get { return _recipeSwitchCommandField; } set { SetTriggerFieldSelection(ref _recipeSwitchCommandField, value, "RecipeSwitchCommandField"); } }
        public string RecipeSwitchCommandValue { get { return _recipeSwitchCommandValue; } set { Set(ref _recipeSwitchCommandValue, value ?? string.Empty); } }
        public string RecipeSwitchValueField { get { return _recipeSwitchValueField; } set { SetTriggerFieldSelection(ref _recipeSwitchValueField, value, "RecipeSwitchValueField"); } }
        public int TriggerPollIntervalMs { get { return _triggerPollIntervalMs; } set { Set(ref _triggerPollIntervalMs, Math.Max(20, value)); } }
        public bool IsTcpTriggerChannel
        {
            get
            {
                var channel = Communications == null ? null : Communications.FirstOrDefault(x => string.Equals(x.Name, TriggerChannel, StringComparison.OrdinalIgnoreCase));
                return channel != null && CommunicationRegistry.IsTcpProtocol(channel.Protocol);
            }
        }
        public bool IsPlcTriggerChannel { get { return !IsTcpTriggerChannel; } }
        public bool CanPasteNode { get { return !IsBusy && _nodeClipboard != null; } }
        public bool CanPasteProjectStructure { get { return _stationClipboard != null || _flowClipboard != null; } }
        public string ProjectStructureClipboardKind { get { return _projectStructureClipboardKind; } }
        public string TriggerAddressLabel { get { return LocalizationService.T(IsTcpTriggerChannel ? "读取地址（TCP不使用）" : "读取地址"); } }
        public string TriggerDataTypeLabel { get { return LocalizationService.T(IsTcpTriggerChannel ? "数据类型（TCP固定文本）" : "数据类型"); } }
        public string TriggerExpectedValueLabel { get { return LocalizationService.T(IsTcpTriggerChannel ? "指定字符串" : "目标值"); } }
        public string TriggerHelpText
        {
            get
            {
                return LocalizationService.T(IsTcpTriggerChannel
                    ? "每个流程可配置独立的匹配字段和值；启动后，共享 TCP 通道会在当前型号的所有已启用流程中路由。TextEquals：字段完全相等；TextContains：字段包含指定值。"
                    : "RisingEdge：0→非0；ValueEquals：进入目标值时触发；AnyChange：数值变化时触发。");
            }
        }

        /// <summary>
        /// Rehydrates the strongly typed editor bindings for a node even when it is already
        /// selected. This is used when a parameter draft has just been applied before opening
        /// one of the detached advanced editors.
        /// </summary>
        public void PrepareNodeEditor(FlowNodeViewModel node)
        {
            if (node == null) return;
            EnsureNodeEditorDefaults(node);
            if (string.Equals(node.NodeType, "CameraGrabNode", StringComparison.OrdinalIgnoreCase))
                TrySyncCameraNodeParameters(node, node.Get("CameraName", string.Empty));
            if (string.Equals(node.NodeType, "CommunicationWriteNode", StringComparison.OrdinalIgnoreCase))
                EnsureCommunicationNodeDefaults(node);
            if (!ReferenceEquals(SelectedNode, node)) SelectedNode = node;
            else
            {
                ApplyNodeToPlatformEditors(node);
                RaiseCommands();
            }
            RefreshRouteChoices();
        }

        public NodeParameterEditorDefinition ResolveNodeParameterEditor(FlowNodeViewModel node, string key)
        {
            var nodeType = node == null ? string.Empty : node.NodeType;
            var fallback = NodeCatalog.ResolveParameterEditor(nodeType, key);
            IEnumerable<string> options = null;
            if (string.Equals(key, "CameraName", StringComparison.OrdinalIgnoreCase))
                options = AvailableStationCameras;
            else if (string.Equals(key, "ControllerName", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(key, "LightControllerName", StringComparison.OrdinalIgnoreCase))
                options = LightControllers.Where(x => x.Enabled && (string.IsNullOrWhiteSpace(StationName) ||
                    string.Equals(x.StationName, StationName, StringComparison.OrdinalIgnoreCase))).Select(x => x.Name);
            else if (string.Equals(key, "ImageSourceKey", StringComparison.OrdinalIgnoreCase))
                options = AvailableImageSources;
            else if (string.Equals(key, "InputKey", StringComparison.OrdinalIgnoreCase))
                options = AvailableJudgeDataSources;
            else if (string.Equals(key, "SourceKey", StringComparison.OrdinalIgnoreCase))
                options = AvailableDataSources;
            else if (string.Equals(key, "Channel", StringComparison.OrdinalIgnoreCase))
                options = AvailableCommunicationChannels;
            else if (string.Equals(key, "ProcedureName", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(nodeType, "VisionMasterProcedureNode", StringComparison.OrdinalIgnoreCase))
                options = Procedures;
            if (options == null) return fallback;
            return new NodeParameterEditorDefinition(NodeParameterEditorKind.Enum,
                options.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase), true);
        }
        public bool IsContinuousRunning { get { return _isContinuousRunning; } private set { if (Set(ref _isContinuousRunning, value)) RefreshCommunicationStatusSnapshot(); } }
        public bool IsCommunicationTriggerRunning { get { return _isCommunicationTriggerRunning; } private set { Set(ref _isCommunicationTriggerRunning, value); } }
        public string ActiveRunMode { get { return _activeRunMode; } private set { Set(ref _activeRunMode, value ?? "Idle"); } }
        public string PlatformMessage { get { return _platformMessage; } private set { if (Set(ref _platformMessage, value)) OnPropertyChanged("PlatformMessageDisplay"); } }
        public string PlatformMessageDisplay { get { return LocalizationService.TDynamic(PlatformMessage); } }
        public string RunState { get { return _runState; } private set { if (Set(ref _runState, value)) { OnPropertyChanged("RunStateDisplay"); RefreshCommunicationStatusSnapshot(); } } }
        public string RunStateDisplay { get { return LocalizationService.TDynamic(RunState); } }
        public string CurrentTimeText { get { return _currentTimeText; } private set { Set(ref _currentTimeText, value); } }
        public double CpuUsagePercent
        {
            get { return _cpuUsagePercent; }
            private set
            {
                if (!Set(ref _cpuUsagePercent, value)) return;
                OnPropertyChanged("CpuUsageText");
                OnPropertyChanged("CpuUsageBackground");
                OnPropertyChanged("CpuUsageForeground");
            }
        }
        public double MemoryUsagePercent
        {
            get { return _memoryUsagePercent; }
            private set
            {
                if (!Set(ref _memoryUsagePercent, value)) return;
                OnPropertyChanged("MemoryUsageText");
                OnPropertyChanged("MemoryUsageBackground");
                OnPropertyChanged("MemoryUsageForeground");
            }
        }
        public string CpuUsageText { get { return string.Format(CultureInfo.InvariantCulture, "CPU {0:0}%", CpuUsagePercent); } }
        public string MemoryUsageText { get { return string.Format(CultureInfo.InvariantCulture, "内存 {0:0}%", MemoryUsagePercent); } }
        public Brush CpuUsageBackground { get { return ResourceBackground(CpuUsagePercent); } }
        public Brush MemoryUsageBackground { get { return ResourceBackground(MemoryUsagePercent); } }
        public Brush CpuUsageForeground { get { return ResourceForeground(CpuUsagePercent); } }
        public Brush MemoryUsageForeground { get { return ResourceForeground(MemoryUsagePercent); } }
        private void UpdateSystemResourceUsage()
        {
            double cpu;
            double memory;
            if (!_systemResourceMonitor.TrySample(out cpu, out memory)) return;
            CpuUsagePercent = cpu;
            MemoryUsagePercent = memory;
        }

        private static Brush ResourceBackground(double percent)
        {
            var level = SystemResourceMonitor.Classify(percent);
            if (level == ResourceUsageLevel.Critical) return CreateFrozenBrush(220, 38, 38);
            if (level == ResourceUsageLevel.Warning) return CreateFrozenBrush(250, 204, 21);
            return CreateFrozenBrush(255, 255, 255);
        }

        private static Brush ResourceForeground(double percent)
        {
            return SystemResourceMonitor.Classify(percent) == ResourceUsageLevel.Normal
                ? CreateFrozenBrush(51, 92, 129)
                : CreateFrozenBrush(255, 255, 255);
        }

        private static Brush CreateFrozenBrush(byte red, byte green, byte blue)
        {
            var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
            if (brush.CanFreeze) brush.Freeze();
            return brush;
        }
        public string ResultState { get { return _resultState; } private set { Set(ref _resultState, value); } }
        public string ResultMessage { get { return _resultMessage; } private set { if (Set(ref _resultMessage, value)) OnPropertyChanged("ResultMessageDisplay"); } }
        public string ResultMessageDisplay { get { return LocalizationService.TDynamic(ResultMessage); } }
        public string CycleTime { get { return _cycleTime; } private set { Set(ref _cycleTime, value); } }
        public bool IsBusy { get { return _isBusy; } private set { if (Set(ref _isBusy, value)) RaiseCommands(); } }
        public BitmapSource PreviewImage
        {
            get { return _previewImage; }
            private set
            {
                if (Set(ref _previewImage, value) && SelectedImageDocument != null)
                    SelectedImageDocument.Source = value;
            }
        }

        public RuntimeUiDefinition RuntimeUi
        {
            get { return _runtimeUi; }
            private set
            {
                if (object.ReferenceEquals(_runtimeUi, value)) return;
                _runtimeUi = value;
                OnPropertyChanged("RuntimeUi");
            }
        }
        public long RuntimeTotalCount { get { return _runtimeTotalCount; } private set { if (Set(ref _runtimeTotalCount, value)) OnPropertyChanged("RuntimeYieldRate"); } }
        public long RuntimeOkCount { get { return _runtimeOkCount; } private set { if (Set(ref _runtimeOkCount, value)) OnPropertyChanged("RuntimeYieldRate"); } }
        public long RuntimeNgCount { get { return _runtimeNgCount; } private set { Set(ref _runtimeNgCount, value); } }
        public long RuntimeErrorCount { get { return _runtimeErrorCount; } private set { Set(ref _runtimeErrorCount, value); } }
        public double RuntimeYieldRate { get { return RuntimeTotalCount <= 0 ? 0 : RuntimeOkCount * 100.0 / RuntimeTotalCount; } }
        public long RuntimeCycleId { get { return _runtimeCycleId; } private set { Set(ref _runtimeCycleId, value); } }
        public event EventHandler RuntimeDataChanged;

        public object ResolveRuntimeValue(string key)
        {
            var normalized = (key ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(normalized)) return null;
            if (string.Equals(normalized, "$System.ProjectName", StringComparison.OrdinalIgnoreCase)) return ProjectName;
            if (string.Equals(normalized, "$System.RecipeName", StringComparison.OrdinalIgnoreCase)) return RecipeName;
            if (string.Equals(normalized, "$System.StationName", StringComparison.OrdinalIgnoreCase)) return StationName;
            if (string.Equals(normalized, "$System.FlowName", StringComparison.OrdinalIgnoreCase)) return FlowName;
            if (string.Equals(normalized, "$System.RunState", StringComparison.OrdinalIgnoreCase)) return RunState;
            if (string.Equals(normalized, "$System.ResultState", StringComparison.OrdinalIgnoreCase)) return ResultState;
            if (string.Equals(normalized, "$System.ResultMessage", StringComparison.OrdinalIgnoreCase)) return ResultMessage;
            if (string.Equals(normalized, "$System.CycleTime", StringComparison.OrdinalIgnoreCase)) return CycleTime;
            if (string.Equals(normalized, "$System.TotalCount", StringComparison.OrdinalIgnoreCase)) return RuntimeTotalCount;
            if (string.Equals(normalized, "$System.OkCount", StringComparison.OrdinalIgnoreCase)) return RuntimeOkCount;
            if (string.Equals(normalized, "$System.NgCount", StringComparison.OrdinalIgnoreCase)) return RuntimeNgCount;
            if (string.Equals(normalized, "$System.ErrorCount", StringComparison.OrdinalIgnoreCase)) return RuntimeErrorCount;
            if (string.Equals(normalized, "$System.YieldRate", StringComparison.OrdinalIgnoreCase)) return RuntimeYieldRate;
            if (string.Equals(normalized, "$System.CurrentTime", StringComparison.OrdinalIgnoreCase)) return CurrentTimeText;
            if (string.Equals(normalized, "$System.RuntimeCycleId", StringComparison.OrdinalIgnoreCase)) return RuntimeCycleId;
            if (string.Equals(normalized, "$Logs", StringComparison.OrdinalIgnoreCase)) return Logs;
            if (string.Equals(normalized, "$Images", StringComparison.OrdinalIgnoreCase)) return ImageDocuments;
            if (string.Equals(normalized, "$Image.Active", StringComparison.OrdinalIgnoreCase))
            {
                var image = ResolveRuntimeImageDocument(normalized);
                return image == null ? null : image.Source;
            }
            lock (_runtimeDataSync)
            {
                object value;
                if (_runtimeOperatorValues.TryGetValue(NormalizeOperatorKey(normalized), out value)) return value;
                if (_runtimeSnapshot.TryGetValue(normalized, out value)) return value;
                var legacyKey = NormalizeDataSourceKey(normalized);
                return _runtimeSnapshot.TryGetValue(legacyKey, out value) ? value : null;
            }
        }

        public IEnumerable ResolveRuntimeItems(string key)
        {
            if (string.Equals((key ?? string.Empty).Trim(), "$Logs", StringComparison.OrdinalIgnoreCase)) return Logs;
            if (string.Equals((key ?? string.Empty).Trim(), "$Images", StringComparison.OrdinalIgnoreCase)) return ImageDocuments;
            var value = ResolveRuntimeValue(key);
            if (value == null || value is string) return new object[0];
            return value as IEnumerable ?? new[] { value };
        }

        public ImageViewDocumentViewModel ResolveRuntimeImageDocument(string key)
        {
            var requested = (key ?? string.Empty).Trim();
            var normalized = string.IsNullOrWhiteSpace(requested) ? "$Image.Active" : requested;
            ImageViewDocumentViewModel pendingDocument = null;
            object pendingValue = null;
            lock (_runtimeDataSync)
            {
                object snapshotValue;
                if (_runtimeSnapshot.TryGetValue(normalized, out snapshotValue) && snapshotValue is ImageViewDocumentViewModel)
                {
                    var snapshotImage = (ImageViewDocumentViewModel)snapshotValue;
                    if (snapshotImage.Source == null && _runtimeNodeImageValues.TryGetValue(normalized, out pendingValue)) pendingDocument = snapshotImage;
                    else return snapshotImage;
                }
                if (pendingDocument == null && !normalized.StartsWith("$Image.", StringComparison.OrdinalIgnoreCase) &&
                    _runtimeSnapshot.TryGetValue("$Image." + normalized, out snapshotValue) && snapshotValue is ImageViewDocumentViewModel)
                    return (ImageViewDocumentViewModel)snapshotValue;
                ImageViewDocumentViewModel nodeImage;
                if (pendingDocument == null && _runtimeNodeImages.TryGetValue(normalized, out nodeImage))
                {
                    if (nodeImage.Source == null && _runtimeNodeImageValues.TryGetValue(normalized, out pendingValue)) pendingDocument = nodeImage;
                    else return nodeImage;
                }
            }
            if (pendingDocument != null)
            {
                var pendingImage = ToRuntimeBitmapSource(pendingValue);
                if (pendingImage != null)
                {
                    lock (_runtimeDataSync)
                    {
                        if (pendingDocument.Source == null) pendingDocument.Source = pendingImage;
                    }
                }
                return pendingDocument;
            }

            if (ImageDocuments == null) return null;
            if (string.Equals(normalized, "$Image.Active", StringComparison.OrdinalIgnoreCase))
            {
                var activeKey = ActiveFlowDocumentKey();
                return ImageDocuments.FirstOrDefault(x => string.Equals(x.Key, activeKey, StringComparison.OrdinalIgnoreCase))
                    ?? SelectedImageDocument ?? ImageDocuments.FirstOrDefault();
            }
            var suffix = normalized.StartsWith("$Image.", StringComparison.OrdinalIgnoreCase) ? normalized.Substring(7) : normalized;
            return ImageDocuments.FirstOrDefault(x => string.Equals(x.Key, suffix, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Title, suffix, StringComparison.OrdinalIgnoreCase));
        }
        public void SetRuntimeOperatorValue(string key, object value)
        {
            var normalized = NormalizeOperatorKey(key);
            if (string.IsNullOrWhiteSpace(normalized) || string.Equals(normalized, "$Operator.", StringComparison.OrdinalIgnoreCase)) return;
            lock (_runtimeDataSync) _runtimeOperatorValues[normalized] = value;
            if (AvailableRuntimeBindings != null && !AvailableRuntimeBindings.Any(x => string.Equals(x, normalized, StringComparison.OrdinalIgnoreCase))) AvailableRuntimeBindings.Add(normalized);
            RaiseRuntimeDataChanged();
        }

        public void ResetRuntimeStatistics()
        {
            RuntimeTotalCount = 0;
            RuntimeOkCount = 0;
            RuntimeNgCount = 0;
            RuntimeErrorCount = 0;
            RaiseRuntimeDataChanged();
        }

        public void SetRuntimeUi(RuntimeUiDefinition definition)
        {
            definition = definition ?? RuntimeUiDefaults.CreateDefault();
            definition.Normalize();
            RuntimeUi = definition;
        }
        public void NewProject()
        {
            if (_runCancellation != null) _runCancellation.Cancel();
            _yoloFolderSequences.Clear();
            _visualFolderSequences.Clear();
            _deletedNodes.Clear();
            ProjectName = "VisionFlowStudio";
            RecipeName = "Model_A";
            StationName = "Station_01";
            FlowName = "MainFlow";
            _currentFlowId = "MainFlow";
            CurrentProjectPath = null;
            ActiveProjectModeId = null;
            _savedProjectFingerprint = null;
            CurrentFlowPath = null;
            Recipes.Clear(); Recipes.Add(new RecipeDefinition { Name = "Model_A", Enabled = true });
            Stations.Clear(); Stations.Add(new StationDefinition { Name = "Station_01", Enabled = true });
            StationFlows.Clear();
            Cameras.Clear(); Cameras.Add(new CameraDefinition { Name = "Camera_01", RecipeName = string.Empty, StationName = "Station_01" });
            LightControllers.Clear();
            Communications.Clear(); Communications.Add(new CommunicationDefinition());
            CommunicationWrites.Clear();
            Logs.Clear();
            ResetRuntimeSession(RuntimeUiDefaults.CreateDefault());
            NewFlow();
            NormalizeProjectStructure();
            RefreshImageDocuments();
            CaptureCurrentStationFlow();
            RefreshProjectTree();
            RefreshRouteChoices();
            AddLog("EDIT", "已创建新项目。");
        }

        public void NewFlow()
        {
            _yoloFolderSequences.Clear();
            _visualFolderSequences.Clear();
            FlowSteps.Clear();
            FlowSteps.Add(FlowNodeViewModel.Create("图像准备", "LogNode", "采集", "Common", "Message", "图像输入已准备"));
            FlowSteps.Add(CreateVisionMasterNode());
            FlowSteps.Add(FlowNodeViewModel.Create("结果判定", "LimitJudgeNode", "判定", "Common", "InputKey", "VisionMaster 流程.VisionMasterOK", "Min", "1", "Max", "1"));
            FlowSteps.Add(FlowNodeViewModel.Create("运行日志", "LogNode", "数据", "Common", "Message", "流程执行完成"));
            FlowName = "MainFlow";
            _currentFlowId = "MainFlow";
            ApplyFlowRuntimeSettings(new FlowDocument());
            CurrentFlowPath = null;
            SelectedNode = FlowSteps.FirstOrDefault();
            Renumber();
            CaptureCurrentStationFlow();
            RefreshProjectTree();
            AddLog("EDIT", "已创建新流程。");
        }

        public void NewStationRecipeFlow()
        {
            CaptureCurrentStationFlow();
            if (!Recipes.Any(x => string.Equals(x.Name, RecipeName, StringComparison.OrdinalIgnoreCase)))
            {
                var recipe = Recipes.FirstOrDefault() ?? new RecipeDefinition { Name = "Model_A", Enabled = true };
                if (!Recipes.Contains(recipe)) Recipes.Add(recipe);
                RecipeName = recipe.Name;
            }
            var station = GetActiveStation();
            if (station == null)
            {
                station = new StationDefinition { Name = string.IsNullOrWhiteSpace(StationName) ? "Station_01" : StationName, Enabled = true };
                Stations.Add(station);
            }
            var flowName = NextFlowName(station.Name, RecipeName);
            var document = CreateDefaultFlowDocument(station.Name, RecipeName);
            document.FlowName = flowName;
            StampFlowDocument(document, station.Name, RecipeName, flowName);
            var stationFlow = new StationRecipeFlowDefinition
            {
                StationName = station.Name,
                RecipeName = RecipeName,
                FlowId = CreateUniqueFlowId(station.Name, RecipeName, flowName),
                FlowName = flowName,
                FlowFile = string.Empty,
                Flow = document,
                Enabled = true
            };
            StationFlows.Add(stationFlow);
            ActivateStationFlow(stationFlow, false);
            RefreshProjectTree();
            RefreshImageDocuments();
            AddLog("EDIT", "已新增流程：" + station.Name + " / " + RecipeName + " / " + flowName);
        }

        public void LoadFlow(string path)
        {
            CaptureCurrentStationFlow();
            var hasStationRecipeContext = FlowDocumentStore.HasStationRecipeContext(path);
            var document = FlowDocumentStore.Load(path);
            var stationFlow = ResolveStationFlowForLoadedDocument(document, path, hasStationRecipeContext);
            if (stationFlow != null)
            {
                ApplyLoadedDocumentToStationFlow(stationFlow, document, path);
                RecipeName = stationFlow.RecipeName;
                ActivateStationFlow(stationFlow, false);
            }
            else
            {
                FlowSteps.Clear();
                foreach (var node in (document.Nodes ?? new List<FlowNodeConfig>()).ToArray())
                    FlowSteps.Add(new FlowNodeViewModel(node));
                FlowName = string.IsNullOrWhiteSpace(document.FlowName) ? "MainFlow" : document.FlowName;
                ApplyFlowRuntimeSettings(document);
                CurrentFlowPath = path;
                SelectedNode = FlowSteps.FirstOrDefault();
                Renumber();
                CaptureCurrentStationFlow();
            }
            RefreshProjectTree();
            AddLog("INFO", "已打开流程：" + path);
        }

        public void SaveFlow(string path)
        {
            var document = CreateCurrentFlowDocument();
            FlowDocumentStore.Save(document, path);
            CurrentFlowPath = path;
            CaptureCurrentStationFlow();
            RefreshProjectTree();
            AddLog("INFO", "流程已保存：" + path);
        }

        public void SaveProject(string path, string password, bool automatic = false)
        {
            CaptureCurrentStationFlow();
            NormalizeProjectStructure();
            StampAllStationFlows();
            var document = CreateCurrentProjectDocument(DateTime.Now);
            ProjectDataStore.Save(document, path, password); CurrentProjectPath = path; UpdateActiveProjectMode();
            RefreshSavedProjectFingerprint();
            AddLog(automatic ? "AUTO" : "INFO", (automatic ? "项目已自动保存：" : "加密项目已保存：") + path);
        }

        public void ReportApplicationLog(string level, string message) { AddLog(level, message); }

        public void LoadProject(string path, string password)
        {
            var document = ProjectDataStore.Load(path, password);
            ApplyProjectDocument(document, path, false);
            AddLog("INFO", "加密项目已加载：" + path);
        }

        private void ApplyProjectDocument(ProjectDocument document, string path, bool preserveCommunications)
        {
            if (document == null) throw new ArgumentNullException("document");
            _yoloFolderSequences.Clear();
            _visualFolderSequences.Clear();
            _deletedNodes.Clear();
            ProjectName = document.ProjectName; CurrentProjectPath = path;
            ResetRuntimeSession(document.RuntimeUi);
            var savedRecipeName = document.RecipeName;
            var savedStationName = document.StationName;
            Recipes.Clear(); foreach (var item in document.Recipes ?? new List<RecipeDefinition>()) Recipes.Add(item);
            Stations.Clear(); foreach (var item in document.Stations ?? new List<StationDefinition>()) Stations.Add(item);
            StationFlows.Clear(); foreach (var item in document.StationFlows ?? new List<StationRecipeFlowDefinition>()) StationFlows.Add(item);
            Cameras.Clear(); foreach (var item in document.Cameras ?? new List<CameraDefinition>()) Cameras.Add(item);
            LightControllers.Clear(); foreach (var item in document.LightControllers ?? new List<LightControllerDefinition>()) LightControllers.Add(item);
            if (!preserveCommunications)
            {
                Communications.Clear(); foreach (var item in document.Communications ?? new List<CommunicationDefinition>()) Communications.Add(item);
            }
            NormalizeProjectStructure();
            RecipeName = Recipes.Any(x => string.Equals(x.Name, savedRecipeName, StringComparison.OrdinalIgnoreCase))
                ? savedRecipeName
                : (Recipes.FirstOrDefault() == null ? "Model_A" : Recipes.First().Name);
            StationName = Stations.Any(x => string.Equals(x.Name, savedStationName, StringComparison.OrdinalIgnoreCase))
                ? savedStationName
                : (Stations.FirstOrDefault() == null ? "Station_01" : Stations.First().Name);
            StampAllStationFlows();
            var station = Stations.FirstOrDefault(x => string.Equals(x.Name, StationName, StringComparison.OrdinalIgnoreCase)) ?? Stations.FirstOrDefault();
            if (station != null) ActivateStation(station, false);
            else NewFlow();
            StartAutomaticDeviceReconnect();
            RefreshProjectTree();
            UpdateActiveProjectMode();
            RefreshSavedProjectFingerprint();
            if (_projectSwitchingConfigured && !preserveCommunications) RestartProjectModeTrigger();
        }

        private ProjectDocument CreateCurrentProjectDocument(DateTime modifiedTime)
        {
            var document = new ProjectDocument
            {
                ProjectName = ProjectName, RecipeName = RecipeName, StationName = StationName,
                FlowFile = string.Empty, ModifiedTime = modifiedTime,
                RuntimeUi = RuntimeUi == null ? RuntimeUiDefaults.CreateDefault() : RuntimeUi.Clone()
            };
            document.Recipes.AddRange(Recipes); document.Stations.AddRange(Stations); document.StationFlows.AddRange(StationFlows);
            document.Cameras.AddRange(Cameras); document.LightControllers.AddRange(LightControllers); document.Communications.AddRange(Communications);
            return document;
        }

        private static string ComputeProjectFingerprint(ProjectDocument document)
        {
            // Communication channels are session-global during SetMode and are intentionally
            // excluded from the project-edit check.
            document.ModifiedTime = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            document.Communications = new List<CommunicationDefinition>();
            // XML DataContract serialization is used only for an in-memory hash. Unlike
            // DataContractJsonSerializer it safely handles DateTime.MinValue/MaxValue
            // that may exist in older or vendor-derived project data.
            var serializer = new DataContractSerializer(typeof(ProjectDocument));
            using (var stream = new MemoryStream())
            using (var sha = SHA256.Create())
            {
                serializer.WriteObject(stream, document);
                return Convert.ToBase64String(sha.ComputeHash(stream.ToArray()));
            }
        }

        private void RefreshSavedProjectFingerprint()
        {
            try { _savedProjectFingerprint = ComputeProjectFingerprint(CreateCurrentProjectDocument(DateTime.UtcNow)); }
            catch (Exception ex)
            {
                // Saving/loading the encrypted project has already succeeded. A diagnostic
                // hash must never turn that successful operation into a save failure.
                _savedProjectFingerprint = null;
                AddLog("WARN", "未保存修改检测初始化失败，不影响工程保存：" + ex.Message);
            }
        }

        private bool HasUnsavedProjectChanges()
        {
            if (string.IsNullOrWhiteSpace(CurrentProjectPath) || string.IsNullOrWhiteSpace(_savedProjectFingerprint)) return false;
            CaptureCurrentStationFlow();
            var current = ComputeProjectFingerprint(CreateCurrentProjectDocument(DateTime.UtcNow));
            return !string.Equals(current, _savedProjectFingerprint, StringComparison.Ordinal);
        }

        public void ConfigureProjectSwitching(Func<string> passwordProvider, string catalogPath = null)
        {
            _projectSwitchPasswordProvider = passwordProvider ?? delegate { return string.Empty; };
            if (!string.IsNullOrWhiteSpace(catalogPath)) _projectModeCatalogPath = Path.GetFullPath(catalogPath);
            _projectSwitchingConfigured = true;
            ReloadProjectModes();
            RestartProjectModeTrigger();
        }

        public void ReloadProjectModes()
        {
            var document = ProjectModeCatalog.Load(_projectModeCatalogPath);
            ProjectModes.Clear();
            foreach (var mode in document.Modes.OrderBy(x => x.ModeId)) ProjectModes.Add(mode);
            var trigger = document.Trigger ?? new ProjectModeTriggerDefinition();
            ProjectModeTriggerEnabled = trigger.Enabled;
            ProjectModeTriggerChannel = trigger.Channel;
            ProjectModeTriggerAddress = trigger.Address;
            ProjectModeTriggerDataType = trigger.DataType;
            ProjectModeTriggerPollIntervalMs = trigger.PollIntervalMs;
            UpdateActiveProjectMode();
        }

        public void SaveProjectModes()
        {
            ProjectModeCatalog.Save(_projectModeCatalogPath, ProjectModes, CreateProjectModeTriggerDefinition());
            ReloadProjectModes();
            RestartProjectModeTrigger();
            AddLog("INFO", "工程模式映射已保存：" + _projectModeCatalogPath);
        }

        private ProjectModeTriggerDefinition CreateProjectModeTriggerDefinition()
        {
            return new ProjectModeTriggerDefinition
            {
                Enabled = ProjectModeTriggerEnabled,
                Channel = ProjectModeTriggerChannel ?? string.Empty,
                Address = ProjectModeTriggerAddress ?? string.Empty,
                DataType = ProjectModeTriggerDataType ?? "Int16",
                PollIntervalMs = ProjectModeTriggerPollIntervalMs
            };
        }

        public ProjectModeDefinition AddProjectMode()
        {
            var next = 0L;
            while (ProjectModes.Any(x => x.ModeId == next)) next++;
            var item = new ProjectModeDefinition { ModeId = next, DisplayName = "模式 " + next.ToString(CultureInfo.InvariantCulture), Enabled = true };
            if (!string.IsNullOrWhiteSpace(CurrentProjectPath))
            {
                string stored;
                if (ProjectModeCatalog.TryCreateStoredProjectPath(_projectModeCatalogPath, CurrentProjectPath, out stored))
                {
                    item.ProjectPath = stored;
                    item.DisplayName = ProjectName;
                }
            }
            ProjectModes.Add(item);
            return item;
        }

        public void RemoveProjectMode(ProjectModeDefinition item)
        {
            if (item != null) ProjectModes.Remove(item);
        }

        private void UpdateActiveProjectMode()
        {
            ActiveProjectModeId = null;
            if (string.IsNullOrWhiteSpace(CurrentProjectPath) || ProjectModes == null) return;
            var current = Path.GetFullPath(CurrentProjectPath);
            foreach (var mode in ProjectModes.Where(x => x != null && x.Enabled))
            {
                try
                {
                    if (string.Equals(ProjectModeCatalog.ResolveProjectPath(_projectModeCatalogPath, mode), current, StringComparison.OrdinalIgnoreCase))
                    {
                        ActiveProjectModeId = mode.ModeId;
                        return;
                    }
                }
                catch { }
            }
        }

        public void ShowCameraFrame(CameraFrameData frame, string source)
        {
            var bitmap = BitmapSource.Create(frame.Width, frame.Height, 96, 96, PixelFormats.Bgr24, null, frame.BgrPixels, frame.Stride); bitmap.Freeze(); PreviewImage = bitmap;
            ResultState = "CAM"; ResultMessage = string.Format("{0}  {1}×{2}  {3:HH:mm:ss.fff}", source, frame.Width, frame.Height, frame.Timestamp); CycleTime = "--";
            UpdateSelectedImageDocumentState(); AddLog("CAM", ResultMessage);
        }

        public string ResolveDebugImagePath(FlowNodeViewModel visualNode)
        {
            if (visualNode == null) return string.Empty;
            var sourceKey = visualNode.Get("ImageSourceKey", "CameraImagePath");
            var visualIndex = FlowSteps.IndexOf(visualNode);
            var cameras = FlowSteps.Where(x => x.NodeType == "CameraGrabNode" && (visualIndex < 0 || FlowSteps.IndexOf(x) < visualIndex)).Reverse().ToList();
            foreach (var camera in cameras)
            {
                var outputKey = camera.Get("OutputPathKey", "CameraImagePath");
                var matches = string.Equals(sourceKey, outputKey, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(sourceKey, camera.NodeId + "." + outputKey, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(sourceKey, camera.NodeName + "." + outputKey, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(sourceKey, "ImagePath", StringComparison.OrdinalIgnoreCase);
                if (!matches) continue;
                var captured = camera.Get("LastImagePath", string.Empty);
                if (!string.IsNullOrWhiteSpace(captured) && File.Exists(captured)) return captured;
            }
            var direct = visualNode.Get("ImagePath", string.Empty);
            if (!string.IsNullOrWhiteSpace(direct) && File.Exists(direct)) return direct;
            return !string.IsNullOrWhiteSpace(ImagePath) && File.Exists(ImagePath) ? ImagePath : string.Empty;
        }

        public RecipeDefinition AddRecipe()
        {
            CaptureCurrentStationFlow();
            var recipe = new RecipeDefinition { Name = NextModelName(), Enabled = true };
            Recipes.Add(recipe);
            if (Stations.Count == 0) AddStationForActiveRecipe();
            foreach (var station in Stations.ToArray()) EnsureStationRecipeFlow(station.Name, recipe.Name);
            RecipeName = recipe.Name;
            ActivateStation(Stations.FirstOrDefault(x => string.Equals(x.Name, StationName, StringComparison.OrdinalIgnoreCase)) ?? Stations.FirstOrDefault(), false);
            RefreshProjectTree();
            AddLog("EDIT", "已新增型号 " + recipe.Name + "，并为现有工站创建对应流程。");
            return recipe;
        }

        public void RenameRecipe(RecipeDefinition recipe, string newName)
        {
            if (recipe == null) return;
            newName = string.IsNullOrWhiteSpace(newName) ? string.Empty : newName.Trim();
            if (string.IsNullOrWhiteSpace(newName)) throw new InvalidOperationException("型号名称不能为空。");
            if (Recipes.Any(x => !object.ReferenceEquals(x, recipe) && string.Equals(x.Name, newName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("已存在同名型号：" + newName);

            CaptureCurrentStationFlow();
            var oldName = recipe.Name;
            var active = string.Equals(oldName, RecipeName, StringComparison.OrdinalIgnoreCase);
            recipe.Name = newName;
            foreach (var flow in StationFlows.Where(x => string.Equals(x.RecipeName, oldName, StringComparison.OrdinalIgnoreCase)))
            {
                flow.RecipeName = newName;
                StampStationFlow(flow);
            }
            foreach (var camera in Cameras.Where(x => string.Equals(x.RecipeName, oldName, StringComparison.OrdinalIgnoreCase))) camera.RecipeName = newName;
            if (active) RecipeName = newName;
            RefreshImageDocuments();
            RefreshProjectTree();
            SelectActiveFlowImageDocument();
            AddLog("EDIT", "型号已重命名：" + oldName + " → " + newName);
        }

        public StationDefinition AddStationForActiveRecipe()
        {
            if (Recipes.Count == 0) Recipes.Add(new RecipeDefinition { Name = string.IsNullOrWhiteSpace(RecipeName) ? "Model_A" : RecipeName });
            CaptureCurrentStationFlow();
            var index = 1; string name;
            do { name = "Station_" + index.ToString("00"); index++; }
            while (Stations.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)));
            var station = new StationDefinition { Name = name, Enabled = true };
            Stations.Add(station);
            foreach (var recipe in Recipes.ToArray()) EnsureStationRecipeFlow(station.Name, recipe.Name);
            Cameras.Add(new CameraDefinition { Name = "Camera_01", RecipeName = string.Empty, StationName = station.Name });
            ActivateStation(station, false); RefreshProjectTree();
            AddLog("EDIT", "已新增工站 " + name + "，并为所有型号创建对应流程。");
            return station;
        }

        public CameraDefinition AddCameraForActiveStation()
        {
            var station = GetActiveStation() ?? AddStationForActiveRecipe();
            var index = 1; string name;
            do { name = "Camera_" + index.ToString("00"); index++; }
            while (Cameras.Any(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)));
            var camera = new CameraDefinition { Name = name, RecipeName = string.Empty, StationName = station.Name };
            Cameras.Add(camera); RefreshImageDocuments(); RefreshProjectTree(); return camera;
        }

        public LightControllerDefinition AddLightControllerForActiveStation()
        {
            var station = GetActiveStation() ?? AddStationForActiveRecipe();
            var index = 1; string name;
            do { name = "LIGHT_" + index.ToString("00"); index++; }
            while (LightControllers.Any(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)));
            var item = new LightControllerDefinition { Name = name, StationName = station.Name };
            LightControllers.Add(item); RefreshProjectTree(); return item;
        }

        public CommunicationDefinition AddCommunication()
        {
            var index = 1; string name;
            do { name = "PLC_" + index.ToString("00"); index++; } while (Communications.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)));
            var item = new CommunicationDefinition { Name = name }; Communications.Add(item); RefreshProjectTree(); return item;
        }

        public void RemoveRecipe(RecipeDefinition recipe)
        {
            if (recipe == null || Recipes.Count <= 1) return;
            CaptureCurrentStationFlow();
            foreach (var flow in StationFlows.Where(x => string.Equals(x.RecipeName, recipe.Name, StringComparison.OrdinalIgnoreCase)).ToList()) StationFlows.Remove(flow);
            Recipes.Remove(recipe);
            var nextRecipe = Recipes.FirstOrDefault(); if (nextRecipe != null) RecipeName = nextRecipe.Name;
            var next = Stations.FirstOrDefault(x => string.Equals(x.Name, StationName, StringComparison.OrdinalIgnoreCase)) ?? Stations.FirstOrDefault(); if (next != null) ActivateStation(next, false);
            RefreshProjectTree();
        }

        public void RemoveStation(StationDefinition station)
        {
            if (station == null) return;
            if (Stations.Count <= 1) return;
            CaptureCurrentStationFlow(); RemoveStationCore(station);
            var next = Stations.FirstOrDefault();
            if (next != null) ActivateStation(next, false); RefreshImageDocuments(); RefreshProjectTree();
        }

        public void RemoveCamera(CameraDefinition camera) { if (camera != null) { Cameras.Remove(camera); RefreshImageDocuments(); RefreshProjectTree(); } }
        public void RemoveLightController(LightControllerDefinition item) { if (item != null) { _lights.Disconnect(item); LightControllers.Remove(item); RefreshProjectTree(); } }
        public void RemoveCommunication(CommunicationDefinition item) { if (item != null) { Communications.Remove(item); RefreshProjectTree(); } }

        public void RenameStation(StationDefinition station, string newName)
        {
            if (station == null) return;
            newName = string.IsNullOrWhiteSpace(newName) ? string.Empty : newName.Trim();
            if (string.IsNullOrWhiteSpace(newName)) throw new InvalidOperationException("工站名称不能为空。");
            if (Stations.Any(x => !object.ReferenceEquals(x, station) && string.Equals(x.Name, newName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("已存在同名工站：" + newName);

            CaptureCurrentStationFlow();
            var oldName = station.Name;
            var active = object.ReferenceEquals(station, GetActiveStation()) || string.Equals(oldName, StationName, StringComparison.OrdinalIgnoreCase);
            station.Name = newName;
            foreach (var camera in Cameras.Where(x => string.Equals(x.StationName, oldName, StringComparison.OrdinalIgnoreCase))) camera.StationName = newName;
            foreach (var light in LightControllers.Where(x => string.Equals(x.StationName, oldName, StringComparison.OrdinalIgnoreCase))) light.StationName = newName;
            foreach (var flow in StationFlows.Where(x => string.Equals(x.StationName, oldName, StringComparison.OrdinalIgnoreCase)))
            {
                flow.StationName = newName;
                StampStationFlow(flow);
            }
            if (active) StationName = newName;
            RefreshImageDocuments();
            RefreshProjectTree();
            SelectActiveFlowImageDocument();
            AddLog("EDIT", "工站已重命名：" + oldName + " → " + newName);
        }

        public void CopyStation(StationDefinition station)
        {
            if (station == null) return;
            CaptureCurrentStationFlow();
            _stationClipboard = new StationClipboardSnapshot
            {
                Station = CloneStationDefinition(station, station.Name),
                Cameras = Cameras.Where(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase)).Select(x => CloneCameraDefinition(x, station.Name)).ToList(),
                LightControllers = LightControllers.Where(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase)).Select(x => CloneLightControllerDefinition(x, station.Name)).ToList(),
                Flows = StationFlows.Where(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase)).Select(CloneStationFlowSnapshot).ToList()
            };
            _flowClipboard = null;
            SetProjectStructureClipboardKind("Station");
            AddLog("EDIT", "工站已复制，可在项目结构空白处右键粘贴：" + station.Name);
        }

        public void CopyStationFlow(StationRecipeFlowDefinition stationFlow)
        {
            if (stationFlow == null) return;
            CaptureCurrentStationFlow();
            _flowClipboard = CloneStationFlowSnapshot(stationFlow);
            _stationClipboard = null;
            SetProjectStructureClipboardKind("Flow");
            AddLog("EDIT", "流程已复制，可切换目标工站/型号后在项目结构空白处右键粘贴：" + stationFlow.FlowName);
        }

        public void PasteProjectStructure(StationDefinition targetStation = null)
        {
            if (string.Equals(ProjectStructureClipboardKind, "Station", StringComparison.OrdinalIgnoreCase) && _stationClipboard != null)
            {
                PasteStation();
                return;
            }
            if (string.Equals(ProjectStructureClipboardKind, "Flow", StringComparison.OrdinalIgnoreCase) && _flowClipboard != null)
            {
                PasteStationFlow(targetStation ?? GetActiveStation());
                return;
            }
            throw new InvalidOperationException("项目结构剪贴板为空，请先复制工站或流程。");
        }

        private void PasteStation()
        {
            CaptureCurrentStationFlow();
            var source = _stationClipboard;
            var newName = CreateUniqueCopyName(source.Station.Name, Stations.Select(x => x.Name));
            var station = CloneStationDefinition(source.Station, newName);
            Stations.Add(station);
            foreach (var camera in source.Cameras) Cameras.Add(CloneCameraDefinition(camera, newName));
            foreach (var light in source.LightControllers) LightControllers.Add(CloneLightControllerDefinition(light, newName));
            foreach (var sourceFlow in source.Flows.Where(x => Recipes.Any(r => string.Equals(r.Name, x.RecipeName, StringComparison.OrdinalIgnoreCase))))
            {
                var flowName = CreateUniqueFlowCopyName(newName, sourceFlow.RecipeName, sourceFlow.FlowName, false);
                var flow = CloneStationFlowForPaste(sourceFlow, newName, sourceFlow.RecipeName, flowName);
                StationFlows.Add(flow);
            }
            foreach (var recipe in Recipes.ToArray()) EnsureStationRecipeFlow(newName, recipe.Name);
            ActivateStation(station, false);
            RefreshImageDocuments();
            RefreshProjectTree();
            AddLog("EDIT", "工站已粘贴：" + newName);
        }

        private void PasteStationFlow(StationDefinition targetStation)
        {
            if (targetStation == null) throw new InvalidOperationException("没有可粘贴流程的目标工站。");
            CaptureCurrentStationFlow();
            var recipeName = Recipes.Any(x => string.Equals(x.Name, RecipeName, StringComparison.OrdinalIgnoreCase)) ? RecipeName : Recipes.Select(x => x.Name).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(recipeName)) throw new InvalidOperationException("没有可粘贴流程的目标型号。");
            var flowName = CreateUniqueFlowCopyName(targetStation.Name, recipeName, _flowClipboard.FlowName, true);
            var flow = CloneStationFlowForPaste(_flowClipboard, targetStation.Name, recipeName, flowName);
            StationFlows.Add(flow);
            ActivateStationFlow(flow, false);
            RefreshImageDocuments();
            RefreshProjectTree();
            AddLog("EDIT", "流程已粘贴到 " + targetStation.Name + " / " + recipeName + "：" + flowName);
        }

        public void ActivateRecipe(RecipeDefinition recipe)
        {
            if (recipe == null) return;
            CaptureCurrentStationFlow();
            RecipeName = recipe.Name;
            var station = GetActiveStation() ?? Stations.FirstOrDefault();
            ActivateStation(station, false);
        }

        public void ActivateStation(StationDefinition station) { ActivateStation(station, true); }

        public void ActivateStationRecipe(StationRecipeFlowDefinition stationFlow)
        {
            if (stationFlow == null) return;
            ActivateStationFlow(stationFlow, true);
        }

        public void RenameStationFlow(StationRecipeFlowDefinition stationFlow, string newName)
        {
            if (stationFlow == null) return;
            newName = string.IsNullOrWhiteSpace(newName) ? string.Empty : newName.Trim();
            if (string.IsNullOrWhiteSpace(newName)) throw new InvalidOperationException("流程名称不能为空。");
            CaptureCurrentStationFlow();
            EnsureFlowIdentity(stationFlow);
            if (StationFlows.Any(x => !object.ReferenceEquals(x, stationFlow) &&
                string.Equals(x.StationName, stationFlow.StationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.RecipeName, stationFlow.RecipeName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.FlowName, newName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("同一工站/型号下已存在同名流程：" + newName);

            var active = IsActiveStationFlow(stationFlow);
            stationFlow.FlowName = newName;
            if (stationFlow.Flow == null) stationFlow.Flow = CreateDefaultFlowDocument(stationFlow.StationName, stationFlow.RecipeName);
            StampFlowDocument(stationFlow.Flow, stationFlow.StationName, stationFlow.RecipeName, newName);
            if (active) FlowName = newName;
            RefreshImageDocuments();
            RefreshProjectTree();
            SelectActiveFlowImageDocument();
            AddLog("EDIT", "流程已重命名：" + stationFlow.StationName + " / " + stationFlow.RecipeName + " / " + newName);
        }

        public void DeleteStationFlow(StationRecipeFlowDefinition stationFlow)
        {
            if (stationFlow == null) return;
            CaptureCurrentStationFlow();
            EnsureFlowIdentity(stationFlow);
            var siblings = StationFlows.Where(x =>
                string.Equals(x.StationName, stationFlow.StationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.RecipeName, stationFlow.RecipeName, StringComparison.OrdinalIgnoreCase)).ToList();
            if (siblings.Count <= 1) throw new InvalidOperationException("同一工站/型号下至少需要保留一个流程。");

            var stationName = stationFlow.StationName;
            var recipeName = stationFlow.RecipeName;
            var flowName = stationFlow.FlowName;
            var active = IsActiveStationFlow(stationFlow);
            var next = siblings.FirstOrDefault(x => !object.ReferenceEquals(x, stationFlow));
            StationFlows.Remove(stationFlow);
            AddLog("EDIT", "流程已删除：" + stationName + " / " + recipeName + " / " + flowName);
            if (active && next != null) ActivateStationFlow(next, false);
            else
            {
                RefreshImageDocuments();
                RefreshProjectTree();
                SelectActiveFlowImageDocument();
            }
        }
        public void ActivateImageDocument(ImageViewDocumentViewModel document)
        {
            if (document == null || string.IsNullOrWhiteSpace(document.Key)) return;
            var parts = document.Key.Split('|');
            if (parts.Length >= 3 && string.Equals(parts[0], "FLOW", StringComparison.OrdinalIgnoreCase))
            {
                CaptureCurrentStationFlow();
                var stationName = parts[1];
                var recipeName = parts[2];
                var flowId = parts.Length >= 4 ? parts[3] : string.Empty;
                var stationFlow = FindStationFlow(stationName, recipeName, flowId) ?? EnsureStationRecipeFlow(stationName, recipeName);
                ActivateStationFlow(stationFlow, false);
                return;
            }
            if (parts.Length >= 3 && string.Equals(parts[0], "CAMERA", StringComparison.OrdinalIgnoreCase))
            {
                var station = Stations.FirstOrDefault(x => string.Equals(x.Name, parts[1], StringComparison.OrdinalIgnoreCase));
                ActivateStation(station);
            }
        }

        private void ActivateStation(StationDefinition station, bool captureCurrent)
        {
            if (station == null) return;
            if (captureCurrent) CaptureCurrentStationFlow();
            StationName = station.Name;
            if (!Recipes.Any(x => string.Equals(x.Name, RecipeName, StringComparison.OrdinalIgnoreCase)))
            {
                var firstRecipe = Recipes.FirstOrDefault();
                RecipeName = firstRecipe == null ? "Model_A" : firstRecipe.Name;
            }
            var stationFlow = FindStationFlow(station.Name, RecipeName, _currentFlowId)
                ?? StationFlows.FirstOrDefault(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(x.RecipeName, RecipeName, StringComparison.OrdinalIgnoreCase))
                ?? EnsureStationRecipeFlow(station.Name, RecipeName);
            EnsureFlowIdentity(stationFlow);
            _currentFlowId = stationFlow.FlowId;
            var document = stationFlow.Flow;
            if (document == null || document.Nodes == null || document.Nodes.Count == 0)
                document = stationFlow.Flow = CreateDefaultFlowDocument(station.Name, RecipeName);
            FlowSteps.Clear();
            foreach (var node in document.Nodes) FlowSteps.Add(new FlowNodeViewModel(node));
            FlowName = string.IsNullOrWhiteSpace(stationFlow.FlowName) ? (string.IsNullOrWhiteSpace(document.FlowName) ? "MainFlow" : document.FlowName) : stationFlow.FlowName;
            ApplyFlowRuntimeSettings(document);
            CurrentFlowPath = !string.IsNullOrWhiteSpace(stationFlow.FlowFile) && File.Exists(stationFlow.FlowFile) ? stationFlow.FlowFile : null;
            SelectedNode = FlowSteps.FirstOrDefault(); Renumber(); RefreshProjectTree(); RefreshImageDocuments(); SelectActiveFlowImageDocument();
            AddLog("INFO", "已切换到 " + StationName + " / " + RecipeName + " / " + FlowName);
        }

        private void ActivateStationFlow(StationRecipeFlowDefinition stationFlow, bool captureCurrent)
        {
            if (stationFlow == null) return;
            if (captureCurrent) CaptureCurrentStationFlow();
            EnsureFlowIdentity(stationFlow);
            if (!Stations.Any(x => string.Equals(x.Name, stationFlow.StationName, StringComparison.OrdinalIgnoreCase)))
                Stations.Add(new StationDefinition { Name = stationFlow.StationName, Enabled = true });
            if (!Recipes.Any(x => string.Equals(x.Name, stationFlow.RecipeName, StringComparison.OrdinalIgnoreCase)))
                Recipes.Add(new RecipeDefinition { Name = stationFlow.RecipeName, Enabled = true });
            StationName = stationFlow.StationName;
            RecipeName = stationFlow.RecipeName;
            _currentFlowId = stationFlow.FlowId;
            var document = stationFlow.Flow;
            if (document == null || document.Nodes == null || document.Nodes.Count == 0)
                document = stationFlow.Flow = CreateDefaultFlowDocument(stationFlow.StationName, stationFlow.RecipeName);
            FlowSteps.Clear();
            foreach (var node in document.Nodes) FlowSteps.Add(new FlowNodeViewModel(node));
            FlowName = string.IsNullOrWhiteSpace(stationFlow.FlowName) ? (string.IsNullOrWhiteSpace(document.FlowName) ? "MainFlow" : document.FlowName) : stationFlow.FlowName;
            ApplyFlowRuntimeSettings(document);
            CurrentFlowPath = !string.IsNullOrWhiteSpace(stationFlow.FlowFile) && File.Exists(stationFlow.FlowFile) ? stationFlow.FlowFile : null;
            SelectedNode = FlowSteps.FirstOrDefault();
            Renumber();
            RefreshProjectTree();
            RefreshImageDocuments();
            SelectActiveFlowImageDocument();
            AddLog("INFO", "已切换到 " + StationName + " / " + RecipeName + " / " + FlowName);
        }

        public void CommitProjectStructure()
        {
            CaptureCurrentStationFlow(); NormalizeProjectStructure(); RefreshImageDocuments(); RefreshProjectTree(); RefreshCommunicationTriggerUi(true);
        }

        private void RefreshCommunicationTriggerUi(bool normalizeMode)
        {
            if (normalizeMode)
            {
                if (IsTcpTriggerChannel && !string.Equals(TriggerMode, "TextEquals", StringComparison.OrdinalIgnoreCase) && !string.Equals(TriggerMode, "TextContains", StringComparison.OrdinalIgnoreCase))
                    TriggerMode = "TextEquals";
                else if (!IsTcpTriggerChannel && (string.Equals(TriggerMode, "TextEquals", StringComparison.OrdinalIgnoreCase) || string.Equals(TriggerMode, "TextContains", StringComparison.OrdinalIgnoreCase)))
                    TriggerMode = "ValueEquals";
            }
            OnPropertyChanged("IsTcpTriggerChannel"); OnPropertyChanged("IsPlcTriggerChannel");
            OnPropertyChanged("TriggerAddressLabel"); OnPropertyChanged("TriggerDataTypeLabel"); OnPropertyChanged("TriggerExpectedValueLabel"); OnPropertyChanged("TriggerHelpText");
        }

        public void RefreshDeviceHealthStatus()
        {
            if (_uiServicesStopped || _deviceHealth == null) return;
            var desiredKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var camera in Cameras.Where(x => x != null).ToArray())
            {
                var descriptor = CameraHealthDescriptor(camera);
                desiredKeys.Add(descriptor.DeviceKey);
                var snapshot = _cameras.GetConnectionSnapshot(camera.Vendor, camera.DeviceId);
                if (_automaticReconnectEnabled && camera.Enabled && !string.IsNullOrWhiteSpace(camera.DeviceId) && !snapshot.IsConnected)
                    ScheduleCameraReconnect(camera, descriptor.DeviceKey);
                else if (snapshot.IsConnected)
                    ClearReconnectState(descriptor.DeviceKey);
                var reconnect = GetReconnectState(descriptor.DeviceKey);
                var state = !camera.Enabled ? DeviceHealthState.Disabled
                    : string.IsNullOrWhiteSpace(camera.DeviceId) ? DeviceHealthState.Offline
                    : snapshot.IsConnected ? DeviceHealthState.Online
                    : reconnect != null && reconnect.FailedAttempts >= 3 ? DeviceHealthState.Offline
                    : reconnect != null ? DeviceHealthState.Connecting
                    : DeviceHealthState.Offline;
                var message = !camera.Enabled ? "相机已禁用"
                    : string.IsNullOrWhiteSpace(camera.DeviceId) ? "尚未绑定物理相机"
                    : snapshot.IsConnected ? snapshot.Description
                    : FormatReconnectMessage(reconnect, "相机", snapshot.Description);
                _deviceHealth.Report(descriptor, new DeviceHealthProbeResult(
                    state, message, snapshot.IpAddress, null, DateTimeOffset.UtcNow, null,
                    new Dictionary<string, string>
                    {
                        { "Vendor", camera.Vendor ?? string.Empty },
                        { "DeviceId", camera.DeviceId ?? string.Empty },
                        { "SerialNumber", snapshot.SerialNumber ?? string.Empty }
                    }));
            }

            foreach (var light in LightControllers.Where(x => x != null).ToArray())
            {
                var descriptor = LightHealthDescriptor(light);
                desiredKeys.Add(descriptor.DeviceKey);
                var snapshot = _lights.GetConnectionSnapshot(light);
                var state = !light.Enabled ? DeviceHealthState.Disabled
                    : snapshot.IsConnected && snapshot.ConfigurationMatches ? DeviceHealthState.Online
                    : DeviceHealthState.Offline;
                _deviceHealth.Report(descriptor, new DeviceHealthProbeResult(
                    state, snapshot.Description, null, null, DateTimeOffset.UtcNow, null,
                    new Dictionary<string, string> { { "ConnectionMode", light.ConnectionMode ?? string.Empty } }));
            }

            foreach (var communication in Communications.Where(x => x != null).ToArray())
            {
                var descriptor = CommunicationHealthDescriptor(communication);
                desiredKeys.Add(descriptor.DeviceKey);
                var snapshot = _communications.GetConnectionSnapshot(communication);
                var isTcp = CommunicationRegistry.IsTcpProtocol(communication.Protocol);
                var isTcpServer = string.Equals(communication.Protocol, "TCP/IP Server", StringComparison.OrdinalIgnoreCase);
                var communicationReady = snapshot.HasSession && snapshot.ConfigurationMatches &&
                    (isTcpServer ? snapshot.IsListening : isTcp ? snapshot.IsConnected : snapshot.IsReady);
                if (_automaticReconnectEnabled && communication.Enabled && !communicationReady)
                    ScheduleCommunicationReconnect(communication, descriptor.DeviceKey);
                else if (communicationReady)
                    ClearReconnectState(descriptor.DeviceKey);
                var reconnect = GetReconnectState(descriptor.DeviceKey);
                DeviceHealthState state;
                if (!communication.Enabled) state = DeviceHealthState.Disabled;
                else if (communicationReady && isTcpServer && snapshot.ConnectedClientCount == 0) state = DeviceHealthState.Connecting;
                else if (communicationReady) state = DeviceHealthState.Online;
                else if (reconnect != null && reconnect.FailedAttempts >= 3) state = DeviceHealthState.Offline;
                else if (reconnect != null) state = DeviceHealthState.Connecting;
                else state = DeviceHealthState.Offline;
                var message = communicationReady
                    ? snapshot.Description
                    : FormatReconnectMessage(reconnect, "通讯", snapshot.Description);
                _deviceHealth.Report(descriptor, new DeviceHealthProbeResult(
                    state, message, null, snapshot.ConnectedClientCount, DateTimeOffset.UtcNow, null,
                    new Dictionary<string, string>
                    {
                        { "Protocol", communication.Protocol ?? string.Empty },
                        { "QueuedMessages", snapshot.QueuedMessageCount.ToString(CultureInfo.InvariantCulture) },
                        { "DroppedMessages", snapshot.DroppedMessageCount.ToString(CultureInfo.InvariantCulture) }
                    }));
            }

            foreach (var stale in _deviceHealth.GetSnapshots().Where(x => !desiredKeys.Contains(x.DeviceKey)).ToArray())
                _deviceHealth.RemoveDevice(stale.DeviceKey);
        }

        public void ShutdownUiServices()
        {
            if (_uiServicesStopped) return;
            _uiServicesStopped = true;
            _clockTimer.Stop();
            _deviceReconnectCancellation.Cancel();
            StopProjectModeTrigger();
            LocalizationService.LanguageChanged -= OnLanguageChanged;
            _deviceHealth.Dispose();
        }

        public void StartAutomaticDeviceReconnect()
        {
            if (_uiServicesStopped) return;
            _automaticReconnectEnabled = true;
            ResetAutomaticReconnectState();
            RefreshDeviceHealthStatus();
        }

        private void ResetAutomaticReconnectState()
        {
            lock (_deviceReconnectSync)
            {
                _deviceReconnectGeneration++;
                _deviceReconnectStates.Clear();
            }
        }

        private DeviceReconnectState GetReconnectState(string key)
        {
            lock (_deviceReconnectSync)
            {
                DeviceReconnectState state;
                if (!_deviceReconnectStates.TryGetValue(key, out state)) return null;
                return state.Clone();
            }
        }

        private void ClearReconnectState(string key)
        {
            lock (_deviceReconnectSync) _deviceReconnectStates.Remove(key);
        }

        private bool TryBeginReconnect(string key, out int attempt, out long generation)
        {
            attempt = 0;
            generation = 0;
            if (_uiServicesStopped || _deviceReconnectCancellation.IsCancellationRequested || IsBusy) return false;
            lock (_deviceReconnectSync)
            {
                DeviceReconnectState state;
                if (!_deviceReconnectStates.TryGetValue(key, out state))
                {
                    state = new DeviceReconnectState();
                    _deviceReconnectStates[key] = state;
                }
                if (state.Attempting || DateTime.UtcNow < state.NextAttemptUtc) return false;
                state.Attempting = true;
                state.CurrentAttempt = state.FailedAttempts >= 3 ? 3 : state.FailedAttempts + 1;
                attempt = state.CurrentAttempt;
                generation = _deviceReconnectGeneration;
                return true;
            }
        }

        private void CompleteReconnect(string key, int attempt, long generation, bool success, string error)
        {
            lock (_deviceReconnectSync)
            {
                if (generation != _deviceReconnectGeneration) return;
                DeviceReconnectState state;
                if (!_deviceReconnectStates.TryGetValue(key, out state)) return;
                state.Attempting = false;
                state.CurrentAttempt = 0;
                if (success)
                {
                    _deviceReconnectStates.Remove(key);
                    return;
                }
                state.FailedAttempts = Math.Min(3, Math.Max(state.FailedAttempts + 1, attempt));
                state.LastError = error ?? string.Empty;
                state.NextAttemptUtc = DateTime.UtcNow.AddSeconds(state.FailedAttempts >= 3 ? 10 : 1);
            }
        }

        private void ScheduleCameraReconnect(CameraDefinition camera, string key)
        {
            int attempt; long generation;
            if (!TryBeginReconnect(key, out attempt, out generation)) return;
            var vendor = camera.Vendor ?? string.Empty;
            var deviceId = camera.DeviceId ?? string.Empty;
            try { _visionMaster.CloseSolution(); RefreshPlatformStatus(); }
            catch { }
            ObserveAutomaticReconnect(Task.Run(delegate
            {
                try
                {
                    _cameras.Connect(vendor, deviceId);
                    CompleteReconnect(key, attempt, generation, true, null);
                }
                catch (Exception ex)
                {
                    CompleteReconnect(key, attempt, generation, false, ex.Message);
                }
                RequestDeviceHealthRefresh();
            }, _deviceReconnectCancellation.Token));
        }

        private void ScheduleCommunicationReconnect(CommunicationDefinition communication, string key)
        {
            int attempt; long generation;
            if (!TryBeginReconnect(key, out attempt, out generation)) return;
            ObserveAutomaticReconnect(Task.Run(delegate
            {
                var result = _communications.TestConnection(communication);
                CompleteReconnect(key, attempt, generation, result.Success, result.Message);
                RequestDeviceHealthRefresh();
            }, _deviceReconnectCancellation.Token));
        }

        private void RequestDeviceHealthRefresh()
        {
            if (_uiServicesStopped || _deviceReconnectCancellation.IsCancellationRequested) return;
            var dispatcher = System.Windows.Application.Current == null ? null : System.Windows.Application.Current.Dispatcher;
            // In the desktop application all observable health state is refreshed by
            // the WPF dispatcher. Headless tests have no dispatcher and poll explicitly;
            // never enumerate UI collections from a worker thread in that case.
            if (dispatcher == null) return;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(new Action(RefreshDeviceHealthStatus), DispatcherPriority.Background);
                return;
            }
            RefreshDeviceHealthStatus();
        }

        private static void ObserveAutomaticReconnect(Task task)
        {
            if (task == null) return;
            task.ContinueWith(x => { var ignored = x.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private static string FormatReconnectMessage(DeviceReconnectState state, string kind, string fallback)
        {
            if (state == null) return string.IsNullOrWhiteSpace(fallback) ? kind + "等待自动连接" : fallback;
            if (state.FailedAttempts >= 3)
                return string.Format(state.Attempting ? "{0}已确认离线，正在后台重连：{1}" : "{0}自动重连 3 次失败：{1}", kind, string.IsNullOrWhiteSpace(state.LastError) ? fallback : state.LastError);
            if (state.Attempting) return string.Format("{0}自动连接中（第 {1}/3 次）", kind, Math.Max(1, state.CurrentAttempt));
            if (state.FailedAttempts > 0)
                return string.Format("{0}重连失败 {1}/3，准备重试：{2}", kind, state.FailedAttempts, string.IsNullOrWhiteSpace(state.LastError) ? fallback : state.LastError);
            return kind + "等待自动连接";
        }

        private sealed class DeviceReconnectState
        {
            public int FailedAttempts;
            public int CurrentAttempt;
            public bool Attempting;
            public DateTime NextAttemptUtc;
            public string LastError = string.Empty;

            public DeviceReconnectState Clone()
            {
                return new DeviceReconnectState
                {
                    FailedAttempts = FailedAttempts,
                    CurrentAttempt = CurrentAttempt,
                    Attempting = Attempting,
                    NextAttemptUtc = NextAttemptUtc,
                    LastError = LastError
                };
            }
        }

        private static DeviceHealthDescriptor CameraHealthDescriptor(CameraDefinition camera)
        {
            return new DeviceHealthDescriptor(CameraHealthKey(camera), camera.Name, DeviceHealthKind.Camera, camera.StationName, camera.Enabled, true);
        }

        private static DeviceHealthDescriptor LightHealthDescriptor(LightControllerDefinition light)
        {
            return new DeviceHealthDescriptor(LightHealthKey(light), light.Name, DeviceHealthKind.LightController, light.StationName, light.Enabled, true);
        }

        private static DeviceHealthDescriptor CommunicationHealthDescriptor(CommunicationDefinition communication)
        {
            return new DeviceHealthDescriptor(CommunicationHealthKey(communication), communication.Name, DeviceHealthKind.Communication, string.Empty, communication.Enabled, true);
        }

        private static string CameraHealthKey(CameraDefinition camera)
        {
            return "Camera|" + (camera == null ? string.Empty : camera.StationName ?? string.Empty) + "|" +
                (camera == null ? string.Empty : camera.Name ?? string.Empty);
        }

        private static string LightHealthKey(LightControllerDefinition light)
        {
            return "Light|" + (light == null ? string.Empty : light.StationName ?? string.Empty) + "|" +
                (light == null ? string.Empty : light.Name ?? string.Empty);
        }

        private static string CommunicationHealthKey(CommunicationDefinition communication)
        {
            return "Communication|" + (communication == null ? string.Empty : communication.Name ?? string.Empty);
        }

        private DeviceHealthEntry FindDeviceHealth(string key)
        {
            return _deviceHealth.Devices.FirstOrDefault(x => string.Equals(x.DeviceKey, key, StringComparison.OrdinalIgnoreCase));
        }

        public void RefreshProjectTree(bool refreshRouteChoices = true)
        {
            if (ProjectTree == null) return;
            RefreshDeviceHealthStatus();
            var root = new ProjectTreeNodeViewModel { Header = ProjectName, Kind = "Project", Model = this };
            var recipesGroup = new ProjectTreeNodeViewModel { Header = LocalizationService.IsEnglish ? LocalizationService.T("产品型号组") : "产品型号", Kind = "Recipes", Model = Recipes };
            foreach (var recipe in Recipes)
                recipesGroup.Children.Add(new ProjectTreeNodeViewModel { Header = recipe.Name, Kind = "Recipe", Model = recipe });
            root.Children.Add(recipesGroup);

            var stationsGroup = new ProjectTreeNodeViewModel { Header = LocalizationService.IsEnglish ? LocalizationService.T("工站组") : "工站", Kind = "Stations", Model = Stations };
            foreach (var station in Stations)
            {
                var stationNode = new ProjectTreeNodeViewModel { Header = station.Name, Kind = "Station", Model = station };
                foreach (var light in LightControllers.Where(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase)))
                    stationNode.Children.Add(new ProjectTreeNodeViewModel { Header = light.Name + "  [" + light.ConnectionMode + "]", Kind = "LightController", Model = light, DeviceHealth = FindDeviceHealth(LightHealthKey(light)) });
                foreach (var camera in Cameras.Where(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase)))
                    stationNode.Children.Add(new ProjectTreeNodeViewModel { Header = camera.Name, Kind = "Camera", Model = camera, DeviceHealth = FindDeviceHealth(CameraHealthKey(camera)) });
                foreach (var recipe in Recipes)
                {
                    var flows = StationFlows
                        .Where(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(x.RecipeName, recipe.Name, StringComparison.OrdinalIgnoreCase))
                        .OrderBy(x => x.FlowName, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    if (flows.Count == 0) flows.Add(EnsureStationRecipeFlow(station.Name, recipe.Name));
                    var recipeNode = new ProjectTreeNodeViewModel { Header = recipe.Name, Kind = "StationRecipe", Model = flows.FirstOrDefault() };
                    foreach (var stationFlow in flows)
                    {
                        EnsureFlowIdentity(stationFlow);
                        recipeNode.Children.Add(new ProjectTreeNodeViewModel { Header = string.IsNullOrWhiteSpace(stationFlow.FlowName) ? "MainFlow" : stationFlow.FlowName, Kind = "StationFlow", Model = stationFlow });
                    }
                    stationNode.Children.Add(recipeNode);
                }
                stationsGroup.Children.Add(stationNode);
            }
            root.Children.Add(stationsGroup);
            var communication = new ProjectTreeNodeViewModel { Header = LocalizationService.IsEnglish ? LocalizationService.T("通信配置组") : "通信配置", Kind = "Communications", Model = Communications };
            foreach (var item in Communications) communication.Children.Add(new ProjectTreeNodeViewModel { Header = item.Name + "  [" + item.Protocol + "]", Kind = "Communication", Model = item, DeviceHealth = FindDeviceHealth(CommunicationHealthKey(item)) });
            root.Children.Add(communication);
            ProjectTree.Clear(); ProjectTree.Add(root);
            RefreshStationCameraChoices();
            if (refreshRouteChoices) RefreshRouteChoices();
        }
        public IReadOnlyList<string> LoadVisionMasterForDebug()
        {
            var names = _visionMaster.LoadSolution(ResolveActiveProgramPath(SolutionPath), SolutionPassword);
            Procedures.Clear(); foreach (var name in names) Procedures.Add(name);
            if (Procedures.Count > 0 && !Procedures.Contains(SelectedProcedure)) SelectedProcedure = Procedures[0];
            RefreshPlatformStatus(); return names;
        }

        public NodeRunResult RunVisionMasterDebugImage(FlowNodeViewModel node, string procedureName, string imagePath, string imageInputName)
        {
            if (node == null) throw new ArgumentNullException("node");
            return _visionMaster.Run(new VisionMasterRunConfig
            {
                SolutionPath = ResolveActiveProgramPath(node.Get("SolutionPath", SolutionPath)),
                SolutionPassword = node.Get("SolutionPassword", SolutionPassword),
                ProcedureName = procedureName,
                ImagePath = imagePath,
                ImageInputName = imageInputName,
                OkOutputName = node.Get("OkOutputName", OkOutputName)
            }, new VisionContext { ProjectName = ProjectName, RecipeName = RecipeName, StationName = StationName });
        }

        public Task DebugRunSelectedAsync()
        {
            return SelectedNode == null ? Task.FromResult(0) : RunFlowNodeStandaloneAsync(SelectedNode);
        }

        public void ReloadHalconProcedure(string path)
        {
            path = ResolveActiveProgramPath(path); _halcon.ReloadProcedure(path); RefreshRouteChoices(true); AddLog("HALCON", "已重新加载 Procedure：" + path);
        }

        public HalconRunConfig CreateHalconDebugConfig(FlowNodeViewModel node, string imagePath)
        {
            if (node == null) throw new ArgumentNullException("node");
            var config = new HalconRunConfig
            {
                ProcedurePath = ResolveActiveProgramPath(node.Get("ProcedurePath", HalconProcedurePath)),
                ImagePath = imagePath ?? string.Empty,
                ImageInputName = node.Get("ImageInputName", HalconImageInputName),
                OkOutputName = node.Get("OkOutputName", HalconOkOutputName)
            };
            foreach (var parameter in node.Parameters.Where(p => p.Key != null && p.Key.StartsWith("Input.", StringComparison.OrdinalIgnoreCase)))
                config.ControlInputs[parameter.Key.Substring(6)] = parameter.Value;
            return config;
        }

        public IHalconDebugSession CreateHalconDebugSession(HalconDebugSessionOptions options)
        {
            var factory = _halcon as IHalconDebugSessionFactory;
            if (factory == null) throw new NotSupportedException("当前 HALCON 适配器不支持 HDevelop 远程调试");
            return factory.CreateDebugSession(options);
        }

        public VisionContext CreateHalconDebugContext()
        {
            return new VisionContext { ProjectName = ProjectName, RecipeName = RecipeName, StationName = StationName };
        }

        public async Task<NodeRunResult> RunHalconObserverAsync(FlowNodeViewModel node, CancellationToken token)
        {
            if (node == null) throw new ArgumentNullException("node");
            if (!string.Equals(node.NodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("运行观察器仅支持 HALCON Procedure 节点");
            IsBusy = true;
            RunState = "HALCON 观察运行中";
            ResetNodeForRun(node);
            node.Status = "Running";
            await Task.Delay(1);
            try
            {
                token.ThrowIfCancellationRequested();
                var context = CreateHalconDebugContext();
                FolderImageSelection selection;
                var imagePath = ResolveVisualImagePath(node, context, ImagePath, out selection);
                if (!string.IsNullOrWhiteSpace(imagePath)) context.Set("ImagePath", imagePath);
                var config = CreateHalconDebugConfig(node, imagePath);
                var result = await Task.Run(() => _halcon.Run(config, context));
                AddVisualImageOutputs(result, imagePath, selection);
                ApplyHalconDebugResult(node, result);
                return result;
            }
            finally { IsBusy = false; }
        }

        public void ApplyHalconDebugResult(FlowNodeViewModel node, NodeRunResult result)
        {
            if (node == null || result == null) return;
            node.ApplyResult(result);
            ResultState = result.Status == NodeRunStatus.Ok ? "OK" : result.Status == NodeRunStatus.Ng ? "NG" : result.Status == NodeRunStatus.Skipped ? "STOP" : "ERROR";
            ResultMessage = result.Message;
            CycleTime = result.CostMs.ToString("0.0 ms");
            AddLog(ResultState, result.Message);
            RunState = result.Status == NodeRunStatus.Skipped ? "调试已停止" : "运行完成";
        }

        public void RefreshVisionOutputChoices()
        {
            RefreshRouteChoices(true); AddLog("VM", "已刷新视觉平台发布输出列表。");
        }

        public void ReloadVisionMasterOutputChoices(FlowNodeViewModel node)
        {
            try
            {
                _visionMaster.CloseSolution();
                if (node != null) _visionMaster.LoadSolution(ResolveActiveProgramPath(node.Get("SolutionPath", SolutionPath)), node.Get("SolutionPassword", SolutionPassword));
                RefreshRouteChoices(true); AddLog("VM", "Solution 已重新加载，发布输出列表已同步。");
            }
            catch (Exception ex) { AddLog("ERROR", "刷新 VisionMaster 输出失败：" + ex.Message); }
        }

        private StationRecipeFlowDefinition ResolveStationFlowForLoadedDocument(FlowDocument document, string path, bool hasStationRecipeContext)
        {
            var pathMatch = FindStationFlowByPath(path);
            var documentStationName = hasStationRecipeContext && document != null ? document.StationName : null;
            var documentRecipeName = hasStationRecipeContext && document != null ? document.RecipeName : null;
            var stationName = hasStationRecipeContext
                ? FirstNonEmpty(documentStationName, pathMatch == null ? null : pathMatch.StationName, StationName)
                : FirstNonEmpty(pathMatch == null ? null : pathMatch.StationName, StationName);
            var recipeName = hasStationRecipeContext
                ? FirstNonEmpty(documentRecipeName, pathMatch == null ? null : pathMatch.RecipeName, RecipeName)
                : FirstNonEmpty(pathMatch == null ? null : pathMatch.RecipeName, RecipeName);
            if (string.IsNullOrWhiteSpace(stationName) || string.IsNullOrWhiteSpace(recipeName)) return GetActiveStationFlow();

            if (!Recipes.Any(x => string.Equals(x.Name, recipeName, StringComparison.OrdinalIgnoreCase)))
                Recipes.Add(new RecipeDefinition { Name = recipeName, Enabled = true });

            if (!Stations.Any(x => string.Equals(x.Name, stationName, StringComparison.OrdinalIgnoreCase)))
                Stations.Add(new StationDefinition
                {
                    Name = stationName,
                    RecipeName = string.Empty,
                    FlowName = document == null || string.IsNullOrWhiteSpace(document.FlowName) ? "MainFlow" : document.FlowName,
                    FlowFile = path ?? string.Empty,
                    Flow = document ?? CreateDefaultFlowDocument(stationName, recipeName),
                    Enabled = true
                });

            return pathMatch ?? FindStationFlow(stationName, recipeName, _currentFlowId) ?? EnsureStationRecipeFlow(stationName, recipeName);
        }

        private StationRecipeFlowDefinition FindStationFlowByPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string fullPath;
            try { fullPath = Path.GetFullPath(path); }
            catch { fullPath = path; }

            return StationFlows.FirstOrDefault(x =>
            {
                if (string.IsNullOrWhiteSpace(x.FlowFile)) return false;
                string candidate;
                try { candidate = Path.GetFullPath(x.FlowFile); }
                catch { candidate = x.FlowFile; }
                return string.Equals(candidate, fullPath, StringComparison.OrdinalIgnoreCase);
            });
        }

        private void ApplyLoadedDocumentToStationFlow(StationRecipeFlowDefinition stationFlow, FlowDocument document, string path)
        {
            if (stationFlow == null || document == null) return;
            if (document.Nodes == null) document.Nodes = new List<FlowNodeConfig>();
            StampFlowDocument(document, stationFlow.StationName, stationFlow.RecipeName, document.FlowName);
            stationFlow.Flow = document;
            EnsureFlowIdentity(stationFlow);
            stationFlow.FlowName = string.IsNullOrWhiteSpace(document.FlowName) ? "MainFlow" : document.FlowName;
            if (string.IsNullOrWhiteSpace(stationFlow.FlowId)) stationFlow.FlowId = CreateUniqueFlowId(stationFlow.StationName, stationFlow.RecipeName, stationFlow.FlowName);
            stationFlow.FlowFile = path ?? string.Empty;
        }

        private void StampAllStationFlows()
        {
            foreach (var flow in StationFlows.ToArray()) StampStationFlow(flow);
        }

        private void StampStationFlow(StationRecipeFlowDefinition flow)
        {
            if (flow == null) return;
            EnsureFlowIdentity(flow);
            if (flow.Flow == null || flow.Flow.Nodes == null) flow.Flow = CreateDefaultFlowDocument(flow.StationName, flow.RecipeName);
            var flowName = string.IsNullOrWhiteSpace(flow.FlowName) ? flow.Flow.FlowName : flow.FlowName;
            StampFlowDocument(flow.Flow, flow.StationName, flow.RecipeName, flowName);
            flow.FlowName = string.IsNullOrWhiteSpace(flow.Flow.FlowName) ? "MainFlow" : flow.Flow.FlowName;
        }

        private void StampFlowDocument(FlowDocument document, string stationName, string recipeName, string flowName)
        {
            if (document == null) return;
            document.ProjectName = string.IsNullOrWhiteSpace(ProjectName) ? "VisionFlowStudio" : ProjectName;
            document.StationName = string.IsNullOrWhiteSpace(stationName) ? (string.IsNullOrWhiteSpace(StationName) ? "Station_01" : StationName) : stationName;
            document.RecipeName = string.IsNullOrWhiteSpace(recipeName) ? (string.IsNullOrWhiteSpace(RecipeName) ? "Model_A" : RecipeName) : recipeName;
            document.FlowName = string.IsNullOrWhiteSpace(flowName)
                ? (string.IsNullOrWhiteSpace(document.FlowName) ? "MainFlow" : document.FlowName)
                : flowName;
        }

        private static string FirstNonEmpty(params string[] values)
        {
            if (values == null) return string.Empty;
            foreach (var value in values)
                if (!string.IsNullOrWhiteSpace(value)) return value;
            return string.Empty;
        }

        private void CaptureCurrentStationFlow()
        {
            if (StationFlows == null || FlowSteps == null) return;
            var stationFlow = GetActiveStationFlow(); if (stationFlow == null) return;
            EnsureFlowIdentity(stationFlow);
            var document = CreateCurrentFlowDocument();
            stationFlow.FlowName = document.FlowName; stationFlow.Flow = document;
            stationFlow.FlowFile = CurrentFlowPath ?? string.Empty;
            if (string.IsNullOrWhiteSpace(_currentFlowId)) _currentFlowId = stationFlow.FlowId;
        }

        private FlowDocument CreateDefaultFlowDocument()
        {
            return CreateDefaultFlowDocument(StationName, RecipeName);
        }

        private FlowDocument CreateDefaultFlowDocument(string stationName, string recipeName)
        {
            var document = new FlowDocument { FlowName = "MainFlow" };
            document.Nodes.Add(FlowNodeViewModel.Create("图像准备", "LogNode", "采集", "Common", "Message", "图像输入已准备").ToConfig());
            document.Nodes.Add(CreateVisionMasterNode().ToConfig());
            document.Nodes.Add(FlowNodeViewModel.Create("结果判定", "LimitJudgeNode", "判定", "Common", "InputKey", "VisionMaster 流程.VisionMasterOK", "Min", "1", "Max", "1").ToConfig());
            document.Nodes.Add(FlowNodeViewModel.Create("运行日志", "LogNode", "数据", "Common", "Message", "流程执行完成").ToConfig());
            StampFlowDocument(document, stationName, recipeName, "MainFlow");
            return document;
        }
        private FlowDocument CreateCurrentFlowDocument()
        {
            var document = new FlowDocument
            {
                ProjectName = string.IsNullOrWhiteSpace(ProjectName) ? "VisionFlowStudio" : ProjectName,
                StationName = string.IsNullOrWhiteSpace(StationName) ? "Station_01" : StationName,
                RecipeName = string.IsNullOrWhiteSpace(RecipeName) ? "Model_A" : RecipeName,
                FlowName = string.IsNullOrWhiteSpace(FlowName) ? "MainFlow" : FlowName,
                ContinuousIntervalMs = ContinuousIntervalMs,
                CommunicationTrigger = new CommunicationTriggerDefinition
                {
                    Channel = TriggerChannel ?? string.Empty, Address = TriggerAddress ?? string.Empty, DataType = TriggerDataType ?? "Bool",
                    Mode = TriggerMode ?? "RisingEdge", ExpectedValue = TriggerExpectedValue ?? "True", MatchField = TriggerMatchField ?? string.Empty,
                    RecipeSwitchCommandField = RecipeSwitchCommandField ?? string.Empty, RecipeSwitchCommandValue = RecipeSwitchCommandValue ?? "SetMode", RecipeSwitchValueField = RecipeSwitchValueField ?? string.Empty, PollIntervalMs = TriggerPollIntervalMs,
                    Fields = CommunicationTriggerFields.Select(x => x.ToDefinition()).ToList()
                }
            };
            foreach (var node in FlowSteps.ToArray()) document.Nodes.Add(node.ToConfig());
            return document;
        }
        private void ApplyFlowRuntimeSettings(FlowDocument document)
        {
            if (document == null) return;
            ContinuousIntervalMs = document.ContinuousIntervalMs <= 0 ? 100 : document.ContinuousIntervalMs;
            var trigger = document.CommunicationTrigger ?? new CommunicationTriggerDefinition();
            TriggerChannel = string.IsNullOrWhiteSpace(trigger.Channel) ? (AvailableCommunicationChannels.FirstOrDefault() ?? "PLC_01") : trigger.Channel;
            TriggerAddress = string.IsNullOrWhiteSpace(trigger.Address) ? "DB1.0" : trigger.Address;
            TriggerDataType = string.IsNullOrWhiteSpace(trigger.DataType) ? "Bool" : trigger.DataType;
            TriggerMode = string.IsNullOrWhiteSpace(trigger.Mode) ? "RisingEdge" : trigger.Mode;
            TriggerExpectedValue = trigger.ExpectedValue ?? "True";
            RecipeSwitchCommandValue = trigger.RecipeSwitchCommandValue ?? "SetMode";
            TriggerPollIntervalMs = trigger.PollIntervalMs <= 0 ? 100 : trigger.PollIntervalMs;
            LoadCommunicationTriggerFields(trigger.Fields);
            TriggerMatchField = trigger.MatchField ?? string.Empty;
            RecipeSwitchCommandField = trigger.RecipeSwitchCommandField ?? string.Empty;
            RecipeSwitchValueField = trigger.RecipeSwitchValueField ?? string.Empty;
            RefreshCommunicationTriggerFieldChoices();
            RefreshCommunicationTriggerUi(true);
        }

        private void SetTriggerFieldSelection(ref string field, string value, string propertyName)
        {
            var normalized = value ?? string.Empty;
            if (_loadingCommunicationTriggerFields && string.IsNullOrWhiteSpace(normalized) && !string.IsNullOrWhiteSpace(field)) return;
            Set(ref field, normalized, propertyName);
        }

        private void SetProjectStructureClipboardKind(string kind)
        {
            _projectStructureClipboardKind = kind ?? string.Empty;
            OnPropertyChanged("ProjectStructureClipboardKind");
            OnPropertyChanged("CanPasteProjectStructure");
        }

        private static string CreateUniqueCopyName(string sourceName, IEnumerable<string> existingNames)
        {
            var source = string.IsNullOrWhiteSpace(sourceName) ? "项目" : sourceName.Trim();
            var baseName = source + "_副本";
            var used = new HashSet<string>(existingNames ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            if (!used.Contains(baseName)) return baseName;
            for (var index = 2; index < 10000; index++)
            {
                var candidate = baseName + "_" + index.ToString("00", CultureInfo.InvariantCulture);
                if (!used.Contains(candidate)) return candidate;
            }
            return baseName + "_" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
        }

        private string CreateUniqueFlowCopyName(string stationName, string recipeName, string sourceName, bool appendCopySuffix)
        {
            var source = string.IsNullOrWhiteSpace(sourceName) ? "MainFlow" : sourceName.Trim();
            var used = new HashSet<string>(StationFlows.Where(x =>
                string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.RecipeName, recipeName, StringComparison.OrdinalIgnoreCase)).Select(x => x.FlowName ?? string.Empty), StringComparer.OrdinalIgnoreCase);
            if (!appendCopySuffix && !used.Contains(source)) return source;
            var baseName = source + "_副本";
            if (!used.Contains(baseName)) return baseName;
            for (var index = 2; index < 10000; index++)
            {
                var candidate = baseName + "_" + index.ToString("00", CultureInfo.InvariantCulture);
                if (!used.Contains(candidate)) return candidate;
            }
            return baseName + "_" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
        }

        private static StationDefinition CloneStationDefinition(StationDefinition source, string stationName)
        {
            return new StationDefinition { Name = stationName, RecipeName = string.Empty, FlowName = "MainFlow", FlowFile = string.Empty, Flow = null, Enabled = source == null || source.Enabled };
        }

        private static CameraDefinition CloneCameraDefinition(CameraDefinition source, string stationName)
        {
            return new CameraDefinition
            {
                Name = source.Name, RecipeName = string.Empty, StationName = stationName, Vendor = source.Vendor, DeviceId = source.DeviceId,
                ExposureUs = source.ExposureUs, Gain = source.Gain, TriggerMode = source.TriggerMode, TriggerSource = source.TriggerSource,
                PixelFormat = source.PixelFormat, FrameRate = source.FrameRate, FrameRateEnabled = source.FrameRateEnabled, UserSet = source.UserSet,
                LightControllerName = source.LightControllerName, LightChannels = source.LightChannels, LightWarmupMs = source.LightWarmupMs,
                TurnLightOffAfterGrab = source.TurnLightOffAfterGrab, Enabled = source.Enabled
            };
        }

        private static LightControllerDefinition CloneLightControllerDefinition(LightControllerDefinition source, string stationName)
        {
            return new LightControllerDefinition
            {
                Name = source.Name, StationName = stationName, ConnectionMode = source.ConnectionMode, Host = source.Host,
                ConnectTimeoutSeconds = source.ConnectTimeoutSeconds, SerialPortNumber = source.SerialPortNumber,
                BaudRate = source.BaudRate, Enabled = source.Enabled
            };
        }

        private static FlowNodeConfig CloneNodeConfig(FlowNodeConfig source, string nodeName, bool preserveNodeId = false)
        {
            var clone = new FlowNodeConfig
            {
                NodeName = nodeName, NodeType = source.NodeType, Category = source.Category, Platform = source.Platform,
                Enabled = source.Enabled, TimeoutMs = source.TimeoutMs, OnError = source.OnError
            };
            if (preserveNodeId && !string.IsNullOrWhiteSpace(source.NodeId)) clone.NodeId = source.NodeId;
            foreach (var parameter in source.Parameters ?? new List<NodeParameter>())
                clone.Parameters.Add(new NodeParameter { Key = parameter.Key, Value = parameter.Value });
            return clone;
        }

        private static CommunicationTriggerDefinition CloneCommunicationTrigger(CommunicationTriggerDefinition source)
        {
            source = source ?? new CommunicationTriggerDefinition();
            return new CommunicationTriggerDefinition
            {
                Channel = source.Channel, Address = source.Address, DataType = source.DataType, Mode = source.Mode,
                ExpectedValue = source.ExpectedValue, MatchField = source.MatchField,
                RecipeSwitchCommandField = source.RecipeSwitchCommandField, RecipeSwitchCommandValue = source.RecipeSwitchCommandValue,
                RecipeSwitchValueField = source.RecipeSwitchValueField, PollIntervalMs = source.PollIntervalMs,
                Fields = (source.Fields ?? new List<CommunicationFieldExtractionDefinition>()).Select(x => new CommunicationFieldExtractionDefinition
                {
                    Name = x.Name, Mode = x.Mode, FieldIndex = x.FieldIndex, Start = x.Start, Length = x.Length,
                    JsonPath = x.JsonPath, Optional = x.Optional, Trim = x.Trim
                }).ToList()
            };
        }

        private FlowDocument CloneFlowDocument(FlowDocument source, string stationName, string recipeName, string flowName)
        {
            source = source ?? CreateDefaultFlowDocument(stationName, recipeName);
            var clone = new FlowDocument
            {
                ConfigVersion = source.ConfigVersion, ProjectName = ProjectName, StationName = stationName, RecipeName = recipeName,
                FlowName = flowName, ContinuousIntervalMs = source.ContinuousIntervalMs,
                CommunicationTrigger = CloneCommunicationTrigger(source.CommunicationTrigger),
                Nodes = (source.Nodes ?? new List<FlowNodeConfig>()).Select(x => CloneNodeConfig(x, x.NodeName, true)).ToList()
            };
            StampFlowDocument(clone, stationName, recipeName, flowName);
            return clone;
        }

        private StationRecipeFlowDefinition CloneStationFlowSnapshot(StationRecipeFlowDefinition source)
        {
            return new StationRecipeFlowDefinition
            {
                StationName = source.StationName, RecipeName = source.RecipeName, FlowId = source.FlowId,
                FlowName = source.FlowName, FlowFile = string.Empty,
                Flow = CloneFlowDocument(source.Flow, source.StationName, source.RecipeName, source.FlowName), Enabled = source.Enabled
            };
        }

        private StationRecipeFlowDefinition CloneStationFlowForPaste(StationRecipeFlowDefinition source, string stationName, string recipeName, string flowName)
        {
            return new StationRecipeFlowDefinition
            {
                StationName = stationName, RecipeName = recipeName,
                FlowId = CreateUniqueFlowId(stationName, recipeName, flowName), FlowName = flowName, FlowFile = string.Empty,
                Flow = CloneFlowDocument(source.Flow, stationName, recipeName, flowName), Enabled = source.Enabled
            };
        }

        private string NextFlowName(string stationName, string recipeName)
        {
            var names = new HashSet<string>(StationFlows
                .Where(x => string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase) && string.Equals(x.RecipeName, recipeName, StringComparison.OrdinalIgnoreCase))
                .Select(x => string.IsNullOrWhiteSpace(x.FlowName) ? "MainFlow" : x.FlowName), StringComparer.OrdinalIgnoreCase);
            if (!names.Contains("MainFlow")) return "MainFlow";
            for (var i = 2; i < 10000; i++)
            {
                var candidate = "MainFlow_" + i.ToString("00", CultureInfo.InvariantCulture);
                if (!names.Contains(candidate)) return candidate;
            }
            return "MainFlow_" + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
        }

        private string CreateUniqueFlowId(string stationName, string recipeName, string preferred)
        {
            var baseId = MakeSafeFlowId(preferred);
            var used = new HashSet<string>(StationFlows
                .Where(x => string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase) && string.Equals(x.RecipeName, recipeName, StringComparison.OrdinalIgnoreCase))
                .Select(x => MakeSafeFlowId(x.FlowId)), StringComparer.OrdinalIgnoreCase);
            var candidate = baseId;
            for (var i = 2; used.Contains(candidate); i++)
                candidate = baseId + "_" + i.ToString("00", CultureInfo.InvariantCulture);
            return candidate;
        }

        private static string MakeSafeFlowId(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "MainFlow";
            var chars = value.Trim().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray();
            var id = new string(chars).Trim('_');
            return string.IsNullOrWhiteSpace(id) ? "MainFlow" : id;
        }

        private void EnsureFlowIdentity(StationRecipeFlowDefinition flow)
        {
            if (flow == null) return;
            if (string.IsNullOrWhiteSpace(flow.FlowName)) flow.FlowName = flow.Flow == null || string.IsNullOrWhiteSpace(flow.Flow.FlowName) ? "MainFlow" : flow.Flow.FlowName;
            if (string.IsNullOrWhiteSpace(flow.FlowId)) flow.FlowId = MakeSafeFlowId(flow.FlowName);
            else flow.FlowId = MakeSafeFlowId(flow.FlowId);
            if (flow.Flow == null || flow.Flow.Nodes == null) flow.Flow = CreateDefaultFlowDocument(flow.StationName, flow.RecipeName);
        }

        private void EnsureUniqueFlowIdentities()
        {
            foreach (var group in StationFlows.GroupBy(x => (x.StationName ?? string.Empty).ToUpperInvariant() + "|" + (x.RecipeName ?? string.Empty).ToUpperInvariant()))
            {
                var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var flow in group)
                {
                    EnsureFlowIdentity(flow);
                    var baseId = MakeSafeFlowId(flow.FlowId);
                    var candidate = baseId;
                    for (var i = 2; used.Contains(candidate); i++)
                        candidate = baseId + "_" + i.ToString("00", CultureInfo.InvariantCulture);
                    flow.FlowId = candidate;
                    used.Add(candidate);
                }
            }
        }

        private StationRecipeFlowDefinition FindStationFlow(string stationName, string recipeName, string flowId)
        {
            if (StationFlows == null) return null;
            if (string.IsNullOrWhiteSpace(flowId)) return null;
            return StationFlows.FirstOrDefault(x =>
                string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.RecipeName, recipeName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(MakeSafeFlowId(x.FlowId), MakeSafeFlowId(flowId), StringComparison.OrdinalIgnoreCase));
        }

        private bool IsActiveStationFlow(StationRecipeFlowDefinition stationFlow)
        {
            if (stationFlow == null) return false;
            EnsureFlowIdentity(stationFlow);
            return string.Equals(stationFlow.StationName, StationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(stationFlow.RecipeName, RecipeName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(MakeSafeFlowId(stationFlow.FlowId), MakeSafeFlowId(_currentFlowId), StringComparison.OrdinalIgnoreCase);
        }

        private StationDefinition GetActiveStation()
        {
            return Stations.FirstOrDefault(x => string.Equals(x.Name, StationName, StringComparison.OrdinalIgnoreCase));
        }

        private StationRecipeFlowDefinition GetActiveStationFlow()
        {
            var station = GetActiveStation();
            if (station == null) return null;
            return FindStationFlow(station.Name, RecipeName, _currentFlowId) ?? EnsureStationRecipeFlow(station.Name, RecipeName);
        }

        private StationRecipeFlowDefinition EnsureStationRecipeFlow(string stationName, string recipeName)
        {
            if (StationFlows == null) return null;
            if (string.IsNullOrWhiteSpace(stationName)) stationName = "Station_01";
            if (string.IsNullOrWhiteSpace(recipeName))
            {
                var firstRecipe = Recipes == null ? null : Recipes.FirstOrDefault();
                recipeName = firstRecipe == null || string.IsNullOrWhiteSpace(firstRecipe.Name) ? "Model_A" : firstRecipe.Name;
            }

            var existing = StationFlows.FirstOrDefault(x =>
                string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.RecipeName, recipeName, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                EnsureFlowIdentity(existing);
                return existing;
            }

            var flow = new StationRecipeFlowDefinition
            {
                StationName = stationName,
                RecipeName = recipeName,
                FlowId = CreateUniqueFlowId(stationName, recipeName, "MainFlow"),
                FlowName = "MainFlow",
                FlowFile = string.Empty,
                Flow = CreateDefaultFlowDocument(stationName, recipeName),
                Enabled = true
            };
            StationFlows.Add(flow);
            return flow;
        }

        private void NormalizeProjectStructure()
        {
            if (Recipes.Count == 0) Recipes.Add(new RecipeDefinition());
            if (Stations.Count == 0) Stations.Add(new StationDefinition { Name = "Station_01", Enabled = true });

            foreach (var station in Stations)
            {
                if (string.IsNullOrWhiteSpace(station.Name)) station.Name = "Station_" + (Stations.IndexOf(station) + 1).ToString("00");
                station.RecipeName = string.Empty;
                station.FlowName = "MainFlow";
                station.FlowFile = string.Empty;
                station.Flow = null;
            }

            foreach (var station in Stations.ToArray())
                foreach (var recipe in Recipes.ToArray())
                    EnsureStationRecipeFlow(station.Name, recipe.Name);

            foreach (var flow in StationFlows.Where(x =>
                !Stations.Any(s => string.Equals(s.Name, x.StationName, StringComparison.OrdinalIgnoreCase)) ||
                !Recipes.Any(r => string.Equals(r.Name, x.RecipeName, StringComparison.OrdinalIgnoreCase))).ToArray())
                StationFlows.Remove(flow);

            EnsureUniqueFlowIdentities();

            foreach (var camera in Cameras)
            {
                var station = Stations.FirstOrDefault(x => string.Equals(x.Name, camera.StationName, StringComparison.OrdinalIgnoreCase)) ?? Stations.First();
                camera.RecipeName = string.Empty; camera.StationName = station.Name;
            }
            foreach (var light in LightControllers)
            {
                var station = Stations.FirstOrDefault(x => string.Equals(x.Name, light.StationName, StringComparison.OrdinalIgnoreCase)) ?? Stations.First();
                light.StationName = station.Name;
            }
            if (Communications.Count == 0) Communications.Add(new CommunicationDefinition());
            foreach (var communication in Communications)
                if (communication != null && communication.ReconnectResultGraceMs <= 0) communication.ReconnectResultGraceMs = 15000;

            if (!Recipes.Any(x => string.Equals(x.Name, RecipeName, StringComparison.OrdinalIgnoreCase))) RecipeName = Recipes[0].Name;
            if (!Stations.Any(x => string.Equals(x.Name, StationName, StringComparison.OrdinalIgnoreCase))) StationName = Stations[0].Name;
            StampAllStationFlows();
            if (RuntimeUi == null) SetRuntimeUi(RuntimeUiDefaults.CreateDefault());
            else RuntimeUi.Normalize();
            RefreshRuntimeBindings();
        }

        private void RemoveStationCore(StationDefinition station)
        {
            foreach (var camera in Cameras.Where(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase)).ToList()) Cameras.Remove(camera);
            foreach (var light in LightControllers.Where(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase)).ToList()) { _lights.Disconnect(light); LightControllers.Remove(light); }
            foreach (var flow in StationFlows.Where(x => string.Equals(x.StationName, station.Name, StringComparison.OrdinalIgnoreCase)).ToList()) StationFlows.Remove(flow);
            Stations.Remove(station);
        }

        private static string FlowDocumentKey(StationRecipeFlowDefinition flow)
        {
            return "FLOW|" + (flow == null ? string.Empty : flow.StationName) + "|" + (flow == null ? string.Empty : flow.RecipeName) + "|" + (flow == null ? string.Empty : MakeSafeFlowId(flow.FlowId));
        }

        private string ActiveFlowDocumentKey()
        {
            var flow = GetActiveStationFlow();
            if (flow != null) return FlowDocumentKey(flow);
            return "FLOW|" + StationName + "|" + RecipeName + "|" + MakeSafeFlowId(_currentFlowId);
        }

        private void RefreshImageDocuments()
        {
            if (ImageDocuments == null) return;

            var desired = new List<Tuple<string, string>>();
            foreach (var flow in StationFlows
                .OrderBy(x => x.StationName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.RecipeName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.FlowName, StringComparer.OrdinalIgnoreCase))
            {
                EnsureFlowIdentity(flow);
                var title = string.Format("{0} / {1} / {2}", flow.StationName, flow.RecipeName, string.IsNullOrWhiteSpace(flow.FlowName) ? "MainFlow" : flow.FlowName);
                desired.Add(Tuple.Create(FlowDocumentKey(flow), title));
            }
            foreach (var old in ImageDocuments.Where(x => !desired.Any(d => string.Equals(d.Item1, x.Key, StringComparison.OrdinalIgnoreCase))).ToArray())
                ImageDocuments.Remove(old);

            for (var i = 0; i < desired.Count; i++)
            {
                var key = desired[i].Item1;
                var title = desired[i].Item2;
                var existing = ImageDocuments.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
                if (existing == null)
                {
                    existing = new ImageViewDocumentViewModel { Key = key, Title = title, ResultState = "READY", ResultMessage = "等待运行", CycleTime = "--" };
                    ImageDocuments.Insert(Math.Min(i, ImageDocuments.Count), existing);
                }
                else
                {
                    existing.Title = title;
                    var currentIndex = ImageDocuments.IndexOf(existing);
                    if (currentIndex != i && i < ImageDocuments.Count) ImageDocuments.Move(currentIndex, i);
                }
            }

            var activeKey = ActiveFlowDocumentKey();
            var active = ImageDocuments.FirstOrDefault(x => string.Equals(x.Key, activeKey, StringComparison.OrdinalIgnoreCase));
            if (SelectedImageDocument == null || !ImageDocuments.Contains(SelectedImageDocument))
                SelectedImageDocument = active ?? ImageDocuments.FirstOrDefault();
            OnPropertyChanged("ImageDocumentCountText");
            RefreshRuntimeBindings();
        }

        private void SelectActiveFlowImageDocument()
        {
            if (ImageDocuments == null) return;
            var activeKey = ActiveFlowDocumentKey();
            var active = ImageDocuments.FirstOrDefault(x => string.Equals(x.Key, activeKey, StringComparison.OrdinalIgnoreCase));
            if (active != null) SelectedImageDocument = active;
        }

        private ImageViewDocumentViewModel FindImageDocument(string key)
        {
            if (ImageDocuments == null || string.IsNullOrWhiteSpace(key)) return null;
            return ImageDocuments.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
        }

        private ImageViewDocumentViewModel GetActiveFlowImageDocument()
        {
            return FindImageDocument(ActiveFlowDocumentKey());
        }

        private void SetImageDocumentSource(ImageViewDocumentViewModel document, BitmapSource image)
        {
            if (document == null) return;
            document.Source = image;
            if (object.ReferenceEquals(SelectedImageDocument, document))
            {
                _previewImage = image;
                OnPropertyChanged("PreviewImage");
            }
        }

        private void UpdateImageDocumentState(ImageViewDocumentViewModel document)
        {
            if (document == null) return;
            document.ResultState = ResultState;
            document.ResultMessage = ResultMessage;
            document.CycleTime = CycleTime;
        }

        private void UpdateSelectedImageDocumentState()
        {
            UpdateImageDocumentState(SelectedImageDocument);
        }
        private string NextModelName()
        {
            for (var c = 'A'; c <= 'Z'; c++) { var candidate = "Model_" + c; if (!Recipes.Any(x => string.Equals(x.Name, candidate, StringComparison.OrdinalIgnoreCase))) return candidate; }
            return "Model_" + (Recipes.Count + 1).ToString("00");
        }

        private void AddNode()
        {
            AddNode("DelayNode");
        }

        public void AddNode(string nodeType)
        {
            var node = new FlowNodeViewModel(NodeCatalog.CreateConfig(nodeType));
            if (node.NodeType == "CommunicationWriteNode") EnsureCommunicationNodeDefaults(node);
            var index = SelectedNode == null ? FlowSteps.Count : FlowSteps.IndexOf(SelectedNode) + 1;
            FlowSteps.Insert(index, node);
            SelectedNode = node;
            Renumber();
        }

        public void ApplyAiFlowPlan(AiFlowPlanCompilation compilation)
        {
            if (compilation == null) throw new ArgumentNullException(nameof(compilation));
            ValidateAndCompleteAiFlowPlan(compilation);
            if (!compilation.IsValid) throw new InvalidOperationException("AI 流程方案未通过本地校验，不能应用。");
            if (IsBusy) throw new InvalidOperationException("流程正在运行，不能应用 AI 流程方案。");
            if (compilation.Nodes.Count > 0 && string.Equals(compilation.Operation, "append", StringComparison.OrdinalIgnoreCase))
            {
                var existingNames = new HashSet<string>(FlowSteps.Select(x => x.NodeName), StringComparer.OrdinalIgnoreCase);
                var duplicate = compilation.Nodes.FirstOrDefault(x => existingNames.Contains(x.NodeName));
                if (duplicate != null) throw new InvalidOperationException("追加方案包含与当前流程同名的节点：" + duplicate.NodeName + "。请在需求中指定不同节点名称后重新生成。");
            }

            foreach (var camera in compilation.Cameras)
            {
                var index = Cameras.ToList().FindIndex(x => string.Equals(x.Name, camera.Name, StringComparison.OrdinalIgnoreCase) && string.Equals(x.StationName, camera.StationName, StringComparison.OrdinalIgnoreCase));
                if (index >= 0) Cameras[index] = camera; else Cameras.Add(camera);
            }
            foreach (var communication in compilation.Communications)
            {
                var index = Communications.ToList().FindIndex(x => string.Equals(x.Name, communication.Name, StringComparison.OrdinalIgnoreCase));
                if (index >= 0) Communications[index] = communication; else Communications.Add(communication);
            }

            if (compilation.Nodes.Count > 0 && !string.Equals(compilation.Operation, "append", StringComparison.OrdinalIgnoreCase)) FlowSteps.Clear();

            foreach (var config in compilation.Nodes) FlowSteps.Add(new FlowNodeViewModel(config));
            SelectedNode = FlowSteps.FirstOrDefault();
            Renumber();
            CaptureCurrentStationFlow();
            RefreshRouteChoices();
            RefreshImageDocuments();
            RefreshProjectTree();
            SelectActiveFlowImageDocument();
            AddLog("AI", string.Format("已应用 DeepSeek 流程方案：{0}，节点 {1}，相机 {2}，通信 {3}。", compilation.Summary, compilation.Nodes.Count, compilation.Cameras.Count, compilation.Communications.Count));
            RaiseCommands();
        }

        public void ValidateAndCompleteAiFlowPlan(AiFlowPlanCompilation compilation)
        {
            AiFlowStrictValidator.ValidateAndComplete(this, compilation);
        }

        public HalconProcedureValidationResult ValidateGeneratedHalconProcedure(AiHalconProcedureCompilation compilation)
        {
            if (compilation == null) throw new ArgumentNullException(nameof(compilation));
            if (string.IsNullOrWhiteSpace(compilation.Xml) || string.IsNullOrWhiteSpace(compilation.ProcedureName))
                return new HalconProcedureValidationResult { IsValid = false, Message = "HDVP 内容或过程名为空。" };
            var validator = _halcon as IHalconProcedureValidator;
            if (validator == null) return new HalconProcedureValidationResult { IsValid = false, Message = "当前 HALCON 适配器不支持 HDevEngine 加载校验。" };
            var directory = Path.Combine(Path.GetTempPath(), "VisionFlowAiHdvp_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, compilation.ProcedureName + ".hdvp");
                File.WriteAllText(path, compilation.Xml, new UTF8Encoding(false));
                return validator.ValidateProcedure(path);
            }
            finally
            {
                try { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
                catch { }
            }
        }

        public void ApplyGeneratedHalconProcedure(string fullPath, AiHalconProcedureCompilation compilation)
        {
            if (compilation == null) throw new ArgumentNullException(nameof(compilation));
            if (!compilation.IsValid) throw new InvalidOperationException("AI 生成的 HDVP 未通过本地校验，不能应用。");
            if (IsBusy) throw new InvalidOperationException("流程正在运行，不能绑定新的 HALCON Procedure。");
            string storedPath;
            if (!TryStoreVisionProgramPath(fullPath, out storedPath)) throw new InvalidOperationException("HDVP 必须保存在当前型号的视觉工程目录：" + ActiveVisionProgramDirectory);

            var created = SelectedNode == null || !string.Equals(SelectedNode.NodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase);
            if (created) AddHalconNode();
            var node = SelectedNode;
            node.SetParameter("ProcedurePath", storedPath);
            node.SetParameter("ImageInputName", compilation.ImageInputName);
            node.SetParameter("OkOutputName", compilation.OkOutputName);
            var inputNames = new HashSet<string>(compilation.InputControl.Select(x => x.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var old in node.Parameters.Where(x => x.Key != null && x.Key.StartsWith("Input.", StringComparison.OrdinalIgnoreCase) && !inputNames.Contains(x.Key.Substring(6))).ToList()) node.Parameters.Remove(old);
            foreach (var input in compilation.InputControl) node.SetParameter("Input." + input.Name, input.DefaultValue ?? string.Empty);
            if (created) node.NodeName = "HALCON " + compilation.ProcedureName;
            _halconProcedurePath = storedPath; _halconImageInputName = compilation.ImageInputName; _halconOkOutputName = compilation.OkOutputName;
            OnPropertyChanged("HalconProcedurePath"); OnPropertyChanged("HalconImageInputName"); OnPropertyChanged("HalconOkOutputName");
            _halcon.ReloadProcedure(fullPath);
            CaptureCurrentStationFlow(); RefreshRouteChoices(true); RefreshProjectTree();
            AddLog("AI", "已保存并绑定 DeepSeek 生成的 HALCON Procedure：" + storedPath);
            RaiseCommands();
        }

        public void AddVisionMasterNode()
        {
            var node = CreateVisionMasterNode();
            FlowSteps.Add(node);
            SelectedNode = node;
            Renumber();
        }

        public void AddVisionProNode()
        {
            var node = FlowNodeViewModel.Create("VisionPro ToolBlock", "VisionProToolBlockNode", "算法", "VisionPro",
                "ToolBlockPath", VisionProToolBlockPath ?? string.Empty, "ImagePath", ImagePath ?? string.Empty,
                "ImageSourceKey", SelectedImageSourceKey, "ImageInputName", VisionProImageInputName, "OkOutputName", VisionProOkOutputName,
                "ImageInputMode", "SingleFile", "ImageFolder", string.Empty, "IncludeSubfolders", "False", "LoopFolder", "True", "FolderSort", "NameAscending");
            FlowSteps.Add(node); SelectedNode = node; Renumber();
        }

        public void AddHalconNode()
        {
            var node = FlowNodeViewModel.Create("HALCON Procedure", "HalconProcedureNode", "算法", "HALCON",
                "ProcedurePath", HalconProcedurePath ?? string.Empty, "ImagePath", ImagePath ?? string.Empty,
                "ImageSourceKey", SelectedImageSourceKey, "ImageInputName", HalconImageInputName, "OkOutputName", HalconOkOutputName,
                "ImageInputMode", "SingleFile", "ImageFolder", string.Empty, "IncludeSubfolders", "False", "LoopFolder", "True", "FolderSort", "NameAscending");
            FlowSteps.Add(node); SelectedNode = node; Renumber();
        }

        private FlowNodeViewModel CreateVisionMasterNode()
        {
            return FlowNodeViewModel.Create("VisionMaster 流程", "VisionMasterProcedureNode", "算法", "VisionMaster",
                "SolutionPath", SolutionPath ?? string.Empty, "ProcedureName", SelectedProcedure ?? "流程1",
                "ImagePath", ImagePath ?? string.Empty, "ImageSourceKey", SelectedImageSourceKey, "ImageInputName", ImageInputName,
                "OkOutputName", OkOutputName, "SolutionPassword", string.Empty,
                "ImageInputMode", "SingleFile", "ImageFolder", string.Empty, "IncludeSubfolders", "False", "LoopFolder", "True", "FolderSort", "NameAscending");
        }

        private void DeleteNode()
        {
            var node = SelectedNode;
            var index = FlowSteps.IndexOf(node);
            if (node == null || index < 0) return;
            var confirmation = DeleteNodeConfirmation;
            if (confirmation != null && !confirmation(node)) return;
            _deletedNodes.Push(new DeletedNodeRecord
            {
                StationName = StationName,
                RecipeName = RecipeName,
                FlowId = _currentFlowId,
                Index = index,
                Node = CloneNodeConfig(node.ToConfig(), node.NodeName, true)
            });
            FlowSteps.RemoveAt(index);
            SelectedNode = FlowSteps.Count == 0 ? null : FlowSteps[Math.Min(index, FlowSteps.Count - 1)];
            Renumber();
            AddLog("EDIT", "已删除节点：" + node.NodeName + "（可使用 Ctrl+Z 撤回）");
            RaiseCommands();
        }

        private bool CanUndoDeleteNode()
        {
            return !IsBusy && _deletedNodes.Count > 0;
        }

        private void UndoDeleteNode()
        {
            if (!CanUndoDeleteNode()) return;
            var deleted = _deletedNodes.Pop();
            var targetFlow = FindStationFlow(deleted.StationName, deleted.RecipeName, deleted.FlowId);
            if (targetFlow == null)
            {
                AddLog("WARN", "无法撤回删除：原流程已不存在。");
                RaiseCommands();
                return;
            }
            var activeFlow = GetActiveStationFlow();
            if (!object.ReferenceEquals(activeFlow, targetFlow)) ActivateStationFlow(targetFlow, true);
            var restored = new FlowNodeViewModel(CloneNodeConfig(deleted.Node, deleted.Node.NodeName, true));
            FlowSteps.Insert(Math.Max(0, Math.Min(deleted.Index, FlowSteps.Count)), restored);
            SelectedNode = restored;
            Renumber();
            CaptureCurrentStationFlow();
            AddLog("EDIT", "已撤回删除节点：" + restored.NodeName);
            RaiseCommands();
        }

        private void CopyNode()
        {
            var index = FlowSteps.IndexOf(SelectedNode);
            if (index < 0) return;
            _nodeClipboard = CloneNodeConfig(SelectedNode.ToConfig(), SelectedNode.NodeName);
            OnPropertyChanged("CanPasteNode");
            PasteNodeCommand.RaiseCanExecuteChanged();
            AddLog("EDIT", "节点已复制，可切换流程后在流程空白处右键粘贴：" + SelectedNode.NodeName);
        }

        public void PasteNode()
        {
            if (IsBusy || _nodeClipboard == null) return;
            var copy = CloneNodeConfig(_nodeClipboard, CreateUniqueNodeCopyName(_nodeClipboard.NodeName));
            var pasted = new FlowNodeViewModel(copy);
            FlowSteps.Add(pasted);
            SelectedNode = pasted;
            Renumber();
            AddLog("EDIT", "节点已粘贴到 " + StationName + " / " + RecipeName + " / " + FlowName + "：" + pasted.NodeName);
        }

        private string CreateUniqueNodeCopyName(string sourceName)
        {
            var baseName = (string.IsNullOrWhiteSpace(sourceName) ? "新节点" : sourceName.Trim()) + " 副本";
            var used = new HashSet<string>(FlowSteps.Select(x => x.NodeName ?? string.Empty), StringComparer.OrdinalIgnoreCase);
            if (!used.Contains(baseName)) return baseName;
            for (var index = 2; index < 10000; index++)
            {
                var candidate = baseName + " " + index.ToString(CultureInfo.InvariantCulture);
                if (!used.Contains(candidate)) return candidate;
            }
            return baseName + " " + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
        }

        private void MoveNode(int offset)
        {
            var index = FlowSteps.IndexOf(SelectedNode);
            var target = index + offset;
            if (index < 0 || target < 0 || target >= FlowSteps.Count) return;
            FlowSteps.Move(index, target);
            Renumber();
            RaiseCommands();
        }

        private void ToggleNode() { if (SelectedNode != null) SelectedNode.Enabled = !SelectedNode.Enabled; }
        private bool HasSelection() { return !IsBusy && SelectedNode != null; }
        private bool CanMove(int offset) { var i = FlowSteps.IndexOf(SelectedNode); return !IsBusy && i >= 0 && i + offset >= 0 && i + offset < FlowSteps.Count; }
        private bool CanRunFlow() { return !IsBusy && FlowSteps.Count > 0; }
        private bool CanRunProductionOnce() { return !IsBusy && GetEnabledProductionFlowsForRecipe(RecipeName).Count > 0; }

        private async Task RunSelectedAsync() { var i = FlowSteps.IndexOf(SelectedNode); await RunFlowAsync(i, i); }
        private async Task RunFromSelectedAsync() { var i = FlowSteps.IndexOf(SelectedNode); await RunFlowAsync(i, FlowSteps.Count - 1); }

        public async Task RunToNodeForDebugAsync(FlowNodeViewModel node)
        {
            var index = FlowSteps.IndexOf(node);
            if (index < 0) throw new InvalidOperationException("The script node is not part of the current flow.");
            await RunFlowAsync(0, index);
        }

        private async Task RunFlowAsync(int start, int end)
        {
            if (!ValidateFlowBeforeRun(FlowSteps.Take(Math.Min(FlowSteps.Count, end + 1)).Select(x => x.ToConfig()), StationName, "当前流程")) return;
            if (!BeginRun("Single")) return;
            try { await RunFlowCoreAsync(start, end, _runCancellation.Token); }
            catch (OperationCanceledException) { SetStoppedState(); }
            finally { EndRun(); }
        }

        private List<StationRecipeFlowDefinition> GetEnabledProductionFlowsForRecipe(string recipeName)
        {
            if (StationFlows == null || Stations == null || string.IsNullOrWhiteSpace(recipeName))
                return new List<StationRecipeFlowDefinition>();
            return StationFlows
                .Where(x => x != null && x.Enabled && string.Equals(x.RecipeName, recipeName, StringComparison.OrdinalIgnoreCase))
                .Where(x => !Stations.Any(s => string.Equals(s.Name, x.StationName, StringComparison.OrdinalIgnoreCase) && !s.Enabled))
                .OrderBy(x => x.StationName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.FlowName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private async Task RunProductionOnceAsync()
        {
            var originalFlow = GetActiveStationFlow();
            CaptureCurrentStationFlow();
            var recipeName = RecipeName;
            var flows = GetEnabledProductionFlowsForRecipe(recipeName);
            foreach (var flow in flows)
                if (!ValidateFlowBeforeRun(flow.Flow == null ? null : flow.Flow.Nodes, flow.StationName, GetFlowRouteName(flow))) return;
            if (flows.Count == 0 || !BeginRun("Single")) return;

            var okCount = 0;
            var ngCount = 0;
            var errorCount = 0;
            var completedCount = 0;
            try
            {
                AddLog("RUN", string.Format("生产单次运行：型号 {0}，共 {1} 个已启用流程。", recipeName, flows.Count));
                foreach (var flow in flows)
                {
                    _runCancellation.Token.ThrowIfCancellationRequested();
                    ActivateStationFlow(flow, true);
                    AddLog("RUN", "开始执行 " + GetFlowRouteName(flow));
                    await RunFlowCoreAsync(0, FlowSteps.Count - 1, _runCancellation.Token);
                    completedCount++;

                    var hasError = FlowSteps.Any(x => string.Equals(x.Status, "Error", StringComparison.OrdinalIgnoreCase));
                    if (hasError) errorCount++;
                    else if (string.Equals(ResultState, "OK", StringComparison.OrdinalIgnoreCase)) okCount++;
                    else ngCount++;
                }

                ResultState = errorCount > 0 ? "ERROR" : (ngCount > 0 ? "NG" : "OK");
                ResultMessage = string.Format("全部流程执行完成：共 {0}，OK {1}，NG {2}，Error {3}", completedCount, okCount, ngCount, errorCount);
                RunState = "全部流程执行完成";
                AddLog(ResultState, ResultMessage);
            }
            catch (OperationCanceledException)
            {
                SetStoppedState();
            }
            catch (Exception ex)
            {
                ResultState = "ERROR";
                ResultMessage = ex.Message;
                RunState = "全部流程执行失败";
                AddLog("ERROR", ex.Message);
            }
            finally
            {
                if (originalFlow != null) ActivateStationFlow(originalFlow, true);
                EndRun();
            }
        }
        private async Task RunContinuousAsync()
        {
            if (!ValidateFlowBeforeRun(FlowSteps.Select(x => x.ToConfig()), StationName, "当前流程")) return;
            if (!BeginRun("Continuous")) return;
            IsContinuousRunning = true;
            try
            {
                while (!_runCancellation.IsCancellationRequested)
                {
                    await RunFlowCoreAsync(0, FlowSteps.Count - 1, _runCancellation.Token);
                    RunState = "连续运行等待中";
                    if (ContinuousIntervalMs > 0) await Task.Delay(ContinuousIntervalMs, _runCancellation.Token);
                }
            }
            catch (OperationCanceledException) { SetStoppedState(); }
            finally { IsContinuousRunning = false; EndRun(); }
        }

        private async Task RunCommunicationTriggerAsync()
        {
            if (!ValidateFlowBeforeRun(FlowSteps.Select(x => x.ToConfig()), StationName, "当前流程")) return;
            if (!BeginRun("Communication")) return;
            IsCommunicationTriggerRunning = true;
            try
            {
                CaptureCurrentStationFlow();
                var channel = Communications.FirstOrDefault(x => string.Equals(x.Name, TriggerChannel, StringComparison.OrdinalIgnoreCase));
                if (channel == null) throw new InvalidOperationException("通信触发通道不存在：" + TriggerChannel);
                if (CommunicationRegistry.IsTcpProtocol(channel.Protocol))
                    await RunTcpFlowDispatcherAsync(_runCancellation.Token);
                else
                    await RunPlcCommunicationTriggerAsync(channel, _runCancellation.Token);
            }
            catch (OperationCanceledException) { SetStoppedState(); }
            catch (Exception ex) { ResultState = "ERROR"; ResultMessage = ex.Message; RunState = "通讯触发失败"; AddLog("ERROR", ex.Message); }
            finally { IsCommunicationTriggerRunning = false; EndRun(); }
        }

        private async Task RunTcpFlowDispatcherAsync(CancellationToken token)
        {
            var routes = GetTcpFlowRoutesForRecipe(RecipeName);
            if (routes.Count == 0) throw new InvalidOperationException("当前型号没有配置可用的 TCP/IP 流程触发路由：" + RecipeName);
            foreach (var route in routes)
            {
                var readiness = AiFlowStrictValidator.ValidateRuntime(this, route.Flow == null || route.Flow.Flow == null ? null : route.Flow.Flow.Nodes, route.Flow == null ? StationName : route.Flow.StationName);
                if (readiness.Count > 0) throw new InvalidOperationException(GetFlowRouteName(route.Flow) + " 运行前检查失败：" + string.Join("；", readiness));
            }
            PrepareTcpFlowRoutes(routes);
            SetTcpDispatcherWaitingState(routes);
            while (!token.IsCancellationRequested)
            {
                routes = GetTcpFlowRoutesForRecipe(RecipeName);
                if (routes.Count == 0) throw new InvalidOperationException("当前型号没有配置可用的 TCP/IP 流程触发路由：" + RecipeName);
                var pollInterval = Math.Max(20, routes.Min(x => x.Flow.Flow.CommunicationTrigger.PollIntervalMs <= 0 ? 100 : x.Flow.Flow.CommunicationTrigger.PollIntervalMs));
                foreach (var routeGroup in routes.GroupBy(x => x.Channel.Name, StringComparer.OrdinalIgnoreCase).ToArray())
                {
                    token.ThrowIfCancellationRequested();
                    var channel = routeGroup.First().Channel;
                    var read = _communications.ReceiveText(channel);
                    if (!read.Success)
                    {
                        RunState = "通讯触发读取失败"; ResultState = "ERROR"; ResultMessage = read.Message;
                        AddLog("ERROR", "通讯触发：" + read.Message);
                        continue;
                    }
                    if (!read.HasValue) continue;
                    await DispatchTcpFrameAsync(channel, read, routeGroup.Select(x => x.Flow).ToArray(), token);
                    if (!token.IsCancellationRequested) SetTcpDispatcherWaitingState(GetTcpFlowRoutesForRecipe(RecipeName));
                }
                await Task.Delay(pollInterval, token);
            }
        }

        private void PrepareTcpFlowRoutes(IReadOnlyCollection<TcpFlowRoute> routes)
        {
            RunState = "通讯触发准备中"; ResultState = "WARMING";
            ResultMessage = "正在建立 TCP 通道并预热相机与 C# 脚本";
            var watch = Stopwatch.StartNew();

            foreach (var channel in routes.Select(x => x.Channel).Where(x => x != null).GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(x => x.First()))
            {
                var ready = _communications.EnsureReady(channel);
                if (!ready.Success) throw new InvalidOperationException(ready.Message);
            }

            var scriptCount = 0;
            foreach (var config in routes.SelectMany(x => x.Flow == null || x.Flow.Flow == null
                ? Enumerable.Empty<FlowNodeConfig>()
                : x.Flow.Flow.Nodes ?? new List<FlowNodeConfig>())
                .Where(x => x != null && x.Enabled && string.Equals(x.NodeType, "CSharpScriptNode", StringComparison.OrdinalIgnoreCase)))
            {
                var node = new FlowNodeViewModel(config);
                var compile = _scriptEngine.Compile(GetScriptConfig(node));
                if (!compile.Success)
                    throw new InvalidOperationException(node.NodeName + " 预编译失败：" + string.Join("；", compile.Diagnostics.Where(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase)).Select(x => x.Message)));
                scriptCount++;
            }

            var cameraCount = 0;
            var connectedCameras = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var route in routes)
                foreach (var config in (route.Flow == null || route.Flow.Flow == null
                    ? Enumerable.Empty<FlowNodeConfig>()
                    : route.Flow.Flow.Nodes ?? new List<FlowNodeConfig>())
                    .Where(x => x != null && x.Enabled && string.Equals(x.NodeType, "CameraGrabNode", StringComparison.OrdinalIgnoreCase)))
                {
                    var node = new FlowNodeViewModel(config);
                    var camera = ResolveCameraDefinition(node, route.Flow.StationName);
                    var key = (camera.Vendor ?? string.Empty) + "|" + (camera.DeviceId ?? string.Empty);
                    if (!connectedCameras.Add(key)) continue;
                    ConnectCamera(camera.Vendor, camera.DeviceId);
                    cameraCount++;
                }

            watch.Stop();
            AddLog("INFO", string.Format("通讯触发预热完成：TCP 通道 {0} 个、相机 {1} 台、C# 脚本 {2} 个，耗时 {3:0} ms。", routes.Select(x => x.Channel.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count(), cameraCount, scriptCount, watch.Elapsed.TotalMilliseconds));
        }

        private List<TcpFlowRoute> GetTcpFlowRoutesForRecipe(string recipeName)
        {
            var channels = Communications
                .Where(x => x != null && x.Enabled && CommunicationRegistry.IsTcpProtocol(x.Protocol) && !string.IsNullOrWhiteSpace(x.Name))
                .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);
            return StationFlows
                .Where(x => x != null && x.Enabled && string.Equals(x.RecipeName, recipeName, StringComparison.OrdinalIgnoreCase))
                .Where(x => !Stations.Any(s => string.Equals(s.Name, x.StationName, StringComparison.OrdinalIgnoreCase) && !s.Enabled))
                .Select(x => new { Flow = x, Trigger = x.Flow == null ? null : x.Flow.CommunicationTrigger })
                .Where(x => x.Trigger != null && !string.IsNullOrWhiteSpace(x.Trigger.Channel) && channels.ContainsKey(x.Trigger.Channel))
                .Select(x => new TcpFlowRoute { Flow = x.Flow, Channel = channels[x.Trigger.Channel] })
                .ToList();
        }

        private void SetTcpDispatcherWaitingState(IReadOnlyCollection<TcpFlowRoute> routes)
        {
            RunState = "等待通讯触发"; ResultState = "ARMED";
            ResultMessage = string.Format("型号 {0} / {1} 个流程 / {2} 个 TCP 通道待命", RecipeName, routes == null ? 0 : routes.Count, routes == null ? 0 : routes.Select(x => x.Channel.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        private async Task DispatchTcpFrameAsync(CommunicationDefinition channel, CommunicationOperationResult read, IEnumerable<StationRecipeFlowDefinition> flows, CancellationToken token)
        {
            var message = Convert.ToString(read.Value, CultureInfo.InvariantCulture) ?? string.Empty;
            var evaluations = TcpFlowRouteEvaluator.Evaluate(flows, channel, message, read.ConnectionId);
            foreach (var evaluation in evaluations.Where(x => !string.IsNullOrWhiteSpace(x.Error)))
                AddLog("WARN", string.Format("TCP/IP 报文对流程 {0} 提取失败，已跳过：{1}", GetFlowRouteName(evaluation.Flow), evaluation.Error));

            foreach (var evaluation in evaluations.Where(x => string.IsNullOrWhiteSpace(x.Error)))
            {
                var trigger = evaluation.Flow.Flow.CommunicationTrigger;
                if (TryHandleRecipeSwitch(evaluation.TriggerData, trigger)) return;
            }

            var matches = evaluations.Where(x => string.IsNullOrWhiteSpace(x.Error) && x.Matched).ToList();
            if (matches.Count == 0)
            {
                AddLog("INFO", string.Format("{0} 收到报文，但当前型号 {1} 没有匹配流程。", channel.Name, RecipeName));
                return;
            }
            if (matches.Count > 1)
            {
                var names = string.Join("、", matches.Select(x => GetFlowRouteName(x.Flow)));
                ResultState = "ERROR"; RunState = "通讯路由冲突"; ResultMessage = "一条报文匹配到多个流程：" + names;
                AddLog("ERROR", ResultMessage + "。请为各流程设置不同的匹配字段/指定值，本次未执行。");
                return;
            }

            var selected = matches[0];
            ActivateStationFlow(selected.Flow, true);
            AddLog("TRIGGER", string.Format("{0} 收到触发，字段值 \"{1}\"，启动 {2}", channel.Name, selected.MatchValue, GetFlowRouteName(selected.Flow)));
            await RunFlowCoreAsync(0, FlowSteps.Count - 1, token, selected.TriggerData);
        }

        private async Task RunPlcCommunicationTriggerAsync(CommunicationDefinition channel, CancellationToken token)
        {
            object previous = null; var hasPrevious = false; var triggerLatched = false;
            RunState = "等待通讯触发"; ResultState = "ARMED"; ResultMessage = TriggerChannel + " / " + TriggerAddress;
            while (!token.IsCancellationRequested)
            {
                var read = _communications.Read(channel, TriggerAddress, TriggerDataType);
                if (!read.Success)
                {
                    RunState = "通讯触发读取失败"; ResultState = "ERROR"; ResultMessage = read.Message;
                    AddLog("ERROR", "通讯触发：" + read.Message);
                    await Task.Delay(Math.Max(TriggerPollIntervalMs, 200), token); continue;
                }
                if (!read.HasValue) { await Task.Delay(TriggerPollIntervalMs, token); continue; }
                var matched = IsTriggerMatched(read.Value, previous, hasPrevious, ref triggerLatched);
                previous = read.Value; hasPrevious = true;
                if (matched)
                {
                    AddLog("TRIGGER", string.Format("{0}.{1}={2}，启动流程 {3}", TriggerChannel, TriggerAddress, Convert.ToString(read.Value, CultureInfo.InvariantCulture), FlowName));
                    await RunFlowCoreAsync(0, FlowSteps.Count - 1, token);
                    RunState = "等待通讯触发";
                }
                await Task.Delay(TriggerPollIntervalMs, token);
            }
        }

        private bool TryHandleRecipeSwitch(IDictionary<string, object> data, CommunicationTriggerDefinition trigger)
        {
            if (data == null || trigger == null || string.IsNullOrWhiteSpace(trigger.RecipeSwitchCommandField) || string.IsNullOrWhiteSpace(trigger.RecipeSwitchValueField)) return false;
            object command; object requested;
            if (!data.TryGetValue("CommunicationTrigger." + trigger.RecipeSwitchCommandField.Trim(), out command) || !string.Equals(Convert.ToString(command, CultureInfo.InvariantCulture), trigger.RecipeSwitchCommandValue ?? string.Empty, StringComparison.Ordinal)) return false;
            if (!data.TryGetValue("CommunicationTrigger." + trigger.RecipeSwitchValueField.Trim(), out requested)) throw new InvalidOperationException("配方切换字段不存在：" + trigger.RecipeSwitchValueField);
            var value = (Convert.ToString(requested, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
            if (string.Equals(trigger.RecipeSwitchCommandValue, "SetMode", StringComparison.OrdinalIgnoreCase))
            {
                long modeId;
                if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out modeId) || modeId < 0)
                    throw new InvalidOperationException("工程模式编号必须是大于等于 0 的整数：" + value);
                SwitchProjectMode(modeId);
                AddLog("MODE", string.Format("收到 {0}，已切换整个工程到模式 {1}", trigger.RecipeSwitchCommandValue, modeId));
                return true;
            }

            var available = Recipes.Where(x => x != null && x.Enabled).ToList();
            var recipe = available.FirstOrDefault(x => string.Equals(x.Name, value, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(x.ProductCode) && string.Equals(x.ProductCode, value, StringComparison.OrdinalIgnoreCase)));
            int recipeIndex;
            if (recipe == null && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out recipeIndex) &&
                recipeIndex >= 0 && recipeIndex < available.Count)
                recipe = available[recipeIndex];
            if (recipe == null)
                throw new KeyNotFoundException("未找到匹配的型号名称、产品编码或型号序号：" + value);
            ActivateRecipe(recipe);
            AddLog("RECIPE", string.Format("收到 {0}，已切换当前工程型号到 {1}", trigger.RecipeSwitchCommandValue, recipe.Name));
            return true;
        }

        CommunicationCommandResponse ICommunicationCommandProcessor.Process(CommunicationCommandRequest request)
        {
            object commandValue;
            if (request == null || request.Fields == null || !request.Fields.TryGetValue("Command", out commandValue)) return new CommunicationCommandResponse();
            var command = Convert.ToString(commandValue, CultureInfo.InvariantCulture) ?? string.Empty;
            if (!string.Equals(command, "SetMode", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(command, "QueryStatus", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(command, "Heartbeat", StringComparison.OrdinalIgnoreCase))
                return new CommunicationCommandResponse();
            // Heartbeat and status polling must never wait for the WPF dispatcher. Camera,
            // HALCON and image rendering can keep the UI thread busy for several seconds.
            if (string.Equals(command, "Heartbeat", StringComparison.OrdinalIgnoreCase))
                return CommandResponse(9000L, "HeartbeatAck", 0, 0, null);
            if (string.Equals(command, "QueryStatus", StringComparison.OrdinalIgnoreCase))
            {
                object queryCmdId;
                if (!request.Fields.TryGetValue("CmdId", out queryCmdId))
                    return CommandResponse(0L, "Status", 1, 4001, StatusData("请求缺少 CmdId"));
                return CommandResponse(queryCmdId, "Status", 0, 0, StatusData(GetCommunicationBusySnapshot() ? "视觉处理中" : "视觉准备"));
            }
            var dispatcher = System.Windows.Application.Current == null ? null : System.Windows.Application.Current.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess()) return dispatcher.Invoke(() => ProcessCommunicationCommand(request));
            return ProcessCommunicationCommand(request);
        }

        private CommunicationCommandResponse ProcessCommunicationCommand(CommunicationCommandRequest request)
        {
            object commandValue;
            if (request == null || request.Fields == null || !request.Fields.TryGetValue("Command", out commandValue)) return new CommunicationCommandResponse();
            var command = Convert.ToString(commandValue, CultureInfo.InvariantCulture) ?? string.Empty;
            if (string.Equals(command, "Heartbeat", StringComparison.OrdinalIgnoreCase))
                return CommandResponse(9000L, "HeartbeatAck", 0, 0, null);
            object cmdId;
            if (!request.Fields.TryGetValue("CmdId", out cmdId))
                return CommandResponse(0L, "Status", 1, 4001, StatusData("请求缺少 CmdId"));
            if (string.Equals(command, "QueryStatus", StringComparison.OrdinalIgnoreCase))
                return CommandResponse(cmdId, "Status", 0, 0, StatusData(IsVisionProcessing() ? "视觉处理中" : "视觉准备"));
            if (!string.Equals(command, "SetMode", StringComparison.OrdinalIgnoreCase)) return new CommunicationCommandResponse();
            object requested;
            if (!request.Fields.TryGetValue("RecipeMode", out requested))
                return CommandResponse(cmdId, "Status", 1, 4001, StatusData("请求缺少 RecipeMode"));
            long modeNumber;
            if (!long.TryParse(Convert.ToString(requested, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out modeNumber) || modeNumber < 0)
                return CommandResponse(cmdId, "Status", 1, 4001, StatusData("RecipeMode 必须是大于等于 0 的整数"));
            if (IsVisionProcessing()) return CommandResponse(cmdId, "Status", 1, 4090, StatusData("视觉流程运行中，不能切换模式"));
            try
            {
                SwitchProjectMode(modeNumber);
                AddLog("MODE", string.Format("SetMode {0}：已切换整个工程到 {1}", modeNumber, ProjectName));
                return CommandResponse(cmdId, "Status", 0, 0, StatusData("工程模式已加载"));
            }
            catch (KeyNotFoundException ex)
            {
                AddLog("WARN", "SetMode 失败：" + ex.Message);
                return CommandResponse(cmdId, "Status", 1, 4004, StatusData(ex.Message));
            }
            catch (UnauthorizedAccessException ex)
            {
                AddLog("ERROR", "SetMode 失败：" + ex.Message);
                return CommandResponse(cmdId, "Status", 1, 4010, StatusData(ex.Message));
            }
            catch (ProjectSwitchBlockedException ex)
            {
                AddLog("WARN", "SetMode 已阻止：" + ex.Message);
                return CommandResponse(cmdId, "Status", 1, 4091, StatusData(ex.Message));
            }
            catch (Exception ex)
            {
                AddLog("ERROR", "SetMode 失败：" + ex.Message);
                return CommandResponse(cmdId, "Status", 1, 5000, StatusData(ex.Message));
            }
        }

        private CommunicationCommandResponse CommandResponse(object cmdId, string command, int result, int errorCode, object data)
        {
            var fields = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
            {
                { "CmdId", cmdId }, { "Command", command }, { "Camera", string.Empty },
                { "Result", result }, { "ErrorCode", errorCode },
                { "TimeStamp", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) }
            };
            if (data != null) fields["Data"] = data;
            return new CommunicationCommandResponse { Handled = true, ConsumeRequest = true, Fields = fields };
        }

        private Dictionary<string, object> StatusData(string message)
        {
            bool busy;
            string projectName;
            long? modeId;
            lock (_communicationStatusSync)
            {
                busy = _communicationStatusBusy;
                projectName = _communicationStatusProjectName;
                modeId = _communicationStatusModeId;
            }
            var data = new Dictionary<string, object>
            {
                { "Ready", !busy }, { "Busy", busy }, { "Message", message ?? string.Empty },
                { "ProjectName", projectName ?? string.Empty }
            };
            if (modeId.HasValue) data["RecipeMode"] = modeId.Value;
            return data;
        }

        private bool GetCommunicationBusySnapshot()
        {
            lock (_communicationStatusSync) return _communicationStatusBusy;
        }

        private void RefreshCommunicationStatusSnapshot()
        {
            lock (_communicationStatusSync)
            {
                _communicationStatusBusy = IsProcessingState(_isContinuousRunning, _runState);
                _communicationStatusProjectName = _projectName ?? string.Empty;
                _communicationStatusModeId = _activeProjectModeId;
            }
        }

        private static bool IsProcessingState(bool continuousRunning, string runState)
        {
            return continuousRunning || string.Equals(runState, "流程运行中", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(runState, "节点调试中", StringComparison.OrdinalIgnoreCase) || string.Equals(runState, "加载方案中", StringComparison.OrdinalIgnoreCase);
        }

        public void RestartProjectModeTrigger()
        {
            StopProjectModeTrigger();
            if (!_projectSwitchingConfigured || !ProjectModeTriggerEnabled)
            {
                ProjectModeTriggerStatus = "工程切换监听未启用";
                return;
            }

            var trigger = CreateProjectModeTriggerDefinition();
            ProjectModeCatalog.NormalizeTrigger(trigger);
            var channel = Communications.FirstOrDefault(x => x != null && x.Enabled && string.Equals(x.Name, trigger.Channel, StringComparison.OrdinalIgnoreCase));
            if (channel == null)
            {
                ProjectModeTriggerStatus = "工程切换通道不存在或未启用：" + trigger.Channel;
                return;
            }

            var cancellation = new CancellationTokenSource();
            lock (_projectModeTriggerSync)
            {
                _projectModeTriggerCancellation = cancellation;
                _projectModeTriggerTask = Task.Run(() => RunProjectModeTriggerLoopAsync(trigger, channel, cancellation.Token));
            }
            ProjectModeTriggerStatus = CommunicationRegistry.IsTcpProtocol(channel.Protocol)
                ? "工程切换监听中：TCP JSON SetMode / RecipeMode"
                : string.Format("工程切换监听中：{0}.{1} ({2})", trigger.Channel, trigger.Address, trigger.DataType);
        }

        private void StopProjectModeTrigger()
        {
            CancellationTokenSource cancellation;
            Task task;
            lock (_projectModeTriggerSync)
            {
                cancellation = _projectModeTriggerCancellation;
                task = _projectModeTriggerTask;
                _projectModeTriggerCancellation = null;
                _projectModeTriggerTask = null;
            }
            if (cancellation == null) return;
            try { cancellation.Cancel(); }
            catch (ObjectDisposedException) { }
            if (task == null || task.IsCompleted) cancellation.Dispose();
            else task.ContinueWith(delegate { cancellation.Dispose(); }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private async Task RunProjectModeTriggerLoopAsync(ProjectModeTriggerDefinition trigger, CommunicationDefinition channel, CancellationToken token)
        {
            try
            {
                var isTcp = CommunicationRegistry.IsTcpProtocol(channel.Protocol);
                while (!token.IsCancellationRequested)
                {
                    if (isTcp)
                    {
                        var ready = _communications.EnsureReady(channel);
                        token.ThrowIfCancellationRequested();
                        ReportProjectModeTriggerStatus(ready.Success
                            ? "工程切换监听中：TCP JSON SetMode / RecipeMode"
                            : "工程切换 TCP 通道未就绪：" + ready.Message);
                        await Task.Delay(Math.Max(500, trigger.PollIntervalMs), token);
                        continue;
                    }

                    var read = _communications.Read(channel, trigger.Address, trigger.DataType);
                    token.ThrowIfCancellationRequested();
                    if (!read.Success)
                    {
                        ReportProjectModeTriggerStatus("工程切换读取失败：" + read.Message);
                        await Task.Delay(Math.Max(200, trigger.PollIntervalMs), token);
                        continue;
                    }
                    if (read.HasValue) InvokeProjectModeTriggerValue(read.Value, trigger, channel);
                    await Task.Delay(trigger.PollIntervalMs, token);
                }
            }
            catch (OperationCanceledException) { }
        }

        private void InvokeProjectModeTriggerValue(object rawValue, ProjectModeTriggerDefinition trigger, CommunicationDefinition channel)
        {
            var dispatcher = System.Windows.Application.Current == null ? null : System.Windows.Application.Current.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                if (Interlocked.Exchange(ref _projectModeTriggerApplyPending, 1) != 0) return;
                dispatcher.BeginInvoke(new Action(delegate
                {
                    try { ApplyProjectModeTriggerValue(rawValue, trigger, channel); }
                    finally { Interlocked.Exchange(ref _projectModeTriggerApplyPending, 0); }
                }), DispatcherPriority.Background);
                return;
            }
            ApplyProjectModeTriggerValue(rawValue, trigger, channel);
        }

        private void ApplyProjectModeTriggerValue(object rawValue, ProjectModeTriggerDefinition trigger, CommunicationDefinition channel)
        {
            long modeId;
            if (!TryParseProjectModeId(rawValue, out modeId))
            {
                ProjectModeTriggerStatus = string.Format("工程切换值无效：{0}.{1}={2}", trigger.Channel, trigger.Address, Convert.ToString(rawValue, CultureInfo.InvariantCulture));
                return;
            }
            if (ActiveProjectModeId == modeId)
            {
                _projectModeTriggerFailedMode = null;
                ProjectModeTriggerStatus = string.Format("工程切换监听中：当前模式 {0}", modeId);
                return;
            }
            if (IsVisionProcessing())
            {
                ProjectModeTriggerStatus = string.Format("工程切换等待流程结束：请求模式 {0}", modeId);
                return;
            }
            if (_projectModeTriggerFailedMode == modeId && DateTime.UtcNow < _projectModeTriggerRetryUtc) return;

            try
            {
                SwitchProjectMode(modeId);
                _projectModeTriggerFailedMode = null;
                ProjectModeTriggerStatus = string.Format("工程切换监听中：已切换到模式 {0}", modeId);
                AddLog("MODE", string.Format("{0}.{1}={2}，已切换整个工程到 {3}", channel.Name, trigger.Address, modeId, ProjectName));
            }
            catch (Exception ex)
            {
                _projectModeTriggerFailedMode = modeId;
                _projectModeTriggerRetryUtc = DateTime.UtcNow.AddSeconds(5);
                ProjectModeTriggerStatus = string.Format("工程切换模式 {0} 失败：{1}", modeId, ex.Message);
                AddLog("WARN", ProjectModeTriggerStatus);
            }
        }

        private static bool TryParseProjectModeId(object value, out long modeId)
        {
            if (value is bool)
            {
                modeId = (bool)value ? 1L : 0L;
                return true;
            }
            var text = (Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
            if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out modeId) && modeId >= 0) return true;
            decimal number;
            if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
                number >= 0 && decimal.Truncate(number) == number && number <= long.MaxValue)
            {
                modeId = decimal.ToInt64(number);
                return true;
            }
            modeId = 0;
            return false;
        }

        private void ReportProjectModeTriggerStatus(string status)
        {
            var dispatcher = System.Windows.Application.Current == null ? null : System.Windows.Application.Current.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(new Action(delegate { ProjectModeTriggerStatus = status; }), DispatcherPriority.Background);
                return;
            }
            ProjectModeTriggerStatus = status;
        }

        private bool IsVisionProcessing()
        {
            return IsProcessingState(_isContinuousRunning, _runState);
        }

        private void SwitchProjectMode(long modeId)
        {
            if (HasUnsavedProjectChanges()) throw new ProjectSwitchBlockedException("当前工程有未保存修改，请先保存后再切换模式。");
            ReloadProjectModes();
            var target = ProjectModeCatalog.Resolve(ProjectModes, modeId);
            if (target == null) throw new KeyNotFoundException("未找到工程模式编号映射：" + modeId.ToString(CultureInfo.InvariantCulture));
            var path = ProjectModeCatalog.ResolveProjectPath(_projectModeCatalogPath, target);
            if (!File.Exists(path)) throw new FileNotFoundException("工程模式文件不存在", path);
            if (ActiveProjectModeId == modeId && string.Equals(Path.GetFullPath(CurrentProjectPath ?? string.Empty), path, StringComparison.OrdinalIgnoreCase)) return;
            var password = _projectSwitchPasswordProvider == null ? string.Empty : _projectSwitchPasswordProvider();
            if (string.IsNullOrEmpty(password)) throw new UnauthorizedAccessException("未配置工程切换密码，请在系统设置中保存自动加载方案密码。");

            // Complete all fallible reads and validation before touching the active project.
            var document = ProjectDataStore.Load(path, password);
            ValidateProjectProgramFiles(document, path);

            try { _visionMaster.CloseSolution(); }
            catch (Exception ex) { AddLog("WARN", "关闭当前 VisionMaster 工程失败，继续切换：" + ex.Message); }
            foreach (var camera in Cameras.Where(x => x != null).ToArray())
            {
                try { _cameras.Disconnect(camera.Vendor, camera.DeviceId); } catch { }
            }
            foreach (var light in LightControllers.Where(x => x != null).ToArray())
            {
                try { _lights.Disconnect(light); } catch { }
            }

            // The global communication collection and its live TCP transport are preserved,
            // so the SetMode response is sent on the same client connection.
            ApplyProjectDocument(document, path, true);
            ActiveProjectModeId = modeId;
        }

        private void ValidateProjectProgramFiles(ProjectDocument document, string projectPath)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(projectPath));
            if (!Directory.Exists(directory)) throw new DirectoryNotFoundException("型号视觉工程目录不存在：" + directory);
            foreach (var flow in (document.StationFlows ?? new List<StationRecipeFlowDefinition>()).Where(x => x != null && x.Enabled))
                foreach (var node in (flow.Flow == null ? new List<FlowNodeConfig>() : flow.Flow.Nodes ?? new List<FlowNodeConfig>()))
                {
                    var key = node.NodeType == "VisionMasterProcedureNode" ? "SolutionPath" : node.NodeType == "VisionProToolBlockNode" ? "ToolBlockPath" : node.NodeType == "HalconProcedureNode" ? "ProcedurePath" : IsYoloNodeType(node.NodeType) ? "ModelPath" : null;
                    if (key == null) continue;
                    var parameter = (node.Parameters ?? new List<NodeParameter>()).FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
                    var configured = parameter == null ? string.Empty : parameter.Value;
                    if (string.IsNullOrWhiteSpace(configured)) continue;
                    var resolved = ProjectModeCatalog.ResolveProgramPath(AppDomain.CurrentDomain.BaseDirectory, projectPath, document.ProjectName, configured);
                    var prefix = directory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!resolved.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(node.NodeName + " 的文件不在目标工程目录：" + resolved);
                    if (!File.Exists(resolved)) throw new FileNotFoundException(node.NodeName + " 的视觉工程文件不存在", resolved);
                }
        }

        private string ResolveActiveProgramPath(string configuredPath)
        {
            return ProjectModeCatalog.ResolveProgramPath(AppDomain.CurrentDomain.BaseDirectory, CurrentProjectPath, ProjectName, configuredPath);
        }

        private static string GetFlowRouteName(StationRecipeFlowDefinition flow)
        {
            return flow == null ? "<未知流程>" : string.Format("{0} / {1} / {2}", flow.StationName, flow.RecipeName, flow.FlowName);
        }

        private sealed class TcpFlowRoute
        {
            public StationRecipeFlowDefinition Flow { get; set; }
            public CommunicationDefinition Channel { get; set; }
        }

        private sealed class ProjectSwitchBlockedException : InvalidOperationException
        {
            public ProjectSwitchBlockedException(string message) : base(message) { }
        }

        private bool IsTriggerMatched(object current, object previous, bool hasPrevious, ref bool latched)
        {
            if (string.Equals(TriggerMode, "AnyChange", StringComparison.OrdinalIgnoreCase)) return hasPrevious && !ValuesEqual(current, previous, TriggerDataType);
            var active = string.Equals(TriggerMode, "RisingEdge", StringComparison.OrdinalIgnoreCase) ? IsNonZero(current, TriggerDataType) : ValuesEqual(current, TriggerExpectedValue, TriggerDataType);
            var fire = active && !latched; latched = active; return fire;
        }
        private static bool IsNonZero(object value, string dataType)
        {
            if (value == null) return false; bool boolean;
            if (string.Equals(dataType, "Bool", StringComparison.OrdinalIgnoreCase) && bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out boolean)) return boolean;
            double number; return double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out number) && Math.Abs(number) > double.Epsilon;
        }
        private static bool ValuesEqual(object left, object right, string dataType)
        {
            if (string.Equals(dataType, "Bool", StringComparison.OrdinalIgnoreCase))
            {
                bool a; bool b; return bool.TryParse(Convert.ToString(left, CultureInfo.InvariantCulture), out a) && bool.TryParse(Convert.ToString(right, CultureInfo.InvariantCulture), out b) && a == b;
            }
            if (string.Equals(dataType, "String", StringComparison.OrdinalIgnoreCase)) return string.Equals(Convert.ToString(left, CultureInfo.InvariantCulture), Convert.ToString(right, CultureInfo.InvariantCulture), StringComparison.Ordinal);
            double x; double y; return double.TryParse(Convert.ToString(left, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out x) && double.TryParse(Convert.ToString(right, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out y) && Math.Abs(x - y) < 0.0000001;
        }

        private bool BeginRun(string mode)
        {
            if (_runCancellation != null || FlowSteps.Count == 0) return false;
            ActiveRunMode = string.IsNullOrWhiteSpace(mode) ? "Single" : mode;
            IsBusy = true; _runCancellation = new CancellationTokenSource(); RaiseCommands(); return true;
        }
        private bool ValidateFlowBeforeRun(IEnumerable<FlowNodeConfig> nodes, string stationName, string owner)
        {
            var errors = AiFlowStrictValidator.ValidateRuntime(this, nodes, stationName);
            if (errors.Count == 0) return true;
            ResultState = "ERROR"; RunState = "运行前检查失败";
            ResultMessage = (string.IsNullOrWhiteSpace(owner) ? "流程" : owner) + " 尚未达到可运行状态：" + string.Join("；", errors.Take(8)) + (errors.Count > 8 ? "；另有 " + (errors.Count - 8) + " 项" : string.Empty);
            AddLog("ERROR", ResultMessage); UpdateSelectedImageDocumentState();
            return false;
        }
        private void EndRun()
        {
            if (_runCancellation != null) { _runCancellation.Dispose(); _runCancellation = null; }
            IsBusy = false; ActiveRunMode = "Idle"; RaiseCommands();
        }
        private void SetStoppedState() { ResultState = "STOP"; ResultMessage = "流程已停止"; RunState = "已停止"; UpdateSelectedImageDocumentState(); }

        private async Task RunFlowCoreAsync(int start, int end, CancellationToken token, IDictionary<string, object> initialData = null)
        {
            if (start < 0 || end < start || end >= FlowSteps.Count) return;
            RunState = "流程运行中"; ResultState = "RUN";
            for (var resetIndex = start; resetIndex <= end; resetIndex++) ResetNodeForRun(FlowSteps[resetIndex]);
            var executionImageKey = ActiveFlowDocumentKey();
            var executionImageDocument = FindImageDocument(executionImageKey);
            var total = Stopwatch.StartNew();
            var context = new VisionContext { ProjectName = ProjectName, RecipeName = RecipeName, StationName = StationName };
            var finalOk = true; var hasNg = false; var hasError = false;
            InjectRuntimeOperatorValues(context);
            if (initialData != null) foreach (var pair in initialData) context.Set(pair.Key, pair.Value);
            for (var i = start; i <= end; i++)
            {
                token.ThrowIfCancellationRequested(); var node = FlowSteps[i];
                if (!node.Enabled)
                {
                    var skipped = new NodeRunResult { Status = NodeRunStatus.Skipped, Message = "节点已禁用" };
                    node.ApplyResult(skipped); RecordRuntimeNodeState(node, skipped, context); continue;
                }
                string skipReason;
                if (!ShouldRunNode(node, context, out skipReason))
                {
                    var skipped = new NodeRunResult { Status = NodeRunStatus.Skipped, Message = skipReason };
                    node.ApplyResult(skipped); RecordRuntimeNodeState(node, skipped, context); continue;
                }
                node.Status = "Running";
                if (executionImageDocument != null)
                {
                    executionImageDocument.ResultState = "RUN";
                    executionImageDocument.ResultMessage = "正在运行：" + node.NodeName;
                    executionImageDocument.CycleTime = "--";
                }
                await YieldForUiRenderAsync();
                var result = await ExecuteNodeAsync(node, context, token, executionImageDocument); node.ApplyResult(result);
                if (executionImageDocument != null)
                {
                    executionImageDocument.ResultState = result.Status.ToString().ToUpperInvariant();
                    executionImageDocument.ResultMessage = node.NodeName + "：" + result.Message;
                    executionImageDocument.CycleTime = result.CostMs.ToString("0.0 ms", CultureInfo.InvariantCulture);
                }
                await YieldForUiRenderAsync();
                RecordRuntimeNodeState(node, result, context);
                AddLog(result.Status.ToString().ToUpperInvariant(), node.NodeName + "：" + result.Message);
                if (result.Status == NodeRunStatus.Ng) { finalOk = false; hasNg = true; }
                if (result.Status == NodeRunStatus.Error || result.Status == NodeRunStatus.Timeout)
                {
                    finalOk = false; hasError = true;
                    if (string.Equals(node.OnError, "StopFlow", StringComparison.OrdinalIgnoreCase))
                    {
                        for (var skippedIndex = i + 1; skippedIndex <= end; skippedIndex++)
                        {
                            var notRun = new NodeRunResult { Status = NodeRunStatus.Skipped, Message = "因上游节点失败未执行" };
                            FlowSteps[skippedIndex].ApplyResult(notRun);
                            RecordRuntimeNodeState(FlowSteps[skippedIndex], notRun, context);
                        }
                        break;
                    }
                }
            }
            total.Stop(); ResultState = finalOk ? "OK" : "NG";
            ResultMessage = finalOk ? "流程执行完成：OK" : "流程执行完成：NG / Error";
            CycleTime = total.Elapsed.TotalMilliseconds.ToString("0.0 ms"); RunState = "运行完成"; UpdateImageDocumentState(executionImageDocument);
            CommitRuntimeSnapshot(context, start == 0 && end == FlowSteps.Count - 1, hasNg, hasError, executionImageKey);
        }

        private static void RecordRuntimeNodeState(FlowNodeViewModel node, NodeRunResult result, VisionContext context)
        {
            if (node == null || result == null || context == null) return;
            foreach (var prefix in new[] { node.NodeId, node.NodeName })
            {
                if (string.IsNullOrWhiteSpace(prefix)) continue;
                context.Set(prefix + ".Status", result.Status.ToString());
                context.Set(prefix + ".Message", result.Message ?? string.Empty);
                context.Set(prefix + ".CostMs", result.CostMs);
            }
        }

        private static async Task YieldForUiRenderAsync()
        {
            var dispatcher = System.Windows.Application.Current == null ? null : System.Windows.Application.Current.Dispatcher;
            if (dispatcher == null || !dispatcher.CheckAccess()) return;
            await Dispatcher.Yield(DispatcherPriority.Render);
        }

        private async Task<NodeRunResult> ExecuteNodeAsync(FlowNodeViewModel node, VisionContext context, CancellationToken token, ImageViewDocumentViewModel imageDocument)
        {
            var watch = Stopwatch.StartNew();
            try
            {
                foreach (var parameter in node.Parameters.Where(x => !string.IsNullOrWhiteSpace(x.Key))) context.Set(node.NodeName + ".Input." + parameter.Key, parameter.Value);
                NodeRunResult result;
                switch (node.NodeType)
                {
                    case "CameraGrabNode":
                    {
                        if (imageDocument != null)
                        {
                            imageDocument.Detections = new List<DefectDetection>();
                            imageDocument.Overlays = new List<VisionOverlay>();
                        }
                        var camera = ResolveCameraDefinition(node, context.StationName);
                        SyncCameraNodeParameters(node, camera);
                        var vendor = camera.Vendor;
                        var provider = ConnectCamera(vendor, camera.DeviceId);
                        var actualDevice = provider.ConnectedDevice;
                        if (!CameraDeviceMatches(actualDevice, camera.DeviceId))
                            throw new InvalidOperationException(string.Format("相机设备校验失败：流程请求 {0}/{1}，实际连接 {2}/{3}。已阻止采图。", vendor, camera.DeviceId, actualDevice == null ? "--" : actualDevice.Vendor, GetActualCameraDeviceId(actualDevice)));
                        var actualDeviceId = GetActualCameraDeviceId(actualDevice);
                        var cameraSettings = new CameraSettings
                        {
                            ExposureUs = camera.ExposureUs, Gain = camera.Gain,
                            TriggerMode = camera.TriggerMode, TriggerSource = camera.TriggerSource,
                            PixelFormat = camera.PixelFormat, FrameRateEnabled = camera.FrameRateEnabled,
                            FrameRate = camera.FrameRate, UserSet = camera.UserSet
                        };
                        provider.ApplySettings(cameraSettings);
                        var hardwareTrigger = string.Equals(cameraSettings.TriggerMode, "On", StringComparison.OrdinalIgnoreCase) && !string.Equals(cameraSettings.TriggerSource, "Software", StringComparison.OrdinalIgnoreCase);
                        var captureTimeout = node.GetInt("TimeoutMs", hardwareTrigger ? 30000 : 3000);
                        var cameraIdentity = FormatConnectedCameraIdentity(context.StationName, camera.Name, actualDevice);
                        if (hardwareTrigger) node.Message = string.Format("{0} 等待硬件触发({1})，超时 {2} ms", cameraIdentity, cameraSettings.TriggerSource, captureTimeout);
                        var lightControllerName = node.Get("LightControllerName", camera.LightControllerName);
                        var lightChannels = LightControllerRegistry.ParseChannels(node.Get("LightChannels", camera.LightChannels));
                        var lightController = ResolveLightController(lightControllerName, context.StationName);
                        if (lightChannels.Count > 0 && lightController == null)
                            throw new InvalidOperationException("已配置光源通道，但当前工站没有已启用的光源控制器。");
                        CameraFrameData frame;
                        try
                        {
                            if (lightChannels.Count == 0)
                            {
                                frame = provider.Acquire(captureTimeout);
                            }
                            else
                            {
                                var warmupMs = node.GetInt("LightWarmupMs", camera.LightWarmupMs);
                                var turnOffAfter = node.GetBool("TurnLightOffAfterGrab", camera.TurnLightOffAfterGrab);
                                node.Message = string.Format("{0} 批量点亮 {1} 路光源，等待 {2} ms 后采图", lightController.Name, lightChannels.Count, warmupMs);
                                frame = await _lights.RunIlluminatedAsync(lightController, lightChannels, warmupMs, turnOffAfter, () => provider.Acquire(captureTimeout), token);
                            }
                        }
                        finally
                        {
                            StopIdleCameraAcquisition(provider);
                        }
                        var frameFingerprint = ComputeFrameFingerprint(frame);
                        var bitmap = BitmapSource.Create(frame.Width, frame.Height, 96, 96, PixelFormats.Bgr24, null, frame.BgrPixels, frame.Stride);
                        bitmap.Freeze(); SetImageDocumentSource(imageDocument, bitmap);
                        var capturedPath = SaveCapturedFrame(bitmap, vendor);
                        node.SetParameter("LastImagePath", capturedPath);
                        var outputImageKey = node.Get("OutputImageKey", "CameraImage"); var outputPathKey = node.Get("OutputPathKey", "CameraImagePath");
                        var exposureTimeUtc = frame.Timestamp.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
                        context.Set(outputImageKey, frame); context.Set(outputPathKey, capturedPath); context.Set("CameraFrame", frame); context.Set("ImagePath", capturedPath); context.Set("CameraExposureTime", frame.Timestamp); context.Set("CameraExposureTimeUtc", exposureTimeUtc);
                        context.Set("CameraName", camera.Name); context.Set("CameraVendor", actualDevice.Vendor); context.Set("CameraDeviceId", actualDeviceId); context.Set("CameraStation", context.StationName);
                        context.Set("CameraModel", actualDevice.DisplayName ?? string.Empty); context.Set("CameraIpAddress", actualDevice.IpAddress ?? string.Empty); context.Set("CameraFrameFingerprint", frameFingerprint);
                        result = Ok(string.Format("{0} 采图完成{3}，{1}×{2}，指纹 {4}", cameraIdentity, frame.Width, frame.Height, hardwareTrigger ? "（硬触发）" : string.Empty, frameFingerprint));
                        result.Outputs["ImagePath"] = capturedPath; result.Outputs[outputPathKey] = capturedPath; result.Outputs[outputImageKey] = frame; result.Outputs["ExposureTime"] = frame.Timestamp; result.Outputs["ExposureTimeUtc"] = exposureTimeUtc;
                        result.Outputs["CameraName"] = camera.Name; result.Outputs["CameraVendor"] = actualDevice.Vendor; result.Outputs["CameraDeviceId"] = actualDeviceId; result.Outputs["CameraStation"] = context.StationName;
                        result.Outputs["CameraModel"] = actualDevice.DisplayName ?? string.Empty; result.Outputs["CameraIpAddress"] = actualDevice.IpAddress ?? string.Empty; result.Outputs["CameraFrameFingerprint"] = frameFingerprint;
                        break;
                    }
                    case "LightControlNode":
                    {
                        var controllerName = node.Get("ControllerName", string.Empty);
                        var controller = ResolveLightController(controllerName, context.StationName);
                        var channels = LightControllerRegistry.ParseChannels(node.Get("Channels", "1=100"));
                        var turnOn = !string.Equals(node.Get("Action", "On"), "Off", StringComparison.OrdinalIgnoreCase);
                        if (turnOn) _lights.TurnOn(controller, channels);
                        else _lights.TurnOff(controller, channels.Select(x => x.Channel));
                        result = Ok(string.Format("{0} 已{1}通道 {2}", controller.Name, turnOn ? "点亮" : "关闭", string.Join(",", channels.Select(x => x.Channel))));
                        result.Outputs["ControllerName"] = controller.Name;
                        result.Outputs["Channels"] = string.Join(",", channels.Select(x => x.Channel));
                        result.Outputs["IsOn"] = turnOn;
                        break;
                    }
                    case "DelayNode":
                        var delay = node.GetInt("DelayMs", 100);
                        await Task.Delay(delay, token);
                        result = Ok("等待 " + delay + " ms");
                        break;
                    case "SetValueNode":
                        var key = node.Get("Key", "Value");
                        var value = node.Get("Value", "0");
                        double number;
                        var outputValue = double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out number) ? (object)number : value;
                        context.Set(key, outputValue);
                        result = Ok("写入 " + key + " = " + value);
                        result.Outputs[key] = outputValue;
                        break;
                    case "SaveImageNode":
                    {
                        string saveSource;
                        var saveBitmap = ResolveSaveImageSource(node, context, ImagePath, out saveSource);
                        if (saveBitmap == null)
                            throw new InvalidOperationException("没有找到可保存的图像。请先执行采图/视觉节点，或将 ImageSourceKey 指向有效的图像数据。");
                        var savedImagePath = SaveFlowImage(saveBitmap, node.Get("Folder", "RunData\\Images"), node.Get("Format", "bmp"), node.NodeName);
                        PublishFlowImage(savedImagePath, imageDocument);
                        result = Ok("图像已保存：" + savedImagePath);
                        result.Outputs["SavedImagePath"] = savedImagePath;
                        result.Outputs["ImagePath"] = savedImagePath;
                        result.Outputs["ImageSource"] = saveSource;
                        break;
                    }
                    case "LimitJudgeNode":
                        var inputKey = node.Get("InputKey", "Value");
                        var input = context.Get<double>(inputKey, 0);
                        var min = node.GetDouble("Min", 0);
                        var max = node.GetDouble("Max", 1);
                        result = new NodeRunResult { Status = input >= min && input <= max ? NodeRunStatus.Ok : NodeRunStatus.Ng, Message = string.Format("{0}={1:0.###}，规格 [{2}, {3}]", inputKey, input, min, max) };
                        break;
                    case "VisionMasterProcedureNode":
                        FolderImageSelection vmFolderSelection;
                        var vmImage = ResolveVisualImagePath(node, context, ImagePath, out vmFolderSelection);
                        if (!string.IsNullOrWhiteSpace(vmImage)) context.Set("ImagePath", vmImage);
                        PublishFlowImage(vmImage, imageDocument);
                        result = _visionMaster.Run(new VisionMasterRunConfig
                        {
                            SolutionPath = ResolveActiveProgramPath(node.Get("SolutionPath", SolutionPath)), SolutionPassword = node.Get("SolutionPassword", string.Empty),
                            ProcedureName = node.Get("ProcedureName", SelectedProcedure), ImagePath = vmImage,
                            ImageInputName = node.Get("ImageInputName", ImageInputName), OkOutputName = node.Get("OkOutputName", OkOutputName)
                        }, context);
                        AddVisualImageOutputs(result, vmImage, vmFolderSelection);
                        break;
                    case "VisionProToolBlockNode":
                        FolderImageSelection vpFolderSelection;
                        var vpImage = ResolveVisualImagePath(node, context, ImagePath, out vpFolderSelection);
                        if (!string.IsNullOrWhiteSpace(vpImage)) context.Set("ImagePath", vpImage);
                        PublishFlowImage(vpImage, imageDocument);
                        result = _visionPro.Run(new VisionProRunConfig
                        {
                            ToolBlockPath = ResolveActiveProgramPath(node.Get("ToolBlockPath", VisionProToolBlockPath)),
                            ImagePath = vpImage,
                            ImageInputName = node.Get("ImageInputName", VisionProImageInputName),
                            OkOutputName = node.Get("OkOutputName", VisionProOkOutputName)
                        }, context);
                        AddVisualImageOutputs(result, vpImage, vpFolderSelection);
                        break;
                    case "HalconProcedureNode":
                        FolderImageSelection haFolderSelection;
                        var haImage = ResolveVisualImagePath(node, context, ImagePath, out haFolderSelection);
                        if (!string.IsNullOrWhiteSpace(haImage)) context.Set("ImagePath", haImage);
                        PublishFlowImage(haImage, imageDocument);
                        var halconConfig = new HalconRunConfig
                        {
                            ProcedurePath = ResolveActiveProgramPath(node.Get("ProcedurePath", HalconProcedurePath)),
                            ImagePath = haImage,
                            ImageInputName = node.Get("ImageInputName", HalconImageInputName),
                            OkOutputName = node.Get("OkOutputName", HalconOkOutputName)
                        };
                        foreach (var parameter in node.Parameters.Where(p => p.Key != null && p.Key.StartsWith("Input.", StringComparison.OrdinalIgnoreCase)))
                            halconConfig.ControlInputs[parameter.Key.Substring(6)] = parameter.Value;
                        result = _halcon.Run(halconConfig, context);
                        AddVisualImageOutputs(result, haImage, haFolderSelection);
                        break;
                    case "YoloDetectionNode":
                    case "YoloSegmentationNode":
                    case "YoloClassificationNode":
                    case "YoloPoseNode":
                    case "YoloObbNode":
                        var yoloInputMode = node.Get("ImageInputMode", "SingleFile");
                        var yoloSourceKey = node.Get("ImageSourceKey", "CameraImage");
                        var yoloImagePath = string.Empty;
                        FolderImageSelection folderSelection = null;
                        if (string.Equals(yoloInputMode, "FolderSequence", StringComparison.OrdinalIgnoreCase))
                        {
                            ImageFolderSequenceReader sequence;
                            if (!_yoloFolderSequences.TryGetValue(node.NodeId, out sequence))
                            {
                                sequence = new ImageFolderSequenceReader();
                                _yoloFolderSequences[node.NodeId] = sequence;
                            }
                            folderSelection = sequence.Next(node.Get("ImageFolder", string.Empty), node.GetBool("IncludeSubfolders", false),
                                node.GetBool("LoopFolder", true), node.Get("FolderSort", "NameAscending"));
                            yoloImagePath = folderSelection.Path;
                            yoloSourceKey = string.Empty;
                        }
                        else
                        {
                            var routedValue = context.GetValue(yoloSourceKey);
                            var routedFrame = routedValue as CameraFrameData;
                            if (routedFrame == null)
                            {
                                yoloImagePath = routedValue as string;
                                if (string.IsNullOrWhiteSpace(yoloImagePath)) yoloImagePath = ResolveImagePath(node, context, ImagePath);
                                yoloSourceKey = string.Empty;
                            }
                            else
                            {
                                yoloImagePath = node.Get("ImagePath", ImagePath);
                            }
                        }
                        if (!string.IsNullOrWhiteSpace(yoloImagePath)) context.Set("ImagePath", yoloImagePath);
                        if (!string.IsNullOrWhiteSpace(yoloImagePath) && File.Exists(yoloImagePath)) PublishFlowImage(yoloImagePath, imageDocument);
                        if (imageDocument != null)
                        {
                            imageDocument.Detections = new List<DefectDetection>();
                            imageDocument.Overlays = new List<VisionOverlay>();
                        }
                        result = _deepLearning.Run(new DeepLearningRunConfig
                        {
                            TaskType = node.Get("TaskType", TaskForNodeType(node.NodeType)),
                            ModelPath = node.Get("ModelPath", string.Empty),
                            ImagePath = yoloImagePath,
                            ImageSourceKey = yoloSourceKey,
                            ConfidenceThreshold = (float)node.GetDouble("ConfidenceThreshold", 0.25),
                            IoUThreshold = (float)node.GetDouble("IoUThreshold", 0.45),
                            InputWidth = node.GetInt("InputWidth", 0),
                            InputHeight = node.GetInt("InputHeight", 0),
                            MaxDetections = node.GetInt("MaxDetections", 300),
                            ClassFilter = node.Get("ClassFilter", string.Empty),
                            MinBoxWidth = (float)node.GetDouble("MinBoxWidth", 0),
                            MinBoxHeight = (float)node.GetDouble("MinBoxHeight", 0),
                            MinBoxArea = (float)node.GetDouble("MinBoxArea", 0),
                            MaxBoxArea = (float)node.GetDouble("MaxBoxArea", 0),
                            AgnosticNms = node.GetBool("AgnosticNms", false),
                            NgWhenDetected = node.GetBool("NgWhenDetected", true),
                            NgMinimumCount = node.GetInt("NgMinimumCount", 1),
                            NgClassFilter = node.Get("NgClassFilter", string.Empty),
                            KeypointThreshold = (float)node.GetDouble("KeypointThreshold", 0.25),
                            ClassificationTopK = node.GetInt("ClassificationTopK", 5),
                            OkClassFilter = node.Get("OkClassFilter", "OK"),
                            MinimumClassificationScore = (float)node.GetDouble("MinimumClassificationScore", 0),
                            ExecutionProvider = node.Get("ExecutionProvider", "CPU")
                        }, context);
                        result.Outputs["InputImagePath"] = yoloImagePath ?? string.Empty;
                        if (folderSelection != null)
                        {
                            result.Outputs["SequenceIndex"] = folderSelection.Index;
                            result.Outputs["SequenceTotal"] = folderSelection.Total;
                            result.Message += string.Format("（文件夹 {0}/{1}：{2}）", folderSelection.Index, folderSelection.Total, Path.GetFileName(folderSelection.Path));
                        }
                        object detectionOutput;
                        if (imageDocument != null && result.Outputs.TryGetValue("Detections", out detectionOutput))
                            imageDocument.Detections = detectionOutput as IList<DefectDetection> ?? new List<DefectDetection>();
                        object overlayOutput;
                        if (imageDocument != null && result.Outputs.TryGetValue("Overlays", out overlayOutput))
                            imageDocument.Overlays = overlayOutput as IList<VisionOverlay> ?? new List<VisionOverlay>();
                        break;
                    case "CommunicationWriteNode":
                        var channelName = node.Get("Channel", CommunicationChannel); var channel = Communications.FirstOrDefault(x => string.Equals(x.Name, channelName, StringComparison.OrdinalIgnoreCase));
                        if (channel == null) throw new InvalidOperationException("通信通道不存在：" + channelName);
                        var writeMessages = new List<string>(); var allWritesOk = true; var writeIndex = 0; var tcpFields = new List<CommunicationTextField>(); var jsonFields = new List<CommunicationJsonField>();
                        var tcpJson = CommunicationRegistry.IsTcpProtocol(channel.Protocol) && string.Equals(channel.PayloadFormat, "Json", StringComparison.OrdinalIgnoreCase);
                        var connectionId = Convert.ToString(context.GetValue("CommunicationTrigger.ConnectionId"), CultureInfo.InvariantCulture);
                        foreach (var mapping in ReadCommunicationWrites(node).Where(x => x.Enabled))
                        {
                            writeIndex++;
                            var sourceValue = ResolveCommunicationWriteValue(context, mapping);
                            if (sourceValue == null)
                            {
                                allWritesOk = false; writeMessages.Add(string.Format("#{0} 流程数据不存在：{1}", writeIndex, mapping.SourceKey)); continue;
                            }
                            if (CommunicationRegistry.IsTcpProtocol(channel.Protocol))
                            {
                                if (tcpJson) jsonFields.Add(new CommunicationJsonField { Path = mapping.Address, DataType = mapping.DataType, Value = sourceValue });
                                else tcpFields.Add(new CommunicationTextField { Template = mapping.Address, DataType = mapping.DataType, Value = sourceValue });
                            }
                            else
                            {
                                var writeResult = _communications.Write(channel, mapping.Address, mapping.DataType, sourceValue);
                                if (!writeResult.Success) allWritesOk = false;
                                writeMessages.Add("#" + writeIndex + " " + writeResult.Message);
                            }
                        }
                        if (writeIndex == 0) throw new InvalidOperationException("通讯节点没有启用的写入映射");
                        if (CommunicationRegistry.IsTcpProtocol(channel.Protocol) && allWritesOk)
                        {
                            var writeResult = tcpJson ? _communications.WriteJson(channel, jsonFields, connectionId) : _communications.WriteCombined(channel, tcpFields, connectionId);
                            if (!writeResult.Success) allWritesOk = false;
                            writeMessages.Add(writeResult.Message);
                        }
                        result = new NodeRunResult { Status = allWritesOk ? NodeRunStatus.Ok : NodeRunStatus.Error, Message = string.Join(" | ", writeMessages) };
                        break;
                    case "CSharpScriptNode":
                        var scriptConfig = GetScriptConfig(node);
                        var scriptGlobals = new ScriptGlobals(context, CreateScriptToolSnapshots(context), token);
                        result = await _scriptEngine.RunAsync(scriptConfig, scriptGlobals, token);
                        break;
                    default:
                        result = Ok(node.Get("Message", "节点执行完成"));
                        break;
                }
                watch.Stop();
                if (result.CostMs <= 0) result.CostMs = watch.Elapsed.TotalMilliseconds;
                var flowPreviewPublished = false;
                foreach (var output in result.Outputs)
                {
                    context.Set(output.Key, output.Value); context.Set(node.NodeId + "." + output.Key, output.Value); context.Set(node.NodeName + "." + output.Key, output.Value);
                    AddDataSourceChoice(node, output.Key);
                    PublishRuntimeNodeImage(node, output.Key, output.Value, result);
                    if (!flowPreviewPublished && imageDocument != null &&
                        !string.Equals(node.NodeType, "CameraGrabNode", StringComparison.OrdinalIgnoreCase) &&
                        IsRuntimeImageCandidate(output.Value))
                    {
                        var preview = ToRuntimeBitmapSource(output.Value);
                        if (preview != null)
                        {
                            if (!IsYoloNodeType(node.NodeType))
                            {
                                imageDocument.Detections = new List<DefectDetection>();
                                imageDocument.Overlays = new List<VisionOverlay>();
                            }
                            SetImageDocumentSource(imageDocument, preview);
                            flowPreviewPublished = true;
                        }
                    }
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                watch.Stop();
                throw;
            }
            catch (Exception ex)
            {
                watch.Stop();
                return new NodeRunResult { Status = NodeRunStatus.Error, Message = ex.Message, CostMs = watch.Elapsed.TotalMilliseconds };
            }
        }

        private static NodeRunResult Ok(string message) { return new NodeRunResult { Status = NodeRunStatus.Ok, Message = message }; }
        private static void ResetNodeForRun(FlowNodeViewModel node)
        {
            if (node == null) return;
            node.Status = "Idle";
            node.Message = string.Empty;
            node.Cost = "--";
        }
        private static bool ShouldRunNode(FlowNodeViewModel node, VisionContext context, out string reason)
        {
            reason = string.Empty;
            var key = node.Get("RunWhenKey", string.Empty);
            if (string.IsNullOrWhiteSpace(key)) return true;
            var current = ResolveCommunicationSource(context, key);
            var mode = node.Get("RunWhenMode", "Equals");
            var expected = node.Get("RunWhenValue", string.Empty);
            var actual = current == null ? string.Empty : Convert.ToString(current, CultureInfo.InvariantCulture);
            bool run;
            if (string.Equals(mode, "Exists", StringComparison.OrdinalIgnoreCase)) run = current != null;
            else if (string.Equals(mode, "NotExists", StringComparison.OrdinalIgnoreCase)) run = current == null;
            else if (string.Equals(mode, "NotEquals", StringComparison.OrdinalIgnoreCase)) run = !string.Equals(actual, expected, StringComparison.Ordinal);
            else if (string.Equals(mode, "EqualsIgnoreCase", StringComparison.OrdinalIgnoreCase)) run = string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
            else if (string.Equals(mode, "Contains", StringComparison.OrdinalIgnoreCase)) run = actual.IndexOf(expected ?? string.Empty, StringComparison.Ordinal) >= 0;
            else if (string.Equals(mode, "NotContains", StringComparison.OrdinalIgnoreCase)) run = actual.IndexOf(expected ?? string.Empty, StringComparison.Ordinal) < 0;
            else run = string.Equals(actual, expected, StringComparison.Ordinal);
            if (!run) reason = string.Format("条件未满足：{0} {1} {2}（当前 {3}）", key, mode, expected, current == null ? "<不存在>" : actual);
            return run;
        }
        private IEnumerable<ScriptToolSnapshot> CreateScriptToolSnapshots(VisionContext context)
        {
            foreach (var flowNode in FlowSteps)
            {
                var snapshot = new ScriptToolSnapshot { Name = flowNode.NodeName, NodeId = flowNode.NodeId, NodeType = flowNode.NodeType, Platform = flowNode.Platform };
                foreach (var input in flowNode.Parameters.Where(x => !string.IsNullOrWhiteSpace(x.Key))) snapshot.Inputs[input.Key] = input.Value;
                foreach (var pair in context.Data)
                {
                    var namePrefix = flowNode.NodeName + "."; var idPrefix = flowNode.NodeId + "."; string outputName = null;
                    if (pair.Key.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase)) outputName = pair.Key.Substring(namePrefix.Length);
                    else if (pair.Key.StartsWith(idPrefix, StringComparison.OrdinalIgnoreCase)) outputName = pair.Key.Substring(idPrefix.Length);
                    if (!string.IsNullOrWhiteSpace(outputName) && !outputName.StartsWith("Input.", StringComparison.OrdinalIgnoreCase)) snapshot.Outputs[outputName] = pair.Value;
                }
                yield return snapshot;
            }
            var communication = new ScriptToolSnapshot { Name = "CommunicationTrigger", NodeId = "CommunicationTrigger", NodeType = "CommunicationTrigger", Platform = "Communication" };
            foreach (var pair in context.Data.Where(x => x.Key.StartsWith("CommunicationTrigger.", StringComparison.OrdinalIgnoreCase)))
                communication.Outputs[pair.Key.Substring("CommunicationTrigger.".Length)] = pair.Value;
            yield return communication;
        }
        private static object ResolveCommunicationSource(VisionContext context, string sourceKey)
        {
            var value = context.GetValue(sourceKey);
            if (value != null) return value;
            var normalized = NormalizeDataSourceKey(sourceKey);
            return string.Equals(normalized, sourceKey, StringComparison.Ordinal) ? null : context.GetValue(normalized);
        }
        private static object ResolveCommunicationWriteValue(VisionContext context, CommunicationWriteItemViewModel mapping)
        {
            if (mapping == null) return null;
            if (mapping.UseConstant) return mapping.ConstantValue ?? string.Empty;
            if (string.Equals(mapping.SourceKey, "$Now", StringComparison.OrdinalIgnoreCase)) return DateTime.Now.ToString("o", CultureInfo.InvariantCulture);
            if (string.Equals(mapping.SourceKey, "$UtcNow", StringComparison.OrdinalIgnoreCase)) return DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            return ResolveCommunicationSource(context, mapping.SourceKey);
        }
        private object ResolveCommunicationRuntimeValue(string key)
        {
            var name = (key ?? string.Empty).Trim();
            if (string.Equals(name, "Ready", StringComparison.OrdinalIgnoreCase)) return _runCancellation == null;
            if (string.Equals(name, "Busy", StringComparison.OrdinalIgnoreCase)) return _runCancellation != null;
            if (string.Equals(name, "ProjectName", StringComparison.OrdinalIgnoreCase)) return ProjectName;
            if (string.Equals(name, "StationName", StringComparison.OrdinalIgnoreCase)) return StationName;
            if (string.Equals(name, "RecipeName", StringComparison.OrdinalIgnoreCase)) return RecipeName;
            if (string.Equals(name, "FlowName", StringComparison.OrdinalIgnoreCase)) return FlowName;
            if (string.Equals(name, "ResultState", StringComparison.OrdinalIgnoreCase)) return ResultState;
            return null;
        }
        private static string NormalizeDataSourceKey(string sourceKey)
        {
            if (string.IsNullOrWhiteSpace(sourceKey)) return string.Empty;
            return string.Join(".", sourceKey.Split('.').Select(x => x.Trim().Trim('%')));
        }
        private string ResolveImagePath(FlowNodeViewModel node, VisionContext context, string fallback)
        {
            // During a complete flow run the explicitly selected upstream image wins.
            // A node-local test image remains a fallback so the visual node can still be
            // debugged independently when no camera node has run in the current context.
            var sourceKey = NormalizeDataSourceKey(node.Get("ImageSourceKey", "CameraImagePath"));
            var routed = context.Get<string>(sourceKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(routed)) return routed;
            var separator = sourceKey.LastIndexOf('.');
            if (separator > 0 && separator < sourceKey.Length - 1)
            {
                var owner = sourceKey.Substring(0, separator);
                var output = sourceKey.Substring(separator + 1);
                var visualIndex = FlowSteps.IndexOf(node);
                var camera = FlowSteps
                    .Where(x => string.Equals(x.NodeType, "CameraGrabNode", StringComparison.OrdinalIgnoreCase) &&
                        (visualIndex < 0 || FlowSteps.IndexOf(x) < visualIndex) &&
                        (string.Equals(x.NodeName, owner, StringComparison.OrdinalIgnoreCase) || string.Equals(x.NodeId, owner, StringComparison.OrdinalIgnoreCase)) &&
                        string.Equals(x.Get("OutputPathKey", "CameraImagePath"), output, StringComparison.OrdinalIgnoreCase))
                    .LastOrDefault();
                var captured = camera == null ? string.Empty : camera.Get("LastImagePath", string.Empty);
                if (!string.IsNullOrWhiteSpace(captured)) return captured;
            }
            var direct = node.Get("ImagePath", string.Empty);
            if (!string.IsNullOrWhiteSpace(direct)) return direct;
            if (!string.IsNullOrWhiteSpace(fallback)) return fallback;
            return context.Get<string>("ImagePath", string.Empty);
        }
        private string ResolveVisualImagePath(FlowNodeViewModel node, VisionContext context, string fallback, out FolderImageSelection selection)
        {
            selection = null;
            if (!string.Equals(node.Get("ImageInputMode", "SingleFile"), "FolderSequence", StringComparison.OrdinalIgnoreCase))
                return ResolveImagePath(node, context, fallback);

            ImageFolderSequenceReader sequence;
            if (!_visualFolderSequences.TryGetValue(node.NodeId, out sequence))
            {
                sequence = new ImageFolderSequenceReader();
                _visualFolderSequences[node.NodeId] = sequence;
            }
            selection = sequence.Next(node.Get("ImageFolder", string.Empty), node.GetBool("IncludeSubfolders", false),
                node.GetBool("LoopFolder", true), node.Get("FolderSort", "NameAscending"));
            return selection.Path;
        }
        private static void AddVisualImageOutputs(NodeRunResult result, string imagePath, FolderImageSelection selection)
        {
            if (result == null) return;
            result.Outputs["InputImagePath"] = imagePath ?? string.Empty;
            if (selection == null) return;
            result.Outputs["SequenceIndex"] = selection.Index;
            result.Outputs["SequenceTotal"] = selection.Total;
            result.Message = (result.Message ?? string.Empty) + string.Format("（文件夹 {0}/{1}：{2}）", selection.Index, selection.Total, Path.GetFileName(selection.Path));
        }
        private static bool CameraDeviceMatches(CameraDeviceInfo device, string requestedDeviceId)
        {
            if (device == null || string.IsNullOrWhiteSpace(requestedDeviceId)) return false;
            return string.Equals(device.DeviceId, requestedDeviceId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(device.SerialNumber, requestedDeviceId, StringComparison.OrdinalIgnoreCase);
        }
        private static string GetActualCameraDeviceId(CameraDeviceInfo device)
        {
            if (device == null) return "--";
            return !string.IsNullOrWhiteSpace(device.SerialNumber) ? device.SerialNumber : device.DeviceId ?? "--";
        }
        private static string FormatConnectedCameraIdentity(string stationName, string cameraName, CameraDeviceInfo device)
        {
            var model = device == null || string.IsNullOrWhiteSpace(device.DisplayName) ? string.Empty : " " + device.DisplayName;
            var ip = device == null || string.IsNullOrWhiteSpace(device.IpAddress) ? string.Empty : " @ " + device.IpAddress;
            return string.Format("{0}/{1} [{2}]{3}{4}", stationName, cameraName, GetActualCameraDeviceId(device), model, ip);
        }
        private static string ComputeFrameFingerprint(CameraFrameData frame)
        {
            var pixels = frame == null ? null : frame.BgrPixels;
            if (pixels == null || pixels.Length == 0) return "EMPTY";
            const ulong offset = 1469598103934665603UL;
            const ulong prime = 1099511628211UL;
            var hash = offset;
            var step = Math.Max(1, pixels.Length / 65536);
            for (var i = 0; i < pixels.Length; i += step) { hash ^= pixels[i]; hash *= prime; }
            hash ^= (ulong)frame.Width; hash *= prime;
            hash ^= (ulong)frame.Height; hash *= prime;
            return hash.ToString("X16", CultureInfo.InvariantCulture);
        }
        private static string SaveCapturedFrame(BitmapSource source, string vendor)
        {
            var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RunData", "CameraTemp"); Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, string.Format("{0}_{1:yyyyMMdd_HHmmss_fff}.bmp", vendor, DateTime.Now));
            var encoder = new BmpBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(source)); using (var stream = File.Create(path)) encoder.Save(stream); return path;
        }
        private static BitmapSource ResolveSaveImageSource(FlowNodeViewModel node, VisionContext context, string fallbackPath, out string sourceDescription)
        {
            sourceDescription = string.Empty;
            var configuredKey = node.Get("ImageSourceKey", "ImagePath");
            var keys = new[] { configuredKey, "ImagePath", "CameraImage", "CameraFrame", "CameraImagePath" }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var key in keys)
            {
                var value = context.GetValue(key);
                var bitmap = ToRuntimeBitmapSource(value);
                if (bitmap == null) continue;
                sourceDescription = key;
                return bitmap;
            }
            var fallbackBitmap = ToRuntimeBitmapSource(fallbackPath);
            if (fallbackBitmap != null)
            {
                sourceDescription = Path.GetFullPath(fallbackPath);
                return fallbackBitmap;
            }
            return null;
        }
        private static string SaveFlowImage(BitmapSource source, string configuredFolder, string configuredFormat, string nodeName)
        {
            if (source == null) throw new InvalidOperationException("没有可保存的图像数据。");
            var folderValue = string.IsNullOrWhiteSpace(configuredFolder) ? "RunData\\Images" : Environment.ExpandEnvironmentVariables(configuredFolder.Trim());
            var folder = Path.IsPathRooted(folderValue)
                ? Path.GetFullPath(folderValue)
                : Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, folderValue));
            Directory.CreateDirectory(folder);

            var format = (configuredFormat ?? "bmp").Trim().TrimStart('.').ToLowerInvariant();
            BitmapEncoder encoder;
            string extension;
            switch (format)
            {
                case "png": encoder = new PngBitmapEncoder(); extension = "png"; break;
                case "jpg":
                case "jpeg": encoder = new JpegBitmapEncoder { QualityLevel = 95 }; extension = "jpg"; break;
                case "tif":
                case "tiff": encoder = new TiffBitmapEncoder(); extension = "tif"; break;
                case "bmp": encoder = new BmpBitmapEncoder(); extension = "bmp"; break;
                default: throw new InvalidOperationException("不支持的图像格式：" + configuredFormat + "。可选 bmp、png、jpg、jpeg、tif、tiff。");
            }

            var safeName = string.IsNullOrWhiteSpace(nodeName) ? "Image" : nodeName.Trim();
            foreach (var invalid in Path.GetInvalidFileNameChars()) safeName = safeName.Replace(invalid, '_');
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "Image";
            var stem = string.Format("{0}_{1:yyyyMMdd_HHmmss_fff}", safeName, DateTime.Now);
            var path = Path.Combine(folder, stem + "." + extension);
            var suffix = 1;
            while (File.Exists(path)) path = Path.Combine(folder, stem + "_" + suffix++ + "." + extension);

            encoder.Frames.Add(BitmapFrame.Create(source));
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) encoder.Save(stream);
            return path;
        }
        private void Stop() { if (_runCancellation != null) _runCancellation.Cancel(); }

        private bool CanUseVisionMaster() { return !IsBusy && !string.IsNullOrWhiteSpace(SolutionPath); }
        private bool CanRunVisionMaster() { return CanUseVisionMaster() && !string.IsNullOrWhiteSpace(SelectedProcedure); }
        private async Task LoadSolutionAsync()
        {
            IsBusy = true; RunState = "加载方案中"; await Task.Delay(1);
            try
            {
                var names = _visionMaster.LoadSolution(ResolveActiveProgramPath(SolutionPath), SolutionPassword);
                Procedures.Clear(); foreach (var name in names) Procedures.Add(name);
                if (Procedures.Count > 0 && !Procedures.Contains(SelectedProcedure)) SelectedProcedure = Procedures[0];
                RefreshRouteChoices(true);
                RunState = "方案已加载"; AddLog("OK", "已加载 " + Path.GetFileName(SolutionPath)); RefreshPlatformStatus();
            }
            catch (Exception ex) { RunState = "加载失败"; ResultState = "ERROR"; ResultMessage = ex.Message; AddLog("ERROR", ex.Message); }
            finally { IsBusy = false; }
        }

        private async Task RunVisionMasterAsync()
        {
            var node = SelectedNode != null && SelectedNode.NodeType == "VisionMasterProcedureNode" ? SelectedNode : CreateVisionMasterNode();
            var old = SelectedNode; SelectedNode = node;
            await RunFlowNodeStandaloneAsync(node);
            if (!FlowSteps.Contains(node)) SelectedNode = old;
        }

        private async Task RunFlowNodeStandaloneAsync(FlowNodeViewModel node)
        {
            IsBusy = true; RunState = "节点调试中"; ResetNodeForRun(node); node.Status = "Running"; await Task.Delay(1);
            try
            {
                var imageDocument = GetActiveFlowImageDocument();
                var result = await ExecuteNodeAsync(node, new VisionContext { ProjectName = ProjectName, RecipeName = RecipeName, StationName = StationName }, CancellationToken.None, imageDocument);
                node.ApplyResult(result); ResultState = result.Status == NodeRunStatus.Ok ? "OK" : result.Status == NodeRunStatus.Ng ? "NG" : "ERROR";
                ResultMessage = result.Message; CycleTime = result.CostMs.ToString("0.0 ms"); UpdateImageDocumentState(imageDocument); AddLog(ResultState, result.Message); RunState = "运行完成";
            }
            finally { IsBusy = false; }
        }

        private async Task CloseSolutionAsync() { IsBusy = true; await Task.Delay(1); try { _visionMaster.CloseSolution(); Procedures.Clear(); RunState = "方案已关闭"; RefreshPlatformStatus(); } finally { IsBusy = false; } }
        private void RefreshPlatformStatus()
        {
            var vm = _visionMaster.GetStatus(); var vp = _visionPro.GetStatus(); var ha = _halcon.GetStatus(); var dl = _deepLearning.GetStatus();
            PlatformMessage = string.Format("VM:{0}  VP:{1}  HALCON:{2}  YOLO:{3}", vm.Installed ? "OK" : "--", vp.Installed ? "OK" : "--", ha.Installed ? "OK" : "--", dl.Installed ? "OK" : "--");
        }

        private void ApplyNodeToPlatformEditors(FlowNodeViewModel node)
        {
            if (node.NodeType == "VisionMasterProcedureNode")
            {
                _solutionPath = node.Get("SolutionPath", _solutionPath); _selectedProcedure = node.Get("ProcedureName", _selectedProcedure);
                _imageInputName = node.Get("ImageInputName", _imageInputName); _okOutputName = node.Get("OkOutputName", _okOutputName); _solutionPassword = node.Get("SolutionPassword", string.Empty);
                OnPropertyChanged("SolutionPath"); OnPropertyChanged("SelectedProcedure"); OnPropertyChanged("ImageInputName"); OnPropertyChanged("OkOutputName"); OnPropertyChanged("SolutionPassword");
            }
            else if (node.NodeType == "VisionProToolBlockNode")
            {
                _visionProToolBlockPath = node.Get("ToolBlockPath", _visionProToolBlockPath); _visionProImageInputName = node.Get("ImageInputName", _visionProImageInputName); _visionProOkOutputName = node.Get("OkOutputName", _visionProOkOutputName);
                OnPropertyChanged("VisionProToolBlockPath"); OnPropertyChanged("VisionProImageInputName"); OnPropertyChanged("VisionProOkOutputName");
            }
            else if (node.NodeType == "HalconProcedureNode")
            {
                _halconProcedurePath = node.Get("ProcedurePath", _halconProcedurePath); _halconImageInputName = node.Get("ImageInputName", _halconImageInputName); _halconOkOutputName = node.Get("OkOutputName", _halconOkOutputName);
                OnPropertyChanged("HalconProcedurePath"); OnPropertyChanged("HalconImageInputName"); OnPropertyChanged("HalconOkOutputName");
            }
            if (node.NodeType == "VisionMasterProcedureNode" || node.NodeType == "VisionProToolBlockNode" || node.NodeType == "HalconProcedureNode")
            {
                _selectedImageSourceKey = node.Get("ImageSourceKey", "CameraImagePath"); OnPropertyChanged("SelectedImageSourceKey");
                _visualImageInputMode = node.Get("ImageInputMode", "SingleFile");
                _visualImageFolder = node.Get("ImageFolder", string.Empty);
                _visualIncludeSubfolders = node.GetBool("IncludeSubfolders", false);
                _visualLoopFolder = node.GetBool("LoopFolder", true);
                _visualFolderSort = node.Get("FolderSort", "NameAscending");
                OnPropertyChanged("VisualImageInputMode"); OnPropertyChanged("VisualImageFolder");
                OnPropertyChanged("VisualIncludeSubfolders"); OnPropertyChanged("VisualLoopFolder"); OnPropertyChanged("VisualFolderSort");
            }
            else if (node.NodeType == "CommunicationWriteNode")
            {
                EnsureCommunicationNodeDefaults(node);
                _communicationChannel = node.Get("Channel", "PLC_01"); _communicationAddress = node.Get("Address", "DB1.0"); _communicationSourceKey = node.Get("SourceKey", string.Empty); _communicationDataType = node.Get("DataType", "Bool");
                OnPropertyChanged("CommunicationChannel"); OnPropertyChanged("CommunicationAddress"); OnPropertyChanged("CommunicationSourceKey"); OnPropertyChanged("CommunicationDataType");
                LoadCommunicationWrites(node);
            }
            // Selecting a node only hydrates its editor fields. It must never replace
            // the live flow result with that node's offline test image. A test image
            // is previewed only when the user explicitly changes/browses ImagePath.
            _imagePath = node.Get("LastImagePath", node.Get("ImagePath", _imagePath)); OnPropertyChanged("ImagePath");
        }

        public void AddCommunicationWrite()
        {
            if (SelectedNode == null || SelectedNode.NodeType != "CommunicationWriteNode") return;
            var item = CreateCommunicationWrite(true, "DB1.0", AvailableDataSources.FirstOrDefault() ?? string.Empty, "Bool", false, string.Empty);
            CommunicationWrites.Add(item); SelectedCommunicationWrite = item; SaveCommunicationWrites();
        }
        public void AddCommunicationTriggerField()
        {
            var index = 1; string name;
            do { name = "Field" + index.ToString("00", CultureInfo.InvariantCulture); index++; }
            while (CommunicationTriggerFields.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)));
            var item = new CommunicationFieldExtractionViewModel { Name = name, Mode = "Delimited", FieldIndex = CommunicationTriggerFields.Count, Trim = true };
            item.PropertyChanged += CommunicationTriggerFieldChanged;
            CommunicationTriggerFields.Add(item); SelectedTriggerField = item; RefreshCommunicationTriggerFieldChoices();
        }
        public void RemoveSelectedCommunicationTriggerField()
        {
            if (SelectedTriggerField == null) return;
            SelectedTriggerField.PropertyChanged -= CommunicationTriggerFieldChanged;
            CommunicationTriggerFields.Remove(SelectedTriggerField);
            SelectedTriggerField = CommunicationTriggerFields.FirstOrDefault(); RefreshCommunicationTriggerFieldChoices();
        }
        private void LoadCommunicationTriggerFields(IEnumerable<CommunicationFieldExtractionDefinition> definitions)
        {
            _loadingCommunicationTriggerFields = true;
            try
            {
                foreach (var old in CommunicationTriggerFields) old.PropertyChanged -= CommunicationTriggerFieldChanged;
                CommunicationTriggerFields.Clear();
                foreach (var definition in definitions ?? Enumerable.Empty<CommunicationFieldExtractionDefinition>())
                {
                    var item = new CommunicationFieldExtractionViewModel(definition);
                    item.PropertyChanged += CommunicationTriggerFieldChanged;
                    CommunicationTriggerFields.Add(item);
                }
                SelectedTriggerField = CommunicationTriggerFields.FirstOrDefault();
                RefreshCommunicationTriggerFieldChoices();
            }
            finally { _loadingCommunicationTriggerFields = false; }
        }
        private void CommunicationTriggerFieldChanged(object sender, PropertyChangedEventArgs e) { RefreshCommunicationTriggerFieldChoices(); }
        private void RefreshCommunicationTriggerFieldChoices()
        {
            var names = CommunicationTriggerFields.Where(x => !string.IsNullOrWhiteSpace(x.Name)).Select(x => x.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            ReplaceItems(AvailableTriggerMatchFields, new[] { string.Empty }.Concat(names));
            if (!string.IsNullOrWhiteSpace(TriggerMatchField) && !names.Any(x => string.Equals(x, TriggerMatchField, StringComparison.OrdinalIgnoreCase))) TriggerMatchField = string.Empty;
            if (!string.IsNullOrWhiteSpace(RecipeSwitchCommandField) && !names.Any(x => string.Equals(x, RecipeSwitchCommandField, StringComparison.OrdinalIgnoreCase))) RecipeSwitchCommandField = string.Empty;
            if (!string.IsNullOrWhiteSpace(RecipeSwitchValueField) && !names.Any(x => string.Equals(x, RecipeSwitchValueField, StringComparison.OrdinalIgnoreCase))) RecipeSwitchValueField = string.Empty;
            RefreshRouteChoices();
        }
        private void EnsureCommunicationNodeDefaults(FlowNodeViewModel node)
        {
            if (node == null || node.NodeType != "CommunicationWriteNode") return;
            var visualOnlyKeys = new HashSet<string>(new[] { "SolutionPath", "SolutionPassword", "ProcedureName", "ToolBlockPath", "ProcedurePath", "ImagePath", "LastImagePath", "ImageSourceKey", "ImageInputName", "OkOutputName" }, StringComparer.OrdinalIgnoreCase);
            foreach (var parameter in node.Parameters.Where(x => visualOnlyKeys.Contains(x.Key)).ToList()) node.Parameters.Remove(parameter);
            var channel = node.Get("Channel", string.Empty);
            if (string.IsNullOrWhiteSpace(channel)) node.SetParameter("Channel", AvailableCommunicationChannels.FirstOrDefault() ?? Communications.Select(x => x.Name).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "PLC_01");
            var source = node.Get("SourceKey", string.Empty);
            if (string.IsNullOrWhiteSpace(source)) node.SetParameter("SourceKey", AvailableDataSources.FirstOrDefault() ?? string.Empty);
            var count = node.GetInt("WriteCount", 0);
            for (var index = 0; index < count; index++)
                if (string.IsNullOrWhiteSpace(node.Get("Write" + index + ".SourceKey", string.Empty))) node.SetParameter("Write" + index + ".SourceKey", node.Get("SourceKey", string.Empty));
        }
        public void RemoveSelectedCommunicationWrite()
        {
            if (SelectedCommunicationWrite == null) return;
            SelectedCommunicationWrite.PropertyChanged -= CommunicationWriteChanged;
            CommunicationWrites.Remove(SelectedCommunicationWrite);
            if (CommunicationWrites.Count == 0) CommunicationWrites.Add(CreateCommunicationWrite(true, "DB1.0", string.Empty, "Bool", false, string.Empty));
            SelectedCommunicationWrite = CommunicationWrites.FirstOrDefault(); SaveCommunicationWrites();
        }
        private CommunicationWriteItemViewModel CreateCommunicationWrite(bool enabled, string address, string sourceKey, string dataType, bool useConstant, string constantValue)
        {
            var item = new CommunicationWriteItemViewModel { Enabled = enabled, Address = address, SourceKey = ToDisplayDataSourceKey(sourceKey), DataType = dataType, UseConstant = useConstant, ConstantValue = constantValue };
            item.PropertyChanged += CommunicationWriteChanged; return item;
        }
        private string ToDisplayDataSourceKey(string sourceKey)
        {
            var normalized = NormalizeDataSourceKey(sourceKey);
            var dot = normalized.IndexOf('.');
            if (dot <= 0) return normalized;
            var prefix = normalized.Substring(0, dot);
            var node = FlowSteps.FirstOrDefault(x => string.Equals(x.NodeId, prefix, StringComparison.OrdinalIgnoreCase));
            return node == null ? normalized : node.NodeName + normalized.Substring(dot);
        }
        private void CommunicationWriteChanged(object sender, PropertyChangedEventArgs e) { SaveCommunicationWrites(); }
        private void LoadCommunicationWrites(FlowNodeViewModel node)
        {
            _loadingCommunicationWrites = true;
            try
            {
                foreach (var old in CommunicationWrites) old.PropertyChanged -= CommunicationWriteChanged;
                CommunicationWrites.Clear();
                var count = node.GetInt("WriteCount", 0);
                if (count > 0)
                {
                    for (var index = 0; index < count; index++)
                        CommunicationWrites.Add(CreateCommunicationWrite(node.GetBool("Write" + index + ".Enabled", true), node.Get("Write" + index + ".Address", "DB1.0"), node.Get("Write" + index + ".SourceKey", string.Empty), node.Get("Write" + index + ".DataType", "Bool"), node.GetBool("Write" + index + ".UseConstant", false), node.Get("Write" + index + ".ConstantValue", string.Empty)));
                }
                else
                {
                    CommunicationWrites.Add(CreateCommunicationWrite(true, node.Get("Address", "DB1.0"), node.Get("SourceKey", string.Empty), node.Get("DataType", "Bool"), false, string.Empty));
                }
                SelectedCommunicationWrite = CommunicationWrites.FirstOrDefault();
            }
            finally { _loadingCommunicationWrites = false; }
        }
        private void SaveCommunicationWrites()
        {
            if (_loadingCommunicationWrites || SelectedNode == null || SelectedNode.NodeType != "CommunicationWriteNode") return;
            foreach (var old in SelectedNode.Parameters.Where(x => IsCommunicationWriteParameter(x.Key)).ToList()) SelectedNode.Parameters.Remove(old);
            SelectedNode.SetParameter("WriteCount", CommunicationWrites.Count.ToString(CultureInfo.InvariantCulture));
            for (var index = 0; index < CommunicationWrites.Count; index++)
            {
                var item = CommunicationWrites[index]; var prefix = "Write" + index + ".";
                SelectedNode.SetParameter(prefix + "Enabled", item.Enabled.ToString());
                SelectedNode.SetParameter(prefix + "Address", item.Address ?? string.Empty);
                SelectedNode.SetParameter(prefix + "SourceKey", item.SourceKey ?? string.Empty);
                SelectedNode.SetParameter(prefix + "DataType", item.DataType ?? "Bool");
                SelectedNode.SetParameter(prefix + "UseConstant", item.UseConstant.ToString());
                SelectedNode.SetParameter(prefix + "ConstantValue", item.ConstantValue ?? string.Empty);
            }
            var first = CommunicationWrites.FirstOrDefault();
            if (first != null)
            {
                SelectedNode.SetParameter("Address", first.Address ?? string.Empty); SelectedNode.SetParameter("SourceKey", first.SourceKey ?? string.Empty); SelectedNode.SetParameter("DataType", first.DataType ?? "Bool");
            }
        }
        private static bool IsCommunicationWriteParameter(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            if (string.Equals(key, "WriteCount", StringComparison.OrdinalIgnoreCase)) return true;
            if (!key.StartsWith("Write", StringComparison.OrdinalIgnoreCase)) return false;
            var dot = key.IndexOf('.'); int index; return dot > 5 && int.TryParse(key.Substring(5, dot - 5), out index);
        }
        private static List<CommunicationWriteItemViewModel> ReadCommunicationWrites(FlowNodeViewModel node)
        {
            var items = new List<CommunicationWriteItemViewModel>(); var count = node.GetInt("WriteCount", 0);
            if (count <= 0)
            {
                items.Add(new CommunicationWriteItemViewModel { Enabled = true, Address = node.Get("Address", "DB1.0"), SourceKey = node.Get("SourceKey", string.Empty), DataType = node.Get("DataType", "Bool") });
                return items;
            }
            for (var index = 0; index < count; index++) items.Add(new CommunicationWriteItemViewModel { Enabled = node.GetBool("Write" + index + ".Enabled", true), Address = node.Get("Write" + index + ".Address", "DB1.0"), SourceKey = node.Get("Write" + index + ".SourceKey", string.Empty), DataType = node.Get("Write" + index + ".DataType", "Bool"), UseConstant = node.GetBool("Write" + index + ".UseConstant", false), ConstantValue = node.Get("Write" + index + ".ConstantValue", string.Empty) });
            return items;
        }

        private void SetSelectedParameterFor(string nodeType, string key, string value)
        {
            if (SelectedNode != null && string.Equals(SelectedNode.NodeType, nodeType, StringComparison.OrdinalIgnoreCase)) SelectedNode.SetParameter(key, value ?? string.Empty);
        }
        private void SetSelectedVisualParameter(string key, string value)
        {
            if (SelectedNode == null) return;
            if (SelectedNode.NodeType == "VisionMasterProcedureNode" || SelectedNode.NodeType == "VisionProToolBlockNode" || SelectedNode.NodeType == "HalconProcedureNode") SelectedNode.SetParameter(key, value ?? string.Empty);
        }
        private void Renumber() { for (var i = 0; i < FlowSteps.Count; i++) FlowSteps[i].Order = i + 1; RefreshRouteChoices(); }
        private void RefreshRouteChoices(bool discoverVisionOutputs = false)
        {
            if (AvailableImageSources == null || _refreshingRouteChoices) return;
            _refreshingRouteChoices = true;
            try
            {
                var nodes = FlowSteps.ToArray();
                var imageSources = new List<string> { "CameraImagePath", "ImagePath" };
                foreach (var node in nodes.Where(x => x.NodeType == "CameraGrabNode"))
                {
                    var outputKey = node.Get("OutputPathKey", "CameraImagePath");
                    imageSources.Add(outputKey);
                    imageSources.Add(node.NodeName + "." + outputKey);
                }
                ReplaceItems(AvailableImageSources, imageSources);
                var dataSources = new List<string>();
                var judgeSources = new List<string>();
                foreach (var node in nodes)
                {
                    IEnumerable<string> fixedOutputs = node.NodeType == "VisionMasterProcedureNode" ? new[] { "VisionMasterOK", "VisionMasterProcessTimeMs", "ProcedureName" }
                        : node.NodeType == "VisionProToolBlockNode" ? new[] { "VisionProOK", "VisionProRunStatus" }
                        : node.NodeType == "HalconProcedureNode" ? new[] { "HalconOK", "Procedure" }
                        : node.NodeType == "CameraGrabNode" ? new[] { "ImagePath", node.Get("OutputPathKey", "CameraImagePath"), "ExposureTime", "ExposureTimeUtc" }
                        : node.NodeType == "CSharpScriptNode" ? CSharpScriptEngine.ParseList(node.Get("OutputNames", string.Empty)).ToArray()
                        : IsYoloNodeType(node.NodeType) ? DiscoverVisionOutputs(node).Select(x => x.Name).ToArray()
                        : new string[0];
                    var outputs = new List<string>(fixedOutputs);
                    // Loading a VM Solution or a vendor tool file is an expensive SDK
                    // operation and some drivers can wait for hardware. It must never
                    // run as a side effect of renumbering nodes, rebuilding the tree,
                    // opening a project, or changing the UI language. Explicit refresh,
                    // platform debug and execution update this persistent cache instead.
                    var discovered = CSharpScriptEngine.ParseList(node.Get("DiscoveredOutputs", string.Empty)).ToList();
                    if (discoverVisionOutputs && IsVisionPlatformNode(node))
                    {
                        try
                        {
                            var definitions = DiscoverVisionOutputs(node);
                            discovered = definitions
                                .Select(x => x.Name)
                                .Where(x => !string.IsNullOrWhiteSpace(x))
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToList();
                            node.SetParameter("DiscoveredOutputs", string.Join(";", discovered));
                            node.SetParameter("DiscoveredImageOutputs", string.Join(";", definitions
                                .Where(x => string.Equals(x.DataType, "Image", StringComparison.OrdinalIgnoreCase))
                                .Select(x => x.Name)
                                .Where(x => !string.IsNullOrWhiteSpace(x))
                                .Distinct(StringComparer.OrdinalIgnoreCase)));
                        }
                        catch (Exception ex)
                        {
                            AddLog("WARN", node.NodeName + " 输出刷新失败，继续使用缓存：" + ex.Message);
                        }
                    }
                    outputs.AddRange(discovered);
                    foreach (var output in outputs.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray())
                    {
                        dataSources.Add(node.NodeName + "." + output);
                        judgeSources.Add(node.NodeName + "." + output);
                        judgeSources.Add(output);
                    }
                }
                ReplaceItems(AvailableDataSources, dataSources);
                ReplaceItems(AvailableJudgeDataSources, judgeSources);
                ReplaceItems(AvailableCommunicationChannels, Communications.ToArray().Select(x => x.Name));
                foreach (var triggerKey in new[] { "CommunicationTrigger.Raw", "CommunicationTrigger.ConnectionId" }.Concat(CommunicationTriggerFields.Where(x => !string.IsNullOrWhiteSpace(x.Name)).Select(x => "CommunicationTrigger." + x.Name.Trim())))
                {
                    if (!AvailableDataSources.Any(x => string.Equals(x, triggerKey, StringComparison.OrdinalIgnoreCase))) AvailableDataSources.Add(triggerKey);
                    if (!AvailableJudgeDataSources.Any(x => string.Equals(x, triggerKey, StringComparison.OrdinalIgnoreCase))) AvailableJudgeDataSources.Add(triggerKey);
                }
                RefreshRuntimeBindings();
            }
            finally { _refreshingRouteChoices = false; }
        }
        private IReadOnlyList<VisionOutputDefinition> DiscoverVisionOutputs(FlowNodeViewModel node)
        {
            if (node.NodeType == "VisionMasterProcedureNode")
                return _visionMaster.GetOutputs(new VisionMasterRunConfig { SolutionPath = ResolveActiveProgramPath(node.Get("SolutionPath", SolutionPath)), SolutionPassword = node.Get("SolutionPassword", string.Empty), ProcedureName = node.Get("ProcedureName", SelectedProcedure) });
            if (node.NodeType == "VisionProToolBlockNode")
                return _visionPro.GetOutputs(new VisionProRunConfig { ToolBlockPath = ResolveActiveProgramPath(node.Get("ToolBlockPath", VisionProToolBlockPath)) });
            if (node.NodeType == "HalconProcedureNode")
                return _halcon.GetOutputs(new HalconRunConfig { ProcedurePath = ResolveActiveProgramPath(node.Get("ProcedurePath", HalconProcedurePath)) });
            if (IsYoloNodeType(node.NodeType))
            {
                var common = new List<VisionOutputDefinition>
                {
                    new VisionOutputDefinition { Name = "DetectionCount", DataType = "Int32" },
                    new VisionOutputDefinition { Name = "NgDetectionCount", DataType = "Int32" },
                    new VisionOutputDefinition { Name = "IsOK", DataType = "Boolean" },
                    new VisionOutputDefinition { Name = "MaxScore", DataType = "Single" },
                    new VisionOutputDefinition { Name = "InferenceMs", DataType = "Double" },
                    new VisionOutputDefinition { Name = "DefectClasses", DataType = "String" },
                    new VisionOutputDefinition { Name = "Overlays", DataType = "List<VisionOverlay>" },
                    new VisionOutputDefinition { Name = "TaskType", DataType = "String" },
                    new VisionOutputDefinition { Name = "InputImagePath", DataType = "String" },
                    new VisionOutputDefinition { Name = "SequenceIndex", DataType = "Int32" },
                    new VisionOutputDefinition { Name = "SequenceTotal", DataType = "Int32" }
                };
                if (node.NodeType == "YoloDetectionNode") common.Insert(0, new VisionOutputDefinition { Name = "Detections", DataType = "List<DefectDetection>" });
                else if (node.NodeType == "YoloSegmentationNode") common.Insert(0, new VisionOutputDefinition { Name = "Segments", DataType = "List<SegmentationDetection>" });
                else if (node.NodeType == "YoloClassificationNode")
                {
                    common.Insert(0, new VisionOutputDefinition { Name = "Classifications", DataType = "List<ClassificationResult>" });
                    common.Insert(1, new VisionOutputDefinition { Name = "Top1ClassName", DataType = "String" });
                    common.Insert(2, new VisionOutputDefinition { Name = "Top1Score", DataType = "Single" });
                }
                else if (node.NodeType == "YoloPoseNode") common.Insert(0, new VisionOutputDefinition { Name = "Poses", DataType = "List<PoseDetection>" });
                else if (node.NodeType == "YoloObbNode") common.Insert(0, new VisionOutputDefinition { Name = "OrientedDetections", DataType = "List<OrientedDetection>" });
                return common;
            }
            return new List<VisionOutputDefinition>();
        }
        private static bool IsVisionPlatformNode(FlowNodeViewModel node)
        {
            return node != null && (node.NodeType == "VisionMasterProcedureNode" ||
                node.NodeType == "VisionProToolBlockNode" || node.NodeType == "HalconProcedureNode" || IsYoloNodeType(node.NodeType));
        }
        private void AddDataSourceChoice(FlowNodeViewModel node, string outputName)
        {
            if (AvailableDataSources == null || node == null || string.IsNullOrWhiteSpace(outputName)) return;
            if (IsVisionPlatformNode(node))
            {
                var cached = CSharpScriptEngine.ParseList(node.Get("DiscoveredOutputs", string.Empty)).ToList();
                if (!cached.Any(x => string.Equals(x, outputName, StringComparison.OrdinalIgnoreCase)))
                {
                    cached.Add(outputName);
                    node.SetParameter("DiscoveredOutputs", string.Join(";", cached));
                }
            }
            var key = node.NodeName + "." + outputName;
            if (!AvailableDataSources.Any(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase))) AvailableDataSources.Add(key);
            if (AvailableJudgeDataSources != null)
            {
                if (!AvailableJudgeDataSources.Any(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase))) AvailableJudgeDataSources.Add(key);
                if (!AvailableJudgeDataSources.Any(x => string.Equals(x, outputName, StringComparison.OrdinalIgnoreCase))) AvailableJudgeDataSources.Add(outputName);
            }
        }
        private static void ReplaceRuntimeImageBindings(ObservableCollection<RuntimeBindingOption> target, IEnumerable<RuntimeBindingOption> values)
        {
            var desired = values.Where(x => x != null && !string.IsNullOrWhiteSpace(x.Key))
                .GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x => x.First()).ToList();
            for (var index = 0; index < desired.Count; index++)
            {
                if (index < target.Count && string.Equals(target[index].Key, desired[index].Key, StringComparison.OrdinalIgnoreCase))
                {
                    target[index].Display = desired[index].Display;
                    continue;
                }
                var existing = -1;
                for (var oldIndex = index + 1; oldIndex < target.Count; oldIndex++)
                    if (string.Equals(target[oldIndex].Key, desired[index].Key, StringComparison.OrdinalIgnoreCase)) { existing = oldIndex; break; }
                if (existing >= 0)
                {
                    target[existing].Display = desired[index].Display;
                    target.Move(existing, index);
                }
                else target.Insert(index, desired[index]);
            }
            while (target.Count > desired.Count) target.RemoveAt(target.Count - 1);
        }

        private static void ReplaceItems(ObservableCollection<string> target, IEnumerable<string> values)
        {
            var desired = values.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            for (var index = 0; index < desired.Count; index++)
            {
                if (index < target.Count && string.Equals(target[index], desired[index], StringComparison.OrdinalIgnoreCase)) continue;
                var existing = -1;
                for (var oldIndex = index + 1; oldIndex < target.Count; oldIndex++)
                    if (string.Equals(target[oldIndex], desired[index], StringComparison.OrdinalIgnoreCase)) { existing = oldIndex; break; }
                if (existing >= 0) target.Move(existing, index);
                else target.Insert(index, desired[index]);
            }
            while (target.Count > desired.Count) target.RemoveAt(target.Count - 1);
        }

        private static void EnsureNodeEditorDefaults(FlowNodeViewModel node)
        {
            if (node == null) return;
            var definition = NodeCatalog.All.FirstOrDefault(x => string.Equals(x.NodeType, node.NodeType, StringComparison.OrdinalIgnoreCase));
            if (definition == null) return;
            foreach (var item in definition.DefaultParameters)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Key) ||
                    node.Parameters.Any(x => string.Equals(x.Key, item.Key, StringComparison.OrdinalIgnoreCase))) continue;
                node.SetParameter(item.Key, item.Value ?? string.Empty);
            }
        }

        private void PublishRuntimeNodeImage(FlowNodeViewModel node, string outputName, object value, NodeRunResult result)
        {
            if (node == null || string.IsNullOrWhiteSpace(outputName)) return;
            if (!IsRuntimeImageCandidate(value)) return;
            var flow = GetActiveStationFlow();
            if (flow == null) return;
            var key = RuntimeNodeImageBindingKey(flow, node.NodeId, outputName);
            var cached = CSharpScriptEngine.ParseList(node.Get("DiscoveredImageOutputs", string.Empty)).ToList();
            if (!cached.Any(x => string.Equals(x, outputName, StringComparison.OrdinalIgnoreCase)))
            {
                cached.Add(outputName);
                node.SetParameter("DiscoveredImageOutputs", string.Join(";", cached));
            }
            ImageViewDocumentViewModel document;
            lock (_runtimeDataSync)
            {
                if (!_runtimeNodeImages.TryGetValue(key, out document))
                {
                    document = new ImageViewDocumentViewModel { Key = key, Title = RuntimeNodeImageDisplay(flow, node.NodeName, outputName) };
                    _runtimeNodeImages[key] = document;
                }
                _runtimeNodeImageValues[key] = value;
                document.ResultState = result == null ? ResultState : result.Status.ToString().ToUpperInvariant();
                document.ResultMessage = result == null ? ResultMessage : result.Message;
                document.CycleTime = result == null ? CycleTime : result.CostMs.ToString("0.0 ms", CultureInfo.InvariantCulture);
            }
            // Creating a WPF bitmap for a 20 MP camera frame is expensive. Keep a cheap
            // document/value pair for late binding, and materialize pixels only on demand.
            if (!IsRuntimeImageBindingInUse(key)) return;
            var image = ToRuntimeBitmapSource(value);
            if (image == null) return;
            lock (_runtimeDataSync) document.Source = image;
        }

        private bool IsRuntimeImageBindingInUse(string key)
        {
            return RuntimeUi != null && RuntimeUi.Pages != null && RuntimeUi.Pages
                .Where(x => x != null && x.Controls != null)
                .SelectMany(x => x.Controls)
                .Any(x => x != null && string.Equals(x.Type, RuntimeControlTypes.Image, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(x.BindingKey, key, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsRuntimeImageCandidate(object value)
        {
            if (value is BitmapSource || value is CameraFrameData) return true;
            var path = value as string;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            var extension = Path.GetExtension(path);
            return new[] { ".bmp", ".png", ".jpg", ".jpeg", ".tif", ".tiff" }.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }

        private static BitmapSource ToRuntimeBitmapSource(object value)
        {
            var bitmapSource = value as BitmapSource;
            if (bitmapSource != null) return bitmapSource;
            var frame = value as CameraFrameData;
            if (frame != null && frame.Width > 0 && frame.Height > 0 && frame.Stride > 0 && frame.BgrPixels != null && frame.BgrPixels.Length >= frame.Stride * frame.Height)
            {
                var bitmap = BitmapSource.Create(frame.Width, frame.Height, 96, 96, PixelFormats.Bgr24, null, frame.BgrPixels, frame.Stride);
                bitmap.Freeze();
                return bitmap;
            }
            var path = value as string;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            var extension = Path.GetExtension(path);
            if (!new[] { ".bmp", ".png", ".jpg", ".jpeg", ".tif", ".tiff" }.Contains(extension, StringComparer.OrdinalIgnoreCase)) return null;
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(Path.GetFullPath(path), UriKind.Absolute);
                image.EndInit();
                image.Freeze();
                return image;
            }
            catch { return null; }
        }

        private static string RuntimeNodeImageBindingKey(StationRecipeFlowDefinition flow, string nodeId, string outputName)
        {
            return "$Image.Node|" + Uri.EscapeDataString(flow == null ? string.Empty : flow.StationName ?? string.Empty) + "|" +
                Uri.EscapeDataString(flow == null ? string.Empty : flow.RecipeName ?? string.Empty) + "|" +
                Uri.EscapeDataString(flow == null ? string.Empty : MakeSafeFlowId(flow.FlowId)) + "|" +
                Uri.EscapeDataString(nodeId ?? string.Empty) + "|" + Uri.EscapeDataString(outputName ?? string.Empty);
        }

        private static string RuntimeNodeImageDisplay(StationRecipeFlowDefinition flow, string nodeName, string outputName)
        {
            return string.Format("{0} / {1} / {2}  ·  {3} / {4}", flow == null ? string.Empty : flow.StationName,
                flow == null ? string.Empty : flow.RecipeName, flow == null || string.IsNullOrWhiteSpace(flow.FlowName) ? "MainFlow" : flow.FlowName,
                string.IsNullOrWhiteSpace(nodeName) ? "节点" : nodeName, outputName);
        }

        private IEnumerable<Tuple<FlowNodeConfig, string>> GetRuntimeImageOutputs(StationRecipeFlowDefinition flow)
        {
            if (flow == null) yield break;
            IEnumerable<FlowNodeConfig> nodes;
            var active = GetActiveStationFlow();
            if (active != null && string.Equals(active.FlowId, flow.FlowId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(active.StationName, flow.StationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(active.RecipeName, flow.RecipeName, StringComparison.OrdinalIgnoreCase))
                nodes = FlowSteps.Select(x => x.ToConfig()).ToArray();
            else nodes = flow.Flow == null || flow.Flow.Nodes == null
                ? (IEnumerable<FlowNodeConfig>)new FlowNodeConfig[0]
                : flow.Flow.Nodes;

            foreach (var node in nodes.Where(x => x != null))
            {
                var outputs = CSharpScriptEngine.ParseList(GetNodeParameter(node, "DiscoveredImageOutputs", string.Empty)).ToList();
                if (string.Equals(node.NodeType, "CameraGrabNode", StringComparison.OrdinalIgnoreCase))
                    outputs.Add(GetNodeParameter(node, "OutputImageKey", "CameraImage"));
                else if (IsYoloNodeType(node.NodeType)) outputs.Add("InputImagePath");
                else if (string.Equals(node.NodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase) && outputs.Count == 0)
                {
                    try
                    {
                        var procedurePath = ResolveActiveProgramPath(GetNodeParameter(node, "ProcedurePath", string.Empty));
                        outputs.AddRange(_halcon.GetOutputs(new HalconRunConfig { ProcedurePath = procedurePath })
                            .Where(x => string.Equals(x.DataType, "Image", StringComparison.OrdinalIgnoreCase)).Select(x => x.Name));
                    }
                    catch { }
                }
                foreach (var output in outputs.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
                    yield return Tuple.Create(node, output);
            }
        }

        private static string GetNodeParameter(FlowNodeConfig node, string key, string fallback)
        {
            var parameter = node == null || node.Parameters == null ? null : node.Parameters.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
            return parameter == null || string.IsNullOrWhiteSpace(parameter.Value) ? fallback : parameter.Value;
        }

        private void ResetRuntimeSession(RuntimeUiDefinition definition)
        {
            lock (_runtimeDataSync)
            {
                _runtimeSnapshot = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                _runtimeOperatorValues.Clear();
                _runtimeNodeImages.Clear();
                _runtimeNodeImageValues.Clear();
            }
            RuntimeCycleId = 0;
            RuntimeTotalCount = 0;
            RuntimeOkCount = 0;
            RuntimeNgCount = 0;
            RuntimeErrorCount = 0;
            SetRuntimeUi(definition ?? RuntimeUiDefaults.CreateDefault());
            RefreshRuntimeBindings();
            RaiseRuntimeDataChanged();
        }

        private static string NormalizeOperatorKey(string key)
        {
            var value = (key ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            if (value.StartsWith("$Operator.", StringComparison.OrdinalIgnoreCase)) return "$Operator." + value.Substring(10).Trim();
            if (value.StartsWith("Operator.", StringComparison.OrdinalIgnoreCase)) return "$Operator." + value.Substring(9).Trim();
            return "$Operator." + value.TrimStart('$').Trim();
        }

        private void InjectRuntimeOperatorValues(VisionContext context)
        {
            if (context == null) return;
            lock (_runtimeDataSync)
            {
                foreach (var pair in _runtimeOperatorValues)
                {
                    context.Set(pair.Key, pair.Value);
                    if (pair.Key.StartsWith("$Operator.", StringComparison.OrdinalIgnoreCase)) context.Set(pair.Key.Substring(1), pair.Value);
                }
            }
        }

        private void CommitRuntimeSnapshot(VisionContext context, bool countStatistics, bool hasNg, bool hasError, string executionImageKey)
        {
            if (countStatistics)
            {
                RuntimeTotalCount++;
                if (hasError) RuntimeErrorCount++;
                else if (hasNg) RuntimeNgCount++;
                else RuntimeOkCount++;
                OnPropertyChanged("RuntimeYieldRate");
            }
            RuntimeCycleId++;

            var snapshot = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            if (context != null)
                foreach (var pair in context.Data) snapshot[pair.Key] = pair.Value;
            lock (_runtimeDataSync)
                foreach (var pair in _runtimeOperatorValues) snapshot[pair.Key] = pair.Value;

            snapshot["$System.ProjectName"] = ProjectName;
            snapshot["$System.RecipeName"] = RecipeName;
            snapshot["$System.StationName"] = StationName;
            snapshot["$System.FlowName"] = FlowName;
            snapshot["$System.RunState"] = RunState;
            snapshot["$System.ResultState"] = ResultState;
            snapshot["$System.ResultMessage"] = ResultMessage;
            snapshot["$System.CycleTime"] = CycleTime;
            snapshot["$System.TotalCount"] = RuntimeTotalCount;
            snapshot["$System.OkCount"] = RuntimeOkCount;
            snapshot["$System.NgCount"] = RuntimeNgCount;
            snapshot["$System.ErrorCount"] = RuntimeErrorCount;
            snapshot["$System.YieldRate"] = RuntimeYieldRate;
            snapshot["$System.CurrentTime"] = CurrentTimeText;
            snapshot["$System.RuntimeCycleId"] = RuntimeCycleId;
            snapshot["$Logs"] = Logs == null ? new LogEntryViewModel[0] : Logs.ToArray();

            var imageSnapshots = new List<ImageViewDocumentViewModel>();
            if (ImageDocuments != null)
            {
                foreach (var document in ImageDocuments.ToArray())
                {
                    var image = CreateRuntimeImageSnapshot(document);
                    imageSnapshots.Add(image);
                    if (!string.IsNullOrWhiteSpace(image.Key)) snapshot["$Image." + image.Key] = image;
                }
            }
            lock (_runtimeDataSync)
            {
                foreach (var pair in _runtimeNodeImages)
                    snapshot[pair.Key] = CreateRuntimeImageSnapshot(pair.Value);
            }
            snapshot["$Images"] = imageSnapshots;
            var active = imageSnapshots.FirstOrDefault(x => string.Equals(x.Key, executionImageKey, StringComparison.OrdinalIgnoreCase))
                ?? imageSnapshots.FirstOrDefault(x => SelectedImageDocument != null && string.Equals(x.Key, SelectedImageDocument.Key, StringComparison.OrdinalIgnoreCase))
                ?? imageSnapshots.FirstOrDefault();
            if (active != null) snapshot["$Image.Active"] = active;

            lock (_runtimeDataSync) _runtimeSnapshot = snapshot;
            RefreshRuntimeBindings();
            RaiseRuntimeDataChanged();
        }

        private static ImageViewDocumentViewModel CreateRuntimeImageSnapshot(ImageViewDocumentViewModel source)
        {
            if (source == null) return new ImageViewDocumentViewModel();
            return new ImageViewDocumentViewModel
            {
                Key = source.Key,
                Title = source.Title,
                Source = source.Source,
                ResultState = source.ResultState,
                ResultMessage = source.ResultMessage,
                CycleTime = source.CycleTime,
                Detections = (source.Detections ?? new List<DefectDetection>()).ToList(),
                Overlays = (source.Overlays ?? new List<VisionOverlay>()).ToList()
            };
        }

        private void RefreshRuntimeBindings()
        {
            if (AvailableRuntimeBindings == null || AvailableRuntimeImageBindings == null) return;
            var bindings = new List<string>
            {
                "$System.ProjectName", "$System.RecipeName", "$System.StationName", "$System.FlowName",
                "$System.RunState", "$System.ResultState", "$System.ResultMessage", "$System.CycleTime",
                "$System.TotalCount", "$System.OkCount", "$System.NgCount", "$System.ErrorCount", "$System.YieldRate",
                "$System.CurrentTime", "$System.RuntimeCycleId", "$Logs", "$Images", "$Image.Active"
            };
            if (AvailableDataSources != null) bindings.AddRange(AvailableDataSources);
            if (AvailableJudgeDataSources != null) bindings.AddRange(AvailableJudgeDataSources);
            if (FlowSteps != null)
            {
                foreach (var node in FlowSteps)
                {
                    bindings.Add(node.NodeName + ".Status");
                    bindings.Add(node.NodeName + ".Message");
                    bindings.Add(node.NodeName + ".CostMs");
                    bindings.Add(node.NodeId + ".Status");
                    bindings.Add(node.NodeId + ".Message");
                    bindings.Add(node.NodeId + ".CostMs");
                    var prefix = node.NodeName + ".";
                    foreach (var existing in bindings.Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray())
                        bindings.Add(node.NodeId + existing.Substring(node.NodeName.Length));
                    if (string.Equals(node.NodeType, "SetValueNode", StringComparison.OrdinalIgnoreCase))
                    {
                        var output = node.Get("Key", "Value");
                        bindings.Add(output);
                        bindings.Add(node.NodeName + "." + output);
                        bindings.Add(node.NodeId + "." + output);
                    }
                }
            }
            var imageBindings = new List<RuntimeBindingOption>
            {
                new RuntimeBindingOption("$Image.Active", "当前运行流程图像")
            };
            if (ImageDocuments != null)
            {
                imageBindings.AddRange(ImageDocuments
                    .Where(x => !string.IsNullOrWhiteSpace(x.Key))
                    .Select(x => new RuntimeBindingOption("$Image." + x.Key, x.Title + "  ·  流程图像")));
            }
            if (StationFlows != null)
            {
                foreach (var flow in StationFlows
                    .Where(x => x != null)
                    .OrderBy(x => x.StationName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.RecipeName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.FlowName, StringComparer.OrdinalIgnoreCase))
                {
                    foreach (var output in GetRuntimeImageOutputs(flow))
                    {
                        var key = RuntimeNodeImageBindingKey(flow, output.Item1.NodeId, output.Item2);
                        imageBindings.Add(new RuntimeBindingOption(key, RuntimeNodeImageDisplay(flow, output.Item1.NodeName, output.Item2)));
                    }
                }
            }
            lock (_runtimeDataSync)
            {
                imageBindings.AddRange(_runtimeNodeImages
                    .Where(x => x.Value != null)
                    .Select(x => new RuntimeBindingOption(x.Key, x.Value.Title)));
            }
            bindings.AddRange(imageBindings.Select(x => x.Key));
            ReplaceRuntimeImageBindings(AvailableRuntimeImageBindings, imageBindings);
            lock (_runtimeDataSync) bindings.AddRange(_runtimeOperatorValues.Keys);
            ReplaceItems(AvailableRuntimeBindings, bindings);
        }

        private void RaiseRuntimeDataChanged()
        {
            var handler = RuntimeDataChanged;
            if (handler == null) return;
            foreach (EventHandler subscriber in handler.GetInvocationList())
            {
                try { subscriber(this, EventArgs.Empty); }
                catch { }
            }
        }
        private void AddLog(string level, string message)
        {
            var timestamp = DateTime.Now;
            Logs.Insert(0, new LogEntryViewModel { Time = timestamp.ToString("HH:mm:ss.fff"), Level = level, Message = message });
            while (Logs.Count > 300) Logs.RemoveAt(Logs.Count - 1);
            RuntimeLogStore.Append(timestamp, level, message);
        }
        private void OnLanguageChanged(object sender, EventArgs e)
        {
            foreach (var node in FlowSteps) node.RefreshLocalization();
            foreach (var entry in Logs) entry.RefreshLocalization();
            foreach (var document in ImageDocuments) document.RefreshLocalization();
            RefreshProjectTree(false);
            OnPropertyChanged("ProjectStatusText");
            OnPropertyChanged("CurrentFlowStatusText");
            OnPropertyChanged("ImageDocumentCountText");
            OnPropertyChanged("PlatformMessageDisplay");
            OnPropertyChanged("RunStateDisplay");
            OnPropertyChanged("ResultMessageDisplay");
            OnPropertyChanged("TriggerAddressLabel");
            OnPropertyChanged("TriggerDataTypeLabel");
            OnPropertyChanged("TriggerExpectedValueLabel");
            OnPropertyChanged("TriggerHelpText");
            OnPropertyChanged("ProjectModeTriggerStatusDisplay");
        }
        private void PublishFlowImage(string path, ImageViewDocumentViewModel imageDocument)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) || imageDocument == null) return;
            LoadPreview(path, imageDocument);
        }

        private void LoadPreview(string path)
        {
            LoadPreview(path, GetActiveFlowImageDocument() ?? SelectedImageDocument);
        }

        private void LoadPreview(string path, ImageViewDocumentViewModel imageDocument)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) || imageDocument == null) return;
            try
            {
                var image = new BitmapImage();
                using (var stream = File.OpenRead(path))
                {
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                }
                SetImageDocumentSource(imageDocument, image);
            }
            catch (Exception ex) { AddLog("WARN", "图像预览失败：" + ex.Message); }
        }

        public void ShowYoloImagePreview(string path)
        {
            SelectActiveFlowImageDocument();
            var imageDocument = GetActiveFlowImageDocument();
            LoadPreview(path, imageDocument);
            if (imageDocument != null)
            {
                imageDocument.Detections = new List<DefectDetection>();
                imageDocument.Overlays = new List<VisionOverlay>();
            }
        }
        public void ResetYoloFolderSequence(FlowNodeViewModel node)
        {
            if (node == null || !IsYoloNodeType(node.NodeType)) return;
            ImageFolderSequenceReader sequence;
            if (_yoloFolderSequences.TryGetValue(node.NodeId, out sequence)) sequence.Reset();
            AddLog("INFO", "YOLO 文件夹图像序列已重置，下次从第一张开始。");
        }
        public void ResetVisualFolderSequence(FlowNodeViewModel node)
        {
            if (!IsClassicVisualNode(node)) return;
            ImageFolderSequenceReader sequence;
            if (_visualFolderSequences.TryGetValue(node.NodeId, out sequence)) sequence.Reset();
            AddLog("INFO", "视觉平台文件夹图像序列已重置，下次从第一张开始。");
        }

        private static bool IsClassicVisualNode(FlowNodeViewModel node)
        {
            if (node == null) return false;
            return string.Equals(node.NodeType, "VisionMasterProcedureNode", StringComparison.OrdinalIgnoreCase)
                || string.Equals(node.NodeType, "VisionProToolBlockNode", StringComparison.OrdinalIgnoreCase)
                || string.Equals(node.NodeType, "HalconProcedureNode", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsYoloNodeType(string nodeType)
        {
            return !string.IsNullOrWhiteSpace(nodeType) && nodeType.StartsWith("Yolo", StringComparison.OrdinalIgnoreCase) && nodeType.EndsWith("Node", StringComparison.OrdinalIgnoreCase);
        }

        private static string TaskForNodeType(string nodeType)
        {
            if (string.Equals(nodeType, "YoloSegmentationNode", StringComparison.OrdinalIgnoreCase)) return YoloTaskTypes.Segmentation;
            if (string.Equals(nodeType, "YoloClassificationNode", StringComparison.OrdinalIgnoreCase)) return YoloTaskTypes.Classification;
            if (string.Equals(nodeType, "YoloPoseNode", StringComparison.OrdinalIgnoreCase)) return YoloTaskTypes.Pose;
            if (string.Equals(nodeType, "YoloObbNode", StringComparison.OrdinalIgnoreCase)) return YoloTaskTypes.OrientedBoundingBox;
            return YoloTaskTypes.Detection;
        }

        private void RaiseCommands()
        {
            LoadSolutionCommand.RaiseCanExecuteChanged(); RunCommand.RaiseCanExecuteChanged(); CloseSolutionCommand.RaiseCanExecuteChanged();
            AddNodeCommand.RaiseCanExecuteChanged(); DeleteNodeCommand.RaiseCanExecuteChanged(); UndoDeleteNodeCommand.RaiseCanExecuteChanged(); CopyNodeCommand.RaiseCanExecuteChanged(); PasteNodeCommand.RaiseCanExecuteChanged();
            MoveUpCommand.RaiseCanExecuteChanged(); MoveDownCommand.RaiseCanExecuteChanged(); ToggleNodeCommand.RaiseCanExecuteChanged();
            RunAllCommand.RaiseCanExecuteChanged(); RunProductionOnceCommand.RaiseCanExecuteChanged(); RunContinuousCommand.RaiseCanExecuteChanged(); RunCommunicationTriggerCommand.RaiseCanExecuteChanged(); RunSelectedCommand.RaiseCanExecuteChanged(); RunFromSelectedCommand.RaiseCanExecuteChanged(); StopCommand.RaiseCanExecuteChanged();
        }

        private sealed class DeletedNodeRecord
        {
            public string StationName { get; set; }
            public string RecipeName { get; set; }
            public string FlowId { get; set; }
            public int Index { get; set; }
            public FlowNodeConfig Node { get; set; }
        }
        private sealed class StationClipboardSnapshot
        {
            public StationDefinition Station { get; set; }
            public List<CameraDefinition> Cameras { get; set; } = new List<CameraDefinition>();
            public List<LightControllerDefinition> LightControllers { get; set; } = new List<LightControllerDefinition>();
            public List<StationRecipeFlowDefinition> Flows { get; set; } = new List<StationRecipeFlowDefinition>();
        }
    }

    public sealed class FlowNodeViewModel : ObservableObject
    {
        private int _order; private string _nodeName; private string _nodeType; private string _category; private string _platform;
        private bool _enabled; private int _timeoutMs; private string _onError; private string _status = "Idle"; private string _message = string.Empty; private string _cost = "--";
        public FlowNodeViewModel(FlowNodeConfig config)
        {
            NodeId = config.NodeId; _nodeName = config.NodeName; _nodeType = config.NodeType; _category = config.Category; _platform = config.Platform;
            _enabled = config.Enabled; _timeoutMs = config.TimeoutMs; _onError = config.OnError;
            Parameters = new ObservableCollection<NodeParameterViewModel>((config.Parameters ?? new List<NodeParameter>()).ToArray().Select(p => new NodeParameterViewModel(config.NodeType, p.Key, p.Value)));
            Parameters.CollectionChanged += Parameters_CollectionChanged;
        }
        public string NodeId { get; private set; }
        public int Order { get { return _order; } set { Set(ref _order, value); } }
        public string NodeName { get { return _nodeName; } set { if (Set(ref _nodeName, value)) OnPropertyChanged("DisplayNodeName"); } }
        public string DisplayNodeName { get { return LocalizationService.TDynamic(NodeName); } set { NodeName = LocalizationService.ToCanonical(value); } }
        public string NodeType
        {
            get { return _nodeType; }
            set
            {
                if (!Set(ref _nodeType, value)) return;
                OnPropertyChanged("DisplayNodeType");
                foreach (var parameter in Parameters) parameter.SetNodeType(value);
                Platform = value == "VisionMasterProcedureNode" ? "VisionMaster" : value == "VisionProToolBlockNode" ? "VisionPro" : value == "HalconProcedureNode" ? "HALCON" : MainViewModel.IsYoloNodeType(value) ? "DeepLearning" : value == "CameraGrabNode" ? "Camera" : value == "CommunicationWriteNode" ? "Communication" : value == "CSharpScriptNode" ? "CSharp" : "Common";
            }
        }
        public string DisplayNodeType
        {
            get
            {
                var definition = NodeCatalog.All.FirstOrDefault(x => string.Equals(x.NodeType, NodeType, StringComparison.OrdinalIgnoreCase));
                return definition == null ? (NodeType ?? string.Empty) : definition.LocalizedDisplayName;
            }
        }
        public string Category { get { return _category; } set { if (Set(ref _category, value)) OnPropertyChanged("DisplayCategory"); } }
        public string DisplayCategory { get { return LocalizationService.TDynamic(Category); } set { Category = LocalizationService.ToCanonical(value); } }
        public string Platform { get { return _platform; } set { Set(ref _platform, value); } }
        public bool Enabled { get { return _enabled; } set { if (Set(ref _enabled, value)) OnPropertyChanged("DisplayStatus"); } }
        public int TimeoutMs { get { return _timeoutMs; } set { Set(ref _timeoutMs, value); } }
        public string OnError { get { return _onError; } set { Set(ref _onError, value); } }
        public string Status { get { return _status; } set { if (Set(ref _status, value)) OnPropertyChanged("DisplayStatus"); } }
        public string DisplayStatus { get { return LocalizationService.TDynamic(GetCanonicalStatusText(Status, Enabled)); } }
        public string Message { get { return _message; } set { if (Set(ref _message, value)) OnPropertyChanged("DisplayMessage"); } }
        public string DisplayMessage { get { return LocalizationService.TDynamic(Message); } }
        public string Cost { get { return _cost; } set { Set(ref _cost, value); } }
        public ObservableCollection<NodeParameterViewModel> Parameters { get; private set; }
        public string CameraName { get { return Get("CameraName", string.Empty); } set { SetParameter("CameraName", value ?? string.Empty); } }
        public string LimitJudgeInputKey { get { return Get("InputKey", string.Empty); } set { SetParameter("InputKey", value ?? string.Empty); } }
        public string LimitJudgeMin { get { return Get("Min", "0"); } set { SetParameter("Min", value ?? string.Empty); } }
        public string LimitJudgeMax { get { return Get("Max", "1"); } set { SetParameter("Max", value ?? string.Empty); } }
        public string YoloModelPath { get { return Get("ModelPath", string.Empty); } set { SetParameter("ModelPath", value ?? string.Empty); } }
        public string YoloImagePath { get { return Get("ImagePath", string.Empty); } set { SetParameter("ImagePath", value ?? string.Empty); } }
        public string YoloImageInputMode { get { return Get("ImageInputMode", "SingleFile"); } set { SetParameter("ImageInputMode", value ?? "SingleFile"); } }
        public string YoloImageFolder { get { return Get("ImageFolder", string.Empty); } set { SetParameter("ImageFolder", value ?? string.Empty); } }
        public bool YoloIncludeSubfolders { get { return GetBool("IncludeSubfolders", false); } set { SetParameter("IncludeSubfolders", value.ToString()); } }
        public bool YoloLoopFolder { get { return GetBool("LoopFolder", true); } set { SetParameter("LoopFolder", value.ToString()); } }
        public string YoloFolderSort { get { return Get("FolderSort", "NameAscending"); } set { SetParameter("FolderSort", value ?? "NameAscending"); } }
        public string YoloImageSourceKey { get { return Get("ImageSourceKey", "CameraImage"); } set { SetParameter("ImageSourceKey", value ?? string.Empty); } }
        public string YoloConfidenceThreshold { get { return Get("ConfidenceThreshold", "0.25"); } set { SetParameter("ConfidenceThreshold", value ?? string.Empty); } }
        public string YoloIoUThreshold { get { return Get("IoUThreshold", "0.45"); } set { SetParameter("IoUThreshold", value ?? string.Empty); } }
        public string YoloInputWidth { get { return Get("InputWidth", "0"); } set { SetParameter("InputWidth", value ?? string.Empty); } }
        public string YoloInputHeight { get { return Get("InputHeight", "0"); } set { SetParameter("InputHeight", value ?? string.Empty); } }
        public string YoloMaxDetections { get { return Get("MaxDetections", "300"); } set { SetParameter("MaxDetections", value ?? string.Empty); } }
        public string YoloClassFilter { get { return Get("ClassFilter", string.Empty); } set { SetParameter("ClassFilter", value ?? string.Empty); } }
        public string YoloMinBoxWidth { get { return Get("MinBoxWidth", "0"); } set { SetParameter("MinBoxWidth", value ?? string.Empty); } }
        public string YoloMinBoxHeight { get { return Get("MinBoxHeight", "0"); } set { SetParameter("MinBoxHeight", value ?? string.Empty); } }
        public string YoloMinBoxArea { get { return Get("MinBoxArea", "0"); } set { SetParameter("MinBoxArea", value ?? string.Empty); } }
        public string YoloMaxBoxArea { get { return Get("MaxBoxArea", "0"); } set { SetParameter("MaxBoxArea", value ?? string.Empty); } }
        public bool YoloAgnosticNms { get { return GetBool("AgnosticNms", false); } set { SetParameter("AgnosticNms", value.ToString()); } }
        public bool YoloNgWhenDetected { get { return GetBool("NgWhenDetected", true); } set { SetParameter("NgWhenDetected", value.ToString()); } }
        public string YoloNgMinimumCount { get { return Get("NgMinimumCount", "1"); } set { SetParameter("NgMinimumCount", value ?? string.Empty); } }
        public string YoloNgClassFilter { get { return Get("NgClassFilter", string.Empty); } set { SetParameter("NgClassFilter", value ?? string.Empty); } }
        public string YoloKeypointThreshold { get { return Get("KeypointThreshold", "0.25"); } set { SetParameter("KeypointThreshold", value ?? string.Empty); } }
        public string YoloClassificationTopK { get { return Get("ClassificationTopK", "5"); } set { SetParameter("ClassificationTopK", value ?? string.Empty); } }
        public string YoloOkClassFilter { get { return Get("OkClassFilter", "OK"); } set { SetParameter("OkClassFilter", value ?? string.Empty); } }
        public string YoloMinimumClassificationScore { get { return Get("MinimumClassificationScore", "0"); } set { SetParameter("MinimumClassificationScore", value ?? string.Empty); } }
        public string YoloExecutionProvider { get { return Get("ExecutionProvider", "CPU"); } set { SetParameter("ExecutionProvider", value ?? "CPU"); } }
        public string Get(string key, string fallback) { var p = Parameters.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)); return p == null ? fallback : p.Value; }
        public int GetInt(string key, int fallback) { int v; return int.TryParse(Get(key, fallback.ToString()), out v) ? v : fallback; }
        public double GetDouble(string key, double fallback) { double v; return double.TryParse(Get(key, fallback.ToString(CultureInfo.InvariantCulture)), NumberStyles.Any, CultureInfo.InvariantCulture, out v) ? v : fallback; }
        public bool GetBool(string key, bool fallback) { bool value; return bool.TryParse(Get(key, fallback.ToString()), out value) ? value : fallback; }
        public void SetParameter(string key, string value)
        {
            var p = Parameters.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
            if (p == null) Parameters.Add(new NodeParameterViewModel(NodeType, key, value));
            else p.Value = value;
            if (string.Equals(key, "CameraName", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("CameraName");
            else if (string.Equals(key, "InputKey", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("LimitJudgeInputKey");
            else if (string.Equals(key, "Min", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("LimitJudgeMin");
            else if (string.Equals(key, "Max", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("LimitJudgeMax");
            else if (string.Equals(key, "ModelPath", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloModelPath");
            else if (string.Equals(key, "ImagePath", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloImagePath");
            else if (string.Equals(key, "ImageInputMode", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloImageInputMode");
            else if (string.Equals(key, "ImageFolder", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloImageFolder");
            else if (string.Equals(key, "IncludeSubfolders", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloIncludeSubfolders");
            else if (string.Equals(key, "LoopFolder", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloLoopFolder");
            else if (string.Equals(key, "FolderSort", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloFolderSort");
            else if (string.Equals(key, "ImageSourceKey", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloImageSourceKey");
            else if (string.Equals(key, "ConfidenceThreshold", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloConfidenceThreshold");
            else if (string.Equals(key, "IoUThreshold", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloIoUThreshold");
            else if (string.Equals(key, "InputWidth", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloInputWidth");
            else if (string.Equals(key, "InputHeight", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloInputHeight");
            else if (string.Equals(key, "MaxDetections", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloMaxDetections");
            else if (string.Equals(key, "ClassFilter", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloClassFilter");
            else if (string.Equals(key, "MinBoxWidth", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloMinBoxWidth");
            else if (string.Equals(key, "MinBoxHeight", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloMinBoxHeight");
            else if (string.Equals(key, "MinBoxArea", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloMinBoxArea");
            else if (string.Equals(key, "MaxBoxArea", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloMaxBoxArea");
            else if (string.Equals(key, "AgnosticNms", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloAgnosticNms");
            else if (string.Equals(key, "NgWhenDetected", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloNgWhenDetected");
            else if (string.Equals(key, "NgMinimumCount", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloNgMinimumCount");
            else if (string.Equals(key, "NgClassFilter", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloNgClassFilter");
            else if (string.Equals(key, "KeypointThreshold", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloKeypointThreshold");
            else if (string.Equals(key, "ClassificationTopK", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloClassificationTopK");
            else if (string.Equals(key, "OkClassFilter", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloOkClassFilter");
            else if (string.Equals(key, "MinimumClassificationScore", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloMinimumClassificationScore");
            else if (string.Equals(key, "ExecutionProvider", StringComparison.OrdinalIgnoreCase)) OnPropertyChanged("YoloExecutionProvider");
        }
        public void ApplyResult(NodeRunResult r) { Status = r.Status.ToString(); Message = r.Message; Cost = r.CostMs > 0 ? r.CostMs.ToString("0.0 ms") : "--"; }
        private static string GetCanonicalStatusText(string status, bool enabled)
        {
            if (string.Equals(status, "Running", StringComparison.OrdinalIgnoreCase)) return "运行中";
            if (string.Equals(status, "Ok", StringComparison.OrdinalIgnoreCase)) return "成功";
            if (string.Equals(status, "Ng", StringComparison.OrdinalIgnoreCase)) return "检测不合格";
            if (string.Equals(status, "Error", StringComparison.OrdinalIgnoreCase)) return "失败";
            if (string.Equals(status, "Timeout", StringComparison.OrdinalIgnoreCase)) return "超时";
            if (string.Equals(status, "Skipped", StringComparison.OrdinalIgnoreCase)) return enabled ? "已跳过" : "已禁用";
            return "未运行";
        }
        public void RefreshLocalization()
        {
            OnPropertyChanged("DisplayNodeName"); OnPropertyChanged("DisplayNodeType"); OnPropertyChanged("DisplayCategory");
            OnPropertyChanged("DisplayStatus"); OnPropertyChanged("DisplayMessage");
            foreach (var parameter in Parameters) parameter.RefreshLocalization();
        }
        public FlowNodeConfig ToConfig() { var c = new FlowNodeConfig { NodeId = NodeId, NodeName = NodeName, NodeType = NodeType, Category = Category, Platform = Platform, Enabled = Enabled, TimeoutMs = TimeoutMs, OnError = OnError }; foreach (var p in Parameters.ToArray().Where(x => !string.IsNullOrWhiteSpace(x.Key))) c.Parameters.Add(new NodeParameter { Key = p.Key, Value = p.Value ?? string.Empty }); return c; }
        public static FlowNodeViewModel Create(string name, string type, string category, string platform, params string[] pairs) { var c = new FlowNodeConfig { NodeName = name, NodeType = type, Category = category, Platform = platform }; if (type == "CameraGrabNode") c.TimeoutMs = 30000; for (var i = 0; i + 1 < pairs.Length; i += 2) c.Parameters.Add(new NodeParameter { Key = pairs[i], Value = pairs[i + 1] }); return new FlowNodeViewModel(c); }
        private void Parameters_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.NewItems == null) return;
            foreach (var item in e.NewItems.OfType<NodeParameterViewModel>()) item.SetNodeType(NodeType);
        }
    }

    public sealed class NodeParameterViewModel : ObservableObject
    {
        private string _nodeType; private string _key; private string _value;
        private NodeParameterEditorDefinition _editor = NodeCatalog.ResolveParameterEditor(string.Empty, string.Empty);
        private NodeParameterEditorDefinition _editorOverride;
        public NodeParameterViewModel() { }
        public NodeParameterViewModel(string nodeType, string key, string value)
        {
            _nodeType = nodeType ?? string.Empty; _key = key ?? string.Empty; _value = value ?? string.Empty; RefreshEditor();
        }
        public string Key
        {
            get { return _key; }
            set
            {
                if (!Set(ref _key, value)) return;
                RefreshEditor();
                OnPropertyChanged("IsFolderPathParameter");
                OnPropertyChanged("IsFilePathParameter");
                OnPropertyChanged("SupportsPathBrowse");
                OnPropertyChanged("IsPasswordParameter");
            }
        }
        public string NodeType { get { return _nodeType; } }
        public bool IsFolderPathParameter
        {
            get
            {
                var key = Key ?? string.Empty;
                return string.Equals(key, "Folder", StringComparison.OrdinalIgnoreCase) ||
                    key.EndsWith("Folder", StringComparison.OrdinalIgnoreCase) ||
                    key.EndsWith("Directory", StringComparison.OrdinalIgnoreCase);
            }
        }
        public bool IsFilePathParameter
        {
            get
            {
                if (IsFolderPathParameter) return false;
                var key = Key ?? string.Empty;
                return key.EndsWith("Path", StringComparison.OrdinalIgnoreCase) ||
                    key.EndsWith("File", StringComparison.OrdinalIgnoreCase);
            }
        }
        public bool SupportsPathBrowse { get { return IsFolderPathParameter || IsFilePathParameter; } }
        public bool IsPasswordParameter
        {
            get { return (Key ?? string.Empty).IndexOf("Password", StringComparison.OrdinalIgnoreCase) >= 0; }
        }
        public string Value
        {
            get { return _value; }
            set
            {
                if (!Set(ref _value, value ?? string.Empty)) return;
                OnPropertyChanged("DisplayValue"); OnPropertyChanged("BooleanValue");
                if (EditorKind == NodeParameterEditorKind.Enum) OnPropertyChanged("EnumOptions");
            }
        }
        public string DisplayValue { get { return LocalizationService.TDynamic(Value); } set { Value = LocalizationService.ToCanonical(value); } }
        public NodeParameterEditorKind EditorKind { get { return _editor.Kind; } }
        public IReadOnlyList<string> EnumOptions
        {
            get
            {
                if (_editor.Kind != NodeParameterEditorKind.Enum || string.IsNullOrWhiteSpace(Value) ||
                    _editor.Options.Any(x => string.Equals(x, Value, StringComparison.OrdinalIgnoreCase))) return _editor.Options;
                return new ReadOnlyCollection<string>(new[] { Value }.Concat(_editor.Options).ToList());
            }
        }
        public bool AllowCustomEnumValue { get { return _editor.AllowCustomValue; } }
        public bool BooleanValue
        {
            get { bool parsed; return bool.TryParse(Value, out parsed) && parsed; }
            set { Value = value ? "True" : "False"; }
        }
        public void SetNodeType(string nodeType)
        {
            var next = nodeType ?? string.Empty;
            if (string.Equals(_nodeType, next, StringComparison.OrdinalIgnoreCase)) return;
            _nodeType = next; RefreshEditor();
        }
        public void SetEditorDefinitionOverride(NodeParameterEditorDefinition definition)
        {
            if (ReferenceEquals(_editorOverride, definition)) return;
            _editorOverride = definition;
            RefreshEditor();
        }
        private void RefreshEditor()
        {
            var next = _editorOverride ?? NodeCatalog.ResolveParameterEditor(_nodeType, Key);
            if (ReferenceEquals(_editor, next)) return;
            _editor = next;
            OnPropertyChanged("EditorKind"); OnPropertyChanged("EnumOptions"); OnPropertyChanged("AllowCustomEnumValue"); OnPropertyChanged("BooleanValue");
        }
        public void RefreshLocalization() { OnPropertyChanged("DisplayValue"); }
    }
    public sealed class CommunicationWriteItemViewModel : ObservableObject
    {
        private bool _enabled = true;
        private string _address = "DB1.0";
        private string _sourceKey = string.Empty;
        private string _dataType = "Bool";
        private bool _useConstant;
        private string _constantValue = string.Empty;
        public bool Enabled { get { return _enabled; } set { Set(ref _enabled, value); } }
        public string Address { get { return _address; } set { Set(ref _address, value); } }
        public string SourceKey { get { return _sourceKey; } set { Set(ref _sourceKey, value); } }
        public string DataType { get { return _dataType; } set { Set(ref _dataType, value); } }
        public bool UseConstant { get { return _useConstant; } set { Set(ref _useConstant, value); } }
        public string ConstantValue { get { return _constantValue; } set { Set(ref _constantValue, value); } }
    }

    public sealed class CommunicationFieldExtractionViewModel : ObservableObject
    {
        private string _name = "SerialNumber";
        private string _mode = "Delimited";
        private int _fieldIndex;
        private int _start;
        private int _length;
        private string _jsonPath = string.Empty;
        private bool _optional;
        private bool _trim = true;
        public CommunicationFieldExtractionViewModel() { }
        public CommunicationFieldExtractionViewModel(CommunicationFieldExtractionDefinition definition)
        {
            if (definition == null) return;
            _name = definition.Name ?? string.Empty; _mode = definition.Mode ?? "Delimited"; _fieldIndex = definition.FieldIndex;
            _start = definition.Start; _length = definition.Length; _jsonPath = definition.JsonPath ?? string.Empty; _optional = definition.Optional; _trim = definition.Trim;
        }
        public string Name { get { return _name; } set { Set(ref _name, value); } }
        public string Mode { get { return _mode; } set { Set(ref _mode, value); } }
        public int FieldIndex { get { return _fieldIndex; } set { Set(ref _fieldIndex, Math.Max(0, value)); } }
        public int Start { get { return _start; } set { Set(ref _start, Math.Max(0, value)); } }
        public int Length { get { return _length; } set { Set(ref _length, Math.Max(0, value)); } }
        public string JsonPath { get { return _jsonPath; } set { Set(ref _jsonPath, value); } }
        public bool Optional { get { return _optional; } set { Set(ref _optional, value); } }
        public bool Trim { get { return _trim; } set { Set(ref _trim, value); } }
        public CommunicationFieldExtractionDefinition ToDefinition()
        {
            return new CommunicationFieldExtractionDefinition { Name = Name ?? string.Empty, Mode = Mode ?? "Delimited", FieldIndex = FieldIndex, Start = Start, Length = Length, JsonPath = JsonPath ?? string.Empty, Optional = Optional, Trim = Trim };
        }
    }

    public sealed class RuntimeBindingOption
    {
        public RuntimeBindingOption(string key, string display)
        {
            Key = key ?? string.Empty;
            Display = string.IsNullOrWhiteSpace(display) ? Key : display;
        }
        public string Key { get; private set; }
        public string Display { get; set; }
        public override string ToString() { return Display; }
    }

    public sealed class ImageViewDocumentViewModel : ObservableObject
    {
        private string _title;
        private BitmapSource _source;
        private string _resultState = "READY";
        private string _resultMessage = "等待运行";
        private string _cycleTime = "--";
        private IList<DefectDetection> _detections = new List<DefectDetection>();
        private IList<VisionOverlay> _overlays = new List<VisionOverlay>();
        public string Key { get; set; }
        public string Title { get { return _title; } set { Set(ref _title, value); } }
        public BitmapSource Source { get { return _source; } set { Set(ref _source, value); } }
        public string ResultState { get { return _resultState; } set { Set(ref _resultState, value); } }
        public string ResultMessage { get { return _resultMessage; } set { if (Set(ref _resultMessage, value)) OnPropertyChanged("DisplayResultMessage"); } }
        public string DisplayResultMessage { get { return LocalizationService.TDynamic(ResultMessage); } }
        public string CycleTime { get { return _cycleTime; } set { Set(ref _cycleTime, value); } }
        public IList<DefectDetection> Detections { get { return _detections; } set { Set(ref _detections, value ?? new List<DefectDetection>()); } }
        public IList<VisionOverlay> Overlays { get { return _overlays; } set { Set(ref _overlays, value ?? new List<VisionOverlay>()); } }
        public void RefreshLocalization() { OnPropertyChanged("DisplayResultMessage"); }
    }

    public sealed class LogEntryViewModel : ObservableObject
    {
        private string _message;
        public string Time { get; set; }
        public string Level { get; set; }
        public string Message { get { return _message; } set { if (Set(ref _message, value)) OnPropertyChanged("DisplayMessage"); } }
        public string DisplayMessage { get { return LocalizationService.TDynamic(Message); } }
        public void RefreshLocalization() { OnPropertyChanged("DisplayMessage"); }
    }
}
