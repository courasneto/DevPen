using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using DevPen.Models;

namespace DevPen.Converters;

public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool boolVal = value is bool b && b;
        bool invert = parameter?.ToString() == "Invert";
        if (invert) boolVal = !boolVal;
        return boolVal ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool isNull = value == null;
        bool invert = parameter?.ToString() == "Invert";
        if (invert) isNull = !isNull;
        return isNull ? Visibility.Collapsed : Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class RiskLevelToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is RiskLevel level)
        {
            return level switch
            {
                RiskLevel.Low => new SolidColorBrush(Color.FromRgb(0x3f, 0xb9, 0x50)),
                RiskLevel.Medium => new SolidColorBrush(Color.FromRgb(0xd2, 0x99, 0x22)),
                RiskLevel.High => new SolidColorBrush(Color.FromRgb(0xf8, 0x51, 0x49)),
                RiskLevel.Critical => new SolidColorBrush(Color.FromRgb(0xff, 0x7b, 0x72)),
                _ => new SolidColorBrush(Colors.Gray)
            };
        }
        return new SolidColorBrush(Colors.Gray);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class RiskLevelToBgConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is RiskLevel level)
        {
            return level switch
            {
                RiskLevel.Low => new SolidColorBrush(Color.FromArgb(30, 0x3f, 0xb9, 0x50)),
                RiskLevel.Medium => new SolidColorBrush(Color.FromArgb(30, 0xd2, 0x99, 0x22)),
                RiskLevel.High => new SolidColorBrush(Color.FromArgb(30, 0xf8, 0x51, 0x49)),
                RiskLevel.Critical => new SolidColorBrush(Color.FromArgb(40, 0xff, 0x7b, 0x72)),
                _ => new SolidColorBrush(Colors.Transparent)
            };
        }
        return new SolidColorBrush(Colors.Transparent);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class PercentageToWidthConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length >= 2 && values[0] is double pct && values[1] is double maxWidth)
        {
            return Math.Max(0, Math.Min(maxWidth, pct / 100.0 * maxWidth));
        }
        return 0.0;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b && !b;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b && !b;
}

public class BoolToTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b && parameter is string s)
        {
            var parts = s.Split('|');
            return b ? parts[0] : (parts.Length > 1 ? parts[1] : "");
        }
        return "";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
