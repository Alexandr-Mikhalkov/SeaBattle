using SeaBattle.Data;
using System.Windows;
using System.Windows.Input;

namespace SeaBattle
{
    public partial class ServerDetailsWindow : Window
    {
        public ServerDetailsWindow(ServerInfo server)
        {
            InitializeComponent();
            DataContext = server;
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = true;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            this.DragMove();
        }
    }
}
