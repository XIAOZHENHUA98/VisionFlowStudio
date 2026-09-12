using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace VisionFlowStudio.Core
{
    public static class RuntimeControlTypes
    {
        public const string Image = "Image";
        public const string StaticImage = "StaticImage";
        public const string Label = "Label";
        public const string Value = "Value";
        public const string Status = "Status";
        public const string Button = "Button";
        public const string DataGrid = "DataGrid";
        public const string LogGrid = "LogGrid";
        public const string ProgressBar = "ProgressBar";
        public const string Gauge = "Gauge";
        public const string Trend = "Trend";
        public const string BarChart = "BarChart";
        public const string GroupBox = "GroupBox";
        public const string Rectangle = "Rectangle";
        public const string Ellipse = "Ellipse";
        public const string Line = "Line";
        public const string DateTime = "DateTime";
        public const string Statistics = "Statistics";
        public const string ResultIndicator = "ResultIndicator";
        public const string Log = "Log";
        public const string AlarmList = "AlarmList";
        public const string Counter = "Counter";
        public const string TrendChart = "TrendChart";
        public const string TextInput = "TextInput";
        public const string NumericInput = "NumericInput";
        public const string Toggle = "Toggle";
        public const string ComboBox = "ComboBox";
        public const string RecipeSelector = "RecipeSelector";
        public const string StationSelector = "StationSelector";
        public const string Clock = "Clock";
        public const string Panel = "Panel";
    }

    [DataContract]
    public sealed class RuntimeUiDefinition
    {
        [DataMember] public string Name { get; set; } = "运行界面";
        [DataMember] public string StartPageId { get; set; } = string.Empty;
        [DataMember] public List<RuntimePageDefinition> Pages { get; set; } = new List<RuntimePageDefinition>();

        public RuntimeUiDefinition Clone()
        {
            var clone = new RuntimeUiDefinition
            {
                Name = Name,
                StartPageId = StartPageId,
                Pages = (Pages ?? new List<RuntimePageDefinition>()).Where(x => x != null).Select(x => x.Clone()).ToList()
            };
            clone.Normalize();
            return clone;
        }

        public void Normalize()
        {
            Name = string.IsNullOrWhiteSpace(Name) ? "运行界面" : Name.Trim();
            if (Pages == null) Pages = new List<RuntimePageDefinition>();
            Pages = Pages.Where(x => x != null).ToList();
            if (Pages.Count == 0) Pages.Add(RuntimeUiDefaults.CreateDefaultPage());
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var page in Pages)
            {
                page.Normalize();
                while (!ids.Add(page.Id)) page.Id = NewId("PAGE");
            }
            if (string.IsNullOrWhiteSpace(StartPageId) || !ids.Contains(StartPageId)) StartPageId = Pages[0].Id;
        }

        internal static string NewId(string prefix)
        {
            return prefix + "_" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        }
    }

    [DataContract]
    public sealed class RuntimePageDefinition
    {
        [DataMember] public string Id { get; set; } = RuntimeUiDefinition.NewId("PAGE");
        [DataMember] public string Name { get; set; } = "主运行画面";
        [DataMember] public double DesignWidth { get; set; } = 1920;
        [DataMember] public double DesignHeight { get; set; } = 1080;
        [DataMember] public string Background { get; set; } = "#FFF3F7FB";
        [DataMember] public List<RuntimeControlDefinition> Controls { get; set; } = new List<RuntimeControlDefinition>();

        public RuntimePageDefinition Clone()
        {
            var clone = new RuntimePageDefinition
            {
                Id = Id,
                Name = Name,
                DesignWidth = DesignWidth,
                DesignHeight = DesignHeight,
                Background = Background,
                Controls = (Controls ?? new List<RuntimeControlDefinition>()).Where(x => x != null).Select(x => x.Clone()).ToList()
            };
            clone.Normalize();
            return clone;
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(Id)) Id = RuntimeUiDefinition.NewId("PAGE");
            Id = Id.Trim();
            Name = string.IsNullOrWhiteSpace(Name) ? "运行画面" : Name.Trim();
            DesignWidth = PositiveOrDefault(DesignWidth, 1920, 320);
            DesignHeight = PositiveOrDefault(DesignHeight, 1080, 240);
            Background = string.IsNullOrWhiteSpace(Background) ? "#FFF3F7FB" : Background.Trim();
            if (Controls == null) Controls = new List<RuntimeControlDefinition>();
            Controls = Controls.Where(x => x != null).ToList();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var control in Controls)
            {
                control.Normalize();
                while (!ids.Add(control.Id)) control.Id = RuntimeUiDefinition.NewId("CTRL");
            }
        }

        private static double PositiveOrDefault(double value, double fallback, double minimum)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0) value = fallback;
            return Math.Max(minimum, value);
        }
    }

    [DataContract]
    public sealed class RuntimeControlDefinition
    {
        [DataMember] public string Id { get; set; } = RuntimeUiDefinition.NewId("CTRL");
        [DataMember] public string Name { get; set; } = "控件";
        [DataMember] public string Type { get; set; } = RuntimeControlTypes.Label;
        [DataMember] public string Title { get; set; } = string.Empty;
        [DataMember] public string BindingKey { get; set; } = string.Empty;
        [DataMember] public string SecondaryBindingKey { get; set; } = string.Empty;
        [DataMember] public string Text { get; set; } = string.Empty;
        [DataMember] public string Format { get; set; } = string.Empty;
        [DataMember] public string Options { get; set; } = string.Empty;
        [DataMember] public string Command { get; set; } = string.Empty;
        [DataMember] public double X { get; set; }
        [DataMember] public double Y { get; set; }
        [DataMember] public double Width { get; set; } = 240;
        [DataMember] public double Height { get; set; } = 80;
        [DataMember] public int ZIndex { get; set; }
        [DataMember] public double FontSize { get; set; } = 16;
        [DataMember] public string Foreground { get; set; } = "#FF0F172A";
        [DataMember] public string Background { get; set; } = "#FFFFFFFF";
        [DataMember] public string BorderBrush { get; set; } = "#FFCBD5E1";
        [DataMember] public double Minimum { get; set; }
        [DataMember] public double Maximum { get; set; } = 100;
        [DataMember] public int MaxRows { get; set; } = 100;
        [DataMember] public bool ShowTitle { get; set; } = true;
        [DataMember] public bool Locked { get; set; }

        public RuntimeControlDefinition Clone()
        {
            var clone = new RuntimeControlDefinition
            {
                Id = Id, Name = Name, Type = Type, Title = Title, BindingKey = BindingKey,
                SecondaryBindingKey = SecondaryBindingKey, Text = Text, Format = Format, Options = Options,
                Command = Command, X = X, Y = Y, Width = Width, Height = Height, ZIndex = ZIndex,
                FontSize = FontSize, Foreground = Foreground, Background = Background, BorderBrush = BorderBrush,
                Minimum = Minimum, Maximum = Maximum, MaxRows = MaxRows, ShowTitle = ShowTitle, Locked = Locked
            };
            clone.Normalize();
            return clone;
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(Id)) Id = RuntimeUiDefinition.NewId("CTRL");
            Id = Id.Trim();
            Name = string.IsNullOrWhiteSpace(Name) ? "控件" : Name.Trim();
            Type = string.IsNullOrWhiteSpace(Type) ? RuntimeControlTypes.Label : Type.Trim();
            Title = Title ?? string.Empty;
            BindingKey = (BindingKey ?? string.Empty).Trim();
            SecondaryBindingKey = (SecondaryBindingKey ?? string.Empty).Trim();
            Text = Text ?? string.Empty;
            Format = Format ?? string.Empty;
            Options = Options ?? string.Empty;
            Command = (Command ?? string.Empty).Trim();
            X = NonNegative(X);
            Y = NonNegative(Y);
            Width = PositiveOrDefault(Width, 240, 24);
            Height = PositiveOrDefault(Height, 80, 20);
            FontSize = PositiveOrDefault(FontSize, 16, 6);
            Foreground = string.IsNullOrWhiteSpace(Foreground) ? "#FF0F172A" : Foreground.Trim();
            Background = string.IsNullOrWhiteSpace(Background) ? "#FFFFFFFF" : Background.Trim();
            BorderBrush = string.IsNullOrWhiteSpace(BorderBrush) ? "#FFCBD5E1" : BorderBrush.Trim();
            if (double.IsNaN(Minimum) || double.IsInfinity(Minimum)) Minimum = 0;
            if (double.IsNaN(Maximum) || double.IsInfinity(Maximum) || Maximum <= Minimum) Maximum = Minimum + 100;
            if (MaxRows <= 0) MaxRows = 100;
        }

        private static double NonNegative(double value)
        {
            return double.IsNaN(value) || double.IsInfinity(value) || value < 0 ? 0 : value;
        }

        private static double PositiveOrDefault(double value, double fallback, double minimum)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0) value = fallback;
            return Math.Max(minimum, value);
        }
    }

    public static class RuntimeUiDefaults
    {
        public static RuntimeUiDefinition CreateDefault()
        {
            var page = CreateDefaultPage();
            var result = new RuntimeUiDefinition
            {
                Name = "运行界面",
                StartPageId = page.Id,
                Pages = new List<RuntimePageDefinition> { page }
            };
            result.Normalize();
            return result;
        }

        internal static RuntimePageDefinition CreateDefaultPage()
        {
            var page = new RuntimePageDefinition { Name = "主运行画面" };
            page.Controls.Add(new RuntimeControlDefinition
            {
                Name = "项目标题", Type = RuntimeControlTypes.Label, Text = "VisionFlow Studio 运行监控",
                X = 20, Y = 15, Width = 900, Height = 50, FontSize = 28,
                Background = "#00FFFFFF", BorderBrush = "#00FFFFFF", ShowTitle = false
            });
            page.Controls.Add(new RuntimeControlDefinition
            {
                Name = "主图像", Type = RuntimeControlTypes.Image, Title = "检测图像", BindingKey = "$Image.Active",
                X = 20, Y = 80, Width = 1320, Height = 860
            });
            page.Controls.Add(new RuntimeControlDefinition
            {
                Name = "检测结果", Type = RuntimeControlTypes.Status, Title = "检测结果", BindingKey = "$System.ResultState",
                SecondaryBindingKey = "$System.ResultMessage", X = 1360, Y = 80, Width = 520, Height = 130, FontSize = 36
            });
            page.Controls.Add(new RuntimeControlDefinition
            {
                Name = "节拍", Type = RuntimeControlTypes.Value, Title = "运行节拍", BindingKey = "$System.CycleTime",
                Format = "{0}", X = 1360, Y = 230, Width = 250, Height = 100, FontSize = 24
            });
            page.Controls.Add(new RuntimeControlDefinition
            {
                Name = "良率", Type = RuntimeControlTypes.Value, Title = "良率", BindingKey = "$System.YieldRate",
                Format = "{0:0.00}%", X = 1630, Y = 230, Width = 250, Height = 100, FontSize = 24
            });
            page.Controls.Add(new RuntimeControlDefinition
            {
                Name = "生产统计", Type = RuntimeControlTypes.Statistics, Title = "生产统计", BindingKey = "$System.TotalCount",
                SecondaryBindingKey = "$System.OkCount", Options = "$System.NgCount;$System.ErrorCount;$System.YieldRate",
                X = 1360, Y = 350, Width = 520, Height = 240
            });
            page.Controls.Add(new RuntimeControlDefinition
            {
                Name = "运行日志", Type = RuntimeControlTypes.LogGrid, Title = "最近日志", BindingKey = "$Logs",
                X = 1360, Y = 610, Width = 520, Height = 330, MaxRows = 100
            });
            page.Normalize();
            return page;
        }
    }
}