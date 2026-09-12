using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VisionFlowStudio.Licensing;

namespace VisionFlowStudio.App
{
    public sealed class AboutWindow : Window
    {
        private static readonly ImageSource AppIconSource = LoadApplicationIcon();

        public AboutWindow()
        {
            Title = LocalizationService.IsEnglish ? "About VisionFlow Studio" : "关于 VisionFlow Studio";
            Width = 600;
            Height = 430;
            MinWidth = Width;
            MinHeight = Height;
            MaxWidth = Width;
            MaxHeight = Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Brushes.White;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            if (AppIconSource != null) Icon = AppIconSource;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(72) });

            var content = new Grid { Margin = new Thickness(34, 30, 34, 24) };
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(112) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(content, 0);
            root.Children.Add(content);

            if (AppIconSource != null)
            {
                content.Children.Add(new Image
                {
                    Source = AppIconSource,
                    Width = 86,
                    Height = 86,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(2, 4, 0, 0)
                });
            }

            var information = new StackPanel { Margin = new Thickness(0, 0, 0, 0) };
            Grid.SetColumn(information, 1);
            content.Children.Add(information);
            information.Children.Add(new TextBlock
            {
                Text = "VisionFlow Studio",
                FontSize = 23,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42))
            });
            information.Children.Add(new TextBlock
            {
                Text = LocalizationService.IsEnglish ? "Industrial vision workflow and device communication platform" : "工业视觉流程与设备通讯平台",
                FontSize = 13,
                Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
                Margin = new Thickness(0, 4, 0, 16)
            });

            var version = typeof(AboutWindow).Assembly.GetName().Version ?? new Version(1, 0, 0, 0);
            var details = LocalizationService.IsEnglish
                ? string.Format("Software version: {0}\nRuntime: .NET Framework 4.8 · {1}\nVision platforms: VisionMaster 4.4 / VisionPro 7.3 / HALCON 18.11\nIndustrial cameras: Basler / Hikrobot / Dahua", version, Environment.Is64BitProcess ? "x64" : "x86")
                : string.Format("软件版本：{0}\n运行平台：.NET Framework 4.8 · {1}\n视觉平台：VisionMaster 4.4 / VisionPro 7.3 / HALCON 18.11\n工业相机：Basler / Hikrobot / Dahua", version, Environment.Is64BitProcess ? "x64" : "x86");
            information.Children.Add(new TextBlock
            {
                Text = details,
                FontSize = 14,
                LineHeight = 25,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 41, 59))
            });
            information.Children.Add(new TextBlock
            {
                Text = (LocalizationService.IsEnglish ? "Machine code:" : "本机机器码：") + "\n" + MachineFingerprint.GetMachineCode(),
                FontSize = 13,
                LineHeight = 21,
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(51, 65, 85)),
                Margin = new Thickness(0, 16, 0, 0)
            });
            information.Children.Add(new TextBlock
            {
                Text = "© 2026 VisionFlow Studio",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                Margin = new Thickness(0, 14, 0, 0)
            });

            var footer = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(243, 244, 246)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(0, 13, 24, 13)
            };
            Grid.SetRow(footer, 1);
            root.Children.Add(footer);
            var ok = new Button
            {
                Content = LocalizationService.T("确定"),
                Width = 118,
                Height = 38,
                HorizontalAlignment = HorizontalAlignment.Right,
                IsDefault = true,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(14, 165, 233)),
                BorderThickness = new Thickness(1.5),
                FontSize = 14
            };
            ok.Click += delegate { DialogResult = true; };
            footer.Child = ok;
            Content = root;
            Loaded += delegate { ok.Focus(); };
        }

        private static ImageSource LoadApplicationIcon()
        {
            try
            {
                using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(typeof(AboutWindow).Assembly.Location))
                {
                    if (icon == null) return null;
                    var source = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    source.Freeze();
                    return source;
                }
            }
            catch { return null; }
        }
    }
}
