using System.Windows;
using System.Windows.Input;

namespace SeaBattle
{
    public partial class MessageBoxWindow : Window
    {
        public MessageBoxResult Result { get; private set; }
        public MessageIcon IconType { get; set; }
     
        public MessageBoxWindow(string title, string message, MessageBoxButton buttons, MessageIcon icon)
        {
            InitializeComponent();
            IconType = icon;
            DataContext = new
            {
                Title = title,
                Message = message,
                ShowOkButton = buttons == MessageBoxButton.OK || buttons == MessageBoxButton.OKCancel,
                ShowCancelButton = buttons == MessageBoxButton.OKCancel || buttons == MessageBoxButton.YesNoCancel,
                Icon = icon
            };
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            Result = MessageBoxResult.OK;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            Result = MessageBoxResult.Cancel;
            Close();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            DragMove();
        }

        public static MessageBoxResult Show(string message, string title = "", MessageBoxButton buttons = MessageBoxButton.OK, MessageIcon icon = MessageIcon.Info, Window owner = null)
        {
            var dialog = new MessageBoxWindow(title, message, buttons, icon);

            dialog.Owner = owner ?? Application.Current.Windows
                .OfType<Window>()
                .FirstOrDefault(w => w.IsActive) ?? Application.Current.MainWindow;

            dialog.ShowDialog();
            return dialog.Result;
        }
    }
}
