using SeaBattle.Services;
using System.Windows;
using System.Net.Mail;
using System.Net;
using System.Windows.Input;
using System.Windows.Media;
using SeaBattle.Data;

namespace SeaBattle
{
    public partial class RecoveryWindow : Window
    {
        private readonly Auth _authService = new Auth();
        private string _userEmail;

        public RecoveryWindow()
        {
            InitializeComponent();
            ResetPasswordButton.IsEnabled = false;
        }

        private async void SendToken_Click(object sender, RoutedEventArgs e)
        {
            _userEmail = EmailTextBox.Text.Trim();

            if (!IsValidEmail(_userEmail))
            {
                MessageBoxWindow.Show("Invalid email format!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                return;
            }

            try
            {
                string token = _authService.GeneratePasswordResetToken(_userEmail);
                await SendTokenEmail(_userEmail, token);

                TokenTextBox.IsEnabled = true;
                TokenTextBox.Background = new SolidColorBrush(Color.FromRgb(51, 51, 51));
                TokenTextBox.Foreground = Brushes.White;
                TokenTextBox.Text = "";

                ResetPasswordButton.Background = new SolidColorBrush(Color.FromRgb(0, 149, 255));
                ResetPasswordButton.Foreground = Brushes.White;
                ResetPasswordButton.IsEnabled = true;
                ResetPasswordButton.Cursor = Cursors.Hand;

                MessageBoxWindow.Show("Token sent to your email!", "Success", MessageBoxButton.OK, MessageIcon.Info, this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void ResetPassword_Click(object sender, RoutedEventArgs e)
        {
            string token = TokenTextBox.Text.Trim();
            if (string.IsNullOrEmpty(token))
            {
                MessageBoxWindow.Show("Enter the token!", "Error", MessageBoxButton.OK, MessageIcon.Error);
                return;
            }

            try
            {
                string newPassword = GenerateRandomPassword();
                string hashedPassword = PasswordHasher.HashPassword(newPassword);
                bool success = _authService.ResetPassword(token, newPassword);

                if (success)
                {
                    await SendNewPasswordEmail(_userEmail, newPassword);
                    MessageBoxWindow.Show("New password sent to your email!", "Success", MessageBoxButton.OK, MessageIcon.Info, this);
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string GenerateRandomPassword()
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            return new string(Enumerable.Repeat(chars, 8).Select(s => s[new Random().Next(s.Length)]).ToArray());
        }

        private async Task SendTokenEmail(string email, string token)
        {
            using (var smtpClient = new SmtpClient(Config.SmtpHost, Config.SmtpPort))
            {
                smtpClient.Credentials = new NetworkCredential(Config.SmtpUsername, Config.SmtpPassword);
                smtpClient.EnableSsl = true;

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(Config.SmtpUsername, "Sea Battle"),
                    Subject = "Password Reset Token",
                    Body = $"Your reset token: <strong>{token}</strong>",
                    IsBodyHtml = true
                };
                mailMessage.To.Add(email);

                await smtpClient.SendMailAsync(mailMessage);
            }
        }

        private async Task SendNewPasswordEmail(string email, string newPassword)
        {
            using (var smtpClient = new SmtpClient(Config.SmtpHost, Config.SmtpPort))
            {
                smtpClient.Credentials = new NetworkCredential(Config.SmtpUsername, Config.SmtpPassword);
                smtpClient.EnableSsl = true;

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(Config.SmtpUsername, "Sea Battle"),
                    Subject = "Your New Password",
                    Body = $"New password: <strong>{newPassword}</strong>",
                    IsBodyHtml = true
                };
                mailMessage.To.Add(email);

                await smtpClient.SendMailAsync(mailMessage);
            }
        }

        private bool IsValidEmail(string email)
        {
            try
            {
                var addr = new MailAddress(email);
                return addr.Address == email;
            }
            catch
            {
                return false;
            }
        }

        private void CloseWindow(object sender, RoutedEventArgs e) => Close();
    }
}