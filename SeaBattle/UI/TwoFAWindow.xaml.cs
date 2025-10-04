using SeaBattle.Services;
using SeaBattle.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace SeaBattle
{
    public partial class TwoFAWindow : Window
    {
        private readonly string _username;
        private readonly Auth _authService = new Auth();

        public TwoFAWindow(string username)
        {
            InitializeComponent();
            _username = username;
        }

        private void Verify_Click(object sender, RoutedEventArgs e)
        {
            string code = CodeTextBox.Text;
            string secret = _authService.Get2FASecret(_username);

            if (TwoFactorAuthenticator.VerifyCode(secret, code))
            {
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBoxWindow.Show("Invalid code!", "Error", MessageBoxButton.OK, MessageIcon.Error);
            }
        }
    }
}
