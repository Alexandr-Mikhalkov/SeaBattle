using SeaBattle.Services;
using System.Windows;
using System.Windows.Controls;

namespace SeaBattle
{
    public partial class AuthWindow : Window
    {
        private readonly Auth _authService = new Auth();

        public AuthWindow()
        {
            InitializeComponent();
        }

        private void OpenRegisterWindow(object sender, RoutedEventArgs e)
        {
            RegisterWindow registerWindow = new RegisterWindow();
            registerWindow.Show();
            this.Close();
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            string username = LoginTextBox.Text;
            string password = PasswordBox.Password;

            if (string.IsNullOrWhiteSpace(username))
            {
                MessageBoxWindow.Show("Enter your username!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                return;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                MessageBoxWindow.Show("Enter your password!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                return;
            }

            bool isSuccess = _authService.Login(username, password);

            if (isSuccess)
            {
                if (_authService.Is2FAEnabled(username))
                {
                    var twoFAWindow = new TwoFAWindow(username);
                    if (twoFAWindow.ShowDialog() == true)
                    {
                        ProceedToMainMenu(username);
                    }
                }
                else
                {
                    ProceedToMainMenu(username);
                }
            }
            else
            {
                MessageBoxWindow.Show("Incorrect username or password!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
            }
        }

        private void ProceedToMainMenu(string username)
        {
            int rating = _authService.GetUserRating(username);
            MainMenuWindow mainMenu = new MainMenuWindow(username, rating);
            mainMenu.Show();
            Close();
        }

        private void OpenRecoveryWindow(object sender, RoutedEventArgs e)
        {
            new RecoveryWindow { Owner = this }.ShowDialog();
        }

        private void TogglePasswordButton_Checked(object sender, RoutedEventArgs e)
        {
            PasswordTextBox.Text = PasswordBox.Password;
            PasswordTextBox.Visibility = Visibility.Visible;
            PasswordBox.Visibility = Visibility.Collapsed;
        }

        private void TogglePasswordButton_Unchecked(object sender, RoutedEventArgs e)
        {
            PasswordBox.Password = PasswordTextBox.Text;
            PasswordBox.Visibility = Visibility.Visible;
            PasswordTextBox.Visibility = Visibility.Collapsed;
        }

        private void PasswordTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            PasswordBox.Password = PasswordTextBox.Text;
        }
    }
}
