using System;
using System.Collections.Generic;

namespace VisionFlowStudio.Core
{
    public static class YoloTaskTypes
    {
        public const string Auto = "auto";
        public const string Detection = "detect";
        public const string Segmentation = "segment";
        public const string Classification = "classify";
        public const string Pose = "pose";
        public const string OrientedBoundingBox = "obb";

        public static string Normalize(string value)
        {
            var task = (value ?? string.Empty).Trim().ToLowerInvariant();
            if (task == "detection") return Detection;
            if (task == "seg" || task == "segmentation" || task == "instance-segmentation") return Segmentation;
            if (task == "cls" || task == "classification") return Classification;
            if (task == "keypoint" || task == "keypoints") return Pose;
            if (task == "oriented" || task == "oriented-bounding-box") return OrientedBoundingBox;
            if (task == Detection || task == Segmentation || task == Classification || task == Pose || task == OrientedBoundingBox) return task;
            return Auto;
        }

        public static bool IsSupported(string value)
        {
            return Normalize(value) != Auto;
        }
    }

    public sealed class DeepLearningRunConfig
    {
        public string TaskType { get; set; } = YoloTaskTypes.Auto;
        public string ModelPath { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public string ImageSourceKey { get; set; } = "CameraImage";
        public float ConfidenceThreshold { get; set; } = 0.25f;
        public float IoUThreshold { get; set; } = 0.45f;
        public int InputWidth { get; set; }
        public int InputHeight { get; set; }
        public int MaxDetections { get; set; } = 300;
        public string ClassFilter { get; set; } = string.Empty;
        public float MinBoxWidth { get; set; }
        public float MinBoxHeight { get; set; }
        public float MinBoxArea { get; set; }
        public float MaxBoxArea { get; set; }
        public bool AgnosticNms { get; set; }
        public bool NgWhenDetected { get; set; } = true;
        public int NgMinimumCount { get; set; } = 1;
        public string NgClassFilter { get; set; } = string.Empty;
        public string ExecutionProvider { get; set; } = "CPU";
        public float KeypointThreshold { get; set; } = 0.25f;
        public int ClassificationTopK { get; set; } = 5;
        public string OkClassFilter { get; set; } = "OK";
        public float MinimumClassificationScore { get; set; }
    }

    public sealed class VisionPointResult
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Score { get; set; } = 1f;
        public int Index { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool Visible { get; set; } = true;
    }

    public sealed class SegmentationDetection
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public float Score { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }
        public IList<VisionPointResult> Polygon { get; set; } = new List<VisionPointResult>();
    }

    public sealed class ClassificationResult
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public float Score { get; set; }
        public int Rank { get; set; }

        public override string ToString()
        {
            return string.Format("#{0} {1} {2:0.000}", Rank, ClassName, Score);
        }
    }

    public sealed class PoseDetection
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public float Score { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }
        public IList<VisionPointResult> Keypoints { get; set; } = new List<VisionPointResult>();
    }

    public sealed class OrientedDetection
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public float Score { get; set; }
        public float CenterX { get; set; }
        public float CenterY { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }
        public float AngleRadians { get; set; }
        public float AngleDegrees { get { return AngleRadians * 180f / (float)Math.PI; } }
        public IList<VisionPointResult> Corners { get; set; } = new List<VisionPointResult>();
    }

    public sealed class VisionOverlay
    {
        public string Kind { get; set; } = "Box";
        public string Label { get; set; } = string.Empty;
        public float Score { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }
        public IList<VisionPointResult> Points { get; set; } = new List<VisionPointResult>();
    }

    public sealed class DefectDetection
    {
        public int ClassId { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public float Score { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }
        public float X1 { get { return X; } }
        public float Y1 { get { return Y; } }
        public float X2 { get { return X + Width; } }
        public float Y2 { get { return Y + Height; } }

        public override string ToString()
        {
            return string.Format("{0} {1:0.000} [{2:0.0},{3:0.0},{4:0.0},{5:0.0}]", ClassName, Score, X, Y, Width, Height);
        }
    }

    public interface IDeepLearningAdapter : IDisposable
    {
        VisionPlatformStatus GetStatus();
        NodeRunResult Run(DeepLearningRunConfig config, VisionContext context);
        void ClearModelCache();
    }

    public sealed class NullDeepLearningAdapter : IDeepLearningAdapter
    {
        public VisionPlatformStatus GetStatus()
        {
            return new VisionPlatformStatus { Name = "DeepLearning", Installed = false, Loaded = false, Message = "深度学习运行模块未初始化" };
        }

        public NodeRunResult Run(DeepLearningRunConfig config, VisionContext context)
        {
            return new NodeRunResult { Status = NodeRunStatus.Error, Message = "深度学习运行模块未初始化" };
        }

        public void ClearModelCache() { }
        public void Dispose() { }
    }
}
