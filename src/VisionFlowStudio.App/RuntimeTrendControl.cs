using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace VisionFlowStudio.App
{
    public sealed class RuntimeTrendControl : UserControl
    {
        private readonly Canvas _canvas;
        private readonly Polyline _line;
        private readonly List<double> _values = new List<double>();

        public RuntimeTrendControl()
        {
            _canvas = new Canvas { Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)), ClipToBounds = true };
            _line = new Polyline { Stroke = new SolidColorBrush(Color.FromRgb(56, 189, 248)), StrokeThickness = 2 };
            _canvas.Children.Add(_line);
            Content = _canvas;
            SizeChanged += delegate { Redraw(); };
        }

        public int MaxPoints { get; set; } = 120;
        public double Minimum { get; set; }
        public double Maximum { get; set; } = 100;

        public void Append(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return;
            _values.Add(value);
            while (_values.Count > Math.Max(2, MaxPoints)) _values.RemoveAt(0);
            Redraw();
        }

        public void Clear()
        {
            _values.Clear();
            Redraw();
        }

        private void Redraw()
        {
            var width = Math.Max(1, ActualWidth);
            var height = Math.Max(1, ActualHeight);
            var min = Minimum;
            var max = Maximum;
            if (max <= min && _values.Count > 0)
            {
                min = _values.Min();
                max = _values.Max();
            }
            if (max <= min) max = min + 1;
            var points = new PointCollection();
            for (var i = 0; i < _values.Count; i++)
            {
                var x = _values.Count <= 1 ? 0 : i * width / (_values.Count - 1);
                var normalized = Math.Max(0, Math.Min(1, (_values[i] - min) / (max - min)));
                points.Add(new Point(x, height - normalized * height));
            }
            _line.Points = points;
        }
    }
}