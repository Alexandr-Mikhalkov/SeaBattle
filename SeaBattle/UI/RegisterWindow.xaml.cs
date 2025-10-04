using SeaBattle.Services;
using System.Net.Mail;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using SeaBattle.Data;

namespace SeaBattle
{
    public partial class RegisterWindow : Window
    {
        private readonly Registration _registrationService = new Registration();

        public RegisterWindow()
        {
            InitializeComponent();
        }

        private async void RegisterButton_Click(object sender, RoutedEventArgs e)
        {
            string username = RegLoginTextBox.Text.Trim();
            string email = EmailTextBox.Text.Trim();
            string password = RegPasswordBox.Password;

            if (string.IsNullOrWhiteSpace(username) || username.Length < 3)
            {
                MessageBoxWindow.Show("Username must be at least 3 characters!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                return;
            }

            if (!IsValidEmail(email))
            {
                MessageBoxWindow.Show("Invalid email format!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                return;
            }

            if (password.Length < 6)
            {
                MessageBoxWindow.Show("Password must be at least 6 characters!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                return;
            }

            
            bool isSuccess = _registrationService.Register(username, password, email);

            if (isSuccess)
            {
                try
                {
                    await SendWelcomeEmail(email, username);
                    MessageBoxWindow.Show("Registration successful! Check your email!", "Success", MessageBoxButton.OK, MessageIcon.Info, this);
                }
                catch
                {
                    MessageBoxWindow.Show("Registration complete, but email sending failed!", "Warning", MessageBoxButton.OK, MessageIcon.Warning, this);
                }
                OpenLoginWindow(sender, e);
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

        private async Task SendWelcomeEmail(string toEmail, string username)
        {
            using (var smtpClient = new SmtpClient(Config.SmtpHost, Config.SmtpPort))
            {
                smtpClient.Credentials = new NetworkCredential(Config.SmtpUsername, Config.SmtpPassword);
                smtpClient.EnableSsl = true;

                var mailMessage = new MailMessage
                {
                    From = new MailAddress(Config.SmtpUsername, "Sea Battle Game"),
                    Subject = "Welcome to Sea Battle!",
                    Body = $@"<h1>Welcome, {username}!</h1>
                            <p>Your account has been successfully created.</p>
                            <p>Have a good game!</p>",
                    IsBodyHtml = true
                };
                mailMessage.To.Add(toEmail);

                await smtpClient.SendMailAsync(mailMessage);
            }
        }

        private void OpenLoginWindow(object sender, RoutedEventArgs e)
        {
            new AuthWindow().Show();
            Close();
        }

        private void TogglePasswordButton_Checked(object sender, RoutedEventArgs e)
        {
            RegPasswordTextBox.Text = RegPasswordBox.Password;
            RegPasswordTextBox.Visibility = Visibility.Visible;
            RegPasswordBox.Visibility = Visibility.Collapsed;
        }

        private void TogglePasswordButton_Unchecked(object sender, RoutedEventArgs e)
        {
            RegPasswordBox.Password = RegPasswordTextBox.Text;
            RegPasswordBox.Visibility = Visibility.Visible;
            RegPasswordTextBox.Visibility = Visibility.Collapsed;
        }

        private void PasswordTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            RegPasswordBox.Password = RegPasswordTextBox.Text;
        }
    }
}