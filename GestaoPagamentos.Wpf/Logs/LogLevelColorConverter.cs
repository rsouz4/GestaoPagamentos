using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Extensions.Logging;

namespace GestaoPagamentos.Wpf.Logs;

public sealed class LogLevelColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        LogLevel.Trace or LogLevel.Debug => Brushes.Gray,
        LogLevel.Information => Brushes.SteelBlue,
        LogLevel.Warning => Brushes.DarkOrange,
        LogLevel.Error => Brushes.Firebrick,
        LogLevel.Critical => Brushes.DarkRed,
        _ => Brushes.Black
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
