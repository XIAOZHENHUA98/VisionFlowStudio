using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.DeepLearning
{
    public sealed class AnnotationImage
    {
        public string TaskType { get; set; } = YoloTaskTypes.Detection;
        public string ImagePath { get; set; } = string.Empty;
        public int Width { get; set; }
        public int Height { get; set; }
        public bool IsReviewed { get; set; }
        public bool IsNegative { get; set; }
        public IList<AnnotationBox> Boxes { get; set; } = new List<AnnotationBox>();
        public IList<AnnotationPolygon> Polygons { get; set; } = new List<AnnotationPolygon>();
        public IList<AnnotationPose> Poses { get; set; } = new List<AnnotationPose>();
        public IList<AnnotationObb> OrientedBoxes { get; set; } = new List<AnnotationObb>();
        public string ImageClassLabel { get; set; } = string.Empty;
        public IList<string> KeypointNames { get; set; } = new List<string>();
    }

    public sealed class AnnotationPoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public int Visibility { get; set; } = 2;
        public string Name { get; set; } = string.Empty;
        public AnnotationPoint Clone() { return new AnnotationPoint { X = X, Y = Y, Visibility = Visibility, Name = Name }; }
    }

    public sealed class AnnotationPolygon
    {
        public string Label { get; set; } = "defect";
        public IList<AnnotationPoint> Points { get; set; } = new List<AnnotationPoint>();
        public AnnotationPolygon Clone() { return new AnnotationPolygon { Label = Label, Points = Points.Select(x => x.Clone()).ToList() }; }
        public override string ToString() { return string.Format("{0}  多边形({1}点)", Label, Points.Count); }
    }

    public sealed class AnnotationPose
    {
        public string Label { get; set; } = "object";
        public AnnotationBox Box { get; set; } = new AnnotationBox();
        public IList<AnnotationPoint> Keypoints { get; set; } = new List<AnnotationPoint>();
        public AnnotationPose Clone() { return new AnnotationPose { Label = Label, Box = Box == null ? null : Box.Clone(), Keypoints = Keypoints.Select(x => x.Clone()).ToList() }; }
        public override string ToString() { return string.Format("{0}  关键点({1})", Label, Keypoints.Count); }
    }

    public sealed class AnnotationObb
    {
        public string Label { get; set; } = "defect";
        public IList<AnnotationPoint> Points { get; set; } = new List<AnnotationPoint>();
        public AnnotationObb Clone() { return new AnnotationObb { Label = Label, Points = Points.Select(x => x.Clone()).ToList() }; }
        public override string ToString() { return string.Format("{0}  旋转框", Label); }
    }

    public sealed class AnnotationBox
    {
        public string Label { get; set; } = "defect";
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }

        public AnnotationBox Clone()
        {
            return new AnnotationBox { Label = Label, X = X, Y = Y, Width = Width, Height = Height };
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}  [{1:0},{2:0},{3:0},{4:0}]", Label, X, Y, Width, Height);
        }
    }

    public static class AnnotationStore
    {
        public static AnnotationImage LoadLabelMe(string jsonPath, string fallbackImagePath)
        {
            if (!File.Exists(jsonPath)) return new AnnotationImage { ImagePath = fallbackImagePath };
            LabelMeDocument value;
            var serializer = new DataContractJsonSerializer(typeof(LabelMeDocument), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            using (var stream = File.OpenRead(jsonPath)) value = (LabelMeDocument)serializer.ReadObject(stream);
            var document = new AnnotationImage
            {
                TaskType = YoloTaskTypes.Normalize(value.TaskType) == YoloTaskTypes.Auto ? YoloTaskTypes.Detection : YoloTaskTypes.Normalize(value.TaskType),
                ImagePath = string.IsNullOrWhiteSpace(fallbackImagePath) ? value.ImagePath : fallbackImagePath,
                Width = value.ImageWidth,
                Height = value.ImageHeight,
                IsReviewed = true,
                IsNegative = value.Flags != null && value.Flags.ContainsKey("negative") && value.Flags["negative"],
                ImageClassLabel = value.ImageClassLabel ?? string.Empty,
                KeypointNames = value.KeypointNames ?? new List<string>()
            };
            var poses = new Dictionary<int, AnnotationPose>();
            foreach (var shape in value.Shapes ?? new List<LabelMeShape>())
            {
                if (shape.Points == null) continue;
                if (string.Equals(shape.ShapeType, "rectangle", StringComparison.OrdinalIgnoreCase) && shape.Points.Count >= 2)
                {
                    var box = ToBox(shape);
                    if (box == null) continue;
                    if (string.Equals(shape.Description, "pose-box", StringComparison.OrdinalIgnoreCase) && shape.GroupId.HasValue)
                    {
                        var pose = new AnnotationPose { Label = shape.Label ?? "object", Box = box };
                        poses[shape.GroupId.Value] = pose; document.Poses.Add(pose);
                    }
                    else document.Boxes.Add(box);
                }
                else if (string.Equals(shape.ShapeType, "polygon", StringComparison.OrdinalIgnoreCase) && shape.Points.Count >= 3)
                {
                    var points = ToPoints(shape.Points);
                    if (string.Equals(shape.Description, "obb", StringComparison.OrdinalIgnoreCase)) document.OrientedBoxes.Add(new AnnotationObb { Label = shape.Label ?? "defect", Points = points });
                    else document.Polygons.Add(new AnnotationPolygon { Label = shape.Label ?? "defect", Points = points });
                }
                else if (string.Equals(shape.ShapeType, "point", StringComparison.OrdinalIgnoreCase) && shape.Points.Count > 0 && shape.GroupId.HasValue)
                {
                    AnnotationPose pose;
                    if (!poses.TryGetValue(shape.GroupId.Value, out pose))
                    {
                        pose = new AnnotationPose { Label = shape.Label ?? "object" }; poses[shape.GroupId.Value] = pose; document.Poses.Add(pose);
                    }
                    var rawPoint = shape.Points[0];
                    if (rawPoint != null && rawPoint.Count >= 2) pose.Keypoints.Add(new AnnotationPoint { X = rawPoint[0], Y = rawPoint[1], Name = shape.Description ?? string.Empty, Visibility = 2 });
                }
            }
            return document;
        }

        public static void SaveLabelMe(string jsonPath, AnnotationImage document)
        {
            if (document == null) throw new ArgumentNullException("document");
            Directory.CreateDirectory(Path.GetDirectoryName(jsonPath) ?? string.Empty);
            var value = new LabelMeDocument
            {
                Version = "5.0.0",
                ImagePath = Path.GetFileName(document.ImagePath),
                ImageWidth = document.Width,
                ImageHeight = document.Height,
                ImageData = null,
                TaskType = YoloTaskTypes.Normalize(document.TaskType),
                ImageClassLabel = document.ImageClassLabel ?? string.Empty,
                KeypointNames = document.KeypointNames == null ? new List<string>() : document.KeypointNames.ToList(),
                Flags = new Dictionary<string, bool> { { "negative", document.IsNegative }, { "reviewed", document.IsReviewed } }
            };
            foreach (var box in document.Boxes.Where(IsValidBox))
            {
                value.Shapes.Add(new LabelMeShape
                {
                    Label = box.Label,
                    ShapeType = "rectangle",
                    Flags = new Dictionary<string, bool>(),
                    Points = new List<List<double>>
                    {
                        new List<double> { box.X, box.Y },
                        new List<double> { box.X + box.Width, box.Y + box.Height }
                    }
                });
            }
            foreach (var polygon in document.Polygons.Where(x => x != null && x.Points != null && x.Points.Count >= 3))
                value.Shapes.Add(CreatePolygonShape(polygon.Label, polygon.Points, "segment"));
            foreach (var obb in document.OrientedBoxes.Where(x => x != null && x.Points != null && x.Points.Count == 4))
                value.Shapes.Add(CreatePolygonShape(obb.Label, obb.Points, "obb"));
            var groupId = 1;
            foreach (var pose in document.Poses.Where(x => x != null && IsValidBox(x.Box)))
            {
                value.Shapes.Add(new LabelMeShape
                {
                    Label = pose.Label, ShapeType = "rectangle", GroupId = groupId, Description = "pose-box", Flags = new Dictionary<string, bool>(),
                    Points = new List<List<double>> { new List<double> { pose.Box.X, pose.Box.Y }, new List<double> { pose.Box.X + pose.Box.Width, pose.Box.Y + pose.Box.Height } }
                });
                foreach (var point in pose.Keypoints)
                    value.Shapes.Add(new LabelMeShape
                    {
                        Label = pose.Label, ShapeType = "point", GroupId = groupId, Description = point.Name ?? string.Empty, Flags = new Dictionary<string, bool>(),
                        Points = new List<List<double>> { new List<double> { point.X, point.Y } }
                    });
                groupId++;
            }
            var serializer = new DataContractJsonSerializer(typeof(LabelMeDocument), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            using (var stream = File.Create(jsonPath)) serializer.WriteObject(stream, value);
        }

        public static void SaveYoloLabel(string labelPath, AnnotationImage document, IList<string> classes)
        {
            if (document.Width <= 0 || document.Height <= 0) throw new InvalidOperationException("图像尺寸无效，无法保存YOLO标签。");
            Directory.CreateDirectory(Path.GetDirectoryName(labelPath) ?? string.Empty);
            var lines = new List<string>();
            foreach (var box in document.Boxes.Where(IsValidBox))
            {
                var classId = IndexOf(classes, box.Label);
                if (classId < 0) throw new InvalidOperationException("标注类别不在类别列表中：" + box.Label);
                var centerX = (box.X + box.Width / 2d) / document.Width;
                var centerY = (box.Y + box.Height / 2d) / document.Height;
                lines.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1:0.######} {2:0.######} {3:0.######} {4:0.######}",
                    classId, Clamp01(centerX), Clamp01(centerY), Clamp01(box.Width / document.Width), Clamp01(box.Height / document.Height)));
            }
            File.WriteAllLines(labelPath, lines, new UTF8Encoding(false));
        }

        public static void ExportYoloDataset(IEnumerable<AnnotationImage> source, IList<string> classes, string outputDirectory, double validationFraction)
        {
            ExportYoloDataset(source, classes, outputDirectory, validationFraction, YoloTaskTypes.Detection, null);
        }

        public static void ExportYoloDataset(IEnumerable<AnnotationImage> source, IList<string> classes, string outputDirectory,
            double validationFraction, string taskType, IList<string> keypointNames)
        {
            taskType = YoloTaskTypes.Normalize(taskType);
            if (taskType == YoloTaskTypes.Auto) taskType = YoloTaskTypes.Detection;
            var documents = source.Where(x => x != null && x.IsReviewed && File.Exists(x.ImagePath)).OrderBy(x => x.ImagePath, StringComparer.OrdinalIgnoreCase).ToList();
            if (documents.Count == 0) throw new InvalidOperationException("没有已确认的标注或负样本可导出。");
            if (classes == null || classes.Count == 0) throw new InvalidOperationException("类别列表为空。");
            validationFraction = Math.Max(0, Math.Min(0.5, validationFraction));
            var validationCount = documents.Count <= 1 ? 0 : Math.Max(1, (int)Math.Round(documents.Count * validationFraction));
            var validation = new HashSet<string>(documents.OrderBy(x => StableHash(x.ImagePath)).Take(validationCount).Select(x => x.ImagePath), StringComparer.OrdinalIgnoreCase);

            if (taskType == YoloTaskTypes.Classification)
            {
                ExportClassificationDataset(documents, classes, outputDirectory, validation);
                File.WriteAllLines(Path.Combine(outputDirectory, "classes.txt"), classes, new UTF8Encoding(false));
                return;
            }
            foreach (var split in new[] { "train", "val" })
            {
                Directory.CreateDirectory(Path.Combine(outputDirectory, "images", split));
                Directory.CreateDirectory(Path.Combine(outputDirectory, "labels", split));
            }
            foreach (var document in documents)
            {
                var split = validation.Contains(document.ImagePath) ? "val" : "train";
                var imageName = Path.GetFileName(document.ImagePath);
                var destinationImage = UniqueDestination(Path.Combine(outputDirectory, "images", split), imageName, document.ImagePath);
                File.Copy(document.ImagePath, destinationImage, true);
                var labelName = Path.GetFileNameWithoutExtension(destinationImage) + ".txt";
                SaveYoloTaskLabel(Path.Combine(outputDirectory, "labels", split, labelName), document, classes, taskType, keypointNames);
            }

            File.WriteAllLines(Path.Combine(outputDirectory, "classes.txt"), classes, new UTF8Encoding(false));
            var yaml = new List<string>
            {
                "path: " + QuoteYaml(Path.GetFullPath(outputDirectory).Replace('\\', '/')),
                "train: images/train",
                "val: images/val",
                "names:"
            };
            for (var i = 0; i < classes.Count; i++) yaml.Add("  " + i.ToString(CultureInfo.InvariantCulture) + ": " + QuoteYaml(classes[i]));
            if (taskType == YoloTaskTypes.Pose)
            {
                var count = keypointNames == null ? documents.SelectMany(x => x.Poses).Select(x => x.Keypoints.Count).DefaultIfEmpty(0).Max() : keypointNames.Count;
                if (count <= 0) throw new InvalidOperationException("关键点任务没有定义关键点名称/数量。");
                yaml.Add("kpt_shape: [" + count.ToString(CultureInfo.InvariantCulture) + ", 3]");
                if (keypointNames != null && keypointNames.Count > 0)
                    yaml.Add("kpt_names: [" + string.Join(", ", keypointNames.Select(QuoteYaml)) + "]");
            }
            File.WriteAllLines(Path.Combine(outputDirectory, "data.yaml"), yaml, new UTF8Encoding(false));
        }

        public static void SaveYoloTaskLabel(string labelPath, AnnotationImage document, IList<string> classes,
            string taskType, IList<string> keypointNames)
        {
            taskType = YoloTaskTypes.Normalize(taskType);
            if (taskType == YoloTaskTypes.Detection) { SaveYoloLabel(labelPath, document, classes); return; }
            if (document.Width <= 0 || document.Height <= 0) throw new InvalidOperationException("图像尺寸无效，无法保存YOLO标签。");
            Directory.CreateDirectory(Path.GetDirectoryName(labelPath) ?? string.Empty);
            var lines = new List<string>();
            if (taskType == YoloTaskTypes.Segmentation)
            {
                foreach (var polygon in document.Polygons.Where(x => x != null && x.Points != null && x.Points.Count >= 3))
                {
                    var classId = RequireClass(classes, polygon.Label);
                    lines.Add(classId.ToString(CultureInfo.InvariantCulture) + " " + string.Join(" ", polygon.Points.SelectMany(x => new[]
                    {
                        Clamp01(x.X / document.Width).ToString("0.######", CultureInfo.InvariantCulture),
                        Clamp01(x.Y / document.Height).ToString("0.######", CultureInfo.InvariantCulture)
                    })));
                }
            }
            else if (taskType == YoloTaskTypes.OrientedBoundingBox)
            {
                foreach (var obb in document.OrientedBoxes.Where(x => x != null && x.Points != null && x.Points.Count == 4))
                {
                    var classId = RequireClass(classes, obb.Label);
                    lines.Add(classId.ToString(CultureInfo.InvariantCulture) + " " + string.Join(" ", obb.Points.SelectMany(x => new[]
                    {
                        Clamp01(x.X / document.Width).ToString("0.######", CultureInfo.InvariantCulture),
                        Clamp01(x.Y / document.Height).ToString("0.######", CultureInfo.InvariantCulture)
                    })));
                }
            }
            else if (taskType == YoloTaskTypes.Pose)
            {
                var expected = keypointNames == null ? 0 : keypointNames.Count;
                foreach (var pose in document.Poses.Where(x => x != null && IsValidBox(x.Box)))
                {
                    var classId = RequireClass(classes, pose.Label);
                    if (expected > 0 && pose.Keypoints.Count != expected)
                        throw new InvalidOperationException(string.Format("{0} 的关键点数量为 {1}，应为 {2}。", Path.GetFileName(document.ImagePath), pose.Keypoints.Count, expected));
                    var values = new List<string>
                    {
                        classId.ToString(CultureInfo.InvariantCulture),
                        Clamp01((pose.Box.X + pose.Box.Width / 2d) / document.Width).ToString("0.######", CultureInfo.InvariantCulture),
                        Clamp01((pose.Box.Y + pose.Box.Height / 2d) / document.Height).ToString("0.######", CultureInfo.InvariantCulture),
                        Clamp01(pose.Box.Width / document.Width).ToString("0.######", CultureInfo.InvariantCulture),
                        Clamp01(pose.Box.Height / document.Height).ToString("0.######", CultureInfo.InvariantCulture)
                    };
                    foreach (var point in pose.Keypoints)
                    {
                        values.Add(Clamp01(point.X / document.Width).ToString("0.######", CultureInfo.InvariantCulture));
                        values.Add(Clamp01(point.Y / document.Height).ToString("0.######", CultureInfo.InvariantCulture));
                        values.Add(Math.Max(0, Math.Min(2, point.Visibility)).ToString(CultureInfo.InvariantCulture));
                    }
                    lines.Add(string.Join(" ", values));
                }
            }
            File.WriteAllLines(labelPath, lines, new UTF8Encoding(false));
        }

        private static void ExportClassificationDataset(IList<AnnotationImage> documents, IList<string> classes, string outputDirectory, HashSet<string> validation)
        {
            foreach (var split in new[] { "train", "val" }) foreach (var className in classes)
                Directory.CreateDirectory(Path.Combine(outputDirectory, split, className));
            foreach (var document in documents)
            {
                if (string.IsNullOrWhiteSpace(document.ImageClassLabel)) throw new InvalidOperationException("分类图像尚未指定类别：" + document.ImagePath);
                var classId = IndexOf(classes, document.ImageClassLabel);
                if (classId < 0) throw new InvalidOperationException("分类类别不在类别列表中：" + document.ImageClassLabel);
                var split = validation.Contains(document.ImagePath) ? "val" : "train";
                var destination = UniqueDestination(Path.Combine(outputDirectory, split, classes[classId]), Path.GetFileName(document.ImagePath), document.ImagePath);
                File.Copy(document.ImagePath, destination, true);
            }
        }

        private static string UniqueDestination(string directory, string fileName, string sourcePath)
        {
            var destination = Path.Combine(directory, fileName);
            if (!File.Exists(destination)) return destination;
            var suffix = StableHash(sourcePath).ToString("X8", CultureInfo.InvariantCulture);
            return Path.Combine(directory, Path.GetFileNameWithoutExtension(fileName) + "_" + suffix + Path.GetExtension(fileName));
        }

        private static uint StableHash(string value)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                return BitConverter.ToUInt32(bytes, 0);
            }
        }

        private static bool IsValidBox(AnnotationBox box) { return box != null && !string.IsNullOrWhiteSpace(box.Label) && box.Width >= 1 && box.Height >= 1; }
        private static int IndexOf(IList<string> values, string value) { for (var i = 0; i < values.Count; i++) if (string.Equals(values[i], value, StringComparison.OrdinalIgnoreCase)) return i; return -1; }
        private static int RequireClass(IList<string> values, string value)
        {
            var index = IndexOf(values, value);
            if (index < 0) throw new InvalidOperationException("标注类别不在类别列表中：" + value);
            return index;
        }
        private static AnnotationBox ToBox(LabelMeShape shape)
        {
            var first = shape.Points[0]; var second = shape.Points[1];
            if (first == null || second == null || first.Count < 2 || second.Count < 2) return null;
            var left = Math.Min(first[0], second[0]); var top = Math.Min(first[1], second[1]);
            return new AnnotationBox { Label = shape.Label ?? "defect", X = left, Y = top, Width = Math.Abs(second[0] - first[0]), Height = Math.Abs(second[1] - first[1]) };
        }
        private static IList<AnnotationPoint> ToPoints(IEnumerable<List<double>> values)
        {
            return values.Where(x => x != null && x.Count >= 2).Select(x => new AnnotationPoint { X = x[0], Y = x[1] }).ToList();
        }
        private static LabelMeShape CreatePolygonShape(string label, IEnumerable<AnnotationPoint> points, string description)
        {
            return new LabelMeShape
            {
                Label = label ?? "defect", ShapeType = "polygon", Description = description, Flags = new Dictionary<string, bool>(),
                Points = points.Select(x => new List<double> { x.X, x.Y }).ToList()
            };
        }
        private static double Clamp01(double value) { return Math.Max(0, Math.Min(1, value)); }
        private static string QuoteYaml(string value) { return "\"" + (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }

        [DataContract]
        private sealed class LabelMeDocument
        {
            [DataMember(Name = "version", Order = 1)] public string Version { get; set; } = "5.0.0";
            [DataMember(Name = "flags", Order = 2)] public Dictionary<string, bool> Flags { get; set; } = new Dictionary<string, bool>();
            [DataMember(Name = "shapes", Order = 3)] public List<LabelMeShape> Shapes { get; set; } = new List<LabelMeShape>();
            [DataMember(Name = "imagePath", Order = 4)] public string ImagePath { get; set; } = string.Empty;
            [DataMember(Name = "imageData", Order = 5, EmitDefaultValue = true)] public string ImageData { get; set; }
            [DataMember(Name = "imageHeight", Order = 6)] public int ImageHeight { get; set; }
            [DataMember(Name = "imageWidth", Order = 7)] public int ImageWidth { get; set; }
            [DataMember(Name = "task_type", Order = 8, EmitDefaultValue = false)] public string TaskType { get; set; } = YoloTaskTypes.Detection;
            [DataMember(Name = "image_class", Order = 9, EmitDefaultValue = false)] public string ImageClassLabel { get; set; } = string.Empty;
            [DataMember(Name = "keypoint_names", Order = 10, EmitDefaultValue = false)] public List<string> KeypointNames { get; set; } = new List<string>();
        }

        [DataContract]
        private sealed class LabelMeShape
        {
            [DataMember(Name = "label", Order = 1)] public string Label { get; set; } = string.Empty;
            [DataMember(Name = "points", Order = 2)] public List<List<double>> Points { get; set; } = new List<List<double>>();
            [DataMember(Name = "group_id", Order = 3, EmitDefaultValue = true)] public int? GroupId { get; set; }
            [DataMember(Name = "description", Order = 4)] public string Description { get; set; } = string.Empty;
            [DataMember(Name = "shape_type", Order = 5)] public string ShapeType { get; set; } = "rectangle";
            [DataMember(Name = "flags", Order = 6)] public Dictionary<string, bool> Flags { get; set; } = new Dictionary<string, bool>();
        }
    }
}
