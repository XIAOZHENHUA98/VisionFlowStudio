using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.DeepLearning
{
    public sealed class OnnxYoloAdapter : IDeepLearningAdapter
    {
        private readonly object _sync = new object();
        private InferenceSession _session;
        private string _modelPath = string.Empty;
        private DateTime _modelWriteTimeUtc;
        private string _inputName = string.Empty;
        private int _modelWidth = 640;
        private int _modelHeight = 640;
        private IReadOnlyDictionary<int, string> _classNames = new Dictionary<int, string>();
        private string _modelTask = YoloTaskTypes.Auto;
        private int _keypointCount;

        public VisionPlatformStatus GetStatus()
        {
            return new VisionPlatformStatus
            {
                Name = "YOLO / ONNX Runtime",
                Installed = true,
                Loaded = _session != null,
                Message = _session == null ? "ONNX Runtime 已就绪，尚未加载模型" : "已加载 " + Path.GetFileName(_modelPath)
            };
        }

        public NodeRunResult Run(DeepLearningRunConfig config, VisionContext context)
        {
            var total = Stopwatch.StartNew();
            try
            {
                if (config == null) throw new ArgumentNullException("config");
                var modelPath = ResolveExistingPath(config.ModelPath, "模型");
                EnsureSession(modelPath, config);
                var task = ResolveTask(config.TaskType, _modelTask);
                config.TaskType = task;

                using (var source = LoadSourceImage(config, context))
                {
                    float scale;
                    float padX;
                    float padY;
                    var tensor = CreateInputTensor(source.Bitmap, config, out scale, out padX, out padY);
                    var inference = Stopwatch.StartNew();
                    NodeRunResult result;
                    lock (_sync)
                    {
                        var input = NamedOnnxValue.CreateFromTensor(_inputName, tensor);
                        using (var results = _session.Run(new[] { input }))
                        {
                            inference.Stop();
                            var tensors = results.Select(x => x.AsTensor<float>()).ToList();
                            result = BuildTaskResult(task, tensors, source.Bitmap.Width, source.Bitmap.Height,
                                scale, padX, padY, config, _classNames, _keypointCount, inference.Elapsed.TotalMilliseconds);
                        }
                    }

                    total.Stop();
                    result.CostMs = total.Elapsed.TotalMilliseconds;
                    result.Outputs["TaskType"] = task;
                    result.Outputs["ImageWidth"] = source.Bitmap.Width;
                    result.Outputs["ImageHeight"] = source.Bitmap.Height;
                    result.Outputs["ModelPath"] = modelPath;
                    return result;
                }
            }
            catch (Exception ex)
            {
                total.Stop();
                return new NodeRunResult { Status = NodeRunStatus.Error, Message = "YOLO：" + ex.Message, CostMs = total.Elapsed.TotalMilliseconds };
            }
        }

        public void ClearModelCache()
        {
            lock (_sync)
            {
                if (_session != null) _session.Dispose();
                _session = null;
                _modelPath = string.Empty;
                _classNames = new Dictionary<int, string>();
                _modelTask = YoloTaskTypes.Auto;
                _keypointCount = 0;
            }
        }

        public void Dispose() { ClearModelCache(); }

        private static string ResolveTask(string requestedTask, string modelTask)
        {
            var requested = YoloTaskTypes.Normalize(requestedTask);
            var detected = YoloTaskTypes.Normalize(modelTask);
            if (requested != YoloTaskTypes.Auto && detected != YoloTaskTypes.Auto && requested != detected)
                throw new InvalidOperationException(string.Format("节点任务为 {0}，但ONNX模型任务为 {1}，请导入匹配的模型。", requested, detected));
            if (requested != YoloTaskTypes.Auto) return requested;
            if (detected != YoloTaskTypes.Auto) return detected;
            return YoloTaskTypes.Detection;
        }

        private static NodeRunResult BuildTaskResult(string task, IList<Tensor<float>> outputs, int sourceWidth, int sourceHeight,
            float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names,
            int keypointCount, double inferenceMs)
        {
            if (outputs == null || outputs.Count == 0) throw new InvalidOperationException("ONNX模型没有输出张量。");
            if (task == YoloTaskTypes.Classification)
                return BuildClassificationResult(outputs[0], config, names, inferenceMs);
            if (task == YoloTaskTypes.Segmentation)
                return BuildSegmentationResult(outputs, sourceWidth, sourceHeight, scale, padX, padY, config, names, inferenceMs);
            if (task == YoloTaskTypes.Pose)
                return BuildPoseResult(outputs[0], sourceWidth, sourceHeight, scale, padX, padY, config, names, keypointCount, inferenceMs);
            if (task == YoloTaskTypes.OrientedBoundingBox)
                return BuildObbResult(outputs[0], sourceWidth, sourceHeight, scale, padX, padY, config, names, inferenceMs);
            return BuildDetectionResult(outputs[0], sourceWidth, sourceHeight, scale, padX, padY, config, names, inferenceMs);
        }

        private static NodeRunResult BuildDetectionResult(Tensor<float> output, int sourceWidth, int sourceHeight,
            float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names, double inferenceMs)
        {
            var detections = ParseOutput(output, sourceWidth, sourceHeight, scale, padX, padY, config, names);
            var ngClasses = ParseClassFilter(config.NgClassFilter, names);
            var ngCount = ngClasses == null ? detections.Count : detections.Count(x => ngClasses.Contains(x.ClassId));
            var isOk = !config.NgWhenDetected || ngCount < Math.Max(1, config.NgMinimumCount);
            var overlays = detections.Select(x => new VisionOverlay
            {
                Kind = "Box", Label = x.ClassName, Score = x.Score, X = x.X, Y = x.Y, Width = x.Width, Height = x.Height
            }).ToList();
            var result = CreateResult(isOk, detections.Count, detections.Count == 0 ? 0f : detections.Max(x => x.Score), inferenceMs, "目标");
            result.Outputs["Detections"] = detections;
            result.Outputs["DetectionCount"] = detections.Count;
            result.Outputs["NgDetectionCount"] = ngCount;
            result.Outputs["DefectClasses"] = string.Join(",", detections.Select(x => x.ClassName).Distinct(StringComparer.OrdinalIgnoreCase));
            result.Outputs["Overlays"] = overlays;
            return result;
        }

        public static List<ClassificationResult> ParseClassification(Tensor<float> output, int topK, IReadOnlyDictionary<int, string> names)
        {
            var dimensions = output.Dimensions.ToArray();
            if (dimensions.Length < 1 || dimensions.Length > 2) throw new NotSupportedException("分类输出维度无效：" + string.Join("x", dimensions));
            var count = dimensions[dimensions.Length - 1];
            if (count <= 0) return new List<ClassificationResult>();
            var values = new float[count];
            for (var i = 0; i < count; i++) values[i] = dimensions.Length == 1 ? output[i] : output[0, i];
            var looksLikeProbability = values.All(x => x >= 0f && x <= 1.0001f) && values.Sum() > 0.8f && values.Sum() < 1.2f;
            if (!looksLikeProbability)
            {
                var max = values.Max();
                var sum = 0d;
                for (var i = 0; i < values.Length; i++) { values[i] = (float)Math.Exp(values[i] - max); sum += values[i]; }
                if (sum > 0) for (var i = 0; i < values.Length; i++) values[i] = (float)(values[i] / sum);
            }
            return Enumerable.Range(0, count).OrderByDescending(i => values[i]).Take(Math.Max(1, Math.Min(topK, count)))
                .Select((id, rank) => new ClassificationResult
                {
                    ClassId = id,
                    ClassName = NameOf(names, id),
                    Score = values[id],
                    Rank = rank + 1
                }).ToList();
        }

        public static List<SegmentationDetection> ParseSegmentation(Tensor<float> detections, Tensor<float> proto,
            int sourceWidth, int sourceHeight, float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names)
        {
            var result = BuildSegmentationResult(new[] { detections, proto }, sourceWidth, sourceHeight, scale, padX, padY, config, names, 0);
            return (List<SegmentationDetection>)result.Outputs["Segments"];
        }

        public static List<PoseDetection> ParsePose(Tensor<float> output, int sourceWidth, int sourceHeight,
            float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names, int keypointCount)
        {
            var result = BuildPoseResult(output, sourceWidth, sourceHeight, scale, padX, padY, config, names, keypointCount, 0);
            return (List<PoseDetection>)result.Outputs["Poses"];
        }

        public static List<OrientedDetection> ParseObb(Tensor<float> output, int sourceWidth, int sourceHeight,
            float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names)
        {
            var result = BuildObbResult(output, sourceWidth, sourceHeight, scale, padX, padY, config, names, 0);
            return (List<OrientedDetection>)result.Outputs["OrientedDetections"];
        }

        private static NodeRunResult BuildClassificationResult(Tensor<float> output, DeepLearningRunConfig config,
            IReadOnlyDictionary<int, string> names, double inferenceMs)
        {
            var classes = ParseClassification(output, config.ClassificationTopK, names);
            var top1 = classes.FirstOrDefault();
            var okClasses = SplitNames(config.OkClassFilter);
            var isOk = top1 != null && (okClasses.Count == 0 || okClasses.Contains(top1.ClassName)) && top1.Score >= config.MinimumClassificationScore;
            var result = new NodeRunResult
            {
                Status = isOk ? NodeRunStatus.Ok : NodeRunStatus.Ng,
                Message = top1 == null ? "YOLO分类完成，模型未返回类别" : string.Format("YOLO分类完成：{0} {1:0.000}，{2:0.0} ms", top1.ClassName, top1.Score, inferenceMs)
            };
            result.Outputs["Classifications"] = classes;
            result.Outputs["Top1"] = top1;
            result.Outputs["Top1ClassId"] = top1 == null ? -1 : top1.ClassId;
            result.Outputs["Top1ClassName"] = top1 == null ? string.Empty : top1.ClassName;
            result.Outputs["Top1Score"] = top1 == null ? 0f : top1.Score;
            result.Outputs["DetectionCount"] = 0;
            result.Outputs["NgDetectionCount"] = isOk ? 0 : 1;
            result.Outputs["DefectClasses"] = top1 == null ? string.Empty : top1.ClassName;
            result.Outputs["MaxScore"] = top1 == null ? 0f : top1.Score;
            result.Outputs["IsOK"] = isOk;
            result.Outputs["InferenceMs"] = inferenceMs;
            result.Outputs["Overlays"] = top1 == null ? new List<VisionOverlay>() : new List<VisionOverlay>
            {
                new VisionOverlay { Kind = "Classification", Label = top1.ClassName, Score = top1.Score }
            };
            return result;
        }

        private static NodeRunResult CreateResult(bool isOk, int count, float maxScore, double inferenceMs, string itemName)
        {
            var result = new NodeRunResult
            {
                Status = isOk ? NodeRunStatus.Ok : NodeRunStatus.Ng,
                Message = count == 0
                    ? string.Format("YOLO推理完成，未检出{0}，{1:0.0} ms", itemName, inferenceMs)
                    : string.Format("YOLO推理完成，检出 {0} 个{1}，最高得分 {2:0.000}，{3:0.0} ms", count, itemName, maxScore, inferenceMs)
            };
            result.Outputs["IsOK"] = isOk;
            result.Outputs["MaxScore"] = maxScore;
            result.Outputs["InferenceMs"] = inferenceMs;
            return result;
        }

        private void EnsureSession(string modelPath, DeepLearningRunConfig config)
        {
            var stamp = File.GetLastWriteTimeUtc(modelPath);
            lock (_sync)
            {
                if (_session != null && string.Equals(_modelPath, modelPath, StringComparison.OrdinalIgnoreCase) && stamp == _modelWriteTimeUtc)
                    return;

                if (!string.Equals(config.ExecutionProvider, "CPU", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(config.ExecutionProvider, "Auto", StringComparison.OrdinalIgnoreCase))
                    throw new NotSupportedException("首版仅启用 CPU/Auto 执行，GPU Provider 将在独立性能验证后接入。");

                var options = new SessionOptions
                {
                    GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
                    ExecutionMode = ExecutionMode.ORT_SEQUENTIAL
                };
                var next = new InferenceSession(modelPath, options);
                var input = next.InputMetadata.First();
                var dimensions = input.Value.Dimensions;
                var inputHeight = dimensions.Count() >= 4 && dimensions[2] > 0 ? dimensions[2] : 640;
                var inputWidth = dimensions.Count() >= 4 && dimensions[3] > 0 ? dimensions[3] : 640;
                var names = ReadClassNames(next, modelPath);
                var task = ReadModelTask(next, modelPath);
                var keypointCount = ReadKeypointCount(next);

                if (_session != null) _session.Dispose();
                _session = next;
                _modelPath = modelPath;
                _modelWriteTimeUtc = stamp;
                _inputName = input.Key;
                _modelHeight = inputHeight;
                _modelWidth = inputWidth;
                _classNames = names;
                _modelTask = task;
                _keypointCount = keypointCount;
            }
        }

        private DenseTensor<float> CreateInputTensor(Bitmap source, DeepLearningRunConfig config, out float scale, out float padX, out float padY)
        {
            var width = config.InputWidth > 0 ? config.InputWidth : _modelWidth;
            var height = config.InputHeight > 0 ? config.InputHeight : _modelHeight;
            if (width <= 0 || height <= 0) throw new InvalidOperationException("模型输入尺寸无效。");

            var classification = YoloTaskTypes.Normalize(config.TaskType) == YoloTaskTypes.Classification;
            // Ultralytics classification evaluation resizes the shortest edge and then center-crops.
            // Localization tasks use the standard aspect-ratio letterbox with gray padding.
            scale = classification ? Math.Max(width / (float)source.Width, height / (float)source.Height) : Math.Min(width / (float)source.Width, height / (float)source.Height);
            var resizedWidth = Math.Max(1, (int)Math.Round(source.Width * scale));
            var resizedHeight = Math.Max(1, (int)Math.Round(source.Height * scale));
            padX = (width - resizedWidth) / 2f;
            padY = (height - resizedHeight) / 2f;

            using (var canvas = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                using (var graphics = Graphics.FromImage(canvas))
                {
                    graphics.Clear(Color.FromArgb(114, 114, 114));
                    graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    graphics.PixelOffsetMode = PixelOffsetMode.Half;
                    graphics.DrawImage(source, (int)Math.Floor(padX), (int)Math.Floor(padY), resizedWidth, resizedHeight);
                }

                var tensor = new DenseTensor<float>(new[] { 1, 3, height, width });
                var data = canvas.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                try
                {
                    var row = new byte[Math.Abs(data.Stride)];
                    for (var y = 0; y < height; y++)
                    {
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                        for (var x = 0; x < width; x++)
                        {
                            var offset = x * 3;
                            tensor[0, 0, y, x] = row[offset + 2] / 255f;
                            tensor[0, 1, y, x] = row[offset + 1] / 255f;
                            tensor[0, 2, y, x] = row[offset] / 255f;
                        }
                    }
                }
                finally { canvas.UnlockBits(data); }
                return tensor;
            }
        }

        private static NodeRunResult BuildSegmentationResult(IList<Tensor<float>> outputs, int sourceWidth, int sourceHeight,
            float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names, double inferenceMs)
        {
            if (outputs.Count < 2) throw new NotSupportedException("实例分割ONNX需要检测输出和掩膜原型两个输出张量。");
            var detectionOutput = outputs.FirstOrDefault(x => x.Dimensions.Length <= 3);
            var proto = outputs.FirstOrDefault(x => x.Dimensions.Length == 4);
            if (detectionOutput == null || proto == null) throw new NotSupportedException("无法识别实例分割ONNX输出结构。");
            var protoDimensions = proto.Dimensions.ToArray();
            var maskChannels = protoDimensions[1];
            var rows = new TensorRows(detectionOutput);
            var classCount = names != null && names.Count > 0 ? names.Count : rows.FeatureCount - 4 - maskChannels;
            if (classCount <= 0 || rows.FeatureCount < 4 + classCount + maskChannels)
                throw new NotSupportedException("实例分割输出特征数与类别/掩膜通道不匹配。");
            var allowed = ParseClassFilter(config.ClassFilter, names);
            var candidates = new List<SegmentCandidate>();
            for (var row = 0; row < rows.RowCount; row++)
            {
                var classId = 0;
                var score = float.MinValue;
                for (var c = 0; c < classCount; c++) if (rows.Get(row, 4 + c) > score) { score = rows.Get(row, 4 + c); classId = c; }
                var boxes = new List<DefectDetection>();
                var cx = rows.Get(row, 0); var cy = rows.Get(row, 1); var width = rows.Get(row, 2); var height = rows.Get(row, 3);
                AddCandidate(boxes, classId, score, cx - width / 2f, cy - height / 2f, cx + width / 2f, cy + height / 2f,
                    sourceWidth, sourceHeight, scale, padX, padY, config, names, allowed);
                if (boxes.Count == 0) continue;
                var coefficients = new float[maskChannels];
                for (var m = 0; m < maskChannels; m++) coefficients[m] = rows.Get(row, 4 + classCount + m);
                candidates.Add(new SegmentCandidate { Box = boxes[0], Coefficients = coefficients });
            }
            var kept = ApplyCandidateNms(candidates, config).Select(x => new SegmentationDetection
            {
                ClassId = x.Box.ClassId, ClassName = x.Box.ClassName, Score = x.Box.Score,
                X = x.Box.X, Y = x.Box.Y, Width = x.Box.Width, Height = x.Box.Height,
                Polygon = DecodeMaskPolygon(x, proto, sourceWidth, sourceHeight, scale, padX, padY)
            }).ToList();
            var ngClasses = ParseClassFilter(config.NgClassFilter, names);
            var ngCount = ngClasses == null ? kept.Count : kept.Count(x => ngClasses.Contains(x.ClassId));
            var isOk = !config.NgWhenDetected || ngCount < Math.Max(1, config.NgMinimumCount);
            var result = CreateResult(isOk, kept.Count, kept.Count == 0 ? 0f : kept.Max(x => x.Score), inferenceMs, "分割实例");
            result.Outputs["Segments"] = kept;
            result.Outputs["DetectionCount"] = kept.Count;
            result.Outputs["NgDetectionCount"] = ngCount;
            result.Outputs["DefectClasses"] = string.Join(",", kept.Select(x => x.ClassName).Distinct(StringComparer.OrdinalIgnoreCase));
            result.Outputs["Overlays"] = kept.Select(x => new VisionOverlay
            {
                Kind = "Polygon", Label = x.ClassName, Score = x.Score, X = x.X, Y = x.Y, Width = x.Width, Height = x.Height, Points = x.Polygon
            }).ToList();
            return result;
        }

        private static IList<VisionPointResult> DecodeMaskPolygon(SegmentCandidate candidate, Tensor<float> proto,
            int sourceWidth, int sourceHeight, float scale, float padX, float padY)
        {
            var dimensions = proto.Dimensions.ToArray();
            var channels = dimensions[1]; var maskHeight = dimensions[2]; var maskWidth = dimensions[3];
            var inputWidth = Math.Max(1f, sourceWidth * scale + padX * 2f);
            var inputHeight = Math.Max(1f, sourceHeight * scale + padY * 2f);
            var leftRows = new List<VisionPointResult>();
            var rightRows = new List<VisionPointResult>();
            for (var py = 0; py < maskHeight; py++)
            {
                var modelY = (py + 0.5f) * inputHeight / maskHeight;
                var sourceY = (modelY - padY) / scale;
                if (sourceY < candidate.Box.Y || sourceY > candidate.Box.Y2) continue;
                var left = -1; var right = -1;
                for (var px = 0; px < maskWidth; px++)
                {
                    var modelX = (px + 0.5f) * inputWidth / maskWidth;
                    var sourceX = (modelX - padX) / scale;
                    if (sourceX < candidate.Box.X || sourceX > candidate.Box.X2) continue;
                    var value = 0f;
                    for (var channel = 0; channel < channels; channel++) value += candidate.Coefficients[channel] * proto[0, channel, py, px];
                    if (value <= 0f) continue;
                    if (left < 0) left = px;
                    right = px;
                }
                if (left < 0) continue;
                leftRows.Add(new VisionPointResult { X = Clamp(((left + 0.5f) * inputWidth / maskWidth - padX) / scale, 0, sourceWidth), Y = Clamp(sourceY, 0, sourceHeight) });
                rightRows.Add(new VisionPointResult { X = Clamp(((right + 0.5f) * inputWidth / maskWidth - padX) / scale, 0, sourceWidth), Y = Clamp(sourceY, 0, sourceHeight) });
            }
            if (leftRows.Count == 0) return BoxCorners(candidate.Box);
            var stride = Math.Max(1, leftRows.Count / 32);
            var polygon = leftRows.Where((x, i) => i % stride == 0 || i == leftRows.Count - 1).ToList();
            polygon.AddRange(rightRows.Where((x, i) => i % stride == 0 || i == rightRows.Count - 1).Reverse());
            return polygon;
        }

        private static NodeRunResult BuildPoseResult(Tensor<float> output, int sourceWidth, int sourceHeight,
            float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names,
            int metadataKeypointCount, double inferenceMs)
        {
            var rows = new TensorRows(output);
            var classCount = names != null && names.Count > 0 ? names.Count : 1;
            var keypointCount = metadataKeypointCount > 0 ? metadataKeypointCount : Math.Max(0, (rows.FeatureCount - 4 - classCount) / 3);
            if (keypointCount <= 0 || rows.FeatureCount < 4 + classCount + keypointCount * 3)
                throw new NotSupportedException("姿态ONNX输出缺少关键点通道。");
            var allowed = ParseClassFilter(config.ClassFilter, names);
            var candidates = new List<PoseDetection>();
            for (var row = 0; row < rows.RowCount; row++)
            {
                var classId = 0; var score = float.MinValue;
                for (var c = 0; c < classCount; c++) if (rows.Get(row, 4 + c) > score) { score = rows.Get(row, 4 + c); classId = c; }
                var boxes = new List<DefectDetection>();
                var cx = rows.Get(row, 0); var cy = rows.Get(row, 1); var width = rows.Get(row, 2); var height = rows.Get(row, 3);
                AddCandidate(boxes, classId, score, cx - width / 2f, cy - height / 2f, cx + width / 2f, cy + height / 2f,
                    sourceWidth, sourceHeight, scale, padX, padY, config, names, allowed);
                if (boxes.Count == 0) continue;
                var box = boxes[0];
                var pose = new PoseDetection { ClassId = box.ClassId, ClassName = box.ClassName, Score = box.Score, X = box.X, Y = box.Y, Width = box.Width, Height = box.Height };
                for (var k = 0; k < keypointCount; k++)
                {
                    var offset = 4 + classCount + k * 3;
                    var pointScore = rows.Get(row, offset + 2);
                    pose.Keypoints.Add(new VisionPointResult
                    {
                        Index = k, Name = "point_" + k.ToString(CultureInfo.InvariantCulture), Score = pointScore,
                        X = Clamp((rows.Get(row, offset) - padX) / scale, 0, sourceWidth),
                        Y = Clamp((rows.Get(row, offset + 1) - padY) / scale, 0, sourceHeight),
                        Visible = pointScore >= config.KeypointThreshold
                    });
                }
                candidates.Add(pose);
            }
            var kept = ApplyPoseNms(candidates, config);
            var ngClasses = ParseClassFilter(config.NgClassFilter, names);
            var ngCount = ngClasses == null ? kept.Count : kept.Count(x => ngClasses.Contains(x.ClassId));
            var isOk = !config.NgWhenDetected || ngCount < Math.Max(1, config.NgMinimumCount);
            var result = CreateResult(isOk, kept.Count, kept.Count == 0 ? 0f : kept.Max(x => x.Score), inferenceMs, "姿态对象");
            result.Outputs["Poses"] = kept;
            result.Outputs["DetectionCount"] = kept.Count;
            result.Outputs["NgDetectionCount"] = ngCount;
            result.Outputs["DefectClasses"] = string.Join(",", kept.Select(x => x.ClassName).Distinct(StringComparer.OrdinalIgnoreCase));
            result.Outputs["Overlays"] = kept.Select(x => new VisionOverlay
            {
                Kind = "Pose", Label = x.ClassName, Score = x.Score, X = x.X, Y = x.Y, Width = x.Width, Height = x.Height, Points = x.Keypoints
            }).ToList();
            return result;
        }

        private static NodeRunResult BuildObbResult(Tensor<float> output, int sourceWidth, int sourceHeight,
            float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names, double inferenceMs)
        {
            var rows = new TensorRows(output);
            var classCount = names != null && names.Count > 0 ? names.Count : rows.FeatureCount - 5;
            if (classCount <= 0 || rows.FeatureCount < 5 + classCount) throw new NotSupportedException("OBB输出特征数无效。");
            var allowed = ParseClassFilter(config.ClassFilter, names);
            var candidates = new List<OrientedCandidate>();
            for (var row = 0; row < rows.RowCount; row++)
            {
                var classId = 0; var score = float.MinValue;
                for (var c = 0; c < classCount; c++) if (rows.Get(row, 4 + c) > score) { score = rows.Get(row, 4 + c); classId = c; }
                if (score < config.ConfidenceThreshold || (allowed != null && !allowed.Contains(classId))) continue;
                var cx = (rows.Get(row, 0) - padX) / scale; var cy = (rows.Get(row, 1) - padY) / scale;
                var width = rows.Get(row, 2) / scale; var height = rows.Get(row, 3) / scale;
                if (width < Math.Max(1, config.MinBoxWidth) || height < Math.Max(1, config.MinBoxHeight)) continue;
                var area = width * height;
                if ((config.MinBoxArea > 0 && area < config.MinBoxArea) || (config.MaxBoxArea > 0 && area > config.MaxBoxArea)) continue;
                var item = new OrientedDetection
                {
                    ClassId = classId, ClassName = NameOf(names, classId), Score = score,
                    CenterX = Clamp(cx, 0, sourceWidth), CenterY = Clamp(cy, 0, sourceHeight),
                    Width = width, Height = height, AngleRadians = rows.Get(row, 4 + classCount)
                };
                item.Corners = RotatedCorners(item);
                var bounds = BoundsOf(item.Corners);
                candidates.Add(new OrientedCandidate { Detection = item, Bounds = bounds });
            }
            var kept = ApplyObbNms(candidates, config).Select(x => x.Detection).ToList();
            var ngClasses = ParseClassFilter(config.NgClassFilter, names);
            var ngCount = ngClasses == null ? kept.Count : kept.Count(x => ngClasses.Contains(x.ClassId));
            var isOk = !config.NgWhenDetected || ngCount < Math.Max(1, config.NgMinimumCount);
            var result = CreateResult(isOk, kept.Count, kept.Count == 0 ? 0f : kept.Max(x => x.Score), inferenceMs, "旋转目标");
            result.Outputs["OrientedDetections"] = kept;
            result.Outputs["DetectionCount"] = kept.Count;
            result.Outputs["NgDetectionCount"] = ngCount;
            result.Outputs["DefectClasses"] = string.Join(",", kept.Select(x => x.ClassName).Distinct(StringComparer.OrdinalIgnoreCase));
            result.Outputs["Overlays"] = kept.Select(x => new VisionOverlay { Kind = "OBB", Label = x.ClassName, Score = x.Score, Points = x.Corners }).ToList();
            return result;
        }

        public static List<DefectDetection> ParseOutput(Tensor<float> output, int sourceWidth, int sourceHeight,
            float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names)
        {
            var dimensions = output.Dimensions.ToArray();
            if (dimensions.Length < 2 || dimensions.Length > 3)
                throw new NotSupportedException("暂不支持的YOLO输出维度：" + string.Join("x", dimensions));

            var allowed = ParseClassFilter(config.ClassFilter, names);
            var candidates = new List<DefectDetection>();
            if (dimensions.Length == 3 && dimensions[2] == 6 && dimensions[1] <= 2000)
            {
                for (var row = 0; row < dimensions[1]; row++)
                {
                    var score = output[0, row, 4];
                    var classId = (int)Math.Round(output[0, row, 5]);
                    AddCandidate(candidates, classId, score, output[0, row, 0], output[0, row, 1], output[0, row, 2], output[0, row, 3],
                        sourceWidth, sourceHeight, scale, padX, padY, config, names, allowed);
                }
                return candidates.OrderByDescending(x => x.Score).Take(Math.Max(1, config.MaxDetections)).ToList();
            }

            var featureFirst = dimensions.Length == 3 && dimensions[1] < dimensions[2];
            var featureCount = dimensions.Length == 2 ? dimensions[1] : (featureFirst ? dimensions[1] : dimensions[2]);
            var rowCount = dimensions.Length == 2 ? dimensions[0] : (featureFirst ? dimensions[2] : dimensions[1]);
            if (featureCount < 5) throw new NotSupportedException("YOLO输出特征数不足：" + featureCount);

            for (var row = 0; row < rowCount; row++)
            {
                Func<int, float> value = feature => dimensions.Length == 2
                    ? output[row, feature]
                    : (featureFirst ? output[0, feature, row] : output[0, row, feature]);
                var bestClass = 0;
                var bestScore = float.MinValue;
                for (var feature = 4; feature < featureCount; feature++)
                {
                    var score = value(feature);
                    if (score > bestScore) { bestScore = score; bestClass = feature - 4; }
                }
                var centerX = value(0); var centerY = value(1); var boxWidth = value(2); var boxHeight = value(3);
                AddCandidate(candidates, bestClass, bestScore, centerX - boxWidth / 2f, centerY - boxHeight / 2f,
                    centerX + boxWidth / 2f, centerY + boxHeight / 2f, sourceWidth, sourceHeight, scale, padX, padY, config, names, allowed);
            }

            return ApplyNms(candidates, config.IoUThreshold, Math.Max(1, config.MaxDetections), config.AgnosticNms);
        }

        private static void AddCandidate(ICollection<DefectDetection> target, int classId, float score,
            float x1, float y1, float x2, float y2, int sourceWidth, int sourceHeight,
            float scale, float padX, float padY, DeepLearningRunConfig config, IReadOnlyDictionary<int, string> names, HashSet<int> allowed)
        {
            if (score < config.ConfidenceThreshold || (allowed != null && !allowed.Contains(classId))) return;
            x1 = (x1 - padX) / scale; y1 = (y1 - padY) / scale;
            x2 = (x2 - padX) / scale; y2 = (y2 - padY) / scale;
            x1 = Clamp(x1, 0, sourceWidth); y1 = Clamp(y1, 0, sourceHeight);
            x2 = Clamp(x2, 0, sourceWidth); y2 = Clamp(y2, 0, sourceHeight);
            var boxWidth = x2 - x1;
            var boxHeight = y2 - y1;
            var boxArea = boxWidth * boxHeight;
            if (boxWidth < Math.Max(1, config.MinBoxWidth) || boxHeight < Math.Max(1, config.MinBoxHeight)) return;
            if (config.MinBoxArea > 0 && boxArea < config.MinBoxArea) return;
            if (config.MaxBoxArea > 0 && boxArea > config.MaxBoxArea) return;
            string className;
            if (names == null || !names.TryGetValue(classId, out className)) className = "class_" + classId.ToString(CultureInfo.InvariantCulture);
            target.Add(new DefectDetection { ClassId = classId, ClassName = className, Score = score, X = x1, Y = y1, Width = boxWidth, Height = boxHeight });
        }

        private static List<DefectDetection> ApplyNms(IEnumerable<DefectDetection> source, float threshold, int maxDetections, bool agnostic)
        {
            var pending = source.OrderByDescending(x => x.Score).ToList();
            var kept = new List<DefectDetection>();
            while (pending.Count > 0 && kept.Count < maxDetections)
            {
                var current = pending[0];
                pending.RemoveAt(0);
                kept.Add(current);
                pending.RemoveAll(x => (agnostic || x.ClassId == current.ClassId) && IoU(current, x) > threshold);
            }
            return kept;
        }

        private static float IoU(DefectDetection a, DefectDetection b)
        {
            var left = Math.Max(a.X1, b.X1); var top = Math.Max(a.Y1, b.Y1);
            var right = Math.Min(a.X2, b.X2); var bottom = Math.Min(a.Y2, b.Y2);
            var intersection = Math.Max(0, right - left) * Math.Max(0, bottom - top);
            var union = a.Width * a.Height + b.Width * b.Height - intersection;
            return union <= 0 ? 0 : intersection / union;
        }

        private static HashSet<int> ParseClassFilter(string value, IReadOnlyDictionary<int, string> names)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var result = new HashSet<int>();
            foreach (var token in value.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int id;
                if (int.TryParse(token.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) result.Add(id);
                else if (names != null)
                    foreach (var pair in names.Where(x => string.Equals(x.Value, token.Trim(), StringComparison.OrdinalIgnoreCase))) result.Add(pair.Key);
            }
            return result;
        }

        private static HashSet<string> SplitNames(string value)
        {
            return new HashSet<string>((value ?? string.Empty).Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0), StringComparer.OrdinalIgnoreCase);
        }

        private static string NameOf(IReadOnlyDictionary<int, string> names, int id)
        {
            string name;
            return names != null && names.TryGetValue(id, out name) ? name : "class_" + id.ToString(CultureInfo.InvariantCulture);
        }

        private static IList<VisionPointResult> BoxCorners(DefectDetection box)
        {
            return new List<VisionPointResult>
            {
                new VisionPointResult { X = box.X1, Y = box.Y1 }, new VisionPointResult { X = box.X2, Y = box.Y1 },
                new VisionPointResult { X = box.X2, Y = box.Y2 }, new VisionPointResult { X = box.X1, Y = box.Y2 }
            };
        }

        private static IList<VisionPointResult> RotatedCorners(OrientedDetection item)
        {
            var cosine = (float)Math.Cos(item.AngleRadians); var sine = (float)Math.Sin(item.AngleRadians);
            var halfWidth = item.Width / 2f; var halfHeight = item.Height / 2f;
            var local = new[] { new[] { -halfWidth, -halfHeight }, new[] { halfWidth, -halfHeight }, new[] { halfWidth, halfHeight }, new[] { -halfWidth, halfHeight } };
            return local.Select((point, index) => new VisionPointResult
            {
                Index = index,
                X = item.CenterX + point[0] * cosine - point[1] * sine,
                Y = item.CenterY + point[0] * sine + point[1] * cosine
            }).ToList();
        }

        private static DefectDetection BoundsOf(IEnumerable<VisionPointResult> points)
        {
            var list = points.ToList();
            var left = list.Min(x => x.X); var top = list.Min(x => x.Y);
            var right = list.Max(x => x.X); var bottom = list.Max(x => x.Y);
            return new DefectDetection { X = left, Y = top, Width = right - left, Height = bottom - top };
        }

        private static List<SegmentCandidate> ApplyCandidateNms(IEnumerable<SegmentCandidate> source, DeepLearningRunConfig config)
        {
            var pending = source.OrderByDescending(x => x.Box.Score).ToList();
            var kept = new List<SegmentCandidate>();
            while (pending.Count > 0 && kept.Count < Math.Max(1, config.MaxDetections))
            {
                var current = pending[0]; pending.RemoveAt(0); kept.Add(current);
                pending.RemoveAll(x => (config.AgnosticNms || x.Box.ClassId == current.Box.ClassId) && IoU(current.Box, x.Box) > config.IoUThreshold);
            }
            return kept;
        }

        private static List<PoseDetection> ApplyPoseNms(IEnumerable<PoseDetection> source, DeepLearningRunConfig config)
        {
            var pending = source.OrderByDescending(x => x.Score).ToList();
            var kept = new List<PoseDetection>();
            while (pending.Count > 0 && kept.Count < Math.Max(1, config.MaxDetections))
            {
                var current = pending[0]; pending.RemoveAt(0); kept.Add(current);
                var currentBox = new DefectDetection { ClassId = current.ClassId, X = current.X, Y = current.Y, Width = current.Width, Height = current.Height };
                pending.RemoveAll(x => (config.AgnosticNms || x.ClassId == current.ClassId) && IoU(currentBox,
                    new DefectDetection { ClassId = x.ClassId, X = x.X, Y = x.Y, Width = x.Width, Height = x.Height }) > config.IoUThreshold);
            }
            return kept;
        }

        private static List<OrientedCandidate> ApplyObbNms(IEnumerable<OrientedCandidate> source, DeepLearningRunConfig config)
        {
            var pending = source.OrderByDescending(x => x.Detection.Score).ToList();
            var kept = new List<OrientedCandidate>();
            while (pending.Count > 0 && kept.Count < Math.Max(1, config.MaxDetections))
            {
                var current = pending[0]; pending.RemoveAt(0); kept.Add(current);
                pending.RemoveAll(x => (config.AgnosticNms || x.Detection.ClassId == current.Detection.ClassId) && IoU(current.Bounds, x.Bounds) > config.IoUThreshold);
            }
            return kept;
        }

        private static string ReadModelTask(InferenceSession session, string modelPath)
        {
            string raw;
            var metadata = session.ModelMetadata.CustomMetadataMap;
            if (metadata != null && metadata.TryGetValue("task", out raw) && YoloTaskTypes.IsSupported(raw)) return YoloTaskTypes.Normalize(raw);
            var manifestPath = Path.Combine(Path.GetDirectoryName(modelPath) ?? string.Empty, "manifest.json");
            if (File.Exists(manifestPath))
            {
                var match = Regex.Match(File.ReadAllText(manifestPath), "[\"']task(?:Type)?[\"']\\s*:\\s*[\"'](?<task>[^\"']+)", RegexOptions.IgnoreCase);
                if (match.Success && YoloTaskTypes.IsSupported(match.Groups["task"].Value)) return YoloTaskTypes.Normalize(match.Groups["task"].Value);
            }
            return YoloTaskTypes.Auto;
        }

        private static int ReadKeypointCount(InferenceSession session)
        {
            string raw;
            var metadata = session.ModelMetadata.CustomMetadataMap;
            if (metadata == null || !metadata.TryGetValue("kpt_shape", out raw)) return 0;
            var match = Regex.Match(raw ?? string.Empty, "(?<count>\\d+)");
            int count;
            return match.Success && int.TryParse(match.Groups["count"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count) ? count : 0;
        }

        private static IReadOnlyDictionary<int, string> ReadClassNames(InferenceSession session, string modelPath)
        {
            var result = new Dictionary<int, string>();
            string raw;
            var metadata = session.ModelMetadata.CustomMetadataMap;
            if (metadata != null && metadata.TryGetValue("names", out raw) && !string.IsNullOrWhiteSpace(raw))
            {
                foreach (Match match in Regex.Matches(raw, "(?<id>\\d+)\\s*:\\s*['\\\"](?<name>[^'\\\"]+)['\\\"]"))
                    result[int.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture)] = match.Groups["name"].Value;
                if (result.Count == 0)
                {
                    var index = 0;
                    foreach (Match match in Regex.Matches(raw, "['\\\"](?<name>[^'\\\"]+)['\\\"]")) result[index++] = match.Groups["name"].Value;
                }
            }
            if (result.Count == 0)
            {
                foreach (var candidate in new[] { Path.ChangeExtension(modelPath, ".names"), Path.Combine(Path.GetDirectoryName(modelPath) ?? string.Empty, "classes.txt") })
                {
                    if (!File.Exists(candidate)) continue;
                    var index = 0;
                    foreach (var line in File.ReadAllLines(candidate).Where(x => !string.IsNullOrWhiteSpace(x))) result[index++] = line.Trim();
                    if (result.Count > 0) break;
                }
            }
            return result;
        }

        private static SourceImage LoadSourceImage(DeepLearningRunConfig config, VisionContext context)
        {
            object value = null;
            if (context != null && !string.IsNullOrWhiteSpace(config.ImageSourceKey)) value = context.GetValue(config.ImageSourceKey);
            var frame = value as CameraFrameData;
            if (frame != null) return new SourceImage(CreateBitmap(frame));
            var path = value as string;
            if (string.IsNullOrWhiteSpace(path)) path = config.ImagePath;
            path = ResolveExistingPath(path, "图像");
            using (var loaded = new Bitmap(path)) return new SourceImage(new Bitmap(loaded));
        }

        private static Bitmap CreateBitmap(CameraFrameData frame)
        {
            if (frame.BgrPixels == null || frame.Width <= 0 || frame.Height <= 0 || frame.Stride < frame.Width * 3)
                throw new InvalidOperationException("相机图像数据无效。");
            var bitmap = new Bitmap(frame.Width, frame.Height, PixelFormat.Format24bppRgb);
            var data = bitmap.LockBits(new Rectangle(0, 0, frame.Width, frame.Height), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                var rowBytes = frame.Width * 3;
                for (var y = 0; y < frame.Height; y++) Marshal.Copy(frame.BgrPixels, y * frame.Stride, IntPtr.Add(data.Scan0, y * data.Stride), rowBytes);
            }
            finally { bitmap.UnlockBits(data); }
            return bitmap;
        }

        private static string ResolveExistingPath(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException(name + "路径为空。");
            var path = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
            if (!Path.IsPathRooted(path)) path = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path));
            if (!File.Exists(path)) throw new FileNotFoundException(name + "文件不存在：" + path, path);
            return path;
        }

        private static float Clamp(float value, float min, float max) { return Math.Max(min, Math.Min(max, value)); }

        private sealed class SourceImage : IDisposable
        {
            public SourceImage(Bitmap bitmap) { Bitmap = bitmap; }
            public Bitmap Bitmap { get; private set; }
            public void Dispose() { if (Bitmap != null) Bitmap.Dispose(); Bitmap = null; }
        }

        private sealed class TensorRows
        {
            private readonly Tensor<float> _tensor;
            private readonly int _rank;
            private readonly bool _featureFirst;

            public TensorRows(Tensor<float> tensor)
            {
                _tensor = tensor;
                var dimensions = tensor.Dimensions.ToArray();
                _rank = dimensions.Length;
                if (_rank < 2 || _rank > 3) throw new NotSupportedException("暂不支持的YOLO输出维度：" + string.Join("x", dimensions));
                _featureFirst = _rank == 3 && dimensions[1] < dimensions[2];
                FeatureCount = _rank == 2 ? dimensions[1] : (_featureFirst ? dimensions[1] : dimensions[2]);
                RowCount = _rank == 2 ? dimensions[0] : (_featureFirst ? dimensions[2] : dimensions[1]);
            }

            public int FeatureCount { get; private set; }
            public int RowCount { get; private set; }
            public float Get(int row, int feature)
            {
                return _rank == 2 ? _tensor[row, feature] : (_featureFirst ? _tensor[0, feature, row] : _tensor[0, row, feature]);
            }
        }

        private sealed class SegmentCandidate
        {
            public DefectDetection Box { get; set; }
            public float[] Coefficients { get; set; }
        }

        private sealed class OrientedCandidate
        {
            public OrientedDetection Detection { get; set; }
            public DefectDetection Bounds { get; set; }
        }
    }
}
