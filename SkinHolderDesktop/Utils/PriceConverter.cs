using System.Globalization;
using System.Windows.Data;

namespace SkinHolderDesktop.Utils;

public class PriceConverter : IValueConverter
{
    public string MissingText { get; set; } = string.Empty;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is decimal price ? $"{price:F2} €" : MissingText;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
