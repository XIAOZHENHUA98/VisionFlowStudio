using System;
using System.Globalization;
using System.Windows.Data;

namespace VisionFlowStudio.App
{
    internal sealed class LocalizedTextConverter : IValueConverter
    {
        public static readonly LocalizedTextConverter Instance = new LocalizedTextConverter();

        private LocalizedTextConverter()
        {
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return LocalizationService.TDynamic(System.Convert.ToString(value, culture));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }
}
