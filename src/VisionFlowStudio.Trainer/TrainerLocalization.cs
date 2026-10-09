using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace VisionFlowStudio.Trainer
{
    public static partial class TrainerLocalization
    {
        public static bool IsEnglish { get; private set; }

        public static void Initialize(string[] args)
        {
            var language = string.Empty;
            for (var index = 1; index + 1 < (args == null ? 0 : args.Length); index++)
            {
                if (!string.Equals(args[index], "--language", StringComparison.OrdinalIgnoreCase)) continue;
                language = args[index + 1];
                break;
            }
            IsEnglish = string.Equals(language, "en-US", StringComparison.OrdinalIgnoreCase);
            var culture = CultureInfo.GetCultureInfo(IsEnglish ? "en-US" : "zh-CN");
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;
        }

        public static string T(string text)
        {
            if (!IsEnglish || string.IsNullOrEmpty(text)) return text;
            string translated;
            return Translations.TryGetValue(text, out translated) ? translated : text;
        }

        public static string TDynamic(string text)
        {
            if (!IsEnglish || string.IsNullOrEmpty(text)) return text;
            var exact = T(text);
            if (!string.Equals(exact, text, StringComparison.Ordinal)) return exact;
            var result = text;
            foreach (var pair in Translations.OrderByDescending(x => x.Key.Length))
            {
                var start = 0;
                while (true)
                {
                    var index = result.IndexOf(pair.Key, start, StringComparison.OrdinalIgnoreCase);
                    if (index < 0) break;
                    result = result.Substring(0, index) + pair.Value + result.Substring(index + pair.Key.Length);
                    start = index + pair.Value.Length;
                }
            }
            return result;
        }

        public static void Apply(Window window)
        {
            if (!IsEnglish || window == null) return;
            ApplyCore(window, new HashSet<DependencyObject>());
            window.FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
        }

        private static void ApplyCore(DependencyObject item, ISet<DependencyObject> visited)
        {
            if (item == null || !visited.Add(item)) return;
            var window = item as Window;
            if (window != null) window.Title = T(window.Title);
            var text = item as TextBlock;
            if (text != null && !string.IsNullOrEmpty(text.Text)) text.Text = T(text.Text);
            var content = item as ContentControl;
            if (content != null && content.Content is string) content.Content = T((string)content.Content);
            var headered = item as HeaderedContentControl;
            if (headered != null && headered.Header is string) headered.Header = T((string)headered.Header);
            var grid = item as DataGrid;
            if (grid != null)
                foreach (var column in grid.Columns) if (column.Header is string) column.Header = T((string)column.Header);
            var element = item as FrameworkElement;
            if (element != null)
            {
                if (element.ToolTip is string) element.ToolTip = T((string)element.ToolTip);
                if (element.ContextMenu != null) ApplyCore(element.ContextMenu, visited);
            }
            var items = item as ItemsControl;
            if (items != null)
                foreach (var child in items.Items.Cast<object>().OfType<DependencyObject>().ToArray()) ApplyCore(child, visited);
            foreach (var child in LogicalTreeHelper.GetChildren(item).Cast<object>().OfType<DependencyObject>().ToArray())
                ApplyCore(child, visited);
        }
    }
}
