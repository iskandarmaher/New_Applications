using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace MYTLNTConnectivityTester.Converters
{
    public class StatusToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string status)
            {
                return status.ToLower() switch
                {
                    "open" => new SolidColorBrush(Color.FromRgb(46, 204, 113)),      // Green
                    "closed" => new SolidColorBrush(Color.FromRgb(231, 76, 60)),      // Red
                    "timed out" => new SolidColorBrush(Color.FromRgb(243, 156, 18)),  // Orange
                    "pending" => new SolidColorBrush(Color.FromRgb(149, 165, 166)),   // Gray
                    "error" => new SolidColorBrush(Color.FromRgb(192, 57, 43)),       // Dark Red
                    _ => new SolidColorBrush(Color.FromRgb(189, 195, 199))            // Default gray
                };
            }
            return new SolidColorBrush(Colors.White);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class StatusToBackgroundConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string status)
            {
                return status.ToLower() switch
                {
                    "open" => new SolidColorBrush(Color.FromArgb(30, 46, 204, 113)),
                    "closed" => new SolidColorBrush(Color.FromArgb(30, 231, 76, 60)),
                    "timed out" => new SolidColorBrush(Color.FromArgb(30, 243, 156, 18)),
                    _ => new SolidColorBrush(Colors.Transparent)
                };
            }
            return new SolidColorBrush(Colors.Transparent);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class StatusToIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string status)
            {
                return status.ToLower() switch
                {
                    "open" => "✔",
                    "closed" => "✘",
                    "timed out" => "⏱",
                    "pending" => "⏳",
                    "error" => "⚠",
                    _ => "?"
                };
            }
            return "?";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
