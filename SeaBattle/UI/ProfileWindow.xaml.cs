using OtpNet;
using SeaBattle.Services;
using SeaBattle.Utils;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace SeaBattle
{
    public partial class ProfileWindow : Window
    {
        private readonly MainMenuWindow _mainWindow;
        private string _current2FASecret;
        private readonly Auth _authService = new Auth();

        public string Username { get; private set; }
        public string Email { get; private set; }
        public int Rating { get; private set; }

        public bool Is2FAEnabled
        {
            get => _authService.Is2FAEnabled(Username);
            set { }
        }

        public ProfileWindow(string username, string email, int rating, MainMenuWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            Username = username;
            Email = email;
            Rating = rating;
            DataContext = this;

            Load2FAStatus();
        }

        private void Load2FAStatus()
        {
            Enable2FACheckBox.Checked -= Enable2FACheckBox_Checked;
            Enable2FACheckBox.Unchecked -= Enable2FACheckBox_Unchecked;

            Enable2FACheckBox.IsChecked = _authService.Is2FAEnabled(Username);

            Enable2FACheckBox.Checked += Enable2FACheckBox_Checked;
            Enable2FACheckBox.Unchecked += Enable2FACheckBox_Unchecked;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var oldPassword = OldPasswordBox.Password;
            var newPassword = NewPasswordBox.Password;
            var confirmPassword = ConfirmPasswordBox.Password;

            if (string.IsNullOrEmpty(oldPassword))
            {
                MessageBoxWindow.Show("Please enter old password!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                return;
            }

            if (newPassword.Length < 6)
            {
                MessageBoxWindow.Show("Password must be at least 6 characters!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                return;
            }

            if (newPassword != confirmPassword)
            {
                MessageBoxWindow.Show("New passwords do not match!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                return;
            }

            try
            {
                var authService = new Auth();
                if (authService.UpdatePassword(Username, oldPassword, newPassword))
                {
                    MessageBoxWindow.Show("Password updated successfully!", "Success", MessageBoxButton.OK, MessageIcon.Info, this);
                    Close();
                }
                else
                {
                    MessageBoxWindow.Show("Invalid old password!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void TogglePasswordButton_Checked(object sender, RoutedEventArgs e)
        {
            var toggleButton = (ToggleButton)sender;
            var parent = toggleButton.Parent as Grid;

            if (parent == null) return;

            var passwordBox = parent.Children.OfType<PasswordBox>().First();
            var textBox = parent.Children.OfType<TextBox>().First();

            textBox.Visibility = Visibility.Visible;
            passwordBox.Visibility = Visibility.Collapsed;
            textBox.Text = passwordBox.Password;
        }

        private void TogglePasswordButton_Unchecked(object sender, RoutedEventArgs e)
        {
            var toggleButton = (ToggleButton)sender;
            var parent = toggleButton.Parent as Grid;

            if (parent == null) return;

            var passwordBox = parent.Children.OfType<PasswordBox>().First();
            var textBox = parent.Children.OfType<TextBox>().First();

            textBox.Visibility = Visibility.Collapsed;
            passwordBox.Visibility = Visibility.Visible;
            passwordBox.Password = textBox.Text;
        }

        private void PasswordTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            var textBox = (TextBox)sender;
            var parent = textBox.Parent as Grid;
            var passwordBox = parent?.Children.OfType<PasswordBox>().First();

            if (passwordBox != null)
            {
                passwordBox.Password = textBox.Text;
            }
        }

        private void NewPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            UpdatePasswordStrengthIndicator();
        }

        private void UpdatePasswordStrengthIndicator()
        {
            Dispatcher.BeginInvoke(() =>
            {
                int strength = CalculatePasswordStrength(NewPasswordBox.Password);
                PasswordStrengthBar.Value = strength;
                PasswordStrengthText.Text = GetStrengthDescription(strength);
            });
        }

        private int CalculatePasswordStrength(string password)
        {
            if (string.IsNullOrEmpty(password)) return 0;

            int score = 0;
            if (password.Length >= 8) score += 25;
            if (password.Any(char.IsUpper)) score += 15;
            if (password.Any(char.IsLower)) score += 15;
            if (password.Any(char.IsDigit)) score += 20;
            if (password.Any(c => !char.IsLetterOrDigit(c))) score += 25;

            return Math.Min(score, 100);
        }

        private string GetStrengthDescription(int strength)
        {
            return strength switch
            {
                < 40 => "Weak",
                < 70 => "Medium",
                < 90 => "Strong",
                _ => "Very Strong"
            };
        }

        private async void Enable2FACheckBox_Checked(object sender, RoutedEventArgs e)
        {
            _current2FASecret = TwoFactorAuthenticator.GenerateSecretKey();

            var totp = new Totp(Base32Encoding.ToBytes(_current2FASecret));
            var exampleCode = totp.ComputeTotp(DateTime.UtcNow);

            await _authService.Send2FASetupEmail(Email, Username, _current2FASecret, exampleCode);

            TwoFAPanel.Visibility = Visibility.Visible;
            Enable2FACheckBox.IsEnabled = false;
        }

        private void Enable2FACheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            TwoFAPanel.Visibility = Visibility.Collapsed;
            Disable2FAPanel.Visibility = Visibility.Visible;
        }

        private void Verify2FACode_Click(object sender, RoutedEventArgs e)
        {
            string userCode = TwoFACodeTextBox.Text;

            if (TwoFactorAuthenticator.VerifyCode(_current2FASecret, userCode))
            {
                _authService.Enable2FA(Username, _current2FASecret);
                MessageBoxWindow.Show("2FA successfully enabled!", "Success", MessageBoxButton.OK, MessageIcon.Info);
                TwoFAPanel.Visibility = Visibility.Collapsed;
                Is2FAEnabled = true;
            }
            else
            {
                MessageBoxWindow.Show("Invalid code!", "Error", MessageBoxButton.OK, MessageIcon.Error);
            }
            Enable2FACheckBox.IsEnabled = true;
        }

        private void CheckBox_Loaded(object sender, RoutedEventArgs e)
        {
            if (_authService.Is2FAEnabled(Username))
            {
                Enable2FACheckBox.IsChecked = true;
                TwoFAPanel.Visibility = Visibility.Collapsed;
            }
        }

        private void Disable2FA_Click(object sender, RoutedEventArgs e)
        {
            string code = Disable2FACodeTextBox.Text;

            bool isValid = TwoFactorAuthenticator.VerifyCode(_authService.Get2FASecret(Username), code)
                        || _authService.ValidateRecoveryCode(Username, code);

            if (isValid)
            {
                _authService.Disable2FA(Username);
                MessageBoxWindow.Show("2FA successfully disabled!", "Success", MessageBoxButton.OK, MessageIcon.Info);
                Disable2FAPanel.Visibility = Visibility.Collapsed;
                Disable2FACodeTextBox.Text = string.Empty;
            }
            else
            {
                MessageBoxWindow.Show("Invalid code!", "Error", MessageBoxButton.OK, MessageIcon.Error);
                Enable2FACheckBox.IsChecked = true;
                Disable2FACodeTextBox.Text = string.Empty;
            }

            Is2FAEnabled = true;
        }
    }
}
