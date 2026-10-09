using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using VisionFlowStudio.Core;
using VisionFlowStudio.VisionMaster;
using VisionFlowStudio.VisionPro;
using VisionFlowStudio.Halcon;
using VisionFlowStudio.Cameras;
using VisionFlowStudio.Communications;
using VisionFlowStudio.Scripting;
using VisionFlowStudio.Lighting;
using VisionFlowStudio.App;
using VisionFlowStudio.DeepLearning;
using Microsoft.ML.OnnxRuntime.Tensors;
using HalconDotNet;

namespace VisionFlowStudio.SmokeTests
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length > 0 && args[0] == "--camera-only")
                    return TestCameras();
                if (args.Length > 0 && args[0] == "--camera-routing")
                    return TestCameraRouting();
                if (args.Length > 0 && args[0] == "--image-routing")
                    return TestImageDocumentRouting();
                if (args.Length > 0 && args[0] == "--halcon-reload")
                    return TestHalconReload(args);
                if (args.Length > 0 && args[0] == "--halcon-editor")
                    return TestHalconEditor(args);
                if (args.Length > 0 && args[0] == "--halcon-resource-directory")
                    return TestHalconResourceDirectory();
                if (args.Length > 0 && args[0] == "--halcon-debug-observer")
                    return TestHalconDebugObserver();
                if (args.Length > 0 && args[0] == "--communication-only")
                    return TestCommunications();
                if (args.Length > 0 && args[0] == "--mode-commands")
                    return TestModeCommands();
                if (args.Length > 0 && args[0] == "--lighting")
                    return TestLighting();
                if (args.Length > 0 && args[0] == "--vm-image")
                    return TestVisionMasterImage(args);
                if (args.Length > 0 && args[0] == "--vp-image")
                    return TestVisionProImage(args);
                if (args.Length > 0 && args[0] == "--vm-outputs")
                    return TestVisionMasterOutputs(args);
                if (args.Length > 0 && args[0] == "--hik-connect")
                    return TestHikrobotConnect(args);
                if (args.Length > 0 && args[0] == "--script")
                    return TestCSharpScript();
                if (args.Length > 0 && args[0] == "--script-message")
                    return TestScriptMessage();
                if (args.Length > 0 && args[0] == "--flow-load")
                    return TestFlowLoad(args);
                if (args.Length > 0 && args[0] == "--flow-script")
                    return TestFlowScript(args);
                if (args.Length > 0 && args[0] == "--project-roundtrip")
                    return TestProjectRoundTrip();
                if (args.Length > 0 && args[0] == "--structure-editing")
                    return TestStructureEditing();
                if (args.Length > 0 && args[0] == "--localization")
                    return TestLocalization();
                if (args.Length > 0 && args[0] == "--deep-learning-smoke")
                    return TestDeepLearningContracts();
                if (args.Length > 0 && args[0] == "--visual-folder-sequence")
                    return TestVisualFolderSequence();
                if (args.Length > 0 && args[0] == "--runtime-ui")
                    return TestRuntimeUi();
                if (args.Length > 0 && args[0] == "--main-layout")
                    return TestMainLayout();
                if (args.Length > 0 && args[0] == "--device-health")
                    return TestDeviceHealth();
                if (args.Length > 0 && args[0] == "--node-status-lifecycle")
                    return TestNodeStatusLifecycle();
                if (args.Length > 0 && args[0] == "--node-parameter-editors")
                    return TestNodeParameterEditors();
                if (args.Length > 0 && args[0] == "--save-image-node")
                    return TestSaveImageNode();
                if (args.Length > 0 && args[0] == "--ai-flow-plan")
                    return TestAiFlowPlanCompiler();
                if (args.Length > 0 && args[0] == "--ai-hdvp-runtime")
                    return TestAiHalconRuntimeValidation();
                if (args.Length > 0 && args[0] == "--ai-flow-strict")
                    return TestAiFlowStrictValidation();
                if (args.Length > 0 && args[0] == "--yolo-inference")
                    return TestYoloInference(args);
                VisionMasterRuntime.Initialize();
                using (var adapter = new VisionMasterAdapter())
                {
                    var status = adapter.GetStatus();
                    if (!status.Installed)
                        throw new InvalidOperationException(status.Message);

                    Console.WriteLine("PASS SDK: " + status.Message);
                    if (args.Length == 0)
                        return 0;

                    var path = Path.GetFullPath(args[0]);
                    var procedures = adapter.LoadSolution(path, string.Empty);
                    Console.WriteLine("PASS SOLUTION: " + Path.GetFileName(path));
                    Console.WriteLine("PROCEDURES: " + string.Join(", ", procedures));
                    if (args.Length > 1 && string.Equals(args[1], "--run", StringComparison.OrdinalIgnoreCase))
                    {
                        var result = adapter.Run(new VisionMasterRunConfig
                        {
                            SolutionPath = path,
                            ProcedureName = procedures.Count > 0 ? procedures[0] : "流程1",
                            OkOutputName = "IsOK"
                        }, new VisionContext());
                        Console.WriteLine(string.Format(
                            "RUN: {0}, {1:0.0} ms, {2}",
                            result.Status,
                            result.CostMs,
                            result.Message));
                        if (result.Status == NodeRunStatus.Error)
                            return 2;
                    }
                    adapter.CloseSolution();
                }
                if (args.Length >= 4)
                {
                    using (var visionPro = new VisionProAdapter())
                    {
                        var status = visionPro.GetStatus();
                        Console.WriteLine("PASS VISIONPRO SDK: " + status.Message);
                        var result = visionPro.Run(new VisionProRunConfig
                        {
                            ToolBlockPath = Path.GetFullPath(args[1]), ImagePath = Path.GetFullPath(args[3]),
                            ImageInputName = "InputImage", OkOutputName = "IsOK"
                        }, new VisionContext());
                        Console.WriteLine("VISIONPRO RUN: " + result.Status + " - " + result.Message);
                        if (result.Status == NodeRunStatus.Error) return 3;
                    }
                    using (var halcon = new HalconAdapter())
                    {
                        var status = halcon.GetStatus();
                        Console.WriteLine("PASS HALCON SDK: " + status.Message);
                        var result = halcon.Run(new HalconRunConfig
                        {
                            ProcedurePath = Path.GetFullPath(args[2]), OkOutputName = "IsOK"
                        }, new VisionContext());
                        Console.WriteLine("HALCON RUN: " + result.Status + " - " + result.Message);
                        if (result.Status != NodeRunStatus.Ok) return 4;
                    }
                }
                TestCameras();
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("FAIL: " + ex.Message);
                return 1;
            }
        }

        private static int TestDeepLearningContracts()
        {
            var tensor = new DenseTensor<float>(new[] { 1, 6, 10 });
            tensor[0, 0, 0] = 320; tensor[0, 1, 0] = 320; tensor[0, 2, 0] = 200; tensor[0, 3, 0] = 100; tensor[0, 4, 0] = 0.91f; tensor[0, 5, 0] = 0.03f;
            tensor[0, 0, 1] = 325; tensor[0, 1, 1] = 322; tensor[0, 2, 1] = 198; tensor[0, 3, 1] = 98; tensor[0, 4, 1] = 0.82f; tensor[0, 5, 1] = 0.02f;
            var config = new DeepLearningRunConfig { ConfidenceThreshold = 0.25f, IoUThreshold = 0.45f, MaxDetections = 20 };
            var detections = OnnxYoloAdapter.ParseOutput(tensor, 640, 480, 1, 0, 80, config, new Dictionary<int, string> { { 0, "scratch" }, { 1, "dent" } });
            if (detections.Count != 1 || detections[0].ClassName != "scratch" || detections[0].Y < 180 || detections[0].Y > 200)
                throw new InvalidOperationException("YOLO11 output parsing, NMS or letterbox coordinate restoration failed.");
            config.MinBoxArea = 25000;
            if (OnnxYoloAdapter.ParseOutput(tensor, 640, 480, 1, 0, 80, config, new Dictionary<int, string> { { 0, "scratch" }, { 1, "dent" } }).Count != 0)
                throw new InvalidOperationException("YOLO industrial bounding-box filtering failed.");
            config.MinBoxArea = 0;
            var classificationTensor = new DenseTensor<float>(new[] { 1, 3 });
            classificationTensor[0, 0] = 0.1f; classificationTensor[0, 1] = 0.8f; classificationTensor[0, 2] = 0.1f;
            var classifications = OnnxYoloAdapter.ParseClassification(classificationTensor, 2, new Dictionary<int, string> { { 0, "NG" }, { 1, "OK" }, { 2, "Unknown" } });
            if (classifications.Count != 2 || classifications[0].ClassName != "OK" || classifications[0].Rank != 1)
                throw new InvalidOperationException("YOLO classification Top-K parsing failed.");
            var poseTensor = new DenseTensor<float>(new[] { 1, 11 });
            poseTensor[0, 0] = 320; poseTensor[0, 1] = 320; poseTensor[0, 2] = 200; poseTensor[0, 3] = 100; poseTensor[0, 4] = 0.9f;
            poseTensor[0, 5] = 300; poseTensor[0, 6] = 300; poseTensor[0, 7] = 0.8f; poseTensor[0, 8] = 340; poseTensor[0, 9] = 330; poseTensor[0, 10] = 0.7f;
            var poses = OnnxYoloAdapter.ParsePose(poseTensor, 640, 480, 1, 0, 80, config, new Dictionary<int, string> { { 0, "part" } }, 2);
            if (poses.Count != 1 || poses[0].Keypoints.Count != 2 || !poses[0].Keypoints[0].Visible)
                throw new InvalidOperationException("YOLO pose parsing failed.");
            var obbTensor = new DenseTensor<float>(new[] { 1, 6 });
            obbTensor[0, 0] = 320; obbTensor[0, 1] = 320; obbTensor[0, 2] = 160; obbTensor[0, 3] = 80; obbTensor[0, 4] = 0.88f; obbTensor[0, 5] = 0.5f;
            var obbs = OnnxYoloAdapter.ParseObb(obbTensor, 640, 480, 1, 0, 80, config, new Dictionary<int, string> { { 0, "part" } });
            if (obbs.Count != 1 || obbs[0].Corners.Count != 4 || Math.Abs(obbs[0].AngleRadians - 0.5f) > 0.001)
                throw new InvalidOperationException("YOLO OBB parsing failed.");
            var segmentTensor = new DenseTensor<float>(new[] { 1, 7 });
            segmentTensor[0, 0] = 320; segmentTensor[0, 1] = 320; segmentTensor[0, 2] = 200; segmentTensor[0, 3] = 120; segmentTensor[0, 4] = 0.92f; segmentTensor[0, 5] = 1; segmentTensor[0, 6] = 0;
            var protoTensor = new DenseTensor<float>(new[] { 1, 2, 4, 4 });
            for (var y = 0; y < 4; y++) for (var x = 0; x < 4; x++) protoTensor[0, 0, y, x] = 1;
            var segments = OnnxYoloAdapter.ParseSegmentation(segmentTensor, protoTensor, 640, 480, 1, 0, 80, config, new Dictionary<int, string> { { 0, "scratch" } });
            if (segments.Count != 1 || segments[0].Polygon.Count < 4)
                throw new InvalidOperationException("YOLO segmentation parsing failed.");
            var yoloNodes = new[] { "YoloDetectionNode", "YoloSegmentationNode", "YoloClassificationNode", "YoloPoseNode", "YoloObbNode" };
            foreach (var nodeType in yoloNodes)
            {
                var node = NodeCatalog.CreateConfig(nodeType);
                if (node.Platform != "DeepLearning" || string.IsNullOrWhiteSpace(node.Parameters.First(x => x.Key == "TaskType").Value))
                    throw new InvalidOperationException("Five-task YOLO node catalog contract failed: " + nodeType);
            }
            using (var routeVisionMaster = new FakeVisionMaster())
            using (var routeVisionPro = new FakeVisionPro())
            using (var routeHalcon = new FakeHalcon())
            using (var routeCameras = new CameraRegistry())
            using (var routeCommunications = new CommunicationRegistry())
            {
                var routeModel = new MainViewModel(routeVisionMaster, routeVisionPro, routeHalcon, routeCameras, routeCommunications);
                foreach (var nodeType in yoloNodes) routeModel.AddNode(nodeType);
                foreach (var node in routeModel.FlowSteps.Where(x => yoloNodes.Contains(x.NodeType)))
                {
                    if (!routeModel.AvailableJudgeDataSources.Contains(node.NodeName + ".IsOK") ||
                        !routeModel.AvailableJudgeDataSources.Contains(node.NodeName + ".DetectionCount") ||
                        !routeModel.AvailableJudgeDataSources.Contains(node.NodeName + ".MaxScore") ||
                        !routeModel.AvailableJudgeDataSources.Contains(node.NodeName + ".InferenceMs"))
                        throw new InvalidOperationException("YOLO judge data sources were not registered: " + node.NodeType);
                }
            }
            var viewer = new VisionImageViewer { Detections = detections, Overlays = new[] { new VisionOverlay { Kind = "Classification", Label = "OK", Score = 0.9f } } };
            var annotationWindow = new DatasetAnnotationWindow();
            if (viewer.Detections == null || viewer.Overlays == null || annotationWindow.Content == null) throw new InvalidOperationException("Five-task overlay or annotation window failed to initialize.");
            annotationWindow.Close();

            var temp = Path.Combine(Path.GetTempPath(), "VisionFlowStudio-YoloSmoke-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                var imagePath = Path.Combine(temp, "sample.jpg");
                File.WriteAllBytes(imagePath, new byte[] { 1, 2, 3 });
                var annotation = new AnnotationImage { ImagePath = imagePath, Width = 640, Height = 480, IsReviewed = true };
                annotation.Boxes.Add(new AnnotationBox { Label = "scratch", X = 100, Y = 80, Width = 120, Height = 60 });
                annotation.Polygons.Add(new AnnotationPolygon { Label = "scratch", Points = new[] { new AnnotationPoint { X = 10, Y = 10 }, new AnnotationPoint { X = 80, Y = 10 }, new AnnotationPoint { X = 50, Y = 70 } } });
                annotation.OrientedBoxes.Add(new AnnotationObb { Label = "scratch", Points = new[] { new AnnotationPoint { X = 100, Y = 100 }, new AnnotationPoint { X = 200, Y = 90 }, new AnnotationPoint { X = 210, Y = 160 }, new AnnotationPoint { X = 110, Y = 170 } } });
                annotation.Poses.Add(new AnnotationPose { Label = "scratch", Box = new AnnotationBox { Label = "scratch", X = 50, Y = 50, Width = 100, Height = 120 }, Keypoints = new[] { new AnnotationPoint { Name = "top", X = 80, Y = 70 }, new AnnotationPoint { Name = "bottom", X = 90, Y = 140 } } });
                annotation.ImageClassLabel = "scratch";
                annotation.KeypointNames = new[] { "top", "bottom" };
                var jsonPath = Path.Combine(temp, "annotations", "sample.json");
                AnnotationStore.SaveLabelMe(jsonPath, annotation);
                var loaded = AnnotationStore.LoadLabelMe(jsonPath, imagePath);
                if (loaded.Boxes.Count != 1 || loaded.Polygons.Count != 1 || loaded.OrientedBoxes.Count != 1 || loaded.Poses.Count != 1 || loaded.ImageClassLabel != "scratch") throw new InvalidOperationException("Five-task Labelme JSON roundtrip failed.");
                AnnotationStore.ExportYoloDataset(new[] { loaded }, new[] { "scratch" }, Path.Combine(temp, "export"), 0.2);
                if (!File.Exists(Path.Combine(temp, "export", "data.yaml")) || !File.Exists(Path.Combine(temp, "export", "labels", "train", "sample.txt")))
                    throw new InvalidOperationException("YOLO dataset export did not create expected files.");
                AnnotationStore.ExportYoloDataset(new[] { loaded }, new[] { "scratch" }, Path.Combine(temp, "export-segment"), 0.2, YoloTaskTypes.Segmentation, null);
                AnnotationStore.ExportYoloDataset(new[] { loaded }, new[] { "scratch" }, Path.Combine(temp, "export-classify"), 0.2, YoloTaskTypes.Classification, null);
                AnnotationStore.ExportYoloDataset(new[] { loaded }, new[] { "scratch" }, Path.Combine(temp, "export-pose"), 0.2, YoloTaskTypes.Pose, new[] { "top", "bottom" });
                AnnotationStore.ExportYoloDataset(new[] { loaded }, new[] { "scratch" }, Path.Combine(temp, "export-obb"), 0.2, YoloTaskTypes.OrientedBoundingBox, null);
                if (!File.Exists(Path.Combine(temp, "export-segment", "labels", "train", "sample.txt")) ||
                    !File.Exists(Path.Combine(temp, "export-classify", "train", "scratch", "sample.jpg")) ||
                    !File.ReadAllText(Path.Combine(temp, "export-pose", "data.yaml")).Contains("kpt_shape: [2, 3]") ||
                    File.ReadAllText(Path.Combine(temp, "export-obb", "labels", "train", "sample.txt")).Split(' ').Length != 9)
                    throw new InvalidOperationException("Five-task YOLO dataset export failed.");

                var sequenceFolder = Path.Combine(temp, "sequence");
                Directory.CreateDirectory(sequenceFolder);
                File.WriteAllBytes(Path.Combine(sequenceFolder, "b.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(sequenceFolder, "a.jpg"), new byte[] { 1 });
                File.WriteAllText(Path.Combine(sequenceFolder, "ignore.txt"), "not an image");
                var sequence = new ImageFolderSequenceReader();
                var first = sequence.Next(sequenceFolder, false, true, "NameAscending");
                var second = sequence.Next(sequenceFolder, false, true, "NameAscending");
                var looped = sequence.Next(sequenceFolder, false, true, "NameAscending");
                if (Path.GetFileName(first.Path) != "a.jpg" || first.Index != 1 || first.Total != 2 ||
                    Path.GetFileName(second.Path) != "b.png" || Path.GetFileName(looped.Path) != "a.jpg")
                    throw new InvalidOperationException("YOLO folder sequence ordering or looping failed.");
                sequence.Reset();
                if (Path.GetFileName(sequence.Next(sequenceFolder, false, true, "NameAscending").Path) != "a.jpg")
                    throw new InvalidOperationException("YOLO folder sequence reset failed.");
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
            Console.WriteLine("PASS DEEP LEARNING: detect/segment/classify/pose/obb parsing; five-task Labelme/export; folder sequence; overlay/annotation UI");
            return 0;
        }

        private static int TestYoloInference(string[] args)
        {
            if (args.Length < 3) throw new ArgumentException("Usage: --yolo-inference <model.onnx> <image>");
            using (var adapter = new OnnxYoloAdapter())
            {
                var result = adapter.Run(new DeepLearningRunConfig
                {
                    ModelPath = Path.GetFullPath(args[1]), ImagePath = Path.GetFullPath(args[2]), ImageSourceKey = string.Empty,
                    ConfidenceThreshold = 0.25f, IoUThreshold = 0.45f, MaxDetections = 300, NgWhenDetected = true
                }, new VisionContext());
                if (result.Status == NodeRunStatus.Error) throw new InvalidOperationException(result.Message);
                if (!result.Outputs.ContainsKey("Detections") || !result.Outputs.ContainsKey("DetectionCount") || !result.Outputs.ContainsKey("NgDetectionCount") || !result.Outputs.ContainsKey("IsOK") || !result.Outputs.ContainsKey("InferenceMs"))
                    throw new InvalidOperationException("YOLO inference did not publish the stable output contract.");
                Console.WriteLine("PASS YOLO INFERENCE: status={0}; count={1}; max={2}; inference={3:0.0} ms", result.Status, result.Outputs["DetectionCount"], result.Outputs["MaxScore"], result.Outputs["InferenceMs"]);
                return 0;
            }
        }

        private static int TestVisualFolderSequence()
        {
            var folder = Path.Combine(Path.GetTempPath(), "VisionFlowVisualSequence_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllBytes(Path.Combine(folder, "b.png"), new byte[] { 1 });
                File.WriteAllBytes(Path.Combine(folder, "a.jpg"), new byte[] { 1 });
                using (var visionMaster = new FakeVisionMaster())
                using (var visionPro = new FakeVisionPro())
                using (var halcon = new FakeHalcon())
                using (var cameras = new CameraRegistry())
                using (var communications = new CommunicationRegistry())
                {
                    var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                    model.FlowSteps.Clear();
                    var vm = FlowNodeViewModel.Create("VM folder", "VisionMasterProcedureNode", "算法", "VisionMaster",
                        "ImageInputMode", "FolderSequence", "ImageFolder", folder, "LoopFolder", "True", "FolderSort", "NameAscending");
                    var vp = FlowNodeViewModel.Create("VP folder", "VisionProToolBlockNode", "算法", "VisionPro",
                        "ImageInputMode", "FolderSequence", "ImageFolder", folder, "LoopFolder", "True", "FolderSort", "NameAscending");
                    var ha = FlowNodeViewModel.Create("HALCON folder", "HalconProcedureNode", "算法", "HALCON",
                        "ImageInputMode", "FolderSequence", "ImageFolder", folder, "LoopFolder", "True", "FolderSort", "NameAscending");
                    model.FlowSteps.Add(vm); model.FlowSteps.Add(vp); model.FlowSteps.Add(ha);

                    var cycle = model.RuntimeCycleId;
                    model.RunAllCommand.Execute(null);
                    WaitUntil(() => model.RuntimeCycleId > cycle, 3000, "First visual folder cycle did not finish.");
                    model.ResetVisualFolderSequence(vm);
                    cycle = model.RuntimeCycleId;
                    model.RunAllCommand.Execute(null);
                    WaitUntil(() => model.RuntimeCycleId > cycle, 3000, "Second visual folder cycle did not finish.");
                    cycle = model.RuntimeCycleId;
                    model.RunAllCommand.Execute(null);
                    WaitUntil(() => model.RuntimeCycleId > cycle, 3000, "Third visual folder cycle did not finish.");

                    var vmNames = visionMaster.ImagePaths.Select(Path.GetFileName).ToArray();
                    var vpNames = visionPro.ImagePaths.Select(Path.GetFileName).ToArray();
                    var haNames = halcon.ImagePaths.Select(Path.GetFileName).ToArray();
                    if (!vmNames.SequenceEqual(new[] { "a.jpg", "a.jpg", "b.png" }) ||
                        !vpNames.SequenceEqual(new[] { "a.jpg", "b.png", "a.jpg" }) ||
                        !haNames.SequenceEqual(new[] { "a.jpg", "b.png", "a.jpg" }))
                        throw new InvalidOperationException("Classic visual folder sequence ordering, looping, or per-node reset failed.");
                }
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
            Console.WriteLine("PASS VISUAL FOLDER SEQUENCE: VisionMaster, VisionPro and HALCON advance independently with sorting, looping and reset");
            return 0;
        }

        private static int TestMainLayout()
        {
            var app = System.Windows.Application.Current as VisionFlowStudio.App.App;
            if (app == null)
            {
                if (System.Windows.Application.Current != null)
                    throw new InvalidOperationException("Unexpected WPF application type in main-layout smoke test.");
                app = new VisionFlowStudio.App.App();
                app.InitializeComponent();
            }

            using (var visionMaster = new FakeVisionMaster())
            using (var visionPro = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry())
            using (var communications = new CommunicationRegistry())
            {
                var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                var window = new MainWindow(model);
                var root = window.Content as System.Windows.FrameworkElement;
                var project = window.FindName("ProjectPaneColumn") as System.Windows.Controls.ColumnDefinition;
                var flow = window.FindName("FlowPaneColumn") as System.Windows.Controls.ColumnDefinition;
                var properties = window.FindName("PropertiesPaneColumn") as System.Windows.Controls.ColumnDefinition;
                var workspace = window.FindName("WorkspacePaneRow") as System.Windows.Controls.RowDefinition;
                var log = window.FindName("RuntimeLogRow") as System.Windows.Controls.RowDefinition;
                var projectSplitter = window.FindName("ProjectPaneSplitter") as System.Windows.Controls.GridSplitter;
                var propertiesSplitter = window.FindName("PropertiesPaneSplitter") as System.Windows.Controls.GridSplitter;
                var flowImageSplitter = window.FindName("FlowImageSplitter") as System.Windows.Controls.GridSplitter;
                var logSplitter = window.FindName("RuntimeLogSplitter") as System.Windows.Controls.GridSplitter;
                var parameterGrid = window.FindName("NodeParametersGrid") as System.Windows.Controls.DataGrid;
                var livePreviewPane = window.FindName("LivePreviewPane") as System.Windows.Controls.Border;
                var liveFlowImageViewer = window.FindName("LiveFlowImageViewer") as System.Windows.FrameworkElement;
                var deviceHealthStatusBadge = window.FindName("DeviceHealthStatusBadge") as System.Windows.Controls.Border;
                var topCommandBar = window.FindName("TopCommandBar") as System.Windows.Controls.Border;
                var topCommandGroups = window.FindName("TopCommandGroups") as System.Windows.Controls.WrapPanel;
                var addNodeMenuButton = window.FindName("AddNodeMenuButton") as System.Windows.Controls.Button;
                var nodeCommandGroup = window.FindName("NodeCommandGroup") as System.Windows.Controls.Border;
                var editCommandGroup = window.FindName("EditCommandGroup") as System.Windows.Controls.Border;
                var runCommandGroup = window.FindName("RunCommandGroup") as System.Windows.Controls.Border;
                var viewCommandGroup = window.FindName("ViewCommandGroup") as System.Windows.Controls.Border;
                var flowGrid = window.FindName("FlowGrid") as System.Windows.Controls.DataGrid;
                if (root == null || project == null || flow == null || properties == null || workspace == null || log == null ||
                    projectSplitter == null || propertiesSplitter == null || flowImageSplitter == null || logSplitter == null || parameterGrid == null ||
                    livePreviewPane == null || liveFlowImageViewer == null || deviceHealthStatusBadge == null ||
                    topCommandBar == null || topCommandGroups == null || addNodeMenuButton == null || nodeCommandGroup == null || editCommandGroup == null ||
                    runCommandGroup == null || viewCommandGroup == null || flowGrid == null)
                    throw new InvalidOperationException("Main layout named elements were not initialized.");
                if (parameterGrid.Columns.Count != 2 || !(parameterGrid.Columns[1] is System.Windows.Controls.DataGridTemplateColumn))
                    throw new InvalidOperationException("Node parameter value column is not using the typed editor template.");
                if (addNodeMenuButton.ContextMenu == null || addNodeMenuButton.ContextMenu.Items.Count < 8)
                    throw new InvalidOperationException("Grouped add-node menu is missing node shortcuts.");
                if (topCommandGroups.Orientation != System.Windows.Controls.Orientation.Horizontal || topCommandBar.MinHeight < 50)
                    throw new InvalidOperationException("Top command groups are not using adaptive horizontal wrapping.");
                if (flowGrid.Columns.Count < 6 || !(flowGrid.Columns[5] is System.Windows.Controls.DataGridTemplateColumn) || flowGrid.RowStyle == null)
                    throw new InvalidOperationException("Flow status column or row status style was not applied.");
                var visualStates = new HashSet<string>(flowGrid.RowStyle.Triggers.OfType<System.Windows.DataTrigger>()
                    .Select(x => Convert.ToString(x.Value)), StringComparer.OrdinalIgnoreCase);
                var requiredStates = new[] { "Idle", "Running", "Ok", "Ng", "Error", "Timeout", "Skipped" };
                if (requiredStates.Any(x => !visualStates.Contains(x)))
                    throw new InvalidOperationException("Flow row style does not cover every node execution state.");

                if (window.MinWidth < 1180 || project.MinWidth < 170 || project.MaxWidth > 300 || flow.MinWidth < 760 ||
                    properties.Width.Value != 0 || propertiesSplitter.Visibility != System.Windows.Visibility.Collapsed || propertiesSplitter.IsEnabled ||
                    workspace.MinHeight < 360 || log.MinHeight < 120 || log.MaxHeight > 340)
                    throw new InvalidOperationException("Main layout constraints do not preserve usable pane dimensions.");
                if (!projectSplitter.ShowsPreview || !flowImageSplitter.ShowsPreview || !logSplitter.ShowsPreview ||
                    projectSplitter.ResizeBehavior != System.Windows.Controls.GridResizeBehavior.PreviousAndNext ||
                    flowImageSplitter.ResizeBehavior != System.Windows.Controls.GridResizeBehavior.PreviousAndNext ||
                    logSplitter.ResizeBehavior != System.Windows.Controls.GridResizeBehavior.PreviousAndNext)
                    throw new InvalidOperationException("Main splitters are missing bounded preview resize behavior.");

                project.Width = new System.Windows.GridLength(900);
                log.Height = new System.Windows.GridLength(900);
                root.Measure(new System.Windows.Size(1480, 900));
                root.Arrange(new System.Windows.Rect(0, 0, 1480, 900));
                root.UpdateLayout();
                if (project.ActualWidth > project.MaxWidth + 0.5 || properties.ActualWidth > 0.5 ||
                    log.ActualHeight > log.MaxHeight + 0.5 || flow.ActualWidth < flow.MinWidth - 0.5 || workspace.ActualHeight < workspace.MinHeight - 0.5)
                    throw new InvalidOperationException("Main layout exceeded its pane bounds under extreme resize input.");

                var communicationNode = new FlowNodeViewModel(NodeCatalog.CreateConfig("CommunicationWriteNode"));
                model.FlowSteps.Add(communicationNode);
                model.SelectedNode = communicationNode;
                var communicationEditor = new CommunicationNodeEditorWindow(model, communicationNode);
                var communicationTabs = communicationEditor.FindName("CommunicationEditorTabs") as System.Windows.Controls.TabControl;
                var writesGrid = communicationEditor.FindName("CommunicationWritesGrid") as System.Windows.Controls.DataGrid;
                var fieldsGrid = communicationEditor.FindName("TriggerFieldsGrid") as System.Windows.Controls.DataGrid;
                var recipePanel = communicationEditor.FindName("RecipeSwitchPanel") as System.Windows.Controls.Grid;
                var recipeCommand = communicationEditor.FindName("RecipeCommandFieldCombo") as System.Windows.Controls.ComboBox;
                var recipeValue = communicationEditor.FindName("RecipeValueFieldCombo") as System.Windows.Controls.ComboBox;
                var runControls = communicationEditor.FindName("CommunicationRunControls") as System.Windows.Controls.WrapPanel;
                if (communicationTabs == null || communicationTabs.Items.Count < 2 || writesGrid == null || writesGrid.Columns.Count < 6 ||
                    fieldsGrid == null || fieldsGrid.Columns.Count < 8 || recipePanel == null || recipeCommand == null || recipeValue == null || runControls == null)
                    throw new InvalidOperationException("Detached communication editor is missing write mapping, TCP extraction, recipe switching, or run controls.");
                communicationEditor.Close();
            }

            Console.WriteLine("PASS MAIN LAYOUT: flow and live image are simultaneous, legacy property pane is removed, and hardware status is visible");
            return 0;
        }

        private static int TestDeviceHealth()
        {
            var instances = new List<FakeCameraProvider>();
            var discovery = new FakeCameraProvider("Hikrobot");
            var connectAttempts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Func<string, bool> shouldFail = deviceId =>
            {
                int count; connectAttempts.TryGetValue(deviceId, out count); count++; connectAttempts[deviceId] = count;
                return string.Equals(deviceId, "HEALTH-CAMERA", StringComparison.OrdinalIgnoreCase) ? count <= 2
                    : string.Equals(deviceId, "MISSING-CAMERA", StringComparison.OrdinalIgnoreCase);
            };
            var factories = new Dictionary<string, Func<ICameraProvider>>(StringComparer.OrdinalIgnoreCase)
            {
                { "Hikrobot", () => { var provider = new FakeCameraProvider("Hikrobot", null, shouldFail); instances.Add(provider); return provider; } }
            };
            using (var visionMaster = new FakeVisionMaster())
            using (var visionPro = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry(new ICameraProvider[] { discovery }, factories))
            using (var communications = new CommunicationRegistry())
            using (var lights = new LightControllerRegistry(new RecordingLightSdk()))
            {
                var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications, null, lights);
                var camera = model.Cameras[0];
                camera.Enabled = true; camera.Vendor = "Hikrobot"; camera.DeviceId = "HEALTH-CAMERA";
                var communication = model.Communications[0];
                var portProbe = new TcpListener(IPAddress.Loopback, 0); portProbe.Start();
                var communicationPort = ((IPEndPoint)portProbe.LocalEndpoint).Port; portProbe.Stop();
                communication.Name = "HEALTH_TCP_SERVER"; communication.Protocol = "TCP/IP Server";
                communication.Host = "127.0.0.1"; communication.Port = communicationPort; communication.Enabled = true;
                model.StartAutomaticDeviceReconnect();
                var cameraHealth = model.DeviceHealth.Devices.FirstOrDefault(x => x.Kind == DeviceHealthKind.Camera);
                if (cameraHealth == null || cameraHealth.State != DeviceHealthState.Connecting)
                    throw new InvalidOperationException("Camera was not shown as connecting during automatic retries.");

                WaitUntil(() => { model.RefreshDeviceHealthStatus(); return cameraHealth.IsOnline; }, 7000, "Camera did not become online after automatic retries.");
                if (cameraHealth.StatusColorHex != DeviceHealthVisuals.OnlineColorHex || !connectAttempts.ContainsKey("HEALTH-CAMERA") || connectAttempts["HEALTH-CAMERA"] != 3)
                    throw new InvalidOperationException("Camera retry count or online/green transition was incorrect.");

                WaitUntil(() => communications.GetConnectionSnapshot(communication).IsListening, 3000, "Communication server was not started automatically.");
                model.RefreshDeviceHealthStatus();
                var communicationHealth = model.DeviceHealth.Devices.FirstOrDefault(x => x.Kind == DeviceHealthKind.Communication);
                if (communicationHealth == null || communicationHealth.State != DeviceHealthState.Connecting || communicationHealth.StatusColorHex == DeviceHealthVisuals.OfflineColorHex)
                    throw new InvalidOperationException("Listening TCP server without clients should be waiting/connecting, not offline/red.");
                communication.Enabled = false;
                model.RefreshDeviceHealthStatus();

                var light = new LightControllerDefinition { Name = "HealthLight", StationName = camera.StationName, Enabled = true };
                model.LightControllers.Add(light);
                model.RefreshDeviceHealthStatus();
                var lightHealth = model.DeviceHealth.Devices.FirstOrDefault(x => x.Kind == DeviceHealthKind.LightController);
                if (lightHealth == null || lightHealth.State != DeviceHealthState.Offline)
                    throw new InvalidOperationException("Configured but disconnected light controller was not shown as offline.");
                if (!lights.TestConnection(light).Success) throw new InvalidOperationException("Fake light controller did not connect.");
                model.RefreshDeviceHealthStatus();
                if (!lightHealth.IsOnline) throw new InvalidOperationException("Connected light controller was not shown as online.");

                model.RefreshProjectTree();
                var stationGroup = model.ProjectTree[0].Children.First(x => x.Kind == "Stations");
                var stationNode = stationGroup.Children.First();
                var cameraNode = stationNode.Children.First(x => x.Kind == "Camera");
                var lightNode = stationNode.Children.First(x => x.Kind == "LightController");
                if (cameraNode.DeviceHealth == null || !cameraNode.DeviceHealth.IsOnline || lightNode.DeviceHealth == null || !lightNode.DeviceHealth.IsOnline)
                    throw new InvalidOperationException("Project tree hardware nodes are not bound to live health entries.");
                if (!model.DeviceHealth.Summary.IsReady || model.DeviceHealth.SummaryColorHex != DeviceHealthVisuals.OnlineColorHex)
                    throw new InvalidOperationException("All-online hardware summary was not shown as ready/green.");

                cameras.Disconnect(camera.Vendor, camera.DeviceId);
                model.RefreshDeviceHealthStatus();
                if (cameraHealth.State == DeviceHealthState.Offline || cameraHealth.State == DeviceHealthState.Fault)
                    throw new InvalidOperationException("Disconnected camera was shown red before automatic reconnect completed three attempts.");
                WaitUntil(() => { model.RefreshDeviceHealthStatus(); return cameraHealth.IsOnline; }, 4000, "Disconnected camera did not reconnect automatically.");

                var missing = new CameraDefinition { Name = "MissingCamera", StationName = camera.StationName, Enabled = true, Vendor = "Hikrobot", DeviceId = "MISSING-CAMERA" };
                model.Cameras.Add(missing);
                model.RefreshDeviceHealthStatus();
                var missingHealth = model.DeviceHealth.Devices.FirstOrDefault(x => x.Kind == DeviceHealthKind.Camera && x.DisplayName == "MissingCamera");
                WaitUntil(() => { model.RefreshDeviceHealthStatus(); missingHealth = model.DeviceHealth.Devices.FirstOrDefault(x => x.Kind == DeviceHealthKind.Camera && x.DisplayName == "MissingCamera"); return missingHealth != null && missingHealth.State == DeviceHealthState.Offline; }, 7000, "Missing camera was not marked offline after three retries.");
                if (connectAttempts["MISSING-CAMERA"] != 3 || missingHealth.StatusColorHex != DeviceHealthVisuals.OfflineColorHex)
                    throw new InvalidOperationException("Missing camera was not marked red after exactly three failed retries.");
                model.ShutdownUiServices();
            }
            Console.WriteLine("PASS DEVICE HEALTH: three-attempt camera reconnect, automatic communication startup, waiting server state, recovery and red-after-three-failures");
            return 0;
        }

        private static int TestNodeStatusLifecycle()
        {
            var previousLanguage = LocalizationService.CurrentLanguage;
            try
            {
                LocalizationService.SetLanguage("zh-CN");
                var statusNode = FlowNodeViewModel.Create("状态节点", "LogNode", "数据", "Common");
                var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Idle", "未运行" }, { "Running", "运行中" }, { "Ok", "成功" }, { "Ng", "检测不合格" },
                    { "Error", "失败" }, { "Timeout", "超时" }, { "Skipped", "已跳过" }
                };
                foreach (var pair in expected)
                {
                    statusNode.Enabled = true;
                    statusNode.Status = pair.Key;
                    if (!string.Equals(statusNode.DisplayStatus, pair.Value, StringComparison.Ordinal))
                        throw new InvalidOperationException("Node status display mapping mismatch: " + pair.Key + " -> " + statusNode.DisplayStatus);
                }
                statusNode.Enabled = false;
                statusNode.Status = "Skipped";
                if (!string.Equals(statusNode.DisplayStatus, "已禁用", StringComparison.Ordinal))
                    throw new InvalidOperationException("Disabled node did not use the dedicated status text.");

                using (var visionMaster = new FakeVisionMaster())
                using (var visionPro = new FakeVisionPro())
                using (var halcon = new FakeHalcon())
                using (var cameras = new CameraRegistry())
                using (var communications = new CommunicationRegistry())
                {
                    var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                    model.ImagePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".missing");
                    model.FlowSteps.Clear();
                    var failed = FlowNodeViewModel.Create("故障节点", "SaveImageNode", "数据", "Common",
                        "ImageSourceKey", "MissingImage", "Folder", "RunData\\StatusSmoke", "Format", "png");
                    failed.OnError = "StopFlow";
                    failed.Status = "Ok";
                    failed.Message = "stale-success";
                    var notRun = FlowNodeViewModel.Create("后续节点", "LogNode", "数据", "Common", "Message", "should-not-run");
                    notRun.Status = "Ok";
                    notRun.Message = "stale-success";
                    model.FlowSteps.Add(failed);
                    model.FlowSteps.Add(notRun);
                    var beforeCycle = model.RuntimeCycleId;
                    model.RunAllCommand.Execute(null);
                    WaitUntil(() => model.RuntimeCycleId > beforeCycle, 3000, "Status lifecycle flow did not finish.");
                    if (!string.Equals(failed.Status, "Error", StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(notRun.Status, "Skipped", StringComparison.OrdinalIgnoreCase) ||
                        notRun.Message.IndexOf("上游节点失败", StringComparison.Ordinal) < 0)
                        throw new InvalidOperationException("Stale node states were not reset or downstream nodes were not marked skipped.");
                }
            }
            finally
            {
                LocalizationService.SetLanguage(previousLanguage);
            }

            Console.WriteLine("PASS NODE STATUS LIFECYCLE: localized labels, stale-state reset and downstream skip after failure");
            return 0;
        }

        private static int TestNodeParameterEditors()
        {
            var camera = new FlowNodeViewModel(NodeCatalog.CreateConfig("CameraGrabNode"));
            var frameRateEnabled = camera.Parameters.First(x => x.Key == "FrameRateEnabled");
            if (frameRateEnabled.EditorKind != NodeParameterEditorKind.Boolean || frameRateEnabled.BooleanValue)
                throw new InvalidOperationException("Camera boolean parameter did not resolve to an unchecked checkbox editor.");
            frameRateEnabled.BooleanValue = true;
            if (!string.Equals(frameRateEnabled.Value, "True", StringComparison.Ordinal))
                throw new InvalidOperationException("Boolean editor did not store the canonical string value.");
            var checkBox = new System.Windows.Controls.CheckBox { DataContext = frameRateEnabled };
            checkBox.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new System.Windows.Data.Binding("BooleanValue")
            {
                Mode = System.Windows.Data.BindingMode.TwoWay,
                UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
            });
            checkBox.IsChecked = false;
            checkBox.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty).UpdateSource();
            if (!string.Equals(frameRateEnabled.Value, "False", StringComparison.Ordinal))
                throw new InvalidOperationException("Checkbox state was not written back to the parameter value.");
            var triggerSource = camera.Parameters.First(x => x.Key == "TriggerSource");
            if (triggerSource.EditorKind != NodeParameterEditorKind.Enum || !triggerSource.EnumOptions.Contains("Software") || !triggerSource.AllowCustomEnumValue)
                throw new InvalidOperationException("Camera enum parameter metadata is incomplete.");
            triggerSource.Value = "VendorSpecificLine";
            if (!triggerSource.EnumOptions.Contains("VendorSpecificLine"))
                throw new InvalidOperationException("Legacy vendor-specific enum value was not preserved in the combo box.");
            var editableCombo = new System.Windows.Controls.ComboBox { DataContext = triggerSource, ItemsSource = triggerSource.EnumOptions, IsEditable = true };
            editableCombo.SetBinding(System.Windows.Controls.ComboBox.TextProperty, new System.Windows.Data.Binding("Value")
            {
                Mode = System.Windows.Data.BindingMode.TwoWay,
                UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
            });
            editableCombo.Text = "VendorSpecificLine2";
            editableCombo.GetBindingExpression(System.Windows.Controls.ComboBox.TextProperty).UpdateSource();
            if (!string.Equals(triggerSource.Value, "VendorSpecificLine2", StringComparison.Ordinal))
                throw new InvalidOperationException("Editable enum value was not written back to the parameter value.");

            using (var visionMaster = new FakeVisionMaster())
            using (var visionPro = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry())
            using (var communications = new CommunicationRegistry())
            {
                var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                try
                {
                    var configuredCamera = model.Cameras.First(x => string.Equals(x.StationName, model.StationName, StringComparison.OrdinalIgnoreCase));
                    configuredCamera.UserSet = "UserSet3";
                    configuredCamera.ExposureUs = 24680;
                    configuredCamera.Gain = 7.5;
                    configuredCamera.TriggerMode = "On";
                    configuredCamera.TriggerSource = "Line1";
                    configuredCamera.PixelFormat = "Mono12";
                    configuredCamera.FrameRateEnabled = true;
                    configuredCamera.FrameRate = 22.5;
                    var cameraSource = new FlowNodeViewModel(NodeCatalog.CreateConfig("CameraGrabNode"));
                    var cameraWindow = new NodeParameterEditorWindow(cameraSource, null, null, null,
                        model.ResolveNodeParameterEditor, null, model.SyncCameraDraftFromSelection);
                    var cameraNameDraft = cameraWindow.EditSession.DraftNode.Parameters.First(x => x.Key == "CameraName");
                    cameraNameDraft.Value = configuredCamera.Name;
                    var cameraDraft = cameraWindow.EditSession.DraftNode;
                    if (cameraDraft.Get("UserSet", string.Empty) != "UserSet3" || cameraDraft.Get("ExposureUs", string.Empty) != "24680" ||
                        cameraDraft.Get("Gain", string.Empty) != "7.5" || cameraDraft.Get("TriggerMode", string.Empty) != "On" ||
                        cameraDraft.Get("TriggerSource", string.Empty) != "Line1" || cameraDraft.Get("PixelFormat", string.Empty) != "Mono12" ||
                        cameraDraft.Get("FrameRateEnabled", string.Empty) != "True" || cameraDraft.Get("FrameRate", string.Empty) != "22.5")
                        throw new InvalidOperationException("Selecting a station camera did not hydrate UserSet and the complete camera parameter snapshot in the draft.");
                    if (cameraSource.Get("UserSet", string.Empty) == "UserSet3")
                        throw new InvalidOperationException("Camera selection leaked draft parameters into the source node before Apply.");
                    string cameraApplyError;
                    if (!cameraWindow.EditSession.Apply(out cameraApplyError) || cameraSource.Get("UserSet", string.Empty) != "UserSet3")
                        throw new InvalidOperationException("Hydrated camera parameters did not apply to the source node: " + cameraApplyError);
                    cameraWindow.Close();

                    cameraSource.SetParameter("ExposureUs", "1");
                    cameraSource.SetParameter("UserSet", "Default");
                    model.PrepareNodeEditor(cameraSource);
                    if (cameraSource.Get("ExposureUs", string.Empty) != "24680" || cameraSource.Get("UserSet", string.Empty) != "UserSet3")
                        throw new InvalidOperationException("Opening an already-bound camera node did not refresh its camera configuration snapshot.");
                }
                finally { model.ShutdownUiServices(); }
            }

            var saveImage = new FlowNodeViewModel(NodeCatalog.CreateConfig("SaveImageNode"));
            var folder = saveImage.Parameters.First(x => x.Key == "Folder");
            var format = saveImage.Parameters.First(x => x.Key == "Format");
            if (folder.EditorKind != NodeParameterEditorKind.Text || format.EditorKind != NodeParameterEditorKind.Enum ||
                !format.EnumOptions.Contains("png") || format.AllowCustomEnumValue)
                throw new InvalidOperationException("Save-image text/enum parameter editors were not resolved correctly.");
            if (!folder.SupportsPathBrowse || !folder.IsFolderPathParameter || folder.IsFilePathParameter)
                throw new InvalidOperationException("Folder parameters did not expose the folder browser editor.");
            var combo = new System.Windows.Controls.ComboBox { DataContext = format, ItemsSource = format.EnumOptions, IsEditable = format.AllowCustomEnumValue };
            combo.SetBinding(System.Windows.Controls.ComboBox.TextProperty, new System.Windows.Data.Binding("Value")
            {
                Mode = System.Windows.Data.BindingMode.TwoWay,
                UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
            });
            combo.SelectedItem = "png";
            combo.GetBindingExpression(System.Windows.Controls.ComboBox.TextProperty).UpdateSource();
            if (!string.Equals(format.Value, "png", StringComparison.Ordinal))
                throw new InvalidOperationException("Combo box selection was not written back to the parameter value.");
            saveImage.SetParameter("RunWhenMode", "Equals");
            if (saveImage.Parameters.First(x => x.Key == "RunWhenMode").EditorKind != NodeParameterEditorKind.Enum)
                throw new InvalidOperationException("Generic run-condition enum did not use a combo box editor.");

            var mutable = FlowNodeViewModel.Create("类型切换", "DelayNode", "通用", "Common", "Format", "bmp");
            if (mutable.Parameters[0].EditorKind != NodeParameterEditorKind.Text)
                throw new InvalidOperationException("Unknown parameter should remain a text editor.");
            mutable.NodeType = "SaveImageNode";
            if (mutable.Parameters[0].EditorKind != NodeParameterEditorKind.Enum)
                throw new InvalidOperationException("Parameter metadata did not refresh after changing node type.");
            var yoloModelPath = new FlowNodeViewModel(NodeCatalog.CreateConfig("YoloDetectionNode")).Parameters.First(x => x.Key == "ModelPath");
            if (!yoloModelPath.SupportsPathBrowse || !yoloModelPath.IsFilePathParameter || yoloModelPath.IsFolderPathParameter)
                throw new InvalidOperationException("ModelPath did not expose the file browser editor.");

            var visualNode = new FlowNodeViewModel(NodeCatalog.CreateConfig("VisionProToolBlockNode"));
            var visualInputMode = visualNode.Parameters.FirstOrDefault(x => x.Key == "ImageInputMode");
            var visualFolderSort = visualNode.Parameters.FirstOrDefault(x => x.Key == "FolderSort");
            if (visualInputMode == null || visualFolderSort == null ||
                visualInputMode.EditorKind != NodeParameterEditorKind.Enum || !visualInputMode.EnumOptions.Contains("FolderSequence") ||
                visualFolderSort.EditorKind != NodeParameterEditorKind.Enum || !visualFolderSort.EnumOptions.Contains("ModifiedDescending"))
                throw new InvalidOperationException("Classic visual nodes lost folder-sequence parameters or typed selectors.");
            var visionMasterNode = new FlowNodeViewModel(NodeCatalog.CreateConfig("VisionMasterProcedureNode"));
            var solutionPassword = visionMasterNode.Parameters.FirstOrDefault(x => x.Key == "SolutionPassword");
            if (solutionPassword == null || !solutionPassword.IsPasswordParameter)
                throw new InvalidOperationException("VisionMaster Solution password is missing or is no longer marked for masked editing.");

            var visualActions = new[]
            {
                new NodeParameterEditorAction("run-node", "运行", delegate { }),
                new NodeParameterEditorAction("reset-image-sequence", "重置序列", delegate { })
            };
            var visualWindow = new NodeParameterEditorWindow(visualNode, null, null, null,
                new NodeParameterEditorResolver(delegate(FlowNodeViewModel draft, string key)
                {
                    return string.Equals(key, "ImageSourceKey", StringComparison.OrdinalIgnoreCase)
                        ? new NodeParameterEditorDefinition(NodeParameterEditorKind.Enum, new[] { "CameraImagePath", "StationImage" }, true)
                        : NodeCatalog.ResolveParameterEditor(draft.NodeType, key);
                }), visualActions);
            var dynamicImageSource = visualWindow.EditSession.DraftNode.Parameters.First(x => x.Key == "ImageSourceKey");
            if (dynamicImageSource.EditorKind != NodeParameterEditorKind.Enum || !dynamicImageSource.EnumOptions.Contains("StationImage") ||
                !visualWindow.QuickActionIds.Contains("run-node") || !visualWindow.QuickActionIds.Contains("reset-image-sequence"))
                throw new InvalidOperationException("Detached node editor lost dynamic route selectors or contextual node actions.");
            visualWindow.Close();

            var source = new FlowNodeViewModel(NodeCatalog.CreateConfig("DelayNode"));
            using (var session = new NodeEditSession(source))
            {
                session.DraftNode.SetParameter("DelayMs", "250");
                if (!session.IsDirty || source.Get("DelayMs", string.Empty) != "100")
                    throw new InvalidOperationException("Node edit draft leaked into the source before Apply.");
                session.DiscardDraft();
                if (session.IsDirty || session.DraftNode.Get("DelayMs", string.Empty) != "100")
                    throw new InvalidOperationException("DiscardDraft did not restore the last applied node values.");
                session.DraftNode.SetParameter("DelayMs", "300");
                string applyError;
                if (!session.Apply(out applyError) || source.Get("DelayMs", string.Empty) != "300" || session.IsDirty || !session.HasAppliedChanges)
                    throw new InvalidOperationException("Node edit Apply failed: " + applyError);
                session.RestoreOpeningDraft();
                if (!session.IsDirty || session.DraftNode.Get("DelayMs", string.Empty) != "100")
                    throw new InvalidOperationException("RestoreOpeningDraft did not restore the opening snapshot as a draft.");
            }

            var specializedFactoryCalls = 0;
            var manager = new NodeEditorWindowManager();
            var editorExpectations = new[]
            {
                Tuple.Create("HalconProcedureNode", true),
                Tuple.Create("VisionProToolBlockNode", true),
                Tuple.Create("VisionMasterProcedureNode", true),
                Tuple.Create("CSharpScriptNode", true),
                Tuple.Create("CommunicationWriteNode", true),
                Tuple.Create("YoloDetectionNode", false),
                Tuple.Create("YoloSegmentationNode", false),
                Tuple.Create("YoloClassificationNode", false),
                Tuple.Create("YoloPoseNode", false),
                Tuple.Create("YoloObbNode", false),
                Tuple.Create("LimitJudgeNode", false)
            };
            foreach (var expectation in editorExpectations)
            {
                var configuredNode = new FlowNodeViewModel(NodeCatalog.CreateConfig(expectation.Item1));
                if (configuredNode.Parameters.Count == 0)
                    throw new InvalidOperationException(expectation.Item1 + " lost its predefined node parameters.");
                NodeSpecializedEditorOpener opener = new NodeSpecializedEditorOpener(delegate
                {
                    specializedFactoryCalls++;
                    return new System.Windows.Window();
                });
                var opened = manager.OpenOrActivate(configuredNode, null, opener);
                var parameterWindow = opened as NodeParameterEditorWindow;
                if (parameterWindow == null || parameterWindow.HasSpecializedEditorAction != expectation.Item2 || specializedFactoryCalls != 0)
                    throw new InvalidOperationException(expectation.Item1 + " did not preserve the parameter window as the primary editor.");
                if (!manager.TryClose(configuredNode.NodeId))
                    throw new InvalidOperationException(expectation.Item1 + " parameter window could not be closed by the editor manager.");
            }

            var trainedYolo = new FlowNodeViewModel(NodeCatalog.CreateConfig("YoloDetectionNode"));
            var trainedWindow = manager.OpenOrActivate(trainedYolo) as NodeParameterEditorWindow;
            if (trainedWindow == null || !manager.TryMergeExternalParameter(trainedYolo.NodeId, "ModelPath", "trained-model.onnx") ||
                trainedWindow.EditSession.DraftNode.Get("ModelPath", string.Empty) != "trained-model.onnx" || !trainedWindow.EditSession.IsDirty)
                throw new InvalidOperationException("External YOLO training result was not merged into the open parameter draft.");
            trainedWindow.EditSession.DiscardDraft();
            if (!manager.TryClose(trainedYolo.NodeId))
                throw new InvalidOperationException("YOLO parameter window could not be closed after external result merge.");

            Console.WriteLine("PASS NODE PARAMETER EDITORS: typed/dynamic values, isolated drafts, contextual actions, and parameter-first platform/script editing");
            return 0;
        }

        private static int TestRuntimeUi()
        {
            Func<double, bool> finite = value => !double.IsNaN(value) && !double.IsInfinity(value);

            var dialogConstructor = typeof(IndustrialConfirmDialog).GetConstructor(
                BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            var industrialDialog = dialogConstructor == null ? null : dialogConstructor.Invoke(null) as IndustrialConfirmDialog;
            var dialogPrimary = industrialDialog == null ? null : industrialDialog.FindName("PrimaryButton") as System.Windows.Controls.Button;
            var primaryBrush = dialogPrimary == null ? null : dialogPrimary.Background as System.Windows.Media.SolidColorBrush;
            if (industrialDialog == null || industrialDialog.WindowStyle != System.Windows.WindowStyle.None ||
                !industrialDialog.AllowsTransparency || industrialDialog.ShowInTaskbar ||
                industrialDialog.Width < 460 || industrialDialog.Width > 520 || industrialDialog.Height > 330 ||
                dialogPrimary == null || primaryBrush == null || primaryBrush.Color != System.Windows.Media.Color.FromRgb(14, 165, 233) ||
                industrialDialog.FindName("SecondaryButton") as System.Windows.Controls.Button == null ||
                industrialDialog.FindName("CancelButton") as System.Windows.Controls.Button == null ||
                !industrialDialog.Resources.Contains("DangerDialogButton"))
                throw new InvalidOperationException("Compact application-themed confirmation dialog is incomplete.");

            var defaults = RuntimeUiDefaults.CreateDefault();
            if (defaults == null || defaults.Pages == null || defaults.Pages.Count == 0 ||
                string.IsNullOrWhiteSpace(defaults.StartPageId) ||
                !defaults.Pages.Any(x => string.Equals(x.Id, defaults.StartPageId, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Runtime UI defaults did not create a valid start page.");
            var defaultPage = defaults.Pages[0];
            if (defaultPage.Controls == null || defaultPage.Controls.Count == 0 ||
                defaultPage.Controls.Any(x => x == null || string.IsNullOrWhiteSpace(x.Id) ||
                    !finite(x.X) || !finite(x.Y) || !finite(x.Width) || !finite(x.Height) || x.Width <= 0 || x.Height <= 0))
                throw new InvalidOperationException("Runtime UI defaults contain invalid controls or geometry.");

            var clone = defaults.Clone();
            if (clone == null || object.ReferenceEquals(clone, defaults) || object.ReferenceEquals(clone.Pages, defaults.Pages) ||
                object.ReferenceEquals(clone.Pages[0], defaults.Pages[0]) ||
                object.ReferenceEquals(clone.Pages[0].Controls, defaults.Pages[0].Controls) ||
                object.ReferenceEquals(clone.Pages[0].Controls[0], defaults.Pages[0].Controls[0]))
                throw new InvalidOperationException("Runtime UI Clone did not deep-copy the definition tree.");
            if (!clone.Pages.Select(x => x.Id).SequenceEqual(defaults.Pages.Select(x => x.Id)) ||
                !clone.Pages[0].Controls.Select(x => x.Id).SequenceEqual(defaults.Pages[0].Controls.Select(x => x.Id)))
                throw new InvalidOperationException("Runtime UI Clone did not preserve page/control identities.");
            var originalPageName = defaults.Pages[0].Name;
            var originalControlText = defaults.Pages[0].Controls[0].Text;
            clone.Pages[0].Name = "克隆页面";
            clone.Pages[0].Controls[0].Text = "克隆控件";
            clone.Pages.Add(new RuntimePageDefinition { Name = "克隆新增页面" });
            if (defaults.Pages.Count == clone.Pages.Count || defaults.Pages[0].Name != originalPageName ||
                defaults.Pages[0].Controls[0].Text != originalControlText)
                throw new InvalidOperationException("Mutating a cloned Runtime UI changed the source definition.");

            var invalid = new RuntimeUiDefinition
            {
                Name = " ",
                StartPageId = "MISSING_PAGE",
                Pages = new List<RuntimePageDefinition>
                {
                    new RuntimePageDefinition
                    {
                        Id = " ", Name = " ", DesignWidth = double.NaN, DesignHeight = 1,
                        Controls = new List<RuntimeControlDefinition>
                        {
                            new RuntimeControlDefinition
                            {
                                Id = " ", Name = " ", Type = " ", X = double.NaN, Y = double.NegativeInfinity,
                                Width = -1, Height = double.PositiveInfinity, FontSize = double.NaN,
                                Minimum = double.NaN, Maximum = double.NegativeInfinity, MaxRows = -1
                            },
                            new RuntimeControlDefinition { Id = "DUPLICATE", Width = 1, Height = 1 },
                            new RuntimeControlDefinition { Id = "DUPLICATE", Width = 1, Height = 1 }
                        }
                    }
                }
            };
            invalid.Normalize();
            var normalizedPage = invalid.Pages[0];
            if (string.IsNullOrWhiteSpace(invalid.Name) || string.IsNullOrWhiteSpace(normalizedPage.Id) ||
                !string.Equals(invalid.StartPageId, normalizedPage.Id, StringComparison.OrdinalIgnoreCase) ||
                !finite(normalizedPage.DesignWidth) || !finite(normalizedPage.DesignHeight) ||
                normalizedPage.DesignWidth < 320 || normalizedPage.DesignHeight < 240)
                throw new InvalidOperationException("Runtime UI Normalize did not repair the page definition.");
            if (normalizedPage.Controls.Select(x => x.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalizedPage.Controls.Count)
                throw new InvalidOperationException("Runtime UI Normalize did not repair empty or duplicate control IDs.");
            if (normalizedPage.Controls.Any(x => string.IsNullOrWhiteSpace(x.Id) || string.IsNullOrWhiteSpace(x.Type) ||
                !finite(x.X) || !finite(x.Y) || x.X < 0 || x.Y < 0 ||
                !finite(x.Width) || !finite(x.Height) || x.Width < 24 || x.Height < 20 ||
                !finite(x.FontSize) || x.FontSize < 6 || !finite(x.Minimum) || !finite(x.Maximum) ||
                x.Maximum <= x.Minimum || x.MaxRows <= 0))
                throw new InvalidOperationException("Runtime UI Normalize left invalid control geometry or ranges.");

            const string password = "RuntimeUi#2026";
            var projectPath = Path.Combine(Path.GetTempPath(), "VisionFlowRuntimeUi_" + Guid.NewGuid().ToString("N") + ".vfsproj");
            try
            {
                var roundTripUi = defaults.Clone();
                roundTripUi.Name = "运行画面往返";
                roundTripUi.Pages[0].Name = "主界面-中文";
                roundTripUi.Pages[0].Controls.Add(new RuntimeControlDefinition
                {
                    Name = "结果表格", Type = RuntimeControlTypes.DataGrid, Title = "检测明细",
                    BindingKey = "YOLO目标检测.Detections", Options = "ClassName,Score,X,Y,Width,Height",
                    X = 120, Y = 240, Width = 680, Height = 360, ZIndex = 42, MaxRows = 37
                });
                var project = new ProjectDocument { ProjectName = "RuntimeUiRoundTrip", RuntimeUi = roundTripUi };
                ProjectDataStore.Save(project, projectPath, password);
                var restored = ProjectDataStore.Load(projectPath, password);
                if (restored == null || restored.RuntimeUi == null) throw new InvalidOperationException("ProjectDataStore lost RuntimeUi.");
                restored.RuntimeUi.Normalize();
                var restoredGrid = restored.RuntimeUi.Pages.SelectMany(x => x.Controls).FirstOrDefault(x => x.Name == "结果表格");
                if (restored.RuntimeUi.Name != "运行画面往返" || restored.RuntimeUi.Pages[0].Name != "主界面-中文" ||
                    restoredGrid == null || restoredGrid.Type != RuntimeControlTypes.DataGrid ||
                    restoredGrid.BindingKey != "YOLO目标检测.Detections" || restoredGrid.Options != "ClassName,Score,X,Y,Width,Height" ||
                    restoredGrid.X != 120 || restoredGrid.Y != 240 || restoredGrid.Width != 680 || restoredGrid.Height != 360 ||
                    restoredGrid.ZIndex != 42 || restoredGrid.MaxRows != 37)
                    throw new InvalidOperationException("ProjectDataStore RuntimeUi roundtrip mismatch.");
            }
            finally
            {
                if (File.Exists(projectPath)) File.Delete(projectPath);
            }

            using (var visionMaster = new FakeVisionMaster())
            using (var visionPro = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry())
            using (var communications = new CommunicationRegistry())
            {
                var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                var logToken = "runtime-file-log-" + Guid.NewGuid().ToString("N");
                var logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RunData", "Logs", "VisionFlowStudio_" + DateTime.Now.ToString("yyyyMMdd") + ".log");
                model.ReportApplicationLog("TEST", logToken);
                var logWatch = Stopwatch.StartNew();
                string persistedLogLine = null;
                while (logWatch.ElapsedMilliseconds < 2000 && persistedLogLine == null)
                {
                    if (File.Exists(logPath))
                    {
                        using (var logStream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        using (var logReader = new StreamReader(logStream))
                        {
                            string line;
                            while ((line = logReader.ReadLine()) != null)
                            {
                                if (line.Contains(logToken)) persistedLogLine = line;
                            }
                        }
                    }
                    if (persistedLogLine == null) Thread.Sleep(20);
                }
                if (persistedLogLine == null || !persistedLogLine.StartsWith(DateTime.Now.ToString("yyyy-MM-dd"), StringComparison.Ordinal) ||
                    !persistedLogLine.Contains("[TEST]"))
                    throw new InvalidOperationException("Runtime log entry was not persisted to the daily RunData log file.");
                if (model.FlowSteps.Count == 0) throw new InvalidOperationException("Default flow must contain a node for delete/undo verification.");
                var originalNodeCount = model.FlowSteps.Count;
                var deletedIndex = Math.Min(1, originalNodeCount - 1);
                var deletedNode = model.FlowSteps[deletedIndex];
                var deletedNodeId = deletedNode.NodeId;
                model.SelectedNode = deletedNode;
                model.DeleteNodeConfirmation = delegate { return false; };
                model.DeleteNodeCommand.Execute(null);
                if (model.FlowSteps.Count != originalNodeCount)
                    throw new InvalidOperationException("Cancelled node deletion changed the flow.");
                model.DeleteNodeConfirmation = delegate { return true; };
                model.DeleteNodeCommand.Execute(null);
                if (model.FlowSteps.Count != originalNodeCount - 1 || !model.UndoDeleteNodeCommand.CanExecute(null))
                    throw new InvalidOperationException("Confirmed node deletion or undo availability mismatch.");
                model.UndoDeleteNodeCommand.Execute(null);
                if (model.FlowSteps.Count != originalNodeCount || model.FlowSteps[deletedIndex].NodeId != deletedNodeId ||
                    !object.ReferenceEquals(model.SelectedNode, model.FlowSteps[deletedIndex]))
                    throw new InvalidOperationException("Undo deletion did not restore node order, identity and selection.");
                model.DeleteNodeConfirmation = null;
                var originalFlowCount = model.StationFlows.Count;
                model.NewStationRecipeFlow();
                if (model.StationFlows.Count != originalFlowCount + 1 || model.ImageDocuments.Count != model.StationFlows.Count ||
                    model.AvailableRuntimeImageBindings.Count != model.ImageDocuments.Count + 1 ||
                    model.AvailableRuntimeImageBindings.Any(x => x == null || !x.Key.StartsWith("$Image.", StringComparison.OrdinalIgnoreCase)) ||
                    model.AvailableRuntimeImageBindings.Skip(1).Any(x => string.IsNullOrWhiteSpace(x.Display) || x.Display.IndexOf("/", StringComparison.Ordinal) < 0))
                    throw new InvalidOperationException("Runtime image bindings did not enumerate every station/recipe/flow image document.");
                model.FlowSteps.Clear();
                var valueNode = FlowNodeViewModel.Create("运行值", "SetValueNode", "数据", "Common", "Key", "MeasuredValue", "Value", "42");
                var judgeNode = FlowNodeViewModel.Create("运行判定", "LimitJudgeNode", "判定", "Common", "InputKey", "$Operator.Target", "Min", "42", "Max", "42");
                model.FlowSteps.Add(valueNode);
                model.FlowSteps.Add(judgeNode);
                model.SetRuntimeOperatorValue("$Operator.Target", 42d);
                model.RunAllCommand.Execute(null);
                WaitUntil(() => model.RuntimeCycleId == 1, 3000, "Runtime cycle snapshot was not committed.");
                if (model.RuntimeTotalCount != 1 || model.RuntimeOkCount != 1 || model.RuntimeNgCount != 0 ||
                    Convert.ToDouble(model.ResolveRuntimeValue("运行值.MeasuredValue"), System.Globalization.CultureInfo.InvariantCulture) != 42d ||
                    Convert.ToDouble(model.ResolveRuntimeValue(valueNode.NodeId + ".MeasuredValue"), System.Globalization.CultureInfo.InvariantCulture) != 42d ||
                    Convert.ToDouble(model.ResolveRuntimeValue("$Operator.Target"), System.Globalization.CultureInfo.InvariantCulture) != 42d ||
                    !string.Equals(Convert.ToString(model.ResolveRuntimeValue(judgeNode.NodeId + ".Status")), "Ok", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Runtime cycle snapshot, operator binding, node output or OK statistics mismatch.");
                var firstImageSnapshot = model.ResolveRuntimeImageDocument("$Image.Active");
                if (firstImageSnapshot == null || object.ReferenceEquals(firstImageSnapshot, model.SelectedImageDocument) || firstImageSnapshot.ResultState != "OK")
                    throw new InvalidOperationException("Runtime image/result snapshot was not isolated from the live debug document.");

                model.SetRuntimeOperatorValue("$Operator.Target", 0d);
                model.RunAllCommand.Execute(null);
                WaitUntil(() => model.RuntimeCycleId == 2, 3000, "Second runtime cycle snapshot was not committed.");
                var secondImageSnapshot = model.ResolveRuntimeImageDocument("$Image.Active");
                if (model.RuntimeTotalCount != 2 || model.RuntimeOkCount != 1 || model.RuntimeNgCount != 1 ||
                    secondImageSnapshot == null || object.ReferenceEquals(secondImageSnapshot, firstImageSnapshot) || secondImageSnapshot.ResultState != "NG")
                    throw new InvalidOperationException("Runtime NG statistics or second atomic image/result snapshot mismatch.");
                var boundFlowDocument = model.SelectedImageDocument;
                var runtimeImagePath = Path.Combine(Path.GetTempPath(), "VisionFlowRuntimeImage_" + Guid.NewGuid().ToString("N") + ".png");
                try
                {
                    var pixels = new byte[] { 20, 40, 80, 30, 60, 120, 40, 80, 160, 50, 100, 200 };
                    var bitmap = System.Windows.Media.Imaging.BitmapSource.Create(2, 2, 96, 96,
                        System.Windows.Media.PixelFormats.Bgr24, null, pixels, 6);
                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                    using (var stream = File.Create(runtimeImagePath)) encoder.Save(stream);

                    model.FlowSteps.Clear();
                    model.FlowSteps.Add(FlowNodeViewModel.Create("HALCON流程图像", "HalconProcedureNode", "算法", "HALCON",
                        "ProcedurePath", "fake.hdvp", "ImagePath", runtimeImagePath, "ImageSourceKey", "ImagePath"));
                    model.RunAllCommand.Execute(null);
                    WaitUntil(() => model.RuntimeCycleId == 3, 3000, "Visual flow runtime snapshot was not committed.");
                    var boundSnapshot = model.ResolveRuntimeImageDocument("$Image." + boundFlowDocument.Key);
                    if (boundSnapshot == null || boundSnapshot.Source == null || boundSnapshot.Source.PixelWidth != 2 || boundSnapshot.Source.PixelHeight != 1)
                        throw new InvalidOperationException("The executed flow did not promote the visual-node result image to the live flow preview.");
                    var halconOutputBinding = model.AvailableRuntimeImageBindings.FirstOrDefault(x =>
                        x.Display.IndexOf("HALCON流程图像", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        x.Display.EndsWith("/ ResultImage", StringComparison.OrdinalIgnoreCase));
                    var halconOutputSnapshot = halconOutputBinding == null ? null : model.ResolveRuntimeImageDocument(halconOutputBinding.Key);
                    if (halconOutputBinding == null || halconOutputSnapshot == null || halconOutputSnapshot.Source == null ||
                        halconOutputSnapshot.Source.PixelWidth != 2 || halconOutputSnapshot.Source.PixelHeight != 1)
                        throw new InvalidOperationException("The runtime image bindings did not enumerate and publish the HALCON iconic output image.");
                    var imagePresenter = new RuntimeControlPresenter(new RuntimeControlDefinition
                    {
                        Type = RuntimeControlTypes.Image, BindingKey = "$Image." + boundFlowDocument.Key,
                        Width = 320, Height = 200
                    }, model, false);
                    imagePresenter.Refresh();
                    var imageViewerField = typeof(RuntimeControlPresenter).GetField("_imageViewer", BindingFlags.Instance | BindingFlags.NonPublic);
                    var boundViewer = imageViewerField == null ? null : imageViewerField.GetValue(imagePresenter) as VisionImageViewer;
                    if (boundViewer == null || boundViewer.Source == null)
                        throw new InvalidOperationException("The runtime image presenter did not refresh from the executed flow image binding.");
                }
                finally
                {
                    if (File.Exists(runtimeImagePath)) File.Delete(runtimeImagePath);
                }
                var productionFlows = model.StationFlows
                    .Where(x => x.Enabled && string.Equals(x.RecipeName, model.RecipeName, StringComparison.OrdinalIgnoreCase))
                    .Where(x => !model.Stations.Any(s => string.Equals(s.Name, x.StationName, StringComparison.OrdinalIgnoreCase) && !s.Enabled))
                    .ToList();
                if (productionFlows.Count < 2) throw new InvalidOperationException("Production run test requires multiple enabled flows.");
                var productionCycleStart = model.RuntimeCycleId;
                model.RunProductionOnceCommand.Execute(null);
                WaitUntil(() => !model.IsBusy && model.RuntimeCycleId == productionCycleStart + productionFlows.Count, 5000,
                    "Production single-run did not execute every enabled flow in the current recipe.");
                if (!model.ResultMessage.Contains("共 " + productionFlows.Count))
                    throw new InvalidOperationException("Production single-run did not publish an all-flow summary.");
                var controlTypes = typeof(RuntimeControlTypes).GetFields(BindingFlags.Public | BindingFlags.Static)
                    .Where(x => x.FieldType == typeof(string) && x.IsLiteral)
                    .Select(x => Convert.ToString(x.GetRawConstantValue()))
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (controlTypes.Length < 16) throw new InvalidOperationException("Runtime control whitelist is unexpectedly incomplete.");
                foreach (var controlType in controlTypes)
                {
                    var element = RuntimeControlPresenter.Create(new RuntimeControlDefinition
                    {
                        Name = controlType, Type = controlType, Title = controlType, BindingKey = "$System.ResultState",
                        Width = 320, Height = 160
                    }, model, true);
                    if (element == null) throw new InvalidOperationException("Runtime control presenter returned null for: " + controlType);
                    element.Measure(new System.Windows.Size(320, 160));
                }
                var unknown = RuntimeControlPresenter.Create(new RuntimeControlDefinition
                {
                    Name = "未来控件", Type = "FutureWidget.Unknown", Width = 240, Height = 80
                }, model, true);
                if (unknown == null) throw new InvalidOperationException("Unknown runtime control type crashed instead of using a placeholder.");

                RuntimeDashboardDesignerWindow designer = null;
                RuntimeDashboardWindow dashboard = null;
                try
                {
                    designer = new RuntimeDashboardDesignerWindow(model);
                    if (designer.Content == null || designer.WorkingDefinition == null)
                        throw new InvalidOperationException("Runtime dashboard designer did not initialize its content/working definition.");
                    var originalPageCount = designer.WorkingDefinition.Pages.Count;
                    var addedPage = designer.AddPage();
                    if (addedPage == null || designer.WorkingDefinition.Pages.Count != originalPageCount + 1 || !object.ReferenceEquals(designer.SelectedPage, addedPage))
                        throw new InvalidOperationException("New runtime page did not refresh and become the selected page immediately.");
                    var imageControl = designer.AddControl(RuntimeControlTypes.Image);
                    var bindingEditorField = typeof(RuntimeDashboardDesignerWindow).GetField("_bindingEditor", BindingFlags.Instance | BindingFlags.NonPublic);
                    var bindingEditor = bindingEditorField == null ? null : bindingEditorField.GetValue(designer) as System.Windows.Controls.ComboBox;
                    var imageBindingItems = bindingEditor == null || bindingEditor.ItemsSource == null ? new object[0] : bindingEditor.ItemsSource.Cast<object>().ToArray();
                    if (imageControl == null || imageBindingItems.Length != model.AvailableRuntimeImageBindings.Count ||
                        imageBindingItems.Any(x => !(x is RuntimeBindingOption)) || imageBindingItems.Cast<RuntimeBindingOption>().Any(x => !x.Key.StartsWith("$Image.", StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Image control binding editor exposed non-image data or omitted flow images.");
                    var movable = designer.AddControl(RuntimeControlTypes.Label);
                    if (movable == null || bindingEditor == null || bindingEditor.ItemsSource == null ||
                        !bindingEditor.ItemsSource.Cast<object>().OfType<string>().Any(x => string.Equals(x, "$System.ResultState", StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("Designer failed to restore general bindings for a non-image control.");
                    var oldWidth = movable.Width;
                    var oldHeight = movable.Height;
                    designer.ResizeSelected(120, 60);
                    if (movable.Width <= oldWidth || movable.Height <= oldHeight)
                        throw new InvalidOperationException("Positive resize delta made the runtime control smaller.");
                    var oldX = movable.X;
                    var oldY = movable.Y;
                    designer.MoveSelected(45, 35);
                    if (movable.X <= oldX || movable.Y <= oldY)
                        throw new InvalidOperationException("Runtime control position did not move with positive drag delta.");
                    var canvasField = typeof(RuntimeDashboardDesignerWindow).GetField("_canvas", BindingFlags.Instance | BindingFlags.NonPublic);
                    var designCanvas = canvasField == null ? null : canvasField.GetValue(designer) as System.Windows.Controls.Canvas;
                    var designFrame = designCanvas == null ? null : designCanvas.Children.Cast<System.Windows.UIElement>().OfType<System.Windows.FrameworkElement>().FirstOrDefault(x => object.ReferenceEquals(x.Tag, movable));
                    var designGrid = designFrame as System.Windows.Controls.Grid;
                    if (designGrid == null || designGrid.Background == null)
                        throw new InvalidOperationException("Designer control frame is not hit-testable across its transparent body.");
                    var down = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Left)
                    {
                        RoutedEvent = System.Windows.UIElement.PreviewMouseLeftButtonDownEvent,
                        Source = designFrame
                    };
                    designFrame.RaiseEvent(down);
                    System.Windows.Input.Mouse.Capture(null);
                    if (!designCanvas.Children.Contains(designFrame))
                        throw new InvalidOperationException("Selecting a runtime control rebuilt the visual and broke mouse capture.");
                    var resizeThumb = ((System.Windows.Controls.Grid)designFrame).Children.OfType<System.Windows.Controls.Primitives.Thumb>().FirstOrDefault();
                    if (resizeThumb == null) throw new InvalidOperationException("Selected runtime control did not expose a resize handle.");
                    var eventWidth = movable.Width;
                    var eventHeight = movable.Height;
                    resizeThumb.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(80, 40)
                    {
                        RoutedEvent = System.Windows.Controls.Primitives.Thumb.DragDeltaEvent,
                        Source = resizeThumb
                    });
                    if (!designCanvas.Children.Contains(designFrame) || movable.Width <= eventWidth || movable.Height <= eventHeight)
                        throw new InvalidOperationException("Interactive resize rebuilt the control or reversed a positive drag delta.");
                    var adaptive = RuntimeControlPresenter.Create(new RuntimeControlDefinition
                    {
                        Type = RuntimeControlTypes.Status, Title = "很长的检测状态标题", Text = "VERY LONG RESULT TEXT THAT MUST FIT",
                        FontSize = 72, Width = 140, Height = 42, ShowTitle = true
                    }, model, true);
                    adaptive.Measure(new System.Windows.Size(140, 42));
                    adaptive.Arrange(new System.Windows.Rect(0, 0, 140, 42));
                    var adaptivePresenter = adaptive as RuntimeControlPresenter;
                    var adaptiveDock = adaptivePresenter == null ? null : adaptivePresenter.Content as System.Windows.Controls.DockPanel;
                    var adaptiveTitle = adaptiveDock == null ? null : adaptiveDock.Children.OfType<System.Windows.Controls.TextBlock>().FirstOrDefault();
                    var adaptiveBody = adaptiveDock == null ? null : adaptiveDock.Children.OfType<System.Windows.Controls.Border>().LastOrDefault();
                    if (adaptive.DesiredSize.Width > 140.01 || adaptive.DesiredSize.Height > 42.01 || adaptiveTitle == null || adaptiveTitle.FontSize > 16.01 ||
                        adaptiveBody == null || !(adaptiveBody.Child is System.Windows.Controls.Viewbox))
                        throw new InvalidOperationException("Adaptive runtime text/title layout exceeded bounds or did not install a downscale host.");
                    var canEditParameters = false;
                    var protectedPresenter = new RuntimeControlPresenter(new RuntimeControlDefinition
                    {
                        Type = "NumericInput", BindingKey = "$Operator.Exposure", Text = "100",
                        Width = 160, Height = 42, ShowTitle = false
                    }, model, false, null, () => canEditParameters);
                    var protectedInputField = typeof(RuntimeControlPresenter).GetField("_textInput", BindingFlags.Instance | BindingFlags.NonPublic);
                    var protectedInput = protectedInputField == null ? null : protectedInputField.GetValue(protectedPresenter) as System.Windows.Controls.TextBox;
                    if (protectedInput == null || !protectedInput.IsReadOnly)
                        throw new InvalidOperationException("Operator runtime parameter was not read-only.");
                    canEditParameters = true;
                    protectedPresenter.RefreshAccessState();
                    if (protectedInput.IsReadOnly)
                        throw new InvalidOperationException("Engineer runtime parameter did not unlock.");

                    if (SystemResourceMonitor.Classify(60.0) != ResourceUsageLevel.Normal ||
                        SystemResourceMonitor.Classify(60.1) != ResourceUsageLevel.Warning ||
                        SystemResourceMonitor.Classify(85.0) != ResourceUsageLevel.Warning ||
                        SystemResourceMonitor.Classify(85.1) != ResourceUsageLevel.Critical)
                        throw new InvalidOperationException("CPU/memory warning thresholds are incorrect.");
                    double sampledCpu;
                    double sampledMemory;
                    var resourceMonitor = new SystemResourceMonitor();
                    if (!resourceMonitor.TrySample(out sampledCpu, out sampledMemory) || sampledCpu < 0 || sampledCpu > 100 || sampledMemory < 0 || sampledMemory > 100)
                        throw new InvalidOperationException("System resource monitor returned an invalid sample.");

                    designer.ApplyChanges();
                    var runtimeAccessSettings = new ApplicationSettings { RuntimeAccessControlEnabled = true };
                    runtimeAccessSettings.SetRuntimePassword(RuntimeAccessRole.Administrator, "runtime-admin");
                    dashboard = new RuntimeDashboardWindow(model, runtimeAccessSettings);                    if (dashboard.Content == null)
                        throw new InvalidOperationException("Runtime dashboard window did not initialize its content.");
                    var accessButtonField = typeof(RuntimeDashboardWindow).GetField("_accessButton", BindingFlags.Instance | BindingFlags.NonPublic);
                    var accessButton = accessButtonField == null ? null : accessButtonField.GetValue(dashboard) as System.Windows.Controls.Button;
                    if (accessButton == null || accessButton.Visibility != System.Windows.Visibility.Visible ||
                        !string.Equals(Convert.ToString(accessButton.Content), "操作员 · 权限解锁", StringComparison.Ordinal))
                        throw new InvalidOperationException("Runtime access button did not initialize its operator label and visible state.");
                    var closePromptQueuedField = typeof(RuntimeDashboardWindow).GetField("_closePromptQueued", BindingFlags.Instance | BindingFlags.NonPublic);
                    var refreshTimerField = typeof(RuntimeDashboardWindow).GetField("_refreshTimer", BindingFlags.Instance | BindingFlags.NonPublic);
                    var refreshTimer = refreshTimerField == null ? null : refreshTimerField.GetValue(dashboard) as System.Windows.Threading.DispatcherTimer;
                    if (closePromptQueuedField == null || refreshTimer == null)
                        throw new InvalidOperationException("Runtime dashboard close-protection infrastructure was not initialized.");
                    closePromptQueuedField.SetValue(dashboard, true);
                    dashboard.Close();
                    closePromptQueuedField.SetValue(dashboard, false);
                    if (!refreshTimer.IsEnabled)
                        throw new InvalidOperationException("Operator window close bypassed runtime access control.");
                    var refreshButtons = typeof(RuntimeDashboardWindow).GetMethod("RefreshCommandButtonStates", BindingFlags.Instance | BindingFlags.NonPublic);
                    var singleButtonField = typeof(RuntimeDashboardWindow).GetField("_singleRunButton", BindingFlags.Instance | BindingFlags.NonPublic);
                    var continuousButtonField = typeof(RuntimeDashboardWindow).GetField("_continuousRunButton", BindingFlags.Instance | BindingFlags.NonPublic);
                    var communicationButtonField = typeof(RuntimeDashboardWindow).GetField("_communicationRunButton", BindingFlags.Instance | BindingFlags.NonPublic);
                    var stopButtonField = typeof(RuntimeDashboardWindow).GetField("_stopButton", BindingFlags.Instance | BindingFlags.NonPublic);
                    var busyStateField = typeof(MainViewModel).GetField("_isBusy", BindingFlags.Instance | BindingFlags.NonPublic);
                    var continuousStateField = typeof(MainViewModel).GetField("_isContinuousRunning", BindingFlags.Instance | BindingFlags.NonPublic);
                    var communicationStateField = typeof(MainViewModel).GetField("_isCommunicationTriggerRunning", BindingFlags.Instance | BindingFlags.NonPublic);
                    var singleButton = singleButtonField == null ? null : singleButtonField.GetValue(dashboard) as System.Windows.Controls.Button;
                    var continuousButton = continuousButtonField == null ? null : continuousButtonField.GetValue(dashboard) as System.Windows.Controls.Button;
                    var communicationButton = communicationButtonField == null ? null : communicationButtonField.GetValue(dashboard) as System.Windows.Controls.Button;
                    var stopButton = stopButtonField == null ? null : stopButtonField.GetValue(dashboard) as System.Windows.Controls.Button;
                    if (refreshButtons == null || singleButton == null || continuousButton == null || communicationButton == null || stopButton == null ||
                        busyStateField == null || continuousStateField == null || communicationStateField == null)
                        throw new InvalidOperationException("Runtime command button state infrastructure was not initialized.");
                    Func<System.Windows.Controls.Button, string> buttonColor = button =>
                    {
                        var brush = button.Background as System.Windows.Media.SolidColorBrush;
                        return brush == null ? string.Empty : brush.Color.ToString();
                    };
                    try
                    {
                        busyStateField.SetValue(model, true);
                        continuousStateField.SetValue(model, false);
                        communicationStateField.SetValue(model, false);
                        refreshButtons.Invoke(dashboard, null);
                        if (!string.Equals(buttonColor(singleButton), "#FF0284C7", StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(buttonColor(stopButton), "#FFDC2626", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Single-run or stop button did not show its active background.");

                        continuousStateField.SetValue(model, true);
                        refreshButtons.Invoke(dashboard, null);
                        if (!string.Equals(buttonColor(continuousButton), "#FF059669", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Continuous-run button did not show its active background.");

                        continuousStateField.SetValue(model, false);
                        communicationStateField.SetValue(model, true);
                        refreshButtons.Invoke(dashboard, null);
                        if (!string.Equals(buttonColor(communicationButton), "#FFD97706", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Communication-trigger button did not show its active background.");
                    }
                    finally
                    {
                        busyStateField.SetValue(model, false);
                        continuousStateField.SetValue(model, false);
                        communicationStateField.SetValue(model, false);
                        refreshButtons.Invoke(dashboard, null);
                    }
                    var navigationPresenter = new RuntimeControlPresenter(new RuntimeControlDefinition
                    {
                        Type = RuntimeControlTypes.Button, Text = "切换到页面2", Command = "Navigate:" + addedPage.Id,
                        Width = 180, Height = 60, ShowTitle = false
                    }, model, false, dashboard.ExecuteRuntimeCommand);
                    var navigationButton = navigationPresenter.Content as System.Windows.Controls.Button;
                    if (navigationButton == null) throw new InvalidOperationException("Navigation button presenter did not create a clickable button.");
                    navigationButton.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    if (dashboard.SelectedPage == null || dashboard.SelectedPage.Id != addedPage.Id)
                        throw new InvalidOperationException("Runtime button did not navigate to the configured page.");
                    if (!dashboard.ExecuteRuntimeCommand("NavigateHome") || dashboard.SelectedPage == null || dashboard.SelectedPage.Id != designer.WorkingDefinition.StartPageId)
                        throw new InvalidOperationException("Runtime NavigateHome command did not return to the start page.");
                    if (!dashboard.ExecuteRuntimeCommand("NextPage") || dashboard.SelectedPage == null || dashboard.SelectedPage.Id == designer.WorkingDefinition.StartPageId)
                        throw new InvalidOperationException("Runtime NextPage command did not change pages.");
                }
                finally
                {
                    if (dashboard != null)
                    {
                        var closeAuthorizedField = typeof(RuntimeDashboardWindow).GetField("_closeAuthorized", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (closeAuthorizedField != null) closeAuthorizedField.SetValue(dashboard, true);
                        dashboard.Close();
                    }
                    if (designer != null) designer.Close();
                }
            }

            Console.WriteLine("PASS RUNTIME UI: daily UTF-8 RunData file logging; compact application-themed confirmation dialog; defaults; confirmed node delete/cancel/undo restore; deep clone; normalization; encrypted project roundtrip; atomic cycle bindings/images/statistics; visual-flow image refresh; all-flow image-only bindings; operator parameter lock/unlock and initial access label; CPU-memory thresholds; active command-button colors; hit-test/move/resize/page navigation/adaptive text; whitelist/unknown presenters; STA designer/dashboard windows");
            return 0;
        }
        private static int TestAiFlowPlanCompiler()
        {
            var plan = new AiFlowPlan
            {
                Summary = "定位引导流程",
                Operation = "replace",
                Cameras = new List<AiResourcePlan>
                {
                    new AiResourcePlan { Name = "CAM_01", Properties = new List<AiPropertyPlan>
                    {
                        new AiPropertyPlan { Key = "Vendor", Value = "Hikrobot" },
                        new AiPropertyPlan { Key = "TriggerMode", Value = "On" },
                        new AiPropertyPlan { Key = "TriggerSource", Value = "Line0" }
                    }}
                },
                Communications = new List<AiResourcePlan>
                {
                    new AiResourcePlan { Name = "PLC_01", Properties = new List<AiPropertyPlan>
                    {
                        new AiPropertyPlan { Key = "Protocol", Value = "Siemens S7Net" },
                        new AiPropertyPlan { Key = "PlcModel", Value = "S1200" },
                        new AiPropertyPlan { Key = "Host", Value = "192.168.0.10" }
                    }}
                },
                Nodes = new List<AiFlowNodePlan>
                {
                    new AiFlowNodePlan { NodeType = "CameraGrabNode", NodeName = "采集定位图像", Enabled = true, TimeoutMs = 30000, OnError = "StopFlow", Parameters = new List<AiPropertyPlan>
                    {
                        new AiPropertyPlan { Key = "CameraName", Value = "CAM_01" },
                        new AiPropertyPlan { Key = "TriggerMode", Value = "On" },
                        new AiPropertyPlan { Key = "TriggerSource", Value = "Line0" }
                    }},
                    new AiFlowNodePlan { NodeType = "VisionProToolBlockNode", NodeName = "定位算法", Enabled = true, TimeoutMs = 5000, OnError = "StopFlow", Parameters = new List<AiPropertyPlan>
                    {
                        new AiPropertyPlan { Key = "ToolBlockPath", Value = "" },
                        new AiPropertyPlan { Key = "ImageSourceKey", Value = "采集定位图像.CameraImagePath" }
                    }},
                    new AiFlowNodePlan { NodeType = "CommunicationWriteNode", NodeName = "写入XYR", Enabled = true, TimeoutMs = 3000, OnError = "StopFlow", Parameters = new List<AiPropertyPlan>
                    {
                        new AiPropertyPlan { Key = "Channel", Value = "PLC_01" },
                        new AiPropertyPlan { Key = "WriteCount", Value = "3" },
                        new AiPropertyPlan { Key = "Write0.Enabled", Value = "True" }, new AiPropertyPlan { Key = "Write0.Address", Value = "DB1.0" }, new AiPropertyPlan { Key = "Write0.SourceKey", Value = "定位算法.X" }, new AiPropertyPlan { Key = "Write0.DataType", Value = "Float" },
                        new AiPropertyPlan { Key = "Write1.Enabled", Value = "True" }, new AiPropertyPlan { Key = "Write1.Address", Value = "DB1.4" }, new AiPropertyPlan { Key = "Write1.SourceKey", Value = "定位算法.Y" }, new AiPropertyPlan { Key = "Write1.DataType", Value = "Float" },
                        new AiPropertyPlan { Key = "Write2.Enabled", Value = "True" }, new AiPropertyPlan { Key = "Write2.Address", Value = "DB1.8" }, new AiPropertyPlan { Key = "Write2.SourceKey", Value = "定位算法.R" }, new AiPropertyPlan { Key = "Write2.DataType", Value = "Float" }
                    }}
                }
            };
            var compiled = AiFlowPlanCompiler.Compile(plan, new CameraDefinition[0], new CommunicationDefinition[0], "Station_01");
            if (!compiled.IsValid || compiled.Nodes.Count != 3 || compiled.Cameras.Count != 1 || compiled.Communications.Count != 1) throw new InvalidOperationException("AI flow plan did not compile expected resources and nodes: " + string.Join(" | ", compiled.Errors));
            if (compiled.Cameras[0].TriggerMode != "On" || compiled.Cameras[0].TriggerSource != "Line0") throw new InvalidOperationException("AI camera hard-trigger properties were not compiled.");
            var communicationNode = compiled.Nodes.Single(x => x.NodeType == "CommunicationWriteNode");
            if (!communicationNode.Parameters.Any(x => x.Key == "Write2.SourceKey" && x.Value == "定位算法.R")) throw new InvalidOperationException("AI multi-write mappings were not compiled.");
            var preserved = AiFlowPlanCompiler.Compile(new AiFlowPlan
            {
                Cameras = new List<AiResourcePlan> { new AiResourcePlan { Name = "CAM_KEEP", Properties = new List<AiPropertyPlan> { new AiPropertyPlan { Key = "DeviceId", Value = "" } } } },
                Communications = new List<AiResourcePlan> { new AiResourcePlan { Name = "PLC_KEEP", Properties = new List<AiPropertyPlan> { new AiPropertyPlan { Key = "Host", Value = "" } } } }
            }, new[] { new CameraDefinition { Name = "CAM_KEEP", StationName = "Station_01", DeviceId = "SN-KEEP" } }, new[] { new CommunicationDefinition { Name = "PLC_KEEP", Host = "192.168.1.20" } }, "Station_01");
            if (preserved.Cameras.Single().DeviceId != "SN-KEEP" || preserved.Communications.Single().Host != "192.168.1.20") throw new InvalidOperationException("AI blank values erased existing device identity or host configuration.");

            var invalid = new AiFlowPlan { Nodes = new List<AiFlowNodePlan> { new AiFlowNodePlan { NodeType = "CameraGrabNode", NodeName = "非法节点", Parameters = new List<AiPropertyPlan> { new AiPropertyPlan { Key = "DangerousParameter", Value = "1" } } } } };
            var rejected = AiFlowPlanCompiler.Compile(invalid, new CameraDefinition[0], new CommunicationDefinition[0], "Station_01");
            if (rejected.IsValid || !rejected.Errors.Any(x => x.IndexOf("DangerousParameter", StringComparison.OrdinalIgnoreCase) >= 0)) throw new InvalidOperationException("AI parameter allow-list did not reject an unknown parameter.");
            var rejectedPreview = rejected.ToPreviewText();
            if (rejectedPreview.IndexOf("错误（必须修正后才能应用）", StringComparison.Ordinal) < 0 || rejectedPreview.IndexOf("错误（必须修正后才能应用）", StringComparison.Ordinal) > rejectedPreview.IndexOf("流程节点", StringComparison.Ordinal)) throw new InvalidOperationException("AI validation errors are not shown before the generated node preview.");

            var halconPlan = new AiHalconProcedurePlan
            {
                Summary = "阈值分割草稿", ProcedureName = "AiThreshold",
                InputIconic = new List<AiHalconParameterPlan> { new AiHalconParameterPlan { Name = "Image", Dimension = 0 } },
                OutputIconic = new List<AiHalconParameterPlan> { new AiHalconParameterPlan { Name = "ResultRegion", Dimension = 0 } },
                InputControl = new List<AiHalconParameterPlan> { new AiHalconParameterPlan { Name = "MinGray", Dimension = 0, DefaultValue = "100" } },
                OutputControl = new List<AiHalconParameterPlan> { new AiHalconParameterPlan { Name = "IsOK", Dimension = 0 }, new AiHalconParameterPlan { Name = "Area", Dimension = 0 } },
                BodyLines = new List<string> { "* AI 草稿", "IsOK := false", "threshold (Image, ResultRegion, MinGray, 255)", "area_center (ResultRegion, Area, Row, Column)", "IsOK := Area > 0" }
            };
            var halconCompiled = AiHalconProcedureCompiler.Compile(halconPlan);
            if (halconCompiled.Errors.Count != 0 || string.IsNullOrWhiteSpace(halconCompiled.Xml) || !halconCompiled.Xml.Contains("<procedure name=\"AiThreshold\">") || !halconCompiled.Xml.Contains("<io>")) throw new InvalidOperationException("AI HALCON plan did not compile to the expected HDVP XML: " + string.Join(" | ", halconCompiled.Errors));
            var halconDocument = XDocument.Parse(halconCompiled.Xml);
            if ((string)halconDocument.Descendants("procedure").First().Attribute("name") != "AiThreshold" || halconDocument.Descendants("body").Elements("l").Count() != 4) throw new InvalidOperationException("Generated HDVP XML structure mismatch.");
            var unsafeHalcon = new AiHalconProcedurePlan
            {
                ProcedureName = "UnsafeWrite", InputIconic = new List<AiHalconParameterPlan> { new AiHalconParameterPlan { Name = "Image" } },
                OutputControl = new List<AiHalconParameterPlan> { new AiHalconParameterPlan { Name = "IsOK" } }, BodyLines = new List<string> { "IsOK := false", "write_image (Image, 'png', 0, 'output.png')" }
            };
            var unsafeResult = AiHalconProcedureCompiler.Compile(unsafeHalcon);
            if (unsafeResult.Errors.Count == 0 || !unsafeResult.Errors.Any(x => x.IndexOf("write_image", StringComparison.OrdinalIgnoreCase) >= 0)) throw new InvalidOperationException("AI HALCON safety policy did not reject write_image.");
            var settings = new ApplicationSettings(); settings.SetDeepSeekApiKey("sk-local-roundtrip-test");
            if (settings.GetDeepSeekApiKey() != "sk-local-roundtrip-test") throw new InvalidOperationException("DeepSeek API key DPAPI roundtrip failed.");
            settings.SetAiProfile(AiProviderCatalog.Kimi, "https://api.moonshot.cn/v1", "kimi-k2.6", "sk-kimi-local-test");
            settings.SetAiProfile(AiProviderCatalog.Qwen, "https://dashscope.aliyuncs.com/compatible-mode/v1", "qwen3.8-max", "sk-qwen-local-test");
            if (settings.GetAiApiKey(AiProviderCatalog.Kimi) != "sk-kimi-local-test" || settings.GetAiModel(AiProviderCatalog.Kimi) != "kimi-k2.6") throw new InvalidOperationException("Kimi AI profile roundtrip failed.");
            if (settings.GetAiApiKey(AiProviderCatalog.Qwen) != "sk-qwen-local-test" || settings.GetAiModel(AiProviderCatalog.Qwen) != "qwen3.8-max") throw new InvalidOperationException("Qwen AI profile roundtrip failed.");
            if (AiProviderCatalog.All.Count != 3) throw new InvalidOperationException("AI provider catalog is incomplete.");
            if (AiProviderCatalog.BuildChatCompletionsEndpoint("https://api.deepseek.com", AiProviderCatalog.DeepSeek) != "https://api.deepseek.com/chat/completions") throw new InvalidOperationException("DeepSeek endpoint resolution failed.");
            if (AiProviderCatalog.BuildChatCompletionsEndpoint("https://api.moonshot.cn/v1/", AiProviderCatalog.Kimi) != "https://api.moonshot.cn/v1/chat/completions") throw new InvalidOperationException("Kimi endpoint resolution failed.");
            if (AiProviderCatalog.BuildChatCompletionsEndpoint("https://dashscope.aliyuncs.com/compatible-mode/v1/chat/completions", AiProviderCatalog.Qwen) != "https://dashscope.aliyuncs.com/compatible-mode/v1/chat/completions") throw new InvalidOperationException("Qwen endpoint resolution failed.");
            if (AiProviderCatalog.SupportsJsonObject(AiProviderCatalog.Qwen, "qwen3-coder-next") || !AiProviderCatalog.SupportsJsonObject(AiProviderCatalog.Qwen, "qwen3.8-max")) throw new InvalidOperationException("Qwen structured-output compatibility selection failed.");
            Console.WriteLine("PASS AI FLOW PLAN: flow resources + HDVP XML generation + unsafe HALCON operator rejection validated offline");
            return 0;
        }

        private static int TestAiHalconRuntimeValidation()
        {
            var plan = new AiHalconProcedurePlan
            {
                Summary = "HDevEngine 加载探针", ProcedureName = "AiRuntimeProbe",
                InputIconic = new List<AiHalconParameterPlan> { new AiHalconParameterPlan { Name = "Image" } },
                OutputControl = new List<AiHalconParameterPlan> { new AiHalconParameterPlan { Name = "IsOK" } },
                BodyLines = new List<string> { "* generated by AI HDVP smoke test", "IsOK := true" }
            };
            var compiled = AiHalconProcedureCompiler.Compile(plan);
            if (compiled.Errors.Count != 0 || string.IsNullOrWhiteSpace(compiled.Xml)) throw new InvalidOperationException("AI HDVP local compile failed: " + string.Join(" | ", compiled.Errors));
            var directory = Path.Combine(Path.GetTempPath(), "VisionFlowAiHdvpRuntime_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(directory); var path = Path.Combine(directory, plan.ProcedureName + ".hdvp"); File.WriteAllText(path, compiled.Xml, new System.Text.UTF8Encoding(false));
                using (var adapter = new HalconAdapter())
                {
                    var validation = ((IHalconProcedureValidator)adapter).ValidateProcedure(path);
                    if (!validation.IsValid) throw new InvalidOperationException("Generated HDVP was rejected by HDevEngine: " + validation.Message);
                    using (var visionMaster = new FakeVisionMaster())
                    using (var visionPro = new FakeVisionPro())
                    using (var cameras = new CameraRegistry())
                    using (var communications = new CommunicationRegistry())
                    {
                        var vm = new MainViewModel(visionMaster, visionPro, adapter, cameras, communications);
                        vm.HalconProcedurePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VisionPrograms", "VisionFlowSmoke.hdvp");
                        var flowPlan = new AiFlowPlan { Nodes = new List<AiFlowNodePlan> { new AiFlowNodePlan { NodeType = "HalconProcedureNode", NodeName = "HALCON Smoke", Parameters = new List<AiPropertyPlan>() } } };
                        var flow = AiFlowPlanCompiler.Compile(flowPlan, vm.Cameras, vm.Communications, vm.StationName);
                        vm.ValidateAndCompleteAiFlowPlan(flow);
                        var halconNode = flow.Nodes.Single();
                        var procedurePath = halconNode.Parameters.First(x => x.Key == "ProcedurePath").Value;
                        var imageInput = halconNode.Parameters.First(x => x.Key == "ImageInputName").Value;
                        if (!flow.IsValid || string.IsNullOrWhiteSpace(procedurePath) || imageInput != "InputImage") throw new InvalidOperationException("Strict AI flow validation did not bind and inspect the current HDVP: " + string.Join(" | ", flow.Errors));
                    }
                    Console.WriteLine("PASS AI HDVP RUNTIME: " + validation.Message);
                }
            }
            finally { try { if (Directory.Exists(directory)) Directory.Delete(directory, true); } catch { } }
            return 0;
        }

        private static int TestAiFlowStrictValidation()
        {
            using (var visionMaster = new FakeVisionMaster())
            using (var visionPro = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry())
            using (var communications = new CommunicationRegistry())
            {
                var vm = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                var invalidScriptPlan = new AiFlowPlan
                {
                    Nodes = new List<AiFlowNodePlan>
                    {
                        new AiFlowNodePlan { NodeType = "CSharpScriptNode", NodeName = "坐标处理", Parameters = new List<AiPropertyPlan>
                        {
                            new AiPropertyPlan { Key = "OutputNames", Value = "OffsetX,OffsetY,ResultOk" },
                            new AiPropertyPlan { Key = "Code", Value = "Context.SetValue(\"OffsetX\", 0.0); Context.SetValue(\"OffsetY\", 0.0); Context.SetValue(\"ResultOk\", true);" }
                        }}
                    }
                };
                var invalidScript = AiFlowPlanCompiler.Compile(invalidScriptPlan, vm.Cameras, vm.Communications, vm.StationName);
                vm.ValidateAndCompleteAiFlowPlan(invalidScript);
                if (invalidScript.IsValid || !invalidScript.Errors.Any(x => x.IndexOf("Context.SetValue", StringComparison.OrdinalIgnoreCase) >= 0 || x.IndexOf("C# 编译失败", StringComparison.OrdinalIgnoreCase) >= 0))
                    throw new InvalidOperationException("Strict AI validation did not reject Context.SetValue.");

                var validScriptPlan = new AiFlowPlan
                {
                    Nodes = new List<AiFlowNodePlan>
                    {
                        new AiFlowNodePlan { NodeType = "CSharpScriptNode", NodeName = "合法脚本", Parameters = new List<AiPropertyPlan>
                        {
                            new AiPropertyPlan { Key = "OutputNames", Value = "X,Y" },
                            new AiPropertyPlan { Key = "Code", Value = "SetOutput(\"X\", 1.0); SetOutput(\"Y\", 2.0);" }
                        }}
                    }
                };
                var validScript = AiFlowPlanCompiler.Compile(validScriptPlan, vm.Cameras, vm.Communications, vm.StationName);
                vm.ValidateAndCompleteAiFlowPlan(validScript);
                var normalizedOutputs = validScript.Nodes[0].Parameters.First(x => x.Key == "OutputNames").Value;
                if (!validScript.IsValid || normalizedOutputs != "X;Y") throw new InvalidOperationException("Strict AI validation did not normalize and compile a valid script: " + string.Join(" | ", validScript.Errors));

                vm.HalconProcedurePath = string.Empty;
                var missingHdvpPlan = new AiFlowPlan
                {
                    Nodes = new List<AiFlowNodePlan> { new AiFlowNodePlan { NodeType = "HalconProcedureNode", NodeName = "HALCON定位", Parameters = new List<AiPropertyPlan> { new AiPropertyPlan { Key = "ProcedurePath", Value = "" } } } }
                };
                var missingHdvp = AiFlowPlanCompiler.Compile(missingHdvpPlan, vm.Cameras, vm.Communications, vm.StationName);
                vm.ValidateAndCompleteAiFlowPlan(missingHdvp);
                if (missingHdvp.IsValid || !missingHdvp.Errors.Any(x => x.IndexOf("ProcedurePath 为空", StringComparison.OrdinalIgnoreCase) >= 0)) throw new InvalidOperationException("Strict AI validation did not reject an empty HDVP path.");
            }
            Console.WriteLine("PASS AI FLOW STRICT: invalid C# rejected; output delimiters normalized; empty HDVP path rejected before apply");
            return 0;
        }

        private static int TestCameras()
        {
            var failures = 0;
            using (var cameras = new CameraRegistry())
            {
                foreach (var vendor in cameras.Vendors)
                {
                    try { Console.WriteLine("ENUM CAMERA: " + vendor); var devices = cameras.Get(vendor).Enumerate(); Console.WriteLine(string.Format("PASS CAMERA SDK: {0}, devices={1}", vendor, devices.Count)); }
                    catch (Exception ex) { failures++; Console.WriteLine("FAIL CAMERA SDK: " + vendor + " - " + ex); }
                }
            }
            return failures == 0 ? 0 : 5;
        }

        private static int TestScriptMessage()
        {
            var engine = new CSharpScriptEngine();
            const string body = "SetOutput(\"ResponseData\", \"null\"); SetOutput(\"Result\", 1); SetOutput(\"ErrorCode\", 6101); SetOutput(\"IsOK\", false); if (Get<bool>(\"WriteMessage\")) SetOutput(\"Message\", Get<object>(\"TestMessage\"));";
            foreach (var classMode in new[] { false, true })
            {
                var config = new ScriptNodeConfig { Code = classMode ? CSharpScriptEngine.WrapStatementsInClass(body) : body };
                foreach (var writeMessage in new[] { false, true })
                foreach (var value in new object[] { "角度超出约定范围 -30～30 度", "成功，轨迹点数：12", "第一行\n第二行", null, "", "  ", 123 })
                {
                    var context = new VisionContext();
                    context.Set("WriteMessage", writeMessage);
                    context.Set("TestMessage", value);
                    var result = engine.RunAsync(config, new ScriptGlobals(context, new ScriptToolSnapshot[0], CancellationToken.None), CancellationToken.None).GetAwaiter().GetResult();
                    var text = value as string;
                    var expected = writeMessage && !string.IsNullOrWhiteSpace(text) ? text
                        : string.Format("{0}执行完成，输出 {1} 项", classMode ? "C# 高级脚本" : "C# 脚本", writeMessage ? 5 : 4);
                    if (result.Status != NodeRunStatus.Ok || result.Message != expected)
                        throw new InvalidOperationException("Script Message display mismatch: " + result.Message);
                    if (Convert.ToString(result.Outputs["ResponseData"]) != "null" || Convert.ToInt32(result.Outputs["Result"]) != 1 || Convert.ToInt32(result.Outputs["ErrorCode"]) != 6101 || Convert.ToBoolean(result.Outputs["IsOK"]))
                        throw new InvalidOperationException("Displaying Message changed script outputs or NG semantics.");
                    if (writeMessage && !object.Equals(result.Outputs["Message"], value))
                        throw new InvalidOperationException("Original Message output was modified.");
                    var node = FlowNodeViewModel.Create("脚本消息测试", "CSharpScriptNode", "脚本", "CSharp");
                    node.ApplyResult(result);
                    if (node.Message != expected || node.Status != "Ok")
                        throw new InvalidOperationException("Node information did not receive script Message.");
                }

                const string failingBody = "SetOutput(\"Message\", \"不能覆盖真实异常\"); throw new System.InvalidOperationException(\"script-error-marker\");";
                var failureConfig = new ScriptNodeConfig { Code = classMode ? CSharpScriptEngine.WrapStatementsInClass(failingBody) : failingBody };
                var failure = engine.RunAsync(failureConfig, new ScriptGlobals(new VisionContext(), new ScriptToolSnapshot[0], CancellationToken.None), CancellationToken.None).GetAwaiter().GetResult();
                if (failure.Status != NodeRunStatus.Error || !failure.Message.Contains("script-error-marker"))
                    throw new InvalidOperationException("Script Message masked a runtime exception.");
            }
            Console.WriteLine("PASS SCRIPT MESSAGE: statement + class scripts; node display; fallback; NG outputs preserved; exceptions preserved.");
            return 0;
        }

        private static int TestCSharpScript()
        {
            TestScriptMessage();
            var context = new VisionContext();
            context.Set("VisionMaster 流程.CodeStr", "ABC123");
            context.Set("CommunicationTrigger.SerialNumber", "SN001");
            context.Set("CommunicationTrigger.CmdId", "1742345678901");
            var vm = new ScriptToolSnapshot { Name = "VisionMaster 流程", NodeId = "vm-1", NodeType = "VisionMasterProcedureNode", Platform = "VisionMaster" };
            vm.Inputs["ProcedureName"] = "流程1";
            vm.Outputs["CodeStr"] = "ABC123";
            var communication = new ScriptToolSnapshot { Name = "CommunicationTrigger", NodeId = "CommunicationTrigger", NodeType = "CommunicationTrigger", Platform = "Communication" };
            communication.Outputs["SerialNumber"] = "SN001";
            communication.Outputs["CmdId"] = "1742345678901";
            var config = new ScriptNodeConfig
            {
                Code = "var code = GetNodeOutput<string>(\"VisionMaster 流程\", \"CodeStr\");\nSetOutput(\"Code\", code);\nSetOutput(\"Length\", code.Length);\nSetOutput(\"Procedure\", GetNodeInput<string>(\"VisionMaster 流程\", \"ProcedureName\"));\nSetOutput(\"SerialNumber\", Get<string>(\"CommunicationTrigger.SerialNumber\"));\nSetOutput(\"SerialNumberByTool\", GetNodeOutput<string>(\"CommunicationTrigger\", \"SerialNumber\"));\nSetOutput(\"CmdId\", Get<long>(\"CommunicationTrigger.CmdId\"));\nSetOutput(\"ExternalType\", typeof(HslCommunication.Profinet.Siemens.SiemensS7Net).Name);",
                References = new[] { Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HslCommunication.dll") },
                Imports = new[] { "System", "System.Linq" },
                DeclaredOutputs = new[] { "Code", "Length", "Procedure", "SerialNumber", "SerialNumberByTool", "CmdId", "ExternalType" }
            };
            var engine = new CSharpScriptEngine();
            var compile = engine.Compile(config);
            if (!compile.Success) throw new InvalidOperationException("Script compile failed: " + string.Join(Environment.NewLine, compile.Diagnostics));
            var globals = new ScriptGlobals(context, new[] { vm, communication }, CancellationToken.None);
            var result = engine.RunAsync(config, globals, CancellationToken.None).GetAwaiter().GetResult();
            if (result.Status != NodeRunStatus.Ok) throw new InvalidOperationException(result.Message);
            if (Convert.ToString(result.Outputs["Code"]) != "ABC123" || Convert.ToInt32(result.Outputs["Length"]) != 6 || Convert.ToString(result.Outputs["Procedure"]) != "流程1" || Convert.ToString(result.Outputs["SerialNumber"]) != "SN001" || Convert.ToString(result.Outputs["SerialNumberByTool"]) != "SN001" || Convert.ToInt64(result.Outputs["CmdId"]) != 1742345678901L || Convert.ToString(result.Outputs["ExternalType"]) != "SiemensS7Net")
                throw new InvalidOperationException("Script output mismatch.");

            var completionConfig = new ScriptNodeConfig { Code = "Context." };
            var completions = engine.GetCompletions(completionConfig, completionConfig.Code.Length);
            if (!completions.Any(x => x.DisplayText == "Data" || x.DisplayText == "Get")) throw new InvalidOperationException("Semantic completion returned no VisionContext members.");

            var invalid = engine.Compile(new ScriptNodeConfig { Code = "SetOutput(\"Bad\", missingVariable);" });
            if (invalid.Success || !invalid.Diagnostics.Any(x => x.Severity == "Error")) throw new InvalidOperationException("Compiler diagnostics were not returned.");

            var classConfig = new ScriptNodeConfig { Code = CSharpScriptEngine.DefaultClassTemplate, DeclaredOutputs = new[] { "Result", "IsOK" } };
            var classCompile = engine.Compile(classConfig); if (!classCompile.Success) throw new InvalidOperationException("Class script compile failed: " + string.Join(Environment.NewLine, classCompile.Diagnostics));
            var classResult = engine.RunAsync(classConfig, new ScriptGlobals(context, new[] { vm, communication }, CancellationToken.None), CancellationToken.None).GetAwaiter().GetResult();
            if (classResult.Status != NodeRunStatus.Ok || Convert.ToString(classResult.Outputs["Result"]) != "ABC123") throw new InvalidOperationException("Class script output mismatch: " + classResult.Message);
            var completionPosition = classConfig.Code.IndexOf("SetOutput", StringComparison.Ordinal) + 4;
            var classCompletions = engine.GetCompletions(classConfig, completionPosition);
            if (!classCompletions.Any(x => x.DisplayText == "SetOutput")) throw new InvalidOperationException("Class script completion did not expose base API.");
            var signaturePosition = classConfig.Code.IndexOf("SetOutput(", StringComparison.Ordinal) + "SetOutput(".Length;
            var hostSignatures = engine.GetSignatureHelp(classConfig, signaturePosition);
            if (hostSignatures.Signatures.Count == 0 || !hostSignatures.Signatures.Any(x => x.Contains("SetOutput"))) throw new InvalidOperationException("Host API signature help returned no overloads.");

            var halconAssembly = @"D:\Program Files\MVTec\HALCON-18.11-Progress\bin\dotnet35\halcondotnet.dll";
            var halconCode = "using System;\nusing VisionFlowStudio.Scripting;\npublic sealed class HalconScript : VisionFlowAdvancedScriptBase { public override void Run() { HTuple length; HOperatorSet.TupleLength(new HTuple(new int[] { 1, 2 }), out length); SetOutput(\"HalconType\", typeof(HTuple).FullName); SetOutput(\"HalconLength\", length.I); } }";
            var halconConfig = new ScriptNodeConfig { Code = halconCode, References = new[] { halconAssembly }, Imports = new[] { "HalconDotNet" }, DeclaredOutputs = new[] { "HalconType", "HalconLength" } };
            if (!CSharpScriptEngine.ApplyImportsToClassCode(halconCode, halconConfig.Imports).Contains("using HalconDotNet;")) throw new InvalidOperationException("Class using injection failed.");
            var halconCompile = engine.Compile(halconConfig); if (!halconCompile.Success) throw new InvalidOperationException("HALCON external DLL compile failed: " + string.Join(Environment.NewLine, halconCompile.Diagnostics));
            var halconResult = engine.RunAsync(halconConfig, new ScriptGlobals(context, new ScriptToolSnapshot[0], CancellationToken.None), CancellationToken.None).GetAwaiter().GetResult();
            if (halconResult.Status != NodeRunStatus.Ok || Convert.ToString(halconResult.Outputs["HalconType"]) != "HalconDotNet.HTuple" || Convert.ToInt32(halconResult.Outputs["HalconLength"]) != 2) throw new InvalidOperationException("HALCON external DLL invocation failed: " + halconResult.Message);
            var halconCompletionCode = "using VisionFlowStudio.Scripting;\nusing HalconDotNet;\npublic sealed class CompletionScript : VisionFlowAdvancedScriptBase { public override void Run() { HOperatorSet. } }";
            var halconCompletionConfig = new ScriptNodeConfig { Code = halconCompletionCode, References = new[] { halconAssembly }, Imports = new[] { "HalconDotNet" } };
            var halconCompletions = engine.GetCompletions(halconCompletionConfig, halconCompletionCode.IndexOf("HOperatorSet.", StringComparison.Ordinal) + "HOperatorSet.".Length);
            if (halconCompletions.Count < 2000 || !halconCompletions.Any(x => x.DisplayText == "TupleLength") || !halconCompletions.Any(x => x.DisplayText == "WriteImage") || !halconCompletions.Any(x => x.DisplayText == "ZoomRegion")) throw new InvalidOperationException("HALCON completion list was truncated: " + halconCompletions.Count);
            var halconSignaturePosition = halconCode.IndexOf("TupleLength(", StringComparison.Ordinal) + "TupleLength(".Length;
            var halconSignatures = engine.GetSignatureHelp(halconConfig, halconSignaturePosition);
            if (halconSignatures.Signatures.Count == 0 || !halconSignatures.Signatures.Any(x => x.Contains("TupleLength"))) throw new InvalidOperationException("HALCON signature help returned no overloads.");
            Console.WriteLine("PASS C# SCRIPT: legacy + full class + HALCON DLL + source using + node I/O + Roslyn completion=" + halconCompletions.Count + "; signature-help=" + halconSignatures.Signatures.Count + "; diagnostics=" + invalid.Diagnostics.Count);
            return 0;
        }

        private static int TestFlowLoad(string[] args)
        {
            if (args.Length < 2) throw new ArgumentException("--flow-load <flow.json>");
            using (var visionMaster = new FakeVisionMaster())
            using (var visionPro = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry())
            using (var communications = new CommunicationRegistry())
            {
                var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                model.LoadFlow(Path.GetFullPath(args[1]));
                model.AddNode("CSharpScriptNode");
                var scriptNode = model.SelectedNode; var saveWatch = System.Diagnostics.Stopwatch.StartNew(); model.SaveScriptConfig(scriptNode, model.GetScriptConfig(scriptNode)); saveWatch.Stop();
                if (saveWatch.ElapsedMilliseconds > 1000) throw new InvalidOperationException("Script editor close-save path is too slow: " + saveWatch.ElapsedMilliseconds + " ms");
                var temporary = Path.Combine(Path.GetTempPath(), "VisionFlowScriptLoad_" + Guid.NewGuid().ToString("N") + ".flow.json");
                var contextTemporary = Path.Combine(Path.GetTempPath(), "VisionFlowContext_" + Guid.NewGuid().ToString("N") + ".flow.json");
                try
                {
                    model.SaveFlow(temporary);
                    model.LoadFlow(temporary);
                    if (!model.FlowSteps.Any(x => x.NodeType == "CSharpScriptNode")) throw new InvalidOperationException("C# script node was not persisted.");

                    var savedRecipe = model.AddRecipe().Name;
                    var savedStation = model.StationName;
                    model.FlowName = "ContextRoundTrip";
                    model.AddNode("DelayNode");
                    model.SaveFlow(contextTemporary);
                    var savedDocument = FlowDocumentStore.Load(contextTemporary);
                    if (!string.Equals(savedDocument.RecipeName, savedRecipe, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(savedDocument.StationName, savedStation, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(savedDocument.FlowName, "ContextRoundTrip", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Saved flow metadata mismatch. Expected=" +
                            savedStation + "/" + savedRecipe + "/ContextRoundTrip, Actual=" +
                            savedDocument.StationName + "/" + savedDocument.RecipeName + "/" + savedDocument.FlowName);
                    var otherRecipe = model.Recipes.FirstOrDefault(x => !string.Equals(x.Name, savedRecipe, StringComparison.OrdinalIgnoreCase));
                    if (otherRecipe != null) model.ActivateRecipe(otherRecipe);
                    model.LoadFlow(contextTemporary);
                    if (!string.Equals(model.RecipeName, savedRecipe, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(model.StationName, savedStation, StringComparison.OrdinalIgnoreCase) ||
                        !string.Equals(model.FlowName, "ContextRoundTrip", StringComparison.OrdinalIgnoreCase) ||
                        !model.FlowSteps.Any(x => x.NodeType == "DelayNode"))
                        throw new InvalidOperationException("Flow station/recipe context was not restored correctly. Expected=" +
                            savedStation + "/" + savedRecipe + "/ContextRoundTrip, Actual=" +
                            model.StationName + "/" + model.RecipeName + "/" + model.FlowName +
                            ", Nodes=" + string.Join(",", model.FlowSteps.Select(x => x.NodeType)));

                    Console.WriteLine("PASS FLOW LOAD: nodes=" + model.FlowSteps.Count + ", script-save=" + saveWatch.ElapsedMilliseconds + " ms");
                }
                finally
                {
                    if (File.Exists(temporary)) File.Delete(temporary);
                    if (File.Exists(contextTemporary)) File.Delete(contextTemporary);
                }
            }
            return 0;
        }

        private static int TestFlowScript(string[] args)
        {
            if (args.Length < 2) throw new ArgumentException("--flow-script <flow.json>");
            FlowDocument flow;
            var serializer = new DataContractJsonSerializer(typeof(FlowDocument));
            using (var stream = File.OpenRead(Path.GetFullPath(args[1])))
                flow = (FlowDocument)serializer.ReadObject(stream);
            var scriptNode = flow.Nodes.FirstOrDefault(x => x.NodeType == "CSharpScriptNode");
            if (scriptNode == null) throw new InvalidOperationException("Flow does not contain CSharpScriptNode.");

            Func<string, string> parameter = key =>
            {
                var item = scriptNode.Parameters.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
                return item == null ? string.Empty : item.Value ?? string.Empty;
            };
            var config = new ScriptNodeConfig { Code = parameter("Code"), ScriptFile = parameter("ScriptFile") };
            foreach (var item in CSharpScriptEngine.ParseList(parameter("References"))) config.References.Add(item);
            foreach (var item in CSharpScriptEngine.ParseList(parameter("Imports"))) config.Imports.Add(item);
            foreach (var item in CSharpScriptEngine.ParseList(parameter("OutputNames"))) config.DeclaredOutputs.Add(item);

            var engine = new CSharpScriptEngine();
            var compile = engine.Compile(config);
            if (!compile.Success) throw new InvalidOperationException("Flow script compile failed: " + string.Join(Environment.NewLine, compile.Diagnostics));

            var context = new VisionContext();
            context.Set("VisionMaster 流程.CodeStr", "ABC123");
            var vm = new ScriptToolSnapshot { Name = "VisionMaster 流程", NodeId = "vm-1", NodeType = "VisionMasterProcedureNode", Platform = "VisionMaster" };
            vm.Outputs["CodeStr"] = "ABC123";
            var result = engine.RunAsync(config, new ScriptGlobals(context, new[] { vm }, CancellationToken.None), CancellationToken.None).GetAwaiter().GetResult();
            if (result.Status != NodeRunStatus.Ok) throw new InvalidOperationException(result.Message);
            if (Convert.ToString(result.Outputs["Decode_str"]) != "ABC123" || Convert.ToBoolean(result.Outputs["IsOK"]) != true)
                throw new InvalidOperationException("Flow script output mismatch with CodeStr.");

            var emptyResult = engine.RunAsync(config, new ScriptGlobals(new VisionContext(), new[] { new ScriptToolSnapshot { Name = "VisionMaster 流程" } }, CancellationToken.None), CancellationToken.None).GetAwaiter().GetResult();
            if (emptyResult.Status != NodeRunStatus.Ok) throw new InvalidOperationException("Flow script should tolerate missing VM output: " + emptyResult.Message);
            if (Convert.ToBoolean(emptyResult.Outputs["IsOK"]) != false)
                throw new InvalidOperationException("Flow script should output IsOK=false when VM output is missing.");

            Console.WriteLine("PASS FLOW SCRIPT: " + Path.GetFileName(args[1]) + ", Decode_str=" + result.Outputs["Decode_str"]);
            return 0;
        }


        private static int TestLighting()
        {
            var channels = LightControllerRegistry.ParseChannels("2=200;1=100");
            if (channels.Count != 2 || channels[0].Channel != 1 || channels[0].Brightness != 100 || channels[1].Channel != 2 || channels[1].Brightness != 200)
                throw new InvalidOperationException("Multi-channel light parsing failed.");

            var duplicateRejected = false;
            try { LightControllerRegistry.ParseChannels("1=100;1=200"); }
            catch (FormatException) { duplicateRejected = true; }
            if (!duplicateRejected) throw new InvalidOperationException("Duplicate light channels were accepted.");

            var sdk = new RecordingLightSdk();
            var definition = new LightControllerDefinition { Name = "LIGHT_TEST", StationName = "Station_01", Host = "127.0.0.1" };
            using (var lights = new LightControllerRegistry(sdk))
            {
                var watch = Stopwatch.StartNew();
                var value = lights.RunIlluminatedAsync(definition, channels, 60, true, () =>
                {
                    sdk.Events.Add("acquire");
                    return 42;
                }, CancellationToken.None).GetAwaiter().GetResult();
                watch.Stop();
                if (value != 42 || watch.ElapsedMilliseconds < 45)
                    throw new InvalidOperationException("Light warmup delay was not applied before acquisition.");
                var expected = new[] { "connect", "brightness:1=100,2=200", "power:on:1,2", "acquire", "power:off:1,2" };
                if (!sdk.Events.SequenceEqual(expected))
                    throw new InvalidOperationException("Unexpected light/acquisition order: " + string.Join(" -> ", sdk.Events));

                var canceled = new CancellationTokenSource();
                canceled.Cancel();
                try
                {
                    lights.RunIlluminatedAsync(definition, channels, 60, true, () => 0, canceled.Token).GetAwaiter().GetResult();
                    throw new InvalidOperationException("Canceled light warmup unexpectedly acquired an image.");
                }
                catch (OperationCanceledException) { }
                if (sdk.Events.Last() != "power:off:1,2")
                    throw new InvalidOperationException("Cancellation did not turn the light channels off.");
            }

            Console.WriteLine("PASS LIGHTING: multi-channel brightness -> power on -> 60 ms warmup -> acquisition -> power off; cancellation is safe");
            return 0;
        }

        private static int TestProjectRoundTrip()
        {
            const string password = "RoundTrip#2026";
            var path = Path.Combine(Path.GetTempPath(), "VisionFlowProjectRoundTrip_" + Guid.NewGuid().ToString("N") + ".vfsproj");
            try
            {
                using (var visionMaster = new FakeVisionMaster())
                using (var visionPro = new FakeVisionPro())
                using (var halcon = new FakeHalcon())
                using (var cameras = new CameraRegistry())
                using (var communications = new CommunicationRegistry())
                {
                    var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                    if (visionMaster.GetOutputsCallCount != 0)
                        throw new InvalidOperationException("MainViewModel startup performed synchronous VisionMaster output discovery.");
                    model.ProjectName = "RoundTripProject";
                    SetProjectFlow(model, "Station_01", "Model_A", "Station01_ModelA", "A_Delay_Unique");

                    var camera = model.Cameras[0];
                    camera.LightControllerName = "LIGHT_01"; camera.LightChannels = "1=80;3=180"; camera.LightWarmupMs = 300; camera.TurnLightOffAfterGrab = true;
                    model.LightControllers.Add(new LightControllerDefinition { Name = "LIGHT_01", StationName = "Station_01", ConnectionMode = "Ethernet", Host = "192.168.1.50", ConnectTimeoutSeconds = 2 });

                    var modelB = model.AddRecipe();
                    SetProjectFlow(model, "Station_01", modelB.Name, "Station01_ModelB", "B_Delay_Unique");

                    var station2 = model.AddStationForActiveRecipe();
                    SetProjectFlow(model, station2.Name, modelB.Name, "Station02_ModelB", "S2B_Delay_Unique");
                    SetProjectFlow(model, station2.Name, "Model_A", "Station02_ModelA", "S2A_Delay_Unique");
                    var firstFlow = model.StationFlows.First(x =>
                        string.Equals(x.StationName, "Station_01", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(x.RecipeName, "Model_A", StringComparison.OrdinalIgnoreCase));
                    model.ActivateStationRecipe(firstFlow);
                    model.NewStationRecipeFlow();
                    model.FlowName = "Station01_ModelA_Second";
                    model.AddNode("DelayNode");
                    model.SelectedNode.NodeName = "A2_Delay_Unique";
                    model.ActivateStationRecipe(firstFlow);

                    var tcpChannel = model.Communications[0];
                    tcpChannel.Name = "TCP_SERVER_01"; tcpChannel.Protocol = "TCP/IP Server"; tcpChannel.Host = "0.0.0.0"; tcpChannel.Port = 9100;
                    tcpChannel.TextEncoding = "UTF-8"; tcpChannel.FrameMode = "LengthPrefix"; tcpChannel.LengthPrefixBytes = 4; tcpChannel.LengthByteOrder = "BigEndian"; tcpChannel.MaxFrameBytes = 2097152; tcpChannel.PayloadFormat = "Json";
                    tcpChannel.FieldSeparator = "<SEP>"; tcpChannel.SendTerminator = "<SEND_END>"; tcpChannel.ReceiveTerminator = "<RECV_END>";
                    tcpChannel.AutoResponses.Add(new CommunicationAutoResponseDefinition { MatchPath = "Command", ExpectedValue = "Heartbeat", ResponseTemplate = "{\"CmdId\":{{CmdId}},\"Command\":\"HeartbeatAck\"}" });
                    model.TriggerChannel = tcpChannel.Name; model.TriggerMode = "TextEquals"; model.TriggerExpectedValue = "RUN"; model.TriggerMatchField = "Command";
                    model.RecipeSwitchCommandField = "Command"; model.RecipeSwitchCommandValue = "SetMode"; model.RecipeSwitchValueField = "RecipeMode";
                    model.CommunicationTriggerFields.Add(new CommunicationFieldExtractionViewModel { Name = "Command", Mode = "Delimited", FieldIndex = 0, Trim = true });
                    model.CommunicationTriggerFields.Add(new CommunicationFieldExtractionViewModel { Name = "SerialNumber", Mode = "Delimited", FieldIndex = 1, Trim = true });
                    model.CommunicationTriggerFields.Add(new CommunicationFieldExtractionViewModel { Name = "Model", Mode = "Position", Start = 10, Length = 7, Trim = true });
                    model.CommunicationTriggerFields.Add(new CommunicationFieldExtractionViewModel { Name = "TaskId", Mode = "JsonPath", JsonPath = "TaskId", Trim = true });
                    model.CommunicationTriggerFields.Add(new CommunicationFieldExtractionViewModel { Name = "RecipeMode", Mode = "JsonPath", JsonPath = "RecipeMode", Optional = true, Trim = true });

                    model.SaveProject(path, password);
                }

                var encrypted = File.ReadAllBytes(path);
                if (encrypted.Length < 64 || System.Text.Encoding.ASCII.GetString(encrypted, 0, 8) != "VFSENC01")
                    throw new InvalidOperationException("Project was not written as an encrypted VFS container.");
                if (System.Text.Encoding.UTF8.GetString(encrypted).Contains("RoundTripProject"))
                    throw new InvalidOperationException("Encrypted project leaked plaintext project data.");
                try { ProjectDataStore.Load(path, "wrong-password"); throw new InvalidOperationException("Wrong project password was accepted."); }
                catch (System.Security.Cryptography.CryptographicException) { }

                var settingsSerializer = new DataContractJsonSerializer(typeof(ApplicationSettings));
                using (var settingsStream = new MemoryStream())
                {
                    var accessSettings = new ApplicationSettings
                    {
                        AutoSaveProject = true,
                        AutoSaveIntervalMinutes = 17,
                        Language = "en-US",
                        RuntimeAccessControlEnabled = true,
                        AutoEnterProductionAfterProjectLoad = true,
                        AutoStartCommunicationTriggerAfterProjectLoad = true
                    };
                    accessSettings.SetRuntimePassword(RuntimeAccessRole.Engineer, "engineer-123");
                    accessSettings.SetRuntimePassword(RuntimeAccessRole.Administrator, "admin-456");
                    settingsSerializer.WriteObject(settingsStream, accessSettings);
                    settingsStream.Position = 0;
                    var restoredSettings = (ApplicationSettings)settingsSerializer.ReadObject(settingsStream);
                    if (restoredSettings == null || !restoredSettings.AutoSaveProject || restoredSettings.AutoSaveIntervalMinutes != 17 ||
                        !string.Equals(restoredSettings.Language, "en-US", StringComparison.OrdinalIgnoreCase) ||
                        !restoredSettings.RuntimeAccessControlEnabled ||
                        !restoredSettings.AutoEnterProductionAfterProjectLoad ||
                        !restoredSettings.AutoStartCommunicationTriggerAfterProjectLoad ||
                        !restoredSettings.VerifyRuntimePassword(RuntimeAccessRole.Engineer, "engineer-123") ||
                        !restoredSettings.VerifyRuntimePassword(RuntimeAccessRole.Administrator, "admin-456") ||
                        restoredSettings.VerifyRuntimePassword(RuntimeAccessRole.Administrator, "wrong-password"))
                        throw new InvalidOperationException("Application settings or runtime access hashes were not serialized correctly.");
                }

                using (var visionMaster = new FakeVisionMaster())
                using (var visionPro = new FakeVisionPro())
                using (var halcon = new FakeHalcon())
                using (var cameras = new CameraRegistry())
                using (var communications = new CommunicationRegistry())
                {
                    var restored = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                    restored.LoadProject(path, password);
                    if (visionMaster.GetOutputsCallCount != 0)
                        throw new InvalidOperationException("Project load performed synchronous VisionMaster output discovery.");

                    if (!string.Equals(restored.ProjectName, "RoundTripProject", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Project name was not restored.");
                    if (restored.Recipes.Count != 2 || restored.Stations.Count != 2)
                        throw new InvalidOperationException(string.Format("Project matrix size mismatch. Recipes={0}, Stations={1}", restored.Recipes.Count, restored.Stations.Count));
                    if (restored.StationFlows.Count != restored.Recipes.Count * restored.Stations.Count + 1)
                        throw new InvalidOperationException("StationFlows matrix is incomplete after project load.");
                    if (restored.ImageDocuments.Count != restored.StationFlows.Count)
                        throw new InvalidOperationException(string.Format("Image document count must match flow count. Images={0}, Flows={1}", restored.ImageDocuments.Count, restored.StationFlows.Count));
                    if (restored.ImageDocuments.Any(x => x.Key.StartsWith("CAMERA|", StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException("A standalone camera image document was created.");
                    var restoredTcp = restored.Communications.FirstOrDefault(x => string.Equals(x.Name, "TCP_SERVER_01", StringComparison.OrdinalIgnoreCase));
                    if (restoredTcp == null || restoredTcp.FrameMode != "LengthPrefix" || restoredTcp.LengthPrefixBytes != 4 || restoredTcp.LengthByteOrder != "BigEndian" || restoredTcp.MaxFrameBytes != 2097152 || restoredTcp.PayloadFormat != "Json" || restoredTcp.FieldSeparator != "<SEP>" || restoredTcp.SendTerminator != "<SEND_END>" || restoredTcp.ReceiveTerminator != "<RECV_END>" || restoredTcp.AutoResponses == null || restoredTcp.AutoResponses.Count != 1)
                        throw new InvalidOperationException("TCP channel delimiters were not restored from the encrypted project.");
                    if (restored.TriggerChannel != "TCP_SERVER_01" || restored.TriggerMode != "TextEquals" || restored.TriggerMatchField != "Command" || restored.RecipeSwitchCommandField != "Command" || restored.RecipeSwitchCommandValue != "SetMode" || restored.RecipeSwitchValueField != "RecipeMode" || restored.CommunicationTriggerFields.Count != 5 || restored.CommunicationTriggerFields[1].Name != "SerialNumber" || restored.CommunicationTriggerFields[2].Mode != "Position" || restored.CommunicationTriggerFields[3].Mode != "JsonPath" || restored.CommunicationTriggerFields[3].JsonPath != "TaskId" || restored.CommunicationTriggerFields[4].JsonPath != "RecipeMode" || !restored.CommunicationTriggerFields[4].Optional)
                        throw new InvalidOperationException("TCP trigger extraction settings were not restored from the encrypted project.");

                    var restoredLight = restored.LightControllers.SingleOrDefault(x => x.Name == "LIGHT_01");
                    var restoredCamera = restored.Cameras.SingleOrDefault(x => x.Name == "Camera_01" && x.StationName == "Station_01");
                    if (restoredLight == null || restoredLight.Host != "192.168.1.50" || restoredLight.ConnectTimeoutSeconds != 2 ||
                        restoredCamera == null || restoredCamera.LightControllerName != "LIGHT_01" || restoredCamera.LightChannels != "1=80;3=180" ||
                        restoredCamera.LightWarmupMs != 300 || !restoredCamera.TurnLightOffAfterGrab)
                        throw new InvalidOperationException("Light controller or camera lighting settings were not restored from the encrypted project.");

                    AssertProjectFlow(restored, "Station_01", "Model_A", "Station01_ModelA", "A_Delay_Unique");
                    AssertProjectFlow(restored, "Station_01", "Model_B", "Station01_ModelB", "B_Delay_Unique");
                    AssertProjectFlow(restored, "Station_02", "Model_A", "Station02_ModelA", "S2A_Delay_Unique");
                    AssertProjectFlow(restored, "Station_02", "Model_B", "Station02_ModelB", "S2B_Delay_Unique");
                    AssertProjectFlow(restored, "Station_01", "Model_A", "Station01_ModelA_Second", "A2_Delay_Unique");

                    Console.WriteLine("PASS PROJECT ROUNDTRIP: recipes=2, stations=2, flows=" + restored.StationFlows.Count);
                }
                return 0;
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        private static int TestStructureEditing()
        {
            using (var visionMaster = new FakeVisionMaster())
            using (var visionPro = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry())
            using (var communications = new CommunicationRegistry())
            {
                var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                var channel = model.Communications[0];
                channel.Name = "TCP_Server";
                channel.Protocol = "TCP/IP Server";
                model.TriggerChannel = channel.Name;
                model.TriggerMode = "TextEquals";
                model.TriggerExpectedValue = "A";
                foreach (var fieldName in new[] { "CmdId", "Command", "Camera", "RecipeMode" })
                {
                    model.AddCommunicationTriggerField();
                    model.SelectedTriggerField.Name = fieldName;
                    model.SelectedTriggerField.Mode = "JsonPath";
                    model.SelectedTriggerField.JsonPath = fieldName;
                    model.SelectedTriggerField.Optional = fieldName == "RecipeMode";
                }
                model.TriggerMatchField = "Camera";
                model.RecipeSwitchCommandField = "Command";
                model.RecipeSwitchCommandValue = "SetMode";
                model.RecipeSwitchValueField = "RecipeMode";

                var matchSelector = CreateTriggerFieldSelector(model, "TriggerMatchField");
                var commandSelector = CreateTriggerFieldSelector(model, "RecipeSwitchCommandField");
                var recipeSelector = CreateTriggerFieldSelector(model, "RecipeSwitchValueField");

                var sourceFlow = model.StationFlows.First(x => x.StationName == "Station_01" && x.RecipeName == "Model_A");
                var station2 = model.AddStationForActiveRecipe();
                model.ActivateStationRecipe(sourceFlow);
                if (model.TriggerMatchField != "Camera" || model.RecipeSwitchCommandField != "Command" || model.RecipeSwitchValueField != "RecipeMode" || model.CommunicationTriggerFields.Count != 4)
                    throw new InvalidOperationException("Adding a station cleared the original flow TCP trigger field selections.");
                if (Convert.ToString(matchSelector.SelectedItem) != "Camera" || Convert.ToString(commandSelector.SelectedItem) != "Command" || Convert.ToString(recipeSelector.SelectedItem) != "RecipeMode")
                    throw new InvalidOperationException("WPF trigger field selectors lost their selections while switching stations.");

                model.AddNode("DelayNode");
                model.SelectedNode.NodeName = "ClipboardDelay";
                model.SelectedNode.SetParameter("DelayMs", "321");
                var sourceNodeId = model.SelectedNode.NodeId;
                var sourceCount = model.FlowSteps.Count;
                model.CopyNodeCommand.Execute(null);
                if (model.FlowSteps.Count != sourceCount || !model.CanPasteNode)
                    throw new InvalidOperationException("Copy node must not paste immediately into the source flow.");

                var station2Flow = model.StationFlows.First(x => x.StationName == station2.Name && x.RecipeName == "Model_A");
                model.ActivateStationRecipe(station2Flow);
                var targetNodeCount = model.FlowSteps.Count;
                model.PasteNode();
                var pastedNode = model.SelectedNode;
                if (model.FlowSteps.Count != targetNodeCount + 1 || pastedNode == null || pastedNode.NodeId == sourceNodeId || pastedNode.Get("DelayMs", string.Empty) != "321")
                    throw new InvalidOperationException("Cross-flow node paste did not create an independent node copy.");

                model.CopyStationFlow(sourceFlow);
                model.ActivateStationRecipe(station2Flow);
                var targetFlowCount = model.StationFlows.Count(x => x.StationName == station2.Name && x.RecipeName == "Model_A");
                model.PasteProjectStructure();
                var pastedFlow = model.StationFlows.FirstOrDefault(x => x.StationName == station2.Name && x.RecipeName == "Model_A" && x.FlowName.Contains("_副本"));
                if (model.StationFlows.Count(x => x.StationName == station2.Name && x.RecipeName == "Model_A") != targetFlowCount + 1 ||
                    pastedFlow == null || pastedFlow.Flow == null || pastedFlow.Flow.CommunicationTrigger == null || pastedFlow.Flow.CommunicationTrigger.MatchField != "Camera" ||
                    object.ReferenceEquals(pastedFlow.Flow, sourceFlow.Flow) || pastedFlow.Flow.Nodes[0].NodeId != sourceFlow.Flow.Nodes[0].NodeId)
                    throw new InvalidOperationException("Cross-station flow paste lost communication settings or reused the source document.");

                var sourceStation = model.Stations.First(x => x.Name == "Station_01");
                var sourceStationFlowCount = model.StationFlows.Count(x => x.StationName == sourceStation.Name);
                model.CopyStation(sourceStation);
                var stationCount = model.Stations.Count;
                model.PasteProjectStructure();
                var pastedStation = model.Stations.FirstOrDefault(x => x.Name.StartsWith("Station_01_副本", StringComparison.OrdinalIgnoreCase));
                if (model.Stations.Count != stationCount + 1 || pastedStation == null || model.StationFlows.Count(x => x.StationName == pastedStation.Name) != sourceStationFlowCount)
                    throw new InvalidOperationException("Station paste did not copy all station flows.");
                var pastedStationOldName = pastedStation.Name;
                var renamedStation = "Station_Copy_Renamed";
                model.RenameStation(pastedStation, renamedStation);
                if (model.Cameras.Any(x => x.StationName == pastedStationOldName) || model.StationFlows.Any(x => x.StationName == pastedStationOldName) ||
                    !model.StationFlows.Any(x => x.StationName == renamedStation))
                    throw new InvalidOperationException("Station rename did not propagate to cameras and flows.");

                var recipe = model.Recipes.First(x => x.Name == "Model_A");
                recipe.ProductCode = "PRODUCT-A";
                var switchedRecipe = model.AddRecipe();
                switchedRecipe.ProductCode = "PRODUCT-B";
                model.ActivateRecipe(recipe);
                var switchMethod = typeof(MainViewModel).GetMethod("TryHandleRecipeSwitch", BindingFlags.Instance | BindingFlags.NonPublic);
                var switchTrigger = new CommunicationTriggerDefinition
                {
                    RecipeSwitchCommandField = "Command",
                    RecipeSwitchCommandValue = "SetRecipe",
                    RecipeSwitchValueField = "Recipe"
                };
                var switchData = new Dictionary<string, object>
                {
                    { "CommunicationTrigger.Command", "SetRecipe" },
                    { "CommunicationTrigger.Recipe", "PRODUCT-B" }
                };
                var switched = switchMethod != null && Convert.ToBoolean(switchMethod.Invoke(model, new object[] { switchData, switchTrigger }));
                if (!switched || !string.Equals(model.RecipeName, switchedRecipe.Name, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("TCP recipe switching did not resolve ProductCode to the requested recipe.");
                model.ActivateRecipe(recipe);
                model.RenameRecipe(recipe, "Model_Renamed");
                if (model.RecipeName != "Model_Renamed" || model.StationFlows.Any(x => x.RecipeName == "Model_A") ||
                    model.StationFlows.Where(x => x.RecipeName == "Model_Renamed").Any(x => x.Flow == null || x.Flow.RecipeName != "Model_Renamed"))
                    throw new InvalidOperationException("Recipe rename did not propagate to station flows and active runtime state.");

                Console.WriteLine("PASS STRUCTURE EDITING: trigger selections retained; recipe switching; deferred/cross-flow node paste; station/recipe/flow copy and rename");
                return 0;
            }
        }

        private static System.Windows.Controls.ComboBox CreateTriggerFieldSelector(MainViewModel model, string propertyName)
        {
            var selector = new System.Windows.Controls.ComboBox { ItemsSource = model.AvailableTriggerMatchFields, IsEditable = true };
            selector.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, new System.Windows.Data.Binding(propertyName)
            {
                Source = model,
                Mode = System.Windows.Data.BindingMode.TwoWay,
                UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
            });
            return selector;
        }

        private static int TestLocalization()
        {
            LocalizationService.Initialize("en-US");
            if (!string.Equals(LocalizationService.T("文件(_F)"), "File (_F)", StringComparison.Ordinal))
                throw new InvalidOperationException("Chinese-to-English UI translation failed.");

            // A MenuItem renders its header through a template TextBlock whose Text
            // property may be empty while its Inline content contains the label. The
            // localization pass must translate the logical header without clearing
            // generated template content (the regression appeared as a blank menu).
            var testWindow = new System.Windows.Window();
            var root = new System.Windows.Controls.StackPanel();
            var menu = new System.Windows.Controls.Menu();
            var menuItem = new System.Windows.Controls.MenuItem { Header = "文件(_F)" };
            menu.Items.Add(menuItem);
            var addNodeButton = new System.Windows.Controls.Button { Content = "＋ 添加节点 ▼" };
            var addNodeMenu = new System.Windows.Controls.ContextMenu();
            var addNodeItem = new System.Windows.Controls.MenuItem { Header = "从节点目录选择..." };
            addNodeMenu.Items.Add(addNodeItem);
            addNodeButton.ContextMenu = addNodeMenu;
            var inlineText = new System.Windows.Controls.TextBlock();
            var inlineRun = new System.Windows.Documents.Run("模板文字");
            inlineText.Inlines.Add(inlineRun);
            root.Children.Add(menu);
            root.Children.Add(addNodeButton);
            root.Children.Add(inlineText);
            testWindow.Content = root;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            LocalizationService.Apply(testWindow);
            watch.Stop();
            if (!string.Equals(Convert.ToString(menuItem.Header), "File (_F)", StringComparison.Ordinal))
                throw new InvalidOperationException("Menu header localization failed.");
            if (!string.Equals(Convert.ToString(addNodeItem.Header), "Select from Node Catalog...", StringComparison.Ordinal))
                throw new InvalidOperationException("Context-menu localization failed.");
            if (!string.Equals(LocalizationService.T("深度学习"), "Deep Learning", StringComparison.Ordinal) ||
                !string.Equals(LocalizationService.T("控件工具箱（双击添加）"), "Control Toolbox (double-click to add)", StringComparison.Ordinal) ||
                !string.Equals(LocalizationService.TDynamic(@"图像已保存：C:\RunData\Images\1.bmp"), @"Image saved: C:\RunData\Images\1.bmp", StringComparison.Ordinal))
                throw new InvalidOperationException("Extended UI or runtime-message localization failed.");
            if (!string.Equals(inlineRun.Text, "模板文字", StringComparison.Ordinal))
                throw new InvalidOperationException("Localization cleared a template TextBlock inline.");
            if (watch.ElapsedMilliseconds > 500)
                throw new InvalidOperationException("Localization pass is unexpectedly slow: " + watch.ElapsedMilliseconds + " ms");

            LocalizationService.SetLanguage("zh-CN");
            if (!string.Equals(LocalizationService.T("File (_F)"), "文件(_F)", StringComparison.Ordinal))
                throw new InvalidOperationException("English-to-Chinese UI translation failed.");
            var productName = "VisionPro ToolBlock";
            var identifier = "IsOK";
            var status = "OK";
            var path = @"C:\Users\Operator\Documents\VisionFlowStudio\VisionPrograms\VisionFlowStudio.vfsproj";
            if (!string.Equals(LocalizationService.TDynamic(productName), productName, StringComparison.Ordinal) ||
                !string.Equals(LocalizationService.TDynamic(identifier), identifier, StringComparison.Ordinal) ||
                !string.Equals(LocalizationService.TDynamic(status), status, StringComparison.Ordinal) ||
                !string.Equals(LocalizationService.TDynamic(path), path, StringComparison.Ordinal))
                throw new InvalidOperationException("Chinese display corrupted an English product name, identifier, status or path.");
            var about = new AboutWindow();
            if (about.Icon == null || about.Content == null || about.Title.IndexOf("VisionFlow Studio", StringComparison.Ordinal) < 0)
                throw new InvalidOperationException("Custom About window did not load the application icon or content.");
            about.Close();
            testWindow.Close();
            Console.WriteLine("PASS LOCALIZATION: zh-CN <-> en-US; custom About window icon/content; runtime identifiers preserved; apply=" + watch.ElapsedMilliseconds + " ms");
            return 0;
        }

        private static void SetProjectFlow(MainViewModel model, string stationName, string recipeName, string flowName, string uniqueNodeName)
        {
            var flow = model.StationFlows.FirstOrDefault(x =>
                string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.RecipeName, recipeName, StringComparison.OrdinalIgnoreCase));
            if (flow == null) throw new InvalidOperationException("Missing station/recipe flow before save: " + stationName + "/" + recipeName);
            model.ActivateStationRecipe(flow);
            model.FlowName = flowName;
            model.AddNode("DelayNode");
            model.SelectedNode.NodeName = uniqueNodeName;
        }

        private static void AssertProjectFlow(MainViewModel model, string stationName, string recipeName, string flowName, string uniqueNodeName)
        {
            var flow = model.StationFlows.FirstOrDefault(x =>
                string.Equals(x.StationName, stationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.RecipeName, recipeName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.FlowName, flowName, StringComparison.OrdinalIgnoreCase));
            if (flow == null) throw new InvalidOperationException("Missing station/recipe/flow after load: " + stationName + "/" + recipeName + "/" + flowName);
            if (!string.Equals(flow.FlowName, flowName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Flow name mismatch for " + stationName + "/" + recipeName + ": " + flow.FlowName);
            if (flow.Flow == null || flow.Flow.Nodes == null || !flow.Flow.Nodes.Any(x => string.Equals(x.NodeName, uniqueNodeName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Flow nodes were not restored for " + stationName + "/" + recipeName + ": " + uniqueNodeName);
            model.ActivateStationRecipe(flow);
            if (!string.Equals(model.FlowName, flowName, StringComparison.OrdinalIgnoreCase) ||
                !model.FlowSteps.Any(x => string.Equals(x.NodeName, uniqueNodeName, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Loaded UI state does not match flow " + stationName + "/" + recipeName);
        }


        private sealed class RecordingLightSdk : ILightControllerSdk
        {
            public List<string> Events { get; } = new List<string>();

            public LightControllerConnection Connect(LightControllerDefinition definition)
            {
                Events.Add("connect");
                return new LightControllerConnection { Handle = 1, ConnectionType = 0 };
            }

            public void Disconnect(LightControllerConnection connection) { Events.Add("disconnect"); }
            public int GetChannelCount(LightControllerConnection connection) { return 4; }

            public void SetBrightness(LightControllerConnection connection, IReadOnlyList<LightChannelSetting> channels)
            {
                Events.Add("brightness:" + string.Join(",", channels.Select(x => x.Channel + "=" + x.Brightness)));
            }

            public void SetPower(LightControllerConnection connection, IReadOnlyList<int> channels, bool on)
            {
                Events.Add("power:" + (on ? "on:" : "off:") + string.Join(",", channels));
            }
        }

        private sealed class FakeVisionMaster : IVisionMasterAdapter
        {
            public int GetOutputsCallCount { get; private set; }
            public List<string> ImagePaths { get; } = new List<string>();
            public VisionPlatformStatus GetStatus() { return new VisionPlatformStatus { Name = "VM", Installed = true, Message = "test" }; }
            public System.Collections.Generic.IReadOnlyList<string> LoadSolution(string path, string password) { return new[] { "流程1" }; }
            public System.Collections.Generic.IReadOnlyList<VisionOutputDefinition> GetOutputs(VisionMasterRunConfig config) { GetOutputsCallCount++; return new VisionOutputDefinition[0]; }
            public NodeRunResult Run(VisionMasterRunConfig config, VisionContext context) { ImagePaths.Add(config.ImagePath); return new NodeRunResult { Status = NodeRunStatus.Ok }; }
            public void CloseSolution() { }
            public void Dispose() { }
        }
        private sealed class FakeVisionPro : IVisionProAdapter
        {
            public List<string> ImagePaths { get; } = new List<string>();
            public VisionPlatformStatus GetStatus() { return new VisionPlatformStatus { Name = "VP", Installed = true, Message = "test" }; }
            public System.Collections.Generic.IReadOnlyList<VisionOutputDefinition> GetOutputs(VisionProRunConfig config) { return new VisionOutputDefinition[0]; }
            public NodeRunResult Run(VisionProRunConfig config, VisionContext context) { ImagePaths.Add(config.ImagePath); return new NodeRunResult { Status = NodeRunStatus.Ok }; }
            public void Dispose() { }
        }
        private sealed class FakeHalcon : IHalconAdapter
        {
            public List<string> ImagePaths { get; } = new List<string>();
            public VisionPlatformStatus GetStatus() { return new VisionPlatformStatus { Name = "HALCON", Installed = true, Message = "test" }; }
            public System.Collections.Generic.IReadOnlyList<VisionOutputDefinition> GetOutputs(HalconRunConfig config)
            {
                return new[] { new VisionOutputDefinition { Name = "ResultImage", DataType = "Image" } };
            }
            public NodeRunResult Run(HalconRunConfig config, VisionContext context)
            {
                ImagePaths.Add(config.ImagePath);
                return new NodeRunResult
                {
                    Status = NodeRunStatus.Ok,
                    Outputs = new Dictionary<string, object>
                    {
                        { "ResultImage", new CameraFrameData { Width = 2, Height = 1, Stride = 6, BgrPixels = new byte[] { 10, 20, 30, 40, 50, 60 }, Timestamp = DateTime.Now } }
                    }
                };
            }
            public void ReloadProcedure(string path) { }
            public void Dispose() { }
        }

        private static int TestModeCommands()
        {
            var application = System.Windows.Application.Current ?? new System.Windows.Application();
            var root = Path.Combine(Path.GetTempPath(), "VisionFlowProjectModes_" + Guid.NewGuid().ToString("N"));
            var visionPrograms = Path.Combine(root, "VisionPrograms");
            var modeDirectory = Path.Combine(visionPrograms, "Mode_002");
            var sourceDirectory = Path.Combine(visionPrograms, "Source");
            var catalogPath = Path.Combine(visionPrograms, ProjectModeCatalog.FileName);
            var projectPath = Path.Combine(modeDirectory, "Model_002.vfsproj");
            var sourceProjectPath = Path.Combine(sourceDirectory, "Source.vfsproj");
            const string password = "ModeTestPassword";
            using (var vm = new FakeVisionMaster())
            using (var vp = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry())
            using (var communications = new CommunicationRegistry())
            {
                var model = new MainViewModel(vm, vp, halcon, cameras, communications);
                Directory.CreateDirectory(modeDirectory);
                Directory.CreateDirectory(sourceDirectory);
                try
                {
                    foreach (var flow in model.StationFlows)
                        foreach (var node in flow.Flow.Nodes)
                            foreach (var parameter in node.Parameters.Where(x => x.Key == "SolutionPath" || x.Key == "ToolBlockPath" || x.Key == "ProcedurePath" || x.Key == "ModelPath"))
                                parameter.Value = "";
                    foreach (var node in model.FlowSteps)
                        foreach (var parameter in node.Parameters.Where(x => x.Key == "SolutionPath" || x.Key == "ToolBlockPath" || x.Key == "ProcedurePath" || x.Key == "ModelPath"))
                            parameter.Value = "";
                    model.ProjectName = "Model_002";
                    model.Communications[0].Name = "TARGET_FILE_CHANNEL";
                    model.SaveProject(projectPath, password);
                    model.ProjectName = "SourceProject";
                    model.SaveProject(sourceProjectPath, password);
                    model.Communications[0].Name = "GLOBAL_ACTIVE_CHANNEL";
                    var modeMappings = new[]
                    {
                        new ProjectModeDefinition { ModeId = 0, DisplayName = "Source", ProjectPath = "Source/Source.vfsproj", Enabled = true },
                        new ProjectModeDefinition { ModeId = 2, DisplayName = "Model 002", ProjectPath = "Mode_002/Model_002.vfsproj", Enabled = true }
                    };
                    var addressTrigger = new ProjectModeTriggerDefinition
                    {
                        Enabled = true, Channel = "GLOBAL_ACTIVE_CHANNEL", Address = "DB7.0", DataType = "Int16", PollIntervalMs = 125
                    };
                    ProjectModeCatalog.Save(catalogPath, modeMappings, addressTrigger);
                    var restoredCatalog = ProjectModeCatalog.Load(catalogPath);
                    if (restoredCatalog.Version != 2 || restoredCatalog.Trigger == null || !restoredCatalog.Trigger.Enabled ||
                        restoredCatalog.Trigger.Channel != "GLOBAL_ACTIVE_CHANNEL" || restoredCatalog.Trigger.Address != "DB7.0" ||
                        restoredCatalog.Trigger.DataType != "Int16" || restoredCatalog.Trigger.PollIntervalMs != 125)
                        throw new InvalidOperationException("Protocol-neutral project switch trigger did not round trip.");
                    restoredCatalog.Trigger.Enabled = false;
                    ProjectModeCatalog.Save(catalogPath, modeMappings, restoredCatalog.Trigger);
                    model.ConfigureProjectSwitching(delegate { return password; }, catalogPath);
                    var manager = new ProjectModeManagerWindow(model);
                    try
                    {
                        if (!ReferenceEquals(manager.DataContext, model))
                            throw new InvalidOperationException("Project mode manager did not bind trigger fields to the main view model.");
                        manager.ShowInTaskbar = false;
                        manager.ShowActivated = false;
                        manager.Opacity = 0;
                        manager.Show();
                        manager.ApplyTemplate();
                        manager.UpdateLayout();
                        var enabledBox = FindBoundElement<System.Windows.Controls.CheckBox>(
                            manager, System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, "ProjectModeTriggerEnabled");
                        var channelBox = FindBoundElement<System.Windows.Controls.ComboBox>(
                            manager, System.Windows.Controls.ComboBox.TextProperty, "ProjectModeTriggerChannel");
                        var addressBox = FindBoundElement<System.Windows.Controls.TextBox>(
                            manager, System.Windows.Controls.TextBox.TextProperty, "ProjectModeTriggerAddress");
                        var intervalBox = FindBoundElement<System.Windows.Controls.TextBox>(
                            manager, System.Windows.Controls.TextBox.TextProperty, "ProjectModeTriggerPollIntervalMs");
                        var dataTypeBox = FindBoundElement<System.Windows.Controls.ComboBox>(
                            manager, System.Windows.Controls.Primitives.Selector.SelectedItemProperty, "ProjectModeTriggerDataType");
                        var saveButton = FindDefaultButton(manager);
                        if (enabledBox == null || channelBox == null || addressBox == null || intervalBox == null ||
                            dataTypeBox == null || saveButton == null || enabledBox.IsChecked != false ||
                            channelBox.Text != "GLOBAL_ACTIVE_CHANNEL" || addressBox.Text != "DB7.0" ||
                            intervalBox.Text != "125" || Convert.ToString(dataTypeBox.SelectedItem) != "Int16")
                            throw new InvalidOperationException("Project mode manager did not hydrate the saved trigger fields.");
                        channelBox.Text = "TRIGGER_CHANNEL_AFTER_SAVE";
                        addressBox.Text = "DB9.4";
                        dataTypeBox.SelectedItem = "UInt16";
                        intervalBox.Focus();
                        intervalBox.Text = "275";
                        saveButton.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                        var savedCatalog = ProjectModeCatalog.Load(catalogPath);
                        if (savedCatalog.Trigger == null || savedCatalog.Trigger.Enabled ||
                            savedCatalog.Trigger.Channel != "TRIGGER_CHANNEL_AFTER_SAVE" ||
                            savedCatalog.Trigger.Address != "DB9.4" || savedCatalog.Trigger.DataType != "UInt16" ||
                            savedCatalog.Trigger.PollIntervalMs != 275)
                            throw new InvalidOperationException("Project mode manager did not save the current trigger field values.");
                    }
                    finally { manager.Close(); }
                    var reopenedManager = new ProjectModeManagerWindow(model);
                    try
                    {
                        reopenedManager.ShowInTaskbar = false;
                        reopenedManager.ShowActivated = false;
                        reopenedManager.Opacity = 0;
                        reopenedManager.Show();
                        reopenedManager.ApplyTemplate();
                        reopenedManager.UpdateLayout();
                        var reopenedChannel = FindBoundElement<System.Windows.Controls.ComboBox>(
                            reopenedManager, System.Windows.Controls.ComboBox.TextProperty, "ProjectModeTriggerChannel");
                        var reopenedAddress = FindBoundElement<System.Windows.Controls.TextBox>(
                            reopenedManager, System.Windows.Controls.TextBox.TextProperty, "ProjectModeTriggerAddress");
                        var reopenedInterval = FindBoundElement<System.Windows.Controls.TextBox>(
                            reopenedManager, System.Windows.Controls.TextBox.TextProperty, "ProjectModeTriggerPollIntervalMs");
                        var reopenedDataType = FindBoundElement<System.Windows.Controls.ComboBox>(
                            reopenedManager, System.Windows.Controls.Primitives.Selector.SelectedItemProperty, "ProjectModeTriggerDataType");
                        if (reopenedChannel == null || reopenedAddress == null || reopenedInterval == null || reopenedDataType == null ||
                            reopenedChannel.Text != "TRIGGER_CHANNEL_AFTER_SAVE" || reopenedAddress.Text != "DB9.4" ||
                            reopenedInterval.Text != "275" || Convert.ToString(reopenedDataType.SelectedItem) != "UInt16")
                            throw new InvalidOperationException("Project mode manager did not restore trigger values after reopening.");
                    }
                    finally { reopenedManager.Close(); }
                    var processor = (ICommunicationCommandProcessor)model;
                    Func<string, object, CommunicationCommandResponse> send = (command, mode) =>
                    {
                        var fields = new Dictionary<string, object> { { "CmdId", 1742345678902L }, { "Command", command } };
                        if (mode != null) fields["RecipeMode"] = mode;
                        return processor.Process(new CommunicationCommandRequest { Protocol = "TCP/IP Server", Channel = "PLC_01", Fields = fields });
                    };
                    var setMode = send("SetMode", 2);
                    if (!setMode.Handled || Convert.ToInt32(setMode.Fields["Result"]) != 0 || Convert.ToString(setMode.Fields["Command"]) != "Status" || Convert.ToString(setMode.Fields["CmdId"]) != "1742345678902" || Convert.ToString(((IDictionary<string, object>)setMode.Fields["Data"])["Message"]) != "工程模式已加载")
                        throw new InvalidOperationException(string.Format("SetMode response mismatch. Result={0}; Error={1}; Message={2}", setMode.Fields.ContainsKey("Result") ? setMode.Fields["Result"] : null, setMode.Fields.ContainsKey("ErrorCode") ? setMode.Fields["ErrorCode"] : null, setMode.Fields.ContainsKey("Data") ? ((IDictionary<string, object>)setMode.Fields["Data"])["Message"] : null));
                    if (!string.Equals(model.CurrentProjectPath, projectPath, StringComparison.OrdinalIgnoreCase) || model.ProjectName != "Model_002" || model.ActiveProjectModeId != 2)
                        throw new InvalidOperationException(string.Format("SetMode did not load the mapped project. Path={0}; Project={1}; Mode={2}", model.CurrentProjectPath, model.ProjectName, model.ActiveProjectModeId));
                    if (model.Communications.Count != 1 || model.Communications[0].Name != "GLOBAL_ACTIVE_CHANNEL")
                        throw new InvalidOperationException("SetMode replaced the global communication configuration.");
                    var query = send("QueryStatus", null);
                    var queryData = (IDictionary<string, object>)query.Fields["Data"];
                    if (Convert.ToInt32(query.Fields["Result"]) != 0 || Convert.ToString(query.Fields["Command"]) != "Status" || !Convert.ToBoolean(queryData["Ready"]) || Convert.ToBoolean(queryData["Busy"]) || Convert.ToInt64(queryData["RecipeMode"]) != 2 || Convert.ToString(queryData["ProjectName"]) != "Model_002")
                        throw new InvalidOperationException("QueryStatus response mismatch.");
                    var backgroundHeartbeat = Task.Run(() => send("Heartbeat", null));
                    if (!backgroundHeartbeat.Wait(1000) || !backgroundHeartbeat.Result.Handled)
                        throw new InvalidOperationException("Heartbeat waited for the busy WPF dispatcher.");
                    var backgroundQuery = Task.Run(() => send("QueryStatus", null));
                    if (!backgroundQuery.Wait(1000) || !backgroundQuery.Result.Handled)
                        throw new InvalidOperationException("QueryStatus waited for the busy WPF dispatcher.");
                    model.ProjectName = "UnsavedEdit";
                    var blocked = send("SetMode", 2);
                    if (Convert.ToInt32(blocked.Fields["Result"]) == 0 || Convert.ToInt32(blocked.Fields["ErrorCode"]) != 4091 || model.ProjectName != "UnsavedEdit")
                        throw new InvalidOperationException("Unsaved project changes were not protected.");
                    model.ProjectName = "Model_002";
                    var heartbeat = send("Heartbeat", null);
                    if (Convert.ToInt64(heartbeat.Fields["CmdId"]) != 9000L || Convert.ToString(heartbeat.Fields["Command"]) != "HeartbeatAck" || heartbeat.Fields.ContainsKey("Data"))
                        throw new InvalidOperationException("Heartbeat response mismatch.");
                    var unknown = send("SetMode", 999);
                    if (Convert.ToInt32(unknown.Fields["Result"]) == 0 || Convert.ToInt32(unknown.Fields["ErrorCode"]) == 0)
                        throw new InvalidOperationException("Unknown mode was accepted.");
                    var applyAddressValue = typeof(MainViewModel).GetMethod("ApplyProjectModeTriggerValue", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (applyAddressValue == null) throw new InvalidOperationException("Protocol-neutral project switch handler was not found.");
                    applyAddressValue.Invoke(model, new object[]
                    {
                        (short)0,
                        new ProjectModeTriggerDefinition { Enabled = true, Channel = "GLOBAL_ACTIVE_CHANNEL", Address = "DB7.0", DataType = "Int16", PollIntervalMs = 125 },
                        model.Communications[0]
                    });
                    if (!string.Equals(model.CurrentProjectPath, sourceProjectPath, StringComparison.OrdinalIgnoreCase) || model.ProjectName != "SourceProject" || model.ActiveProjectModeId != 0)
                        throw new InvalidOperationException("Address-based project switch value did not load the mapped project.");
                    if (model.Communications.Count != 1 || model.Communications[0].Name != "GLOBAL_ACTIVE_CHANNEL")
                        throw new InvalidOperationException("Address-based project switch replaced the global communication configuration.");
                    string stored;
                    var file = Path.Combine(modeDirectory, "main.hdvp"); File.WriteAllText(file, "test");
                    if (!ProjectModeCatalog.TryCreateStoredProgramPath(root, projectPath, "Model_002", file, out stored) || stored != "main.hdvp")
                        throw new InvalidOperationException("Vision program relative path mismatch.");
                    if (ProjectModeCatalog.ResolveProgramPath(root, projectPath, "Model_002", stored) != file)
                        throw new InvalidOperationException("Vision program path did not round trip.");
                    var legacyDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VisionPrograms");
                    var legacyFile = Path.Combine(legacyDirectory, "LegacyPath_" + Guid.NewGuid().ToString("N") + ".hdvp");
                    Directory.CreateDirectory(legacyDirectory); File.WriteAllText(legacyFile, "legacy");
                    try
                    {
                        if (!string.Equals(model.ResolveVisionProgramPath(Path.GetFileName(legacyFile)), legacyFile, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Legacy VisionPrograms relative path fallback failed.");
                    }
                    finally { File.Delete(legacyFile); }
                    string storedProject;
                    if (!ProjectModeCatalog.TryCreateStoredProjectPath(catalogPath, projectPath, out storedProject) || storedProject != "Mode_002/Model_002.vfsproj")
                        throw new InvalidOperationException("Project catalog relative path mismatch.");
                    File.Delete(file);
                }
                finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
            }
            Console.WriteLine("PASS MODE COMMANDS: global trigger persistence, TCP SetMode, address-value project switch, preserved communication, unsaved-edit protection, QueryStatus, Heartbeat and project-local paths.");
            return 0;
        }

        private static T FindBoundElement<T>(System.Windows.DependencyObject root, System.Windows.DependencyProperty property, string path)
            where T : System.Windows.DependencyObject
        {
            var candidate = root as T;
            if (candidate != null)
            {
                var binding = System.Windows.Data.BindingOperations.GetBinding(candidate, property);
                if (binding != null && binding.Path != null && string.Equals(binding.Path.Path, path, StringComparison.Ordinal))
                    return candidate;
            }
            foreach (var child in System.Windows.LogicalTreeHelper.GetChildren(root))
            {
                var dependencyObject = child as System.Windows.DependencyObject;
                if (dependencyObject == null) continue;
                var match = FindBoundElement<T>(dependencyObject, property, path);
                if (match != null) return match;
            }
            return null;
        }

        private static System.Windows.Controls.Button FindDefaultButton(System.Windows.DependencyObject root)
        {
            var candidate = root as System.Windows.Controls.Button;
            if (candidate != null && candidate.IsDefault) return candidate;
            foreach (var child in System.Windows.LogicalTreeHelper.GetChildren(root))
            {
                var dependencyObject = child as System.Windows.DependencyObject;
                if (dependencyObject == null) continue;
                var match = FindDefaultButton(dependencyObject);
                if (match != null) return match;
            }
            return null;
        }

        private static int TestImageDocumentRouting()
        {
            var imagePath = Path.Combine(Path.GetTempPath(), "VisionFlowImageRouting_" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                var pixels = new byte[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120 };
                var bitmap = System.Windows.Media.Imaging.BitmapSource.Create(2, 2, 96, 96, System.Windows.Media.PixelFormats.Bgr24, null, pixels, 6);
                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using (var stream = File.Create(imagePath)) encoder.Save(stream);

                using (var visionMaster = new FakeVisionMaster())
                using (var visionPro = new FakeVisionPro())
                using (var halcon = new FakeHalcon())
                using (var cameras = new CameraRegistry())
                using (var communications = new CommunicationRegistry())
                {
                    var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                    while (model.ImageDocuments.Count < 3) model.NewStationRecipeFlow();
                    var documents = model.ImageDocuments.Take(3).ToArray();
                    var originalSources = documents.Select(x => new System.Windows.Media.Imaging.BitmapImage()).ToArray();
                    for (var i = 0; i < documents.Length; i++) documents[i].Source = originalSources[i];

                    var target = documents[1];
                    model.ActivateImageDocument(target);
                    model.FlowSteps.Clear();
                    var halconNode = FlowNodeViewModel.Create("流程B图像", "HalconProcedureNode", "算法", "HALCON",
                        "ProcedurePath", "fake.hdvp", "ImagePath", imagePath, "ImageSourceKey", "ImagePath");
                    model.FlowSteps.Add(halconNode);

                    // Deliberately select another card. Execution must still update only
                    // the active flow document captured at run start.
                    model.SelectedImageDocument = documents[0];
                    var beforeCycle = model.RuntimeCycleId;
                    model.RunAllCommand.Execute(null);
                    WaitUntil(() => model.RuntimeCycleId > beforeCycle, 3000, "Image routing flow did not finish.");

                    if (target.Source == null || target.Source.PixelWidth != 2 || target.Source.PixelHeight != 1)
                        throw new InvalidOperationException("The executed flow image document did not show the visual-node result image.");
                    if (!object.ReferenceEquals(documents[0].Source, originalSources[0]) ||
                        !object.ReferenceEquals(documents[2].Source, originalSources[2]))
                        throw new InvalidOperationException("Running one flow refreshed another flow image document.");

                    model.SelectedNode = halconNode;
                    if (target.Source == null || target.Source.PixelWidth != 2 || target.Source.PixelHeight != 1)
                        throw new InvalidOperationException("Selecting a visual node replaced the live result with its offline test image.");
                }
            }
            finally
            {
                if (File.Exists(imagePath)) File.Delete(imagePath);
            }

            Console.WriteLine("PASS IMAGE ROUTING: only the executed flow document refreshed, and node selection did not replace the live result with an offline test image");
            return 0;
        }
        private static int TestSaveImageNode()
        {
            var testRoot = Path.Combine(Path.GetTempPath(), "VisionFlowSaveImage_" + Guid.NewGuid().ToString("N"));
            var sourcePath = Path.Combine(testRoot, "source.bmp");
            var outputFolder = Path.Combine(testRoot, "Images");
            Directory.CreateDirectory(testRoot);
            try
            {
                var pixels = new byte[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120 };
                var bitmap = System.Windows.Media.Imaging.BitmapSource.Create(2, 2, 96, 96, System.Windows.Media.PixelFormats.Bgr24, null, pixels, 6);
                var sourceEncoder = new System.Windows.Media.Imaging.BmpBitmapEncoder();
                sourceEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using (var stream = File.Create(sourcePath)) sourceEncoder.Save(stream);

                using (var visionMaster = new FakeVisionMaster())
                using (var visionPro = new FakeVisionPro())
                using (var halcon = new FakeHalcon())
                using (var cameras = new CameraRegistry())
                using (var communications = new CommunicationRegistry())
                {
                    var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                    model.FlowSteps.Clear();
                    model.FlowSteps.Add(FlowNodeViewModel.Create("HALCON图像", "HalconProcedureNode", "算法", "HALCON",
                        "ProcedurePath", "fake.hdvp", "ImagePath", sourcePath, "ImageSourceKey", "CameraImagePath"));
                    var saveNode = FlowNodeViewModel.Create("保存图像", "SaveImageNode", "数据", "Common",
                        "ImageSourceKey", "ImagePath", "Folder", outputFolder, "Format", "png");
                    model.FlowSteps.Add(saveNode);
                    var beforeCycle = model.RuntimeCycleId;
                    model.RunAllCommand.Execute(null);
                    WaitUntil(() => model.RuntimeCycleId > beforeCycle, 3000, "Save-image flow did not finish.");

                    var files = Directory.Exists(outputFolder) ? Directory.GetFiles(outputFolder, "*.png") : new string[0];
                    if (saveNode.Status != "Ok" || files.Length != 1 || saveNode.Message.IndexOf(Path.GetFullPath(files[0]), StringComparison.OrdinalIgnoreCase) < 0)
                        throw new InvalidOperationException("SaveImageNode did not create one PNG file or report its full path.");
                    var signature = File.ReadAllBytes(files[0]).Take(8).ToArray();
                    if (!signature.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
                        throw new InvalidOperationException("SaveImageNode output did not contain a valid PNG signature.");
                }
            }
            finally
            {
                if (Directory.Exists(testRoot)) Directory.Delete(testRoot, true);
            }

            Console.WriteLine("PASS SAVE IMAGE NODE: upstream image routed, output folder created, PNG encoded and full path reported");
            return 0;
        }
        private static int TestCameraRouting()
        {
            var discovery = new FakeCameraProvider("Hikrobot");
            var instances = new List<FakeCameraProvider>();
            var factories = new Dictionary<string, Func<ICameraProvider>>(StringComparer.OrdinalIgnoreCase)
            {
                { "Hikrobot", () => { var item = new FakeCameraProvider("Hikrobot"); instances.Add(item); return item; } }
            };
            using (var cameras = new CameraRegistry(new ICameraProvider[] { discovery }, factories))
            {
                var cameraA = cameras.Connect("Hikrobot", "CAMERA-A");
                var cameraAAgain = cameras.Connect("Hikrobot", "CAMERA-A");
                if (!ReferenceEquals(cameraA, cameraAAgain) || instances.Count != 1 || instances[0].ConnectCount != 1)
                    throw new InvalidOperationException("Same serial number should reuse one dedicated camera instance.");

                var cameraB = cameras.Connect("Hikrobot", "CAMERA-B");
                if (ReferenceEquals(cameraA, cameraB) || instances.Count != 2)
                    throw new InvalidOperationException("Different serial numbers must use different camera instances.");
                if (!cameraA.IsConnected || !cameraB.IsConnected)
                    throw new InvalidOperationException("Connecting CAMERA-B must not disconnect CAMERA-A.");
                if (cameraA.ConnectedDevice.DeviceId != "CAMERA-A" || cameraB.ConnectedDevice.DeviceId != "CAMERA-B")
                    throw new InvalidOperationException("Dedicated camera instances reported the wrong connected device.");

                cameras.Disconnect("Hikrobot", "CAMERA-A");
                if (cameraA.IsConnected || !cameraB.IsConnected)
                    throw new InvalidOperationException("Disconnecting CAMERA-A must leave CAMERA-B connected.");

                var blankRejected = false;
                try { cameras.Connect("Hikrobot", string.Empty); }
                catch (InvalidOperationException) { blankRejected = true; }
                if (!blankRejected) throw new InvalidOperationException("Blank camera device ID was not rejected.");
            }

            var mismatchRejected = false;
            var mismatchDiscovery = new FakeCameraProvider("Hikrobot");
            var mismatchFactories = new Dictionary<string, Func<ICameraProvider>>(StringComparer.OrdinalIgnoreCase)
            {
                { "Hikrobot", () => new FakeCameraProvider("Hikrobot", "WRONG-CAMERA") }
            };
            using (var cameras = new CameraRegistry(new ICameraProvider[] { mismatchDiscovery }, mismatchFactories))
            {
                try { cameras.Connect("Hikrobot", "CAMERA-A"); }
                catch (InvalidOperationException ex) { mismatchRejected = ex.Message.IndexOf("实际连接", StringComparison.OrdinalIgnoreCase) >= 0; }
            }
            if (!mismatchRejected) throw new InvalidOperationException("Actual-device mismatch was not rejected.");

            var flowInstances = new List<FakeCameraProvider>();
            var flowFactories = new Dictionary<string, Func<ICameraProvider>>(StringComparer.OrdinalIgnoreCase)
            {
                { "Hikrobot", () => { var item = new FakeCameraProvider("Hikrobot"); flowInstances.Add(item); return item; } }
            };
            using (var visionMaster = new FakeVisionMaster())
            using (var visionPro = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry(new ICameraProvider[] { new FakeCameraProvider("Hikrobot") }, flowFactories))
            using (var communications = new CommunicationRegistry())
            {
                var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, communications);
                var configured = model.Cameras.First(x => string.Equals(x.StationName, model.StationName, StringComparison.OrdinalIgnoreCase));
                configured.Vendor = "Hikrobot"; configured.DeviceId = "CAMERA-ON-DEMAND"; configured.TriggerMode = "Off";
                model.FlowSteps.Clear();
                var cameraNode = FlowNodeViewModel.Create("工业相机采图", "CameraGrabNode", "采集", "Camera", "CameraName", configured.Name, "TimeoutMs", "3000");
                var offlinePath = Path.Combine(Path.GetTempPath(), "VisionFlowOffline_" + Guid.NewGuid().ToString("N") + ".bmp");
                model.FlowSteps.Add(cameraNode);
                model.FlowSteps.Add(FlowNodeViewModel.Create("HALCON 路由验证", "HalconProcedureNode", "算法", "HALCON",
                    "ProcedurePath", "fake.hdvp", "ImagePath", offlinePath, "ImageSourceKey", cameraNode.NodeName + ".CameraImagePath"));
                var beforeCycle = model.RuntimeCycleId;
                model.RunAllCommand.Execute(null);
                WaitUntil(() => model.RuntimeCycleId > beforeCycle, 3000, "On-demand camera flow did not finish.");
                var used = flowInstances.SingleOrDefault();
                if (used == null || used.AcquireCount != 1 || used.StopAcquisitionCount != 1 || used.IsAcquiring)
                    throw new InvalidOperationException("Camera flow did not stop the acquisition stream after one frame.");
                var capturedPath = cameraNode.Get("LastImagePath", string.Empty);
                if (halcon.ImagePaths.Count != 1 || string.IsNullOrWhiteSpace(capturedPath) ||
                    !string.Equals(halcon.ImagePaths[0], capturedPath, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(halcon.ImagePaths[0], offlinePath, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("HALCON did not receive the explicitly selected camera image route.");
            }

            Console.WriteLine("PASS CAMERA ROUTING: dedicated handles, identity mismatch rejected, single-frame flow stopped idle acquisition, HALCON consumed the selected camera image");
            return 0;
        }

        private sealed class FakeCameraProvider : ICameraProvider, ICameraAcquisitionControl
        {
            private readonly string _forcedDeviceId;
            private readonly Func<string, bool> _connectShouldFail;
            public FakeCameraProvider(string vendor, string forcedDeviceId = null, Func<string, bool> connectShouldFail = null) { Vendor = vendor; _forcedDeviceId = forcedDeviceId; _connectShouldFail = connectShouldFail; }
            public string Vendor { get; private set; }
            public bool IsConnected { get; private set; }
            public CameraDeviceInfo ConnectedDevice { get; private set; }
            public int ConnectCount { get; private set; }
            public int AcquireCount { get; private set; }
            public int StopAcquisitionCount { get; private set; }
            public bool IsAcquiring { get; private set; }
            public string LastDeviceId { get; private set; }
            public IReadOnlyList<CameraDeviceInfo> Enumerate() { return new CameraDeviceInfo[0]; }
            public void Connect(string deviceId)
            {
                ConnectCount++;
                LastDeviceId = deviceId;
                if (_connectShouldFail != null && _connectShouldFail(deviceId)) throw new InvalidOperationException("Fake camera unavailable: " + deviceId);
                var actual = string.IsNullOrWhiteSpace(_forcedDeviceId) ? deviceId : _forcedDeviceId;
                ConnectedDevice = new CameraDeviceInfo { Vendor = Vendor, DeviceId = actual, SerialNumber = actual, DisplayName = "Fake " + actual };
                IsConnected = true;
            }
            public CameraSettings GetSettings() { return new CameraSettings(); }
            public void ApplySettings(CameraSettings settings) { }
            public void LoadUserSet(string userSet) { }
            public void SaveUserSet(string userSet) { }
            public CameraFrameData Acquire(int timeoutMs)
            {
                AcquireCount++; IsAcquiring = true;
                return new CameraFrameData { Width = 2, Height = 2, Stride = 6, BgrPixels = new byte[12], Timestamp = DateTime.Now };
            }
            public void StopAcquisition() { StopAcquisitionCount++; IsAcquiring = false; }
            public void Disconnect() { IsConnected = false; IsAcquiring = false; ConnectedDevice = null; }
            public void Dispose() { Disconnect(); }
        }
        private static int TestHikrobotConnect(string[] args)
        {
            if (args.Any(x => string.Equals(x, "--app", StringComparison.OrdinalIgnoreCase)))
            {
                VisionMasterRuntime.Initialize();
                Console.WriteLine("APP INIT: VisionMaster runtime initialized");
            }
            using (var cameras = new CameraRegistry())
            {
                if (args.Length > 2 && string.Equals(args[2], "--all", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var item in cameras.EnumerateAll())
                        Console.WriteLine(string.Format("ALL: vendor={0}, name={1}, serial={2}, id={3}", item.Vendor, item.DisplayName, item.SerialNumber, item.DeviceId));
                }
                var provider = cameras.Get("Hikrobot"); var devices = provider.Enumerate();
                foreach (var item in devices) Console.WriteLine(string.Format("HIK: {0}, serial={1}, ip={2}, id={3}", item.DisplayName, item.SerialNumber, item.IpAddress, item.DeviceId));
                if (devices.Count == 0) throw new InvalidOperationException("No Hikrobot camera enumerated.");
                var serial = args.Length > 1 ? args[1] : devices[0].DeviceId;
                provider.Connect(serial); Console.WriteLine("CONNECTED: " + serial);
                var settings = provider.GetSettings(); Console.WriteLine(string.Format("SETTINGS: exposure={0}, gain={1}", settings.ExposureUs, settings.Gain));
                provider.Disconnect(); Console.WriteLine("DISCONNECTED"); return 0;
            }
        }

        private static int TestCommunications()
        {
            var hsl = Assembly.Load("HslCommunication");
            if (hsl.GetName().Version == null || hsl.GetName().Version.ToString() != "7.0.0.0")
                throw new InvalidOperationException("HslCommunication version mismatch: " + hsl.GetName().Version);
            var requiredTypes = new[]
            {
                "HslCommunication.Profinet.Siemens.SiemensS7Net",
                "HslCommunication.Profinet.Melsec.MelsecMcAsciiNet",
                "HslCommunication.ModBus.ModbusTcpNet",
                "HslCommunication.ModBus.ModbusRtu",
                "HslCommunication.Profinet.Omron.OmronFinsNet",
                "HslCommunication.Profinet.AllenBradley.AllenBradleyNet"
            };
            foreach (var name in requiredTypes)
                if (hsl.GetType(name, false) == null) throw new TypeLoadException(name);
            if (CommunicationRegistry.Protocols.Length < requiredTypes.Length + 2 ||
                !CommunicationRegistry.Protocols.Contains("TCP/IP Client") ||
                !CommunicationRegistry.Protocols.Contains("TCP/IP Server"))
                throw new InvalidOperationException("Communication protocol registry is incomplete.");
            TestCommunicationConfigurationRoundTrip();
            TestTcpFlowRouting();
            TestTcpTextRoundTrip();
            TestTcpDefensiveReceiveLimits();
            TestTcpLengthPrefixedJsonRoundTrip();
            TestTcpReconnectResultRouting();
            TestTcpFlowDispatcherEndToEnd();
            Console.WriteLine("PASS HSL: " + hsl.GetName().Version + ", protocols=" + string.Join(", ", CommunicationRegistry.Protocols));
            Console.WriteLine("DATA TYPES: " + string.Join(", ", CommunicationRegistry.DataTypes));
            return 0;
        }

        private static void TestCommunicationConfigurationRoundTrip()
        {
            var document = new FlowDocument
            {
                CommunicationTrigger = new CommunicationTriggerDefinition
                {
                    Channel = "TCP_SERVER",
                    Mode = "TextEquals",
                    ExpectedValue = "RUN",
                    MatchField = "Command",
                    RecipeSwitchCommandField = "Command",
                    RecipeSwitchCommandValue = "SetMode",
                    RecipeSwitchValueField = "RecipeMode",
                    Fields = new List<CommunicationFieldExtractionDefinition>
                    {
                        new CommunicationFieldExtractionDefinition { Name = "Command", Mode = "Delimited", FieldIndex = 0 },
                        new CommunicationFieldExtractionDefinition { Name = "SerialNumber", Mode = "Delimited", FieldIndex = 1 },
                        new CommunicationFieldExtractionDefinition { Name = "Model", Mode = "Position", Start = 10, Length = 7 },
                        new CommunicationFieldExtractionDefinition { Name = "TaskId", Mode = "JsonPath", JsonPath = "TaskId" }
                    }
                }
            };
            var serializer = new DataContractJsonSerializer(typeof(FlowDocument));
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, document); stream.Position = 0;
                var restored = (FlowDocument)serializer.ReadObject(stream);
                if (restored == null || restored.CommunicationTrigger == null || restored.CommunicationTrigger.MatchField != "Command" || restored.CommunicationTrigger.RecipeSwitchCommandField != "Command" || restored.CommunicationTrigger.RecipeSwitchValueField != "RecipeMode" || restored.CommunicationTrigger.Fields == null || restored.CommunicationTrigger.Fields.Count != 4 || restored.CommunicationTrigger.Fields[2].Mode != "Position" || restored.CommunicationTrigger.Fields[3].Mode != "JsonPath" || restored.CommunicationTrigger.Fields[3].JsonPath != "TaskId")
                    throw new InvalidOperationException("TCP communication trigger extraction settings were not serialized correctly.");
            }
            var channelSerializer = new DataContractJsonSerializer(typeof(CommunicationDefinition));
            using (var stream = new MemoryStream())
            {
                channelSerializer.WriteObject(stream, new CommunicationDefinition { Protocol = "TCP/IP Server", FrameMode = "LengthPrefix", LengthPrefixBytes = 4, LengthByteOrder = "BigEndian", MaxFrameBytes = 1024, PayloadFormat = "Json", FieldSeparator = "<SEP>", SendTerminator = "<SEND_END>", ReceiveTerminator = "<RECV_END>", AutoResponses = new List<CommunicationAutoResponseDefinition> { new CommunicationAutoResponseDefinition { MatchPath = "Command", ExpectedValue = "Heartbeat", ResponseTemplate = "{\"CmdId\":{{CmdId}},\"Command\":\"HeartbeatAck\"}" } } }); stream.Position = 0;
                var restored = (CommunicationDefinition)channelSerializer.ReadObject(stream);
                if (restored.FrameMode != "LengthPrefix" || restored.LengthPrefixBytes != 4 || restored.LengthByteOrder != "BigEndian" || restored.MaxFrameBytes != 1024 || restored.PayloadFormat != "Json" || restored.FieldSeparator != "<SEP>" || restored.SendTerminator != "<SEND_END>" || restored.ReceiveTerminator != "<RECV_END>" || restored.AutoResponses == null || restored.AutoResponses.Count != 1)
                    throw new InvalidOperationException("TCP delimiter settings were not serialized correctly.");
            }
            Console.WriteLine("PASS TCP/IP communication configuration round trip");
        }

        private static void TestTcpFlowRouting()
        {
            var channel = new CommunicationDefinition { Name = "GLOBAL_TCP_SERVER", Protocol = "TCP/IP Server", PayloadFormat = "Json" };
            var flows = new[] { "A", "B", "C" }.Select(camera => new StationRecipeFlowDefinition
            {
                StationName = "Station_" + camera,
                RecipeName = "Model_A",
                FlowId = "Camera_" + camera,
                FlowName = "Camera " + camera,
                Enabled = true,
                Flow = new FlowDocument
                {
                    CommunicationTrigger = new CommunicationTriggerDefinition
                    {
                        Channel = channel.Name,
                        Mode = "TextEquals",
                        MatchField = "Camera",
                        ExpectedValue = camera,
                        Fields = new List<CommunicationFieldExtractionDefinition>
                        {
                            new CommunicationFieldExtractionDefinition { Name = "Command", Mode = "JsonPath", JsonPath = "Command" },
                            new CommunicationFieldExtractionDefinition { Name = "Camera", Mode = "JsonPath", JsonPath = "Camera" },
                            new CommunicationFieldExtractionDefinition { Name = "TaskId", Mode = "JsonPath", JsonPath = "TaskId" }
                        }
                    }
                }
            }).ToList();

            var evaluations = TcpFlowRouteEvaluator.Evaluate(
                flows,
                channel,
                "{\"Command\":\"Trigger\",\"Camera\":\"B\",\"TaskId\":\"SN-002\"}",
                "connection-2");
            var matches = evaluations.Where(x => x.Matched).ToList();
            if (matches.Count != 1 || matches[0].Flow.FlowId != "Camera_B")
                throw new InvalidOperationException("Shared TCP server did not select the unique Camera B flow.");
            if (Convert.ToString(matches[0].TriggerData["CommunicationTrigger.TaskId"]) != "SN-002" ||
                Convert.ToString(matches[0].TriggerData["CommunicationTrigger.ConnectionId"]) != "connection-2")
                throw new InvalidOperationException("Shared TCP route did not preserve extracted trigger context.");

            flows[2].Flow.CommunicationTrigger.ExpectedValue = "B";
            var ambiguous = TcpFlowRouteEvaluator.Evaluate(flows, channel, "{\"Command\":\"Trigger\",\"Camera\":\"B\",\"TaskId\":\"SN-003\"}", "connection-3");
            if (ambiguous.Count(x => x.Matched) != 2)
                throw new InvalidOperationException("Ambiguous shared TCP routes were not detected by the evaluator.");
            Console.WriteLine("PASS TCP/IP shared-server multi-flow routing");
        }

        private static void TestTcpFlowDispatcherEndToEnd()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start(); var port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            using (var visionMaster = new FakeVisionMaster())
            using (var visionPro = new FakeVisionPro())
            using (var halcon = new FakeHalcon())
            using (var cameras = new CameraRegistry())
            using (var serverRegistry = new CommunicationRegistry())
            using (var clientRegistry = new CommunicationRegistry())
            {
                var model = new MainViewModel(visionMaster, visionPro, halcon, cameras, serverRegistry);
                var server = model.Communications[0];
                server.Name = "GLOBAL_TCP_SERVER_E2E"; server.Protocol = "TCP/IP Server"; server.Host = "127.0.0.1"; server.Port = port;
                server.FrameMode = "Terminator"; server.ReceiveTerminator = "\\r\\n"; server.SendTerminator = "\\r\\n"; server.PayloadFormat = "Json";
                var client = new CommunicationDefinition
                {
                    Name = "GLOBAL_TCP_CLIENT_E2E", Protocol = "TCP/IP Client", Host = "127.0.0.1", Port = port,
                    FrameMode = "Terminator", ReceiveTerminator = "\\r\\n", SendTerminator = "\\r\\n", PayloadFormat = "Json"
                };

                var flowA = model.StationFlows.First();
                model.FlowName = "Camera A";
                model.FlowSteps.Clear(); model.FlowSteps.Add(FlowNodeViewModel.Create("A 已运行", "LogNode", "数据", "Common", "Message", "A"));
                model.TriggerChannel = server.Name; model.TriggerMode = "TextEquals"; model.TriggerMatchField = "Camera"; model.TriggerExpectedValue = "A"; model.TriggerPollIntervalMs = 20;
                model.CommunicationTriggerFields.Clear();
                model.CommunicationTriggerFields.Add(new CommunicationFieldExtractionViewModel { Name = "Command", Mode = "JsonPath", JsonPath = "Command" });
                model.CommunicationTriggerFields.Add(new CommunicationFieldExtractionViewModel { Name = "Camera", Mode = "JsonPath", JsonPath = "Camera" });
                model.CommunicationTriggerFields.Add(new CommunicationFieldExtractionViewModel { Name = "TaskId", Mode = "JsonPath", JsonPath = "TaskId" });
                model.CommitProjectStructure();
                flowA = model.StationFlows.First();
                var flowB = new StationRecipeFlowDefinition
                {
                    StationName = flowA.StationName, RecipeName = flowA.RecipeName, FlowId = "Camera_B", FlowName = "Camera B", Enabled = true,
                    Flow = new FlowDocument
                    {
                        ProjectName = model.ProjectName, StationName = flowA.StationName, RecipeName = flowA.RecipeName, FlowName = "Camera B",
                        Nodes = new List<FlowNodeConfig>
                        {
                            FlowNodeViewModel.Create("冷启动脚本", "CSharpScriptNode", "脚本", "CSharp", "Code", "SetOutput(\"Prepared\", true);", "OutputNames", "Prepared").ToConfig(),
                            FlowNodeViewModel.Create("B 已运行", "LogNode", "数据", "Common", "Message", "B").ToConfig()
                        },
                        CommunicationTrigger = CreateCameraRouteTrigger(server.Name, "B")
                    }
                };
                model.StationFlows.Add(flowB);

                model.RunCommunicationTriggerCommand.Execute(null);
                WaitUntil(() => model.IsCommunicationTriggerRunning, 3000, "TCP dispatcher did not enter armed state.");
                WaitUntil(() => model.Logs.Any(x => x.Message.Contains("C# 脚本 1 个")), 5000, "TCP dispatcher did not precompile the routed C# script.");
                var connected = clientRegistry.TestConnection(client);
                if (!connected.Success) throw new InvalidOperationException("TCP dispatcher test client failed to connect: " + connected.Message);
                var sent = clientRegistry.WriteRawText(client, "{\"Command\":\"Trigger\",\"Camera\":\"B\",\"TaskId\":\"SN-E2E-002\"}");
                if (!sent.Success) throw new InvalidOperationException("TCP dispatcher test trigger failed to send: " + sent.Message);
                WaitUntil(() => string.Equals(model.FlowName, "Camera B", StringComparison.Ordinal) && model.Logs.Any(x => x.Message.Contains("B 已运行")), 5000, "Shared TCP dispatcher did not run Camera B flow.");
                model.StopCommand.Execute(null);
                WaitUntil(() => !model.IsCommunicationTriggerRunning && !model.IsBusy, 3000, "TCP dispatcher did not stop cleanly.");
            }
            Console.WriteLine("PASS TCP/IP shared-server dispatcher end to end");
        }

        private static void TestTcpReconnectResultRouting()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start(); var port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            var serverConfig = new CommunicationDefinition
            {
                Name = "TCP_RECONNECT_SERVER", Protocol = "TCP/IP Server", Host = "127.0.0.1", Port = port,
                FrameMode = "Terminator", ReceiveTerminator = "\\r\\n", SendTerminator = "\\r\\n",
                PayloadFormat = "Json", ReconnectResultGraceMs = 5000
            };
            var clientConfig = new CommunicationDefinition
            {
                Name = "TCP_RECONNECT_CLIENT", Protocol = "TCP/IP Client", Host = "127.0.0.1", Port = port,
                FrameMode = "Terminator", ReceiveTerminator = "\\r\\n", SendTerminator = "\\r\\n", PayloadFormat = "Json"
            };

            using (var server = new CommunicationRegistry())
            {
                if (!server.EnsureReady(serverConfig).Success) throw new InvalidOperationException("Reconnect test server did not start.");
                string originalConnectionId;
                using (var firstClient = new CommunicationRegistry())
                {
                    if (!firstClient.TestConnection(clientConfig).Success) throw new InvalidOperationException("Initial reconnect test client did not connect.");
                    if (!firstClient.WriteRawText(clientConfig, "{\"Command\":\"Trigger\",\"TaskId\":\"RECONNECT-001\"}").Success)
                        throw new InvalidOperationException("Initial reconnect test request was not sent.");
                    var watch = Stopwatch.StartNew();
                    CommunicationOperationResult request;
                    do
                    {
                        request = server.ReceiveText(serverConfig);
                        if (!request.Success) throw new InvalidOperationException(request.Message);
                        if (!request.HasValue) Thread.Sleep(10);
                    }
                    while (!request.HasValue && watch.ElapsedMilliseconds < 3000);
                    if (!request.HasValue || string.IsNullOrWhiteSpace(request.ConnectionId)) throw new TimeoutException("Server did not retain the original TCP connection identity.");
                    originalConnectionId = request.ConnectionId;
                }

                Thread.Sleep(250);
                using (var reconnectedClient = new CommunicationRegistry())
                {
                    if (!reconnectedClient.TestConnection(clientConfig).Success) throw new InvalidOperationException("Reconnect test client did not reconnect.");
                    Thread.Sleep(100);
                    var result = server.WriteRawText(serverConfig, "{\"Command\":\"TriggerResult\",\"TaskId\":\"RECONNECT-001\"}", originalConnectionId);
                    if (!result.Success) throw new InvalidOperationException("Result was not routed to the unique reconnected client: " + result.Message);
                    var received = WaitForTcpMessage(reconnectedClient, clientConfig, 3000);
                    object taskId;
                    if (!CommunicationRegistry.TryGetJsonPathValue(received, "TaskId", out taskId) || Convert.ToString(taskId) != "RECONNECT-001")
                        throw new InvalidOperationException("Reconnected client received the wrong result: " + received);
                }
            }
            Console.WriteLine("PASS TCP/IP reconnect result routing: original request identity -> unique same-address reconnect");
        }

        private static CommunicationTriggerDefinition CreateCameraRouteTrigger(string channel, string camera)
        {
            return new CommunicationTriggerDefinition
            {
                Channel = channel, Mode = "TextEquals", MatchField = "Camera", ExpectedValue = camera, PollIntervalMs = 20,
                Fields = new List<CommunicationFieldExtractionDefinition>
                {
                    new CommunicationFieldExtractionDefinition { Name = "Command", Mode = "JsonPath", JsonPath = "Command" },
                    new CommunicationFieldExtractionDefinition { Name = "Camera", Mode = "JsonPath", JsonPath = "Camera" },
                    new CommunicationFieldExtractionDefinition { Name = "TaskId", Mode = "JsonPath", JsonPath = "TaskId" }
                }
            };
        }

        private static void WaitUntil(Func<bool> condition, int timeoutMs, string error)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                if (watch.ElapsedMilliseconds >= timeoutMs) throw new TimeoutException(error);
                Thread.Sleep(20);
            }
        }

        private static void TestTcpTextRoundTrip()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            var serverConfig = new CommunicationDefinition { Name = "TCP_SERVER_TEST", Protocol = "TCP/IP Server", Host = "127.0.0.1", Port = port, TextEncoding = "UTF-8", FieldSeparator = "|", SendTerminator = "<RESULT_END>", ReceiveTerminator = "<REQUEST_END>" };
            var clientConfig = new CommunicationDefinition { Name = "TCP_CLIENT_TEST", Protocol = "TCP/IP Client", Host = "127.0.0.1", Port = port, TextEncoding = "UTF-8", FieldSeparator = "|", SendTerminator = "<REQUEST_END>", ReceiveTerminator = "<RESULT_END>" };
            using (var server = new CommunicationRegistry())
            using (var client = new CommunicationRegistry())
            {
                var serverStart = server.TestConnection(serverConfig);
                if (!serverStart.Success) throw new InvalidOperationException("TCP server start failed: " + serverStart.Message);
                var clientStart = client.TestConnection(clientConfig);
                if (!clientStart.Success) throw new InvalidOperationException("TCP client connect failed: " + clientStart.Message);
                var triggerSend = client.WriteCombined(clientConfig, new[]
                {
                    new CommunicationTextField { DataType = "String", Value = "RUN" },
                    new CommunicationTextField { DataType = "String", Value = "SN001" },
                    new CommunicationTextField { DataType = "String", Value = "MODEL-A" }
                });
                if (!triggerSend.Success) throw new InvalidOperationException("TCP client send failed: " + triggerSend.Message);
                var receivedTrigger = WaitForTcpMessage(server, serverConfig, 3000);
                if (!string.Equals(receivedTrigger, "RUN|SN001|MODEL-A", StringComparison.Ordinal)) throw new InvalidOperationException("TCP server received unexpected message: " + receivedTrigger);
                var fields = CommunicationRegistry.ExtractTextFields(receivedTrigger, serverConfig.FieldSeparator, new[]
                {
                    new CommunicationFieldExtractionDefinition { Name = "Command", Mode = "Delimited", FieldIndex = 0 },
                    new CommunicationFieldExtractionDefinition { Name = "SerialNumber", Mode = "Delimited", FieldIndex = 1 },
                    new CommunicationFieldExtractionDefinition { Name = "Model", Mode = "Position", Start = 10, Length = 7 }
                });
                if (fields["Command"] != "RUN" || fields["SerialNumber"] != "SN001" || fields["Model"] != "MODEL-A")
                    throw new InvalidOperationException("TCP field extraction returned unexpected values.");
                var resultSend = server.WriteCombined(serverConfig, new[]
                {
                    new CommunicationTextField { Template = "RESULT:{Value}", DataType = "Bool", Value = true },
                    new CommunicationTextField { Template = "SN:{Value}", DataType = "String", Value = fields["SerialNumber"] },
                    new CommunicationTextField { Template = "SCORE:{Value}", DataType = "Double", Value = 98.5 }
                });
                if (!resultSend.Success) throw new InvalidOperationException("TCP server send failed: " + resultSend.Message);
                var receivedResult = WaitForTcpMessage(client, clientConfig, 3000);
                if (!string.Equals(receivedResult, "RESULT:True|SN:SN001|SCORE:98.5", StringComparison.Ordinal)) throw new InvalidOperationException("TCP client received unexpected message: " + receivedResult);
            }
            Console.WriteLine("PASS TCP/IP text client/server round trip");
        }

        private static void TestTcpDefensiveReceiveLimits()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start(); var port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            var boundedConfig = new CommunicationDefinition
            {
                Name = "TCP_TERMINATOR_LIMIT_TEST", Protocol = "TCP/IP Server", Host = "127.0.0.1", Port = port,
                TextEncoding = "UTF-8", FrameMode = "Terminator", ReceiveTerminator = "<END>", SendTerminator = "<END>", MaxFrameBytes = 32
            };
            using (var server = new CommunicationRegistry())
            {
                if (!server.TestConnection(boundedConfig).Success) throw new InvalidOperationException("Terminator limit test server did not start.");
                using (var rawClient = new TcpClient())
                {
                    rawClient.NoDelay = true; rawClient.Connect(IPAddress.Loopback, port);
                    var stream = rawClient.GetStream();
                    var maximumBody = new string('A', 32);
                    var bodyAndPartialTerminator = System.Text.Encoding.UTF8.GetBytes(maximumBody + "<END");
                    stream.Write(bodyAndPartialTerminator, 0, bodyAndPartialTerminator.Length); stream.Flush();
                    Thread.Sleep(50);
                    var incomplete = server.ReceiveText(boundedConfig);
                    if (!incomplete.Success || incomplete.HasValue)
                        throw new InvalidOperationException("A maximum-size frame with a partial terminator was rejected or delivered early.");
                    stream.WriteByte((byte)'>'); stream.Flush();
                    var boundaryMessage = WaitForTcpMessage(server, boundedConfig, 3000);
                    if (!string.Equals(boundaryMessage, maximumBody, StringComparison.Ordinal))
                        throw new InvalidOperationException("Maximum-size terminator frame was not preserved.");

                    var oversized = System.Text.Encoding.UTF8.GetBytes(new string('B', 33));
                    stream.Write(oversized, 0, oversized.Length); stream.Flush();
                    var failure = WaitForTcpFailure(server, boundedConfig, 3000);
                    if (failure.Message == null || failure.Message.IndexOf("超过上限 32 字节", StringComparison.Ordinal) < 0)
                        throw new InvalidOperationException("Oversized terminator frame did not report a diagnostic length error: " + failure.Message);
                }

                using (var recoveryClient = new TcpClient())
                {
                    recoveryClient.NoDelay = true; recoveryClient.Connect(IPAddress.Loopback, port);
                    var recoveryFrame = System.Text.Encoding.UTF8.GetBytes("RECOVERED<END>");
                    var recoveryStream = recoveryClient.GetStream();
                    recoveryStream.Write(recoveryFrame, 0, recoveryFrame.Length); recoveryStream.Flush();
                    if (!string.Equals(WaitForTcpMessage(server, boundedConfig, 3000), "RECOVERED", StringComparison.Ordinal))
                        throw new InvalidOperationException("TCP server did not continue listening after disconnecting the oversized-frame client.");
                }
            }

            probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start(); port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            var queueConfig = new CommunicationDefinition
            {
                Name = "TCP_QUEUE_LIMIT_TEST", Protocol = "TCP/IP Server", Host = "127.0.0.1", Port = port,
                TextEncoding = "UTF-8", FrameMode = "Terminator", ReceiveTerminator = "\n", SendTerminator = "\n", MaxFrameBytes = 32
            };
            using (var server = new CommunicationRegistry())
            using (var traceText = new StringWriter())
            using (var traceListener = new TextWriterTraceListener(traceText))
            {
                Trace.Listeners.Add(traceListener);
                try
                {
                    if (!server.TestConnection(queueConfig).Success) throw new InvalidOperationException("Queue limit test server did not start.");
                    using (var rawClient = new TcpClient())
                    {
                        rawClient.NoDelay = true; rawClient.Connect(IPAddress.Loopback, port);
                        var burst = string.Concat(Enumerable.Range(0, 1005).Select(index => "M" + index.ToString("D4") + "\n"));
                        var bytes = System.Text.Encoding.UTF8.GetBytes(burst);
                        var stream = rawClient.GetStream();
                        stream.Write(bytes, 0, bytes.Length); stream.Flush();
                        WaitUntil(() =>
                        {
                            Trace.Flush();
                            return traceText.ToString().IndexOf("累计丢弃 5 条", StringComparison.Ordinal) >= 0;
                        }, 3000, "TCP receive queue overflow did not emit a drop diagnostic.");
                    }

                    var messages = new List<string>();
                    for (var index = 0; index < 1000; index++) messages.Add(WaitForTcpMessage(server, queueConfig, 3000));
                    if (messages[0] != "M0005" || messages[messages.Count - 1] != "M1004")
                        throw new InvalidOperationException("TCP receive queue did not retain the newest 1000 messages after overflow.");
                    var warning = server.ReceiveText(queueConfig);
                    if (!warning.Success || warning.HasValue || warning.Message == null || warning.Message.IndexOf("累计丢弃 5 条", StringComparison.Ordinal) < 0)
                        throw new InvalidOperationException("TCP receive queue drop count was not available as a diagnostic: " + warning.Message);
                }
                finally
                {
                    Trace.Listeners.Remove(traceListener);
                }
            }
            Console.WriteLine("PASS TCP/IP terminator frame limit, offending-client disconnect and queue-drop diagnostics");
        }

        private static void TestTcpLengthPrefixedJsonRoundTrip()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start(); var port = ((IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            var serverConfig = new CommunicationDefinition
            {
                Name = "TCP_JSON_SERVER_TEST", Protocol = "TCP/IP Server", Host = "127.0.0.1", Port = port,
                TextEncoding = "UTF-8", FrameMode = "LengthPrefix", LengthPrefixBytes = 4, LengthByteOrder = "BigEndian",
                MaxFrameBytes = 1024 * 1024, PayloadFormat = "Json",
                AutoResponses = new List<CommunicationAutoResponseDefinition>
                {
                    new CommunicationAutoResponseDefinition { MatchPath = "Command", ExpectedValue = "Heartbeat", ResponseTemplate = "{\"CmdId\":{{CmdId}},\"Command\":\"HeartbeatAck\"}", ConsumeMessage = true }
                }
            };
            var clientConfig = new CommunicationDefinition
            {
                Name = "TCP_JSON_CLIENT_TEST", Protocol = "TCP/IP Client", Host = "127.0.0.1", Port = port,
                TextEncoding = "UTF-8", FrameMode = "LengthPrefix", LengthPrefixBytes = 4, LengthByteOrder = "BigEndian",
                MaxFrameBytes = 1024 * 1024, PayloadFormat = "Json"
            };
            using (var server = new CommunicationRegistry())
            using (var client = new CommunicationRegistry())
            {
                if (!server.TestConnection(serverConfig).Success) throw new InvalidOperationException("TCP JSON server start failed.");
                if (!client.TestConnection(clientConfig).Success) throw new InvalidOperationException("TCP JSON client connect failed.");

                var heartbeat = client.WriteRawText(clientConfig, "{\"CmdId\":1742345678903,\"Command\":\"Heartbeat\"}");
                if (!heartbeat.Success) throw new InvalidOperationException("Heartbeat send failed: " + heartbeat.Message);
                var heartbeatAck = WaitForTcpMessage(client, clientConfig, 3000);
                object heartbeatCommand; object heartbeatCmdId;
                if (!CommunicationRegistry.TryGetJsonPathValue(heartbeatAck, "Command", out heartbeatCommand) || Convert.ToString(heartbeatCommand) != "HeartbeatAck" || !CommunicationRegistry.TryGetJsonPathValue(heartbeatAck, "CmdId", out heartbeatCmdId) || Convert.ToInt64(heartbeatCmdId) != 1742345678903L)
                    throw new InvalidOperationException("Heartbeat auto response mismatch: " + heartbeatAck);
                Thread.Sleep(50);
                if (server.ReceiveText(serverConfig).HasValue) throw new InvalidOperationException("Consumed heartbeat was incorrectly forwarded to workflow trigger queue.");

                var request = "{\"CmdId\":1742345678901,\"Command\":\"Trigger\",\"Camera\":\"A\",\"TaskId\":\"SN20260812-001\",\"RecipeMode\":1}";
                if (!client.WriteRawText(clientConfig, request).Success) throw new InvalidOperationException("Trigger JSON send failed.");
                var received = WaitForTcpMessage(server, serverConfig, 3000);
                var extracted = CommunicationRegistry.ExtractTextFields(received, "|", new[]
                {
                    new CommunicationFieldExtractionDefinition { Name = "CmdId", Mode = "JsonPath", JsonPath = "CmdId" },
                    new CommunicationFieldExtractionDefinition { Name = "Command", Mode = "JsonPath", JsonPath = "Command" },
                    new CommunicationFieldExtractionDefinition { Name = "TaskId", Mode = "JsonPath", JsonPath = "TaskId" },
                    new CommunicationFieldExtractionDefinition { Name = "RecipeMode", Mode = "JsonPath", JsonPath = "RecipeMode", Optional = true }
                });
                if (extracted["Command"] != "Trigger" || extracted["TaskId"] != "SN20260812-001" || extracted["CmdId"] != "1742345678901" || extracted["RecipeMode"] != "1")
                    throw new InvalidOperationException("JSON path extraction mismatch.");
                var optional = CommunicationRegistry.ExtractTextFields("{\"Command\":\"Trigger\"}", "|", new[] { new CommunicationFieldExtractionDefinition { Name = "RecipeMode", Mode = "JsonPath", JsonPath = "RecipeMode", Optional = true } });
                if (optional["RecipeMode"] != string.Empty) throw new InvalidOperationException("Optional JSON path extraction mismatch.");

                var response = server.WriteJson(serverConfig, new[]
                {
                    new CommunicationJsonField { Path = "CmdId", DataType = "Int64", Value = extracted["CmdId"] },
                    new CommunicationJsonField { Path = "Command", DataType = "String", Value = "TriggerResult" },
                    new CommunicationJsonField { Path = "Camera", DataType = "String", Value = "A" },
                    new CommunicationJsonField { Path = "Result", DataType = "Int32", Value = 0 },
                    new CommunicationJsonField { Path = "ErrorCode", DataType = "Int32", Value = 0 },
                    new CommunicationJsonField { Path = "TimeStamp", DataType = "String", Value = "2026-08-12T15:31:20.123Z" },
                    new CommunicationJsonField { Path = "Data.Trajectory", DataType = "Json", Value = "[{\"X\":120.345,\"Y\":45.678},{\"X\":121.234,\"Y\":46.123},{\"X\":122.567,\"Y\":47.890}]" },
                    new CommunicationJsonField { Path = "Data.PointCount", DataType = "Int32", Value = 3 }
                });
                if (!response.Success) throw new InvalidOperationException("TriggerResult JSON send failed: " + response.Message);
                var resultJson = WaitForTcpMessage(client, clientConfig, 3000);
                object pointCount; object thirdX; object command;
                if (!CommunicationRegistry.TryGetJsonPathValue(resultJson, "Command", out command) || Convert.ToString(command) != "TriggerResult" || !CommunicationRegistry.TryGetJsonPathValue(resultJson, "Data.PointCount", out pointCount) || Convert.ToInt32(pointCount) != 3 || !CommunicationRegistry.TryGetJsonPathValue(resultJson, "Data.Trajectory[2].X", out thirdX) || Math.Abs(Convert.ToDouble(thirdX) - 122.567) > 0.0001)
                    throw new InvalidOperationException("Nested JSON result mismatch: " + resultJson);

                const int concurrentFrameCount = 16;
                var concurrentSends = Enumerable.Range(0, concurrentFrameCount)
                    .Select(index => Task.Run(() => server.WriteRawText(serverConfig,
                        "{\"Command\":\"Concurrent\",\"Sequence\":" + index + ",\"Padding\":\"" + new string((char)('A' + index), 8192) + "\"}")))
                    .ToArray();
                if (!Task.WaitAll(concurrentSends, 5000) || concurrentSends.Any(x => !x.Result.Success))
                    throw new InvalidOperationException("Concurrent TCP send failed.");
                var sequences = new HashSet<int>();
                for (var index = 0; index < concurrentFrameCount; index++)
                {
                    var concurrentJson = WaitForTcpMessage(client, clientConfig, 5000);
                    object sequence;
                    if (!CommunicationRegistry.TryGetJsonPathValue(concurrentJson, "Sequence", out sequence))
                        throw new InvalidOperationException("Concurrent TCP frame was corrupted: " + concurrentJson);
                    sequences.Add(Convert.ToInt32(sequence));
                }
                if (sequences.Count != concurrentFrameCount) throw new InvalidOperationException("Concurrent TCP frames were lost or duplicated.");

                using (var rawClient = new TcpClient())
                {
                    rawClient.NoDelay = true; rawClient.Connect(IPAddress.Loopback, port);
                    var first = BuildLengthPrefixedUtf8("{\"CmdId\":2,\"Command\":\"Trigger\",\"TaskId\":\"中文序列号\"}");
                    var second = BuildLengthPrefixedUtf8("{\"CmdId\":3,\"Command\":\"Trigger\",\"TaskId\":\"SN-003\"}");
                    var network = rawClient.GetStream();
                    network.Write(first, 0, 2); network.Flush(); Thread.Sleep(25);
                    var tailAndNext = new byte[first.Length - 2 + second.Length];
                    Buffer.BlockCopy(first, 2, tailAndNext, 0, first.Length - 2); Buffer.BlockCopy(second, 0, tailAndNext, first.Length - 2, second.Length);
                    network.Write(tailAndNext, 0, tailAndNext.Length); network.Flush();
                    var fragmented = WaitForTcpMessage(server, serverConfig, 3000);
                    var coalesced = WaitForTcpMessage(server, serverConfig, 3000);
                    object unicodeTask; object secondCmdId;
                    if (!CommunicationRegistry.TryGetJsonPathValue(fragmented, "TaskId", out unicodeTask) || Convert.ToString(unicodeTask) != "中文序列号" || !CommunicationRegistry.TryGetJsonPathValue(coalesced, "CmdId", out secondCmdId) || Convert.ToInt32(secondCmdId) != 3)
                        throw new InvalidOperationException("Length-prefix fragmented/coalesced framing mismatch.");
                }
            }
            Console.WriteLine("PASS TCP/IP 4-byte big-endian length-prefix JSON + JSONPath + auto response");
        }

        private static byte[] BuildLengthPrefixedUtf8(string text)
        {
            var body = System.Text.Encoding.UTF8.GetBytes(text ?? string.Empty);
            var frame = new byte[4 + body.Length];
            frame[0] = (byte)((body.Length >> 24) & 0xFF); frame[1] = (byte)((body.Length >> 16) & 0xFF); frame[2] = (byte)((body.Length >> 8) & 0xFF); frame[3] = (byte)(body.Length & 0xFF);
            Buffer.BlockCopy(body, 0, frame, 4, body.Length); return frame;
        }

        private static string WaitForTcpMessage(CommunicationRegistry registry, CommunicationDefinition config, int timeoutMs)
        {
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                var result = registry.ReceiveText(config);
                if (!result.Success) throw new InvalidOperationException(result.Message);
                if (result.HasValue) return Convert.ToString(result.Value);
                Thread.Sleep(20);
            }
            throw new TimeoutException("Timed out waiting for TCP/IP message on " + config.Name);
        }

        private static CommunicationOperationResult WaitForTcpFailure(CommunicationRegistry registry, CommunicationDefinition config, int timeoutMs)
        {
            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                var result = registry.ReceiveText(config);
                if (!result.Success) return result;
                Thread.Sleep(20);
            }
            throw new TimeoutException("Timed out waiting for TCP/IP receive failure on " + config.Name);
        }

        private static int TestVisionMasterImage(string[] args)
        {
            if (args.Length < 3) throw new ArgumentException("--vm-image <sol> <image> [procedure] [input] [ok-output]");
            VisionMasterRuntime.Initialize();
            using (var adapter = new VisionMasterAdapter())
            {
                var solution = Path.GetFullPath(args[1]); var image = Path.GetFullPath(args[2]);
                var procedures = adapter.LoadSolution(solution, string.Empty);
                var procedure = args.Length > 3 ? args[3] : procedures.FirstOrDefault();
                var input = args.Length > 4 ? args[4] : "InputImage";
                var okOutput = args.Length > 5 ? args[5] : string.Empty;
                var result = adapter.Run(new VisionMasterRunConfig { SolutionPath = solution, ProcedureName = procedure, ImagePath = image, ImageInputName = input, OkOutputName = okOutput }, new VisionContext());
                Console.WriteLine(string.Format("VM IMAGE RUN: {0}, procedure={1}, input={2}, {3:0.0} ms - {4}", result.Status, procedure, input, result.CostMs, result.Message));
                foreach (var output in result.Outputs)
                    Console.WriteLine(string.Format("VM VALUE: key={0}, type={1}, value={2}", output.Key, output.Value == null ? "<null>" : output.Value.GetType().FullName, FormatValue(output.Value)));
                if (result.Status == NodeRunStatus.Error) throw new InvalidOperationException(result.Message);
                return 0;
            }
        }

        private static string FormatValue(object value)
        {
            var items = value as System.Collections.IEnumerable;
            if (items == null || value is string) return Convert.ToString(value);
            return string.Join(",", items.Cast<object>().Select(Convert.ToString));
        }

        private static int TestVisionMasterOutputs(string[] args)
        {
            if (args.Length < 2) throw new ArgumentException("--vm-outputs <sol> [procedure]");
            VisionMasterRuntime.Initialize();
            using (var adapter = new VisionMasterAdapter())
            {
                var solution = Path.GetFullPath(args[1]); var procedures = adapter.LoadSolution(solution, string.Empty);
                var procedure = args.Length > 2 ? args[2] : procedures.FirstOrDefault();
                var outputs = adapter.GetOutputs(new VisionMasterRunConfig { SolutionPath = solution, ProcedureName = procedure });
                foreach (var output in outputs) Console.WriteLine(output.Name + " : " + output.DataType);
                return outputs.Count == 0 ? 2 : 0;
            }
        }

        private static int TestVisionProImage(string[] args)
        {
            if (args.Length < 3) throw new ArgumentException("--vp-image <vpp> <image> [input] [ok-output]");
            using (var adapter = new VisionProAdapter())
            {
                var input = args.Length > 3 ? args[3] : "InputImage"; var okOutput = args.Length > 4 ? args[4] : "IsOK";
                var result = adapter.Run(new VisionProRunConfig { ToolBlockPath = Path.GetFullPath(args[1]), ImagePath = Path.GetFullPath(args[2]), ImageInputName = input, OkOutputName = okOutput }, new VisionContext());
                Console.WriteLine(string.Format("VP IMAGE RUN: {0}, input={1}, {2:0.0} ms - {3}", result.Status, input, result.CostMs, result.Message));
                if (result.Status == NodeRunStatus.Error) throw new InvalidOperationException(result.Message);
                return 0;
            }
        }

        private static int TestHalconEditor(string[] args)
        {
            foreach (var blankBody in new[] { new XElement("body"), new XElement("body", new XElement("c", "")),
                new XElement("body", new XElement("c", ""), new XElement("c", "  "), new XElement("c", "")) })
            {
                var blankCopy = new XElement(blankBody);
                HalconScriptBodyCodec.Write(blankCopy, HalconScriptBodyCodec.Read(blankCopy));
                AssertHdvpBodyEqual(blankBody, blankCopy);
            }
            var body = new XElement("body",
                new XElement("c", "* 开头注释"),
                new XElement("l", "tuple_abs (-3, \\\n    AbsDeltaRow)"),
                new XElement("c", ""),
                new XElement("c", "    * 中间注释"),
                new XElement("l", "tuple_abs (-4, \\\n    AbsDeltaCol)"),
                new XElement("l", "tuple_atan2 (AbsDeltaRow, \\\n    AbsDeltaCol, \\\n    Angle)"),
                new XElement("c", "* 注释末尾反斜杠不续行 \\"),
                new XElement("l", "Result := \\\n    AbsDeltaRow + \\\n    AbsDeltaCol"),
                new XElement("c", "* 结尾注释"),
                new XElement("c", ""));
            var text = HalconScriptBodyCodec.Read(body);
            foreach (var newline in new[] { "\r\n", "\n", "\r" })
            {
                var copy = new XElement(body);
                HalconScriptBodyCodec.Write(copy, text.Replace("\r\n", "\n").Replace("\n", newline));
                AssertHdvpBodyEqual(body, copy);
                HalconScriptBodyCodec.Write(copy, HalconScriptBodyCodec.Read(copy));
                AssertHdvpBodyEqual(body, copy);
            }
            var edited = new XElement(body);
            HalconScriptBodyCodec.Write(edited, text.Replace("* 中间注释", "* 修改后的注释").Replace("tuple_abs (-3", "tuple_abs (-5"));
            if (!HalconScriptBodyCodec.Read(edited).Contains("* 修改后的注释") ||
                !edited.Elements("l").First().Value.Contains("tuple_abs (-5"))
                throw new InvalidOperationException("HDVP edits were not persisted.");
            var beforeInvalid = edited.ToString(SaveOptions.DisableFormatting);
            foreach (var invalid in new[] { "Result := \\", "Result := \\\n", "Result := \\\n* comment", "Result := \\\n \n1" })
            {
                var rejected = false;
                try { HalconScriptBodyCodec.Write(edited, invalid); }
                catch (InvalidDataException) { rejected = true; }
                if (!rejected || edited.ToString(SaveOptions.DisableFormatting) != beforeInvalid)
                    throw new InvalidOperationException("Incomplete continuation modified the HDVP body.");
            }
            var unknown = new XElement("body", new XElement("unknown", "preserve me"));
            try { HalconScriptBodyCodec.Read(unknown); throw new Exception("Unknown HDVP structure was silently accepted."); }
            catch (InvalidDataException) { }
            var quoted = new XElement("body");
            HalconScriptBodyCodec.Write(quoted, "Text := '\\\\'\n* comment\\\nResult := 1\n");
            if (quoted.Elements("l").Count() != 2 || quoted.Elements("c").Count() != 2)
                throw new InvalidOperationException("Quoted backslash or comment was treated as continuation.");

            var tempDirectory = Path.Combine(Path.GetTempPath(), "VisionFlowHdvpEditor_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            var createdFiles = new List<string>();
            try
            {
                var fixturePath = Path.Combine(tempDirectory, "EditorRoundTrip.hdvp");
                createdFiles.Add(fixturePath);
                var fixture = new XDocument(new XElement("hdevelop", new XAttribute("file_version", "1.2"), new XAttribute("halcon_version", "18.11.0.1"),
                    new XElement("procedure", new XAttribute("name", "EditorRoundTrip"),
                        new XElement("interface", new XElement("oc", new XElement("par", new XAttribute("name", "Result"), new XAttribute("base_type", "ctrl"), new XAttribute("dimension", "0")))),
                        new XElement(body))));
                var fixtureBody = fixture.Descendants("body").First();
                HalconScriptBodyCodec.Write(fixtureBody, HalconScriptBodyCodec.Read(fixtureBody));
                SaveHdvpTestDocument(fixture, fixturePath);
                AssertHdvpBodyEqual(body, XDocument.Load(fixturePath).Descendants("body").First());
                using (var adapter = new HalconAdapter())
                {
                    var result = adapter.Run(new HalconRunConfig { ProcedurePath = fixturePath, OkOutputName = "" }, new VisionContext());
                    if (result.Status != NodeRunStatus.Ok || Convert.ToDouble(result.Outputs["Result"]) != 7)
                        throw new InvalidOperationException("Saved multiline HDVP did not execute: " + result.Message);
                }

                if (args.Length > 1)
                {
                    var sourcePath = Path.GetFullPath(args[1]);
                    var originalBytes = File.ReadAllBytes(sourcePath);
                    var source = XDocument.Load(sourcePath, LoadOptions.PreserveWhitespace);
                    var original = new XDocument(source);
                    foreach (var sourceBody in source.Descendants("body"))
                        HalconScriptBodyCodec.Write(sourceBody, HalconScriptBodyCodec.Read(sourceBody));
                    var candidatePath = Path.Combine(tempDirectory, Path.GetFileName(sourcePath));
                    if (File.Exists(candidatePath)) throw new InvalidOperationException("Duplicate test fixture name.");
                    createdFiles.Add(candidatePath);
                    SaveHdvpTestDocument(source, candidatePath);
                    var reloaded = XDocument.Load(candidatePath);
                    var originalBodies = original.Descendants("body").ToArray();
                    var actualBodies = reloaded.Descendants("body").ToArray();
                    if (originalBodies.Length != actualBodies.Length) throw new InvalidOperationException("HDVP body count changed.");
                    for (var i = 0; i < originalBodies.Length; i++) AssertHdvpBodyEqual(originalBodies[i], actualBodies[i]);
                    if (!original.Descendants("interface").Select(x => x.ToString(SaveOptions.DisableFormatting)).SequenceEqual(
                        source.Descendants("interface").Select(x => x.ToString(SaveOptions.DisableFormatting))) ||
                        !original.Descendants("docu").Select(x => x.ToString(SaveOptions.DisableFormatting)).SequenceEqual(
                        source.Descendants("docu").Select(x => x.ToString(SaveOptions.DisableFormatting))))
                        throw new InvalidOperationException("HDVP interfaces or documentation changed.");

                    // Load only: do not execute the customer's image/calibration/model procedure.
                    var loadContext = new VisionContext();
                    loadContext.Set("ProcedureDirectory", tempDirectory);
                    loadContext.Set("ProcedureName", Path.GetFileNameWithoutExtension(candidatePath));
                    using (var adapter = new HalconAdapter())
                    {
                        var loadConfig = new ScriptNodeConfig
                        {
                            References = new[] { Path.Combine(HalconAdapter.ManagedDirectory, "halcondotnet.dll") },
                            Code = "using (var engine = new HalconDotNet.HDevEngine()) { engine.SetProcedurePath(Get<string>(\"ProcedureDirectory\")); var procedure = new HalconDotNet.HDevProcedure(Get<string>(\"ProcedureName\")); try { SetOutput(\"Loaded\", true); } finally { var disposable = (object)procedure as System.IDisposable; if (disposable != null) disposable.Dispose(); } }"
                        };
                        var loaded = new CSharpScriptEngine().RunAsync(loadConfig, new ScriptGlobals(loadContext, new ScriptToolSnapshot[0], CancellationToken.None), CancellationToken.None).GetAwaiter().GetResult();
                        if (loaded.Status != NodeRunStatus.Ok || !Convert.ToBoolean(loaded.Outputs["Loaded"]))
                            throw new InvalidOperationException("Customer HDVP copy failed HDevEngine loading: " + loaded.Message);
                    }
                    if (!originalBytes.SequenceEqual(File.ReadAllBytes(sourcePath))) throw new InvalidOperationException("Source HDVP was modified.");
                    Console.WriteLine("PASS CUSTOMER HDVP COPY: ordered body entries and interfaces preserved; HDevEngine load; source unchanged.");
                }
                Console.WriteLine("PASS HALCON EDITOR: comments/blanks, continuation grouping, repeated saves, newline formats, invalid-input protection, HALCON execution.");
                return 0;
            }
            finally
            {
                foreach (var file in createdFiles) if (File.Exists(file)) File.Delete(file);
                Directory.Delete(tempDirectory);
            }
        }

        private static void SaveHdvpTestDocument(XDocument document, string path)
        {
            var settings = new System.Xml.XmlWriterSettings { Encoding = new System.Text.UTF8Encoding(false), Indent = false, NewLineHandling = System.Xml.NewLineHandling.None };
            using (var writer = System.Xml.XmlWriter.Create(path, settings)) document.Save(writer);
        }

        private static void AssertHdvpBodyEqual(XElement expected, XElement actual)
        {
            Func<XElement, string> entry = x => x.Name + "|" + x.Value.Replace("\r\n", "\n").Replace("\r", "\n");
            if (!expected.Elements().Select(entry).SequenceEqual(actual.Elements().Select(entry)))
                throw new InvalidOperationException("HDVP statement boundaries, comments, or their order changed.");
        }

        private static int TestHalconResourceDirectory()
        {
            var tempDirectory = Path.Combine(Path.GetTempPath(), "VisionFlowHalconResources_" + Guid.NewGuid().ToString("N"));
            var overrideDirectory = Path.Combine(tempDirectory, "override");
            Directory.CreateDirectory(overrideDirectory);
            try
            {
                const string procedureName = "ResourceDirectoryProbe";
                var procedurePath = Path.Combine(tempDirectory, procedureName + ".hdvp");
                var tuplePath = Path.Combine(tempDirectory, "probe.tup");
                var overrideTuplePath = Path.Combine(overrideDirectory, "probe.tup");
                using (var bootstrap = new HalconAdapter())
                {
                    HOperatorSet.WriteTuple(new HTuple(42.125), tuplePath);
                    HOperatorSet.WriteTuple(new HTuple(99.5), overrideTuplePath);
                }

                var document = new XDocument(
                    new XElement("hdevelop",
                        new XAttribute("file_version", "1.2"),
                        new XAttribute("halcon_version", "18.11.0.1"),
                        new XElement("procedure",
                            new XAttribute("name", procedureName),
                            new XElement("interface",
                                new XElement("ic", new XElement("par",
                                    new XAttribute("name", HalconAdapter.ResourceDirectoryInputName),
                                    new XAttribute("base_type", "ctrl"),
                                    new XAttribute("dimension", "0"))),
                                new XElement("oc", new XElement("par",
                                    new XAttribute("name", "Value"),
                                    new XAttribute("base_type", "ctrl"),
                                    new XAttribute("dimension", "0")))),
                            new XElement("body",
                                new XElement("l", "TupleFile := ResourceDirectory + '/probe.tup'"),
                                new XElement("l", "read_tuple (TupleFile, Value)")))));
                SaveHdvpTestDocument(document, procedurePath);

                using (var adapter = new HalconAdapter())
                {
                    var automatic = adapter.Run(new HalconRunConfig
                    {
                        ProcedurePath = procedurePath,
                        OkOutputName = string.Empty
                    }, new VisionContext());
                    if (automatic.Status != NodeRunStatus.Ok || Math.Abs(Convert.ToDouble(automatic.Outputs["Value"]) - 42.125) > 0.000001)
                        throw new InvalidOperationException("HALCON did not resolve a sidecar resource from the HDVP directory: " + automatic.Message);

                    var configured = new HalconRunConfig
                    {
                        ProcedurePath = procedurePath,
                        OkOutputName = string.Empty
                    };
                    configured.ControlInputs[HalconAdapter.ResourceDirectoryInputName] = overrideDirectory.Replace(Path.DirectorySeparatorChar, '/');
                    var overridden = adapter.Run(configured, new VisionContext());
                    if (overridden.Status != NodeRunStatus.Ok || Math.Abs(Convert.ToDouble(overridden.Outputs["Value"]) - 99.5) > 0.000001)
                        throw new InvalidOperationException("Explicit HALCON ResourceDirectory input was not preserved: " + overridden.Message);
                }

                Console.WriteLine("PASS HALCON RESOURCE DIRECTORY: automatic HDVP sibling resources and explicit override.");
                return 0;
            }
            finally
            {
                if (Directory.Exists(tempDirectory)) Directory.Delete(tempDirectory, true);
            }
        }

        private static int TestHalconDebugObserver()
        {
            var tempDirectory = Path.Combine(Path.GetTempPath(), "VisionFlowHalconObserver_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            try
            {
                var procedurePath = Path.Combine(tempDirectory, "DebugObserverProbe.hdvp");
                var imagePath = Path.Combine(tempDirectory, "probe.png");
                var body = new XElement("body");
                HalconScriptBodyCodec.Write(body,
                    "threshold (Image, Region, 0, 128)\n" +
                    "copy_obj (Image, ResultImage, 1, -1)\n" +
                    "copy_obj (Region, ResultRegion, 1, -1)\n" +
                    "IsOK := true\n");
                var document = new XDocument(
                    new XElement("hdevelop", new XAttribute("file_version", "1.2"), new XAttribute("halcon_version", "18.11.0.1"),
                        new XElement("procedure", new XAttribute("name", "DebugObserverProbe"),
                            new XElement("interface",
                                new XElement("io", new XElement("par", new XAttribute("name", "Image"), new XAttribute("base_type", "iconic"), new XAttribute("dimension", "0"))),
                                new XElement("oo",
                                    new XElement("par", new XAttribute("name", "ResultImage"), new XAttribute("base_type", "iconic"), new XAttribute("dimension", "0")),
                                    new XElement("par", new XAttribute("name", "ResultRegion"), new XAttribute("base_type", "iconic"), new XAttribute("dimension", "0"))),
                                new XElement("oc", new XElement("par", new XAttribute("name", "IsOK"), new XAttribute("base_type", "ctrl"), new XAttribute("dimension", "0")))),
                            body)));
                SaveHdvpTestDocument(document, procedurePath);
                using (var adapter = new HalconAdapter())
                {
                    HObject image = null;
                    try
                    {
                        HOperatorSet.GenImageConst(out image, "byte", 64, 48);
                        HOperatorSet.WriteImage(image, "png", 0, imagePath);
                    }
                    finally { if (image != null) image.Dispose(); }
                    var result = adapter.Run(new HalconRunConfig { ProcedurePath = procedurePath, ImagePath = imagePath, ImageInputName = "Image", OkOutputName = "IsOK" }, new VisionContext());
                    if (result.Status != NodeRunStatus.Ok) throw new InvalidOperationException("HALCON 观察器过程运行失败：" + result.Message);
                    var resultImage = result.Outputs["ResultImage"] as CameraFrameData;
                    var resultRegion = result.Outputs["ResultRegion"] as VisionIconicSnapshot;
                    if (resultImage == null || resultImage.Width != 64 || resultImage.Height != 48)
                        throw new InvalidOperationException("HALCON 图像变量快照缺失或尺寸错误。");
                    if (resultRegion == null || resultRegion.Preview == null || resultRegion.Preview.Width <= 0 || resultRegion.Preview.Height <= 0)
                        throw new InvalidOperationException("HALCON 区域变量预览未生成：" + (resultRegion == null ? "无输出" : resultRegion.Summary));

                    var portProbe = new TcpListener(IPAddress.Loopback, 0);
                    portProbe.Start();
                    var debugPort = ((IPEndPoint)portProbe.LocalEndpoint).Port;
                    portProbe.Stop();
                    using (var session = adapter.CreateDebugSession(new HalconDebugSessionOptions { Port = debugPort, Password = "VisionFlowSmoke" }))
                    {
                        var debugTask = session.ExecuteAsync(new HalconRunConfig { ProcedurePath = procedurePath, ImagePath = imagePath, ImageInputName = "Image", OkOutputName = "IsOK" }, new VisionContext());
                        var timeout = Stopwatch.StartNew();
                        while (!session.IsServerRunning && !debugTask.IsCompleted && timeout.ElapsedMilliseconds < 5000) Thread.Sleep(20);
                        if (!session.IsServerRunning) throw new InvalidOperationException("HALCON 远程调试服务器未启动。");
                        session.Stop();
                        if (!debugTask.Wait(5000)) throw new InvalidOperationException("HALCON 远程调试等待连接时无法停止。");
                        if (debugTask.Result.Status != NodeRunStatus.Skipped)
                            throw new InvalidOperationException("HALCON 远程调试停止状态错误：" + debugTask.Result.Status);
                    }
                }
                Console.WriteLine("PASS HALCON DEBUG OBSERVER: control, image, region preview, typed snapshots, and remote-debug stop.");
                return 0;
            }
            finally { if (Directory.Exists(tempDirectory)) Directory.Delete(tempDirectory, true); }
        }

        private static int TestHalconReload(string[] args)
        {
            if (args.Length < 3) throw new ArgumentException("--halcon-reload <hdvp> <image>");
            var tempPath = Path.Combine(Path.GetTempPath(), "VisionFlowReload_" + Guid.NewGuid().ToString("N") + ".hdvp");
            File.Copy(Path.GetFullPath(args[1]), tempPath, true);
            try
            {
                var document = XDocument.Load(tempPath);
                var procedure = document.Descendants("procedure").First();
                var interfaceElement = procedure.Element("interface");
                var iconicInputs = interfaceElement.Element("io");
                if (iconicInputs == null) { iconicInputs = new XElement("io"); interfaceElement.AddFirst(iconicInputs); }
                var parameter = iconicInputs.Elements("par").FirstOrDefault();
                if (parameter == null) { parameter = new XElement("par", new XAttribute("name", "Image"), new XAttribute("base_type", "iconic"), new XAttribute("dimension", "0")); iconicInputs.Add(parameter); }
                parameter.SetAttributeValue("name", "Image"); document.Save(tempPath);

                using (var adapter = new HalconAdapter())
                {
                    var first = adapter.Run(new HalconRunConfig { ProcedurePath = tempPath, ImagePath = Path.GetFullPath(args[2]), ImageInputName = "Image", OkOutputName = "IsOK" }, new VisionContext());
                    if (first.Status == NodeRunStatus.Error) throw new InvalidOperationException("初次运行失败：" + first.Message);
                    parameter.SetAttributeValue("name", "InputImage"); document.Save(tempPath);
                    adapter.ReloadProcedure(tempPath);
                    var second = adapter.Run(new HalconRunConfig { ProcedurePath = tempPath, ImagePath = Path.GetFullPath(args[2]), ImageInputName = "InputImage", OkOutputName = "IsOK" }, new VisionContext());
                    if (second.Status == NodeRunStatus.Error) throw new InvalidOperationException("重载后运行失败：" + second.Message);
                    Console.WriteLine("PASS HALCON RELOAD: Image -> InputImage, " + second.Message);
                }
                return 0;
            }
            finally { if (File.Exists(tempPath)) File.Delete(tempPath); }
        }
    }
}
