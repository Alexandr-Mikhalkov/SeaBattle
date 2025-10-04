using System.Windows.Data;
using System.Globalization;

namespace SeaBattle
{
    public enum MessageIcon { Info, Warning, Error }

    public class IconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var icon = (MessageIcon)value;
            return icon switch
            {
                MessageIcon.Warning => "/Resources/Icons/warning.png",
                MessageIcon.Error => "/Resources/Icons/error.png",
                _ => "/Resources/Icons/info.png"
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}