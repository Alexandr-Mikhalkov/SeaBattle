using MySql.Data.MySqlClient;
using OtpNet;
using SeaBattle.Data;
using SeaBattle.Utils;
using System.Net.Mail;
using System.Net;
using System.Windows;
using System.Text;
using System.Security.Cryptography;

namespace SeaBattle.Services
{
    public class Auth
    {
        private readonly DataBase _db = new DataBase();
        public string Username { get; set; }
        public string Mail {  get; set; }

        public bool Login(string username, string password)
        {
            Username = username;
            string storedHash = null;

            using (var connection = _db.GetConnection())
            {
                connection.Open();
                using (var cmd = new MySqlCommand(
                    "SELECT password_hash FROM users WHERE login = @username",
                    connection))
                {
                    cmd.Parameters.AddWithValue("@username", username);
                    var result = cmd.ExecuteScalar();
                    if (result != null) storedHash = result.ToString();
                }
            }

            return !string.IsNullOrEmpty(storedHash) &&
                   PasswordHasher.VerifyPassword(password, storedHash);
        }

        public int GetUserRating(string login)
        {
            using (var connection = _db.GetConnection())
            {
                connection.Open();
                string query = "SELECT rating FROM users WHERE login = @login";
                using (var cmd = new MySqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@login", login);
                    var result = cmd.ExecuteScalar();
                    return result != null ? Convert.ToInt32(result) : 1000;
                }
            }
        }

        public void UpdateRating(string login, int newRating)
        {
            using (var connection = _db.GetConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        string query = "UPDATE users SET rating = GREATEST(@rating, 0) WHERE login = @login";
                        using (var cmd = new MySqlCommand(query, connection))
                        {
                            cmd.Transaction = transaction;
                            cmd.Parameters.AddWithValue("@rating", newRating);
                            cmd.Parameters.AddWithValue("@login", login);
                            cmd.ExecuteNonQuery();
                        }
                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
        }

        public string GeneratePasswordResetToken(string email)
        {
            using (var connection = _db.GetConnection())
            {
                connection.Open();

                object userIdObj;
                using (var cmd = new MySqlCommand("SELECT id FROM users WHERE mail = @mail", connection))
                {
                    cmd.Parameters.AddWithValue("@mail", email);
                    userIdObj = cmd.ExecuteScalar();
                }

                if (userIdObj == null)
                    throw new Exception("Email not found");

                int userId = Convert.ToInt32(userIdObj);
                string token = Guid.NewGuid().ToString();
                DateTime expiration = DateTime.Now.AddHours(1);

                using (var cmd = new MySqlCommand("INSERT INTO password_reset_tokens (user_id, token, expiration) " + "VALUES (@userId, @token, @expiration)", connection))
                {
                    cmd.Parameters.AddWithValue("@userId", userId);
                    cmd.Parameters.AddWithValue("@token", token);
                    cmd.Parameters.AddWithValue("@expiration", expiration);
                    cmd.ExecuteNonQuery();
                }

                return token;
            }
        }

        public bool ResetPassword(string token, string newPassword)
        {
            using (var connection = _db.GetConnection())
            {
                connection.Open();

                var cmd = new MySqlCommand("SELECT user_id FROM password_reset_tokens " + "WHERE token = @token AND expiration > NOW()", connection);

                cmd.Parameters.AddWithValue("@token", token);
                var userId = cmd.ExecuteScalar();

                if (userId == null) return false;

                string hashedPassword = PasswordHasher.HashPassword(newPassword);
                cmd = new MySqlCommand("UPDATE users SET password_hash = @pass WHERE id = @userId", connection);
                cmd.Parameters.AddWithValue("@pass", hashedPassword);
                cmd.Parameters.AddWithValue("@userId", userId);
                cmd.ExecuteNonQuery();

                cmd = new MySqlCommand("DELETE FROM password_reset_tokens WHERE token = @token", connection);
                cmd.Parameters.AddWithValue("@token", token);
                cmd.ExecuteNonQuery();

                return true;
            }
        }

        public string GetUserEmail(string login)
        {
            using (var connection = _db.GetConnection())
            {
                connection.Open();
                string query = "SELECT mail FROM users WHERE login = @login";
                using (var cmd = new MySqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@login", login);
                    return cmd.ExecuteScalar()?.ToString();
                }
            }
        }

        public bool UpdatePassword(string login, string oldPassword, string newPassword)
        {
            if (!Login(login, oldPassword))
                return false;

            string newHashedPassword = PasswordHasher.HashPassword(newPassword);

            using (var connection = _db.GetConnection())
            {
                connection.Open();
                string query = "UPDATE users SET password_hash = @pass WHERE login = @login";
                using (var cmd = new MySqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@pass", newHashedPassword);
                    cmd.Parameters.AddWithValue("@login", login);
                    cmd.ExecuteNonQuery();
                }
            }
            return true;
        }

        public void Enable2FA(string login, string secretKey)
        {
            using (var connection = _db.GetConnection())
            {
                connection.Open();
                string query = "UPDATE users SET twofa_secret = @secret WHERE login = @login";
                using (var cmd = new MySqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@secret", secretKey);
                    cmd.Parameters.AddWithValue("@login", login);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public bool Verify2FASetupCode(string secretKey, string code)
        {
            return TwoFactorAuthenticator.VerifyCode(secretKey, code);
        }

        public bool Is2FAEnabled(string login)
        {
            using (var connection = _db.GetConnection())
            {
                connection.Open();
                string query = "SELECT twofa_secret FROM users WHERE login = @login";
                using (var cmd = new MySqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@login", login);
                    var result = cmd.ExecuteScalar();

                    return result != null
                           && result != DBNull.Value
                           && !string.IsNullOrWhiteSpace(result.ToString());
                }
            }
        }

        public async Task Send2FASetupEmail(string email, string tempusername, string secretKey, string exampleCode)
        {
            Mail = email;
            var recoveryCodes = GenerateRecoveryCodes(tempusername);

            try
            {
                using (var smtpClient = new SmtpClient(Config.SmtpHost, Config.SmtpPort))
                {
                    smtpClient.Credentials = new NetworkCredential(Config.SmtpUsername, Config.SmtpPassword);
                    smtpClient.EnableSsl = true;

                    var mailMessage = new MailMessage
                    {
                        From = new MailAddress(Config.SmtpUsername, "Sea Battle 2FA Setup"),
                        Subject = "Two-Factor Authentication Setup",
                        Body = $@"
                                <h2>Setting up two-factor authentication</h2>
                                <p>Sample code to enter: <strong>{exampleCode}</strong></p>
                                <p>Recovery codes (save these!):</p>
                                <ul>{string.Join("", recoveryCodes.Select(c => $"<li><strong>{c}</strong></li>"))}</ul>
                                <p>Use the Google Authenticator app to scan the QR code:</p>
                                <img src='{GenerateQrCodeUrl(secretKey)}'/>",
                        IsBodyHtml = true
                    };
                    mailMessage.To.Add(email);

                    await smtpClient.SendMailAsync(mailMessage);
                }
            }
            catch
            {
                MessageBoxWindow.Show("Error sending letter", "Error", MessageBoxButton.OK, MessageIcon.Error);
            }
        }

        private string GenerateQrCodeUrl(string secretKey)
        {
            var issuer = "SeaBattle";
            var encodedIssuer = Uri.EscapeDataString(issuer);
            var encodedSecret = Uri.EscapeDataString(secretKey);
            return $"https://api.qrserver.com/v1/create-qr-code/?data=otpauth://totp/{encodedIssuer}:{Mail}?secret={encodedSecret}&issuer={encodedIssuer}&size=200x200";
        }

        public string Get2FASecret(string login)
        {
            using (var connection = _db.GetConnection())
            {
                connection.Open();
                string query = "SELECT twofa_secret FROM users WHERE login = @login";
                using (var cmd = new MySqlCommand(query, connection))
                {
                    cmd.Parameters.AddWithValue("@login", login);
                    return cmd.ExecuteScalar()?.ToString();
                }
            }
        }

        public List<string> GenerateRecoveryCodes(string login)
        {
            List<string> originalCodes = new List<string>();

            try
            {
                using (var connection = _db.GetConnection())
                {
                    connection.Open();
                    int userId = GetUserId(login, connection);
                    if (userId == 0) throw new Exception("Invalid user.");

                    using (var cmd = new MySqlCommand(
                        "DELETE FROM recovery_codes WHERE user_id = @userId",
                        connection))
                    {
                        cmd.Parameters.AddWithValue("@userId", userId);
                        cmd.ExecuteNonQuery();
                    }

                    originalCodes = Enumerable.Range(0, 5)
                        .Select(_ => Guid.NewGuid().ToString().Replace("-", "").Substring(0, 8).ToUpper())
                        .ToList();

                    foreach (var code in originalCodes)
                    {
                        using (var cmd = new MySqlCommand(
                            "INSERT INTO recovery_codes (user_id, code) VALUES (@userId, @code)",
                            connection))
                        {
                            cmd.Parameters.AddWithValue("@userId", userId);
                            cmd.Parameters.AddWithValue("@code", HashRecoveryCode(code));
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
                return originalCodes;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка: {ex.Message}");
                throw;
            }
        }

        private int GetUserId(string login, MySqlConnection connection)
        {
            using (var cmd = new MySqlCommand("SELECT id FROM users WHERE login = @login", connection))
            {
                cmd.Parameters.AddWithValue("@login", login);
                var result = cmd.ExecuteScalar();
                return result != null ? Convert.ToInt32(result) : 0;
            }
        }

        public bool ValidateRecoveryCode(string login, string code)
        {
            code = code.Trim().ToUpper();
            string hashedCode = HashRecoveryCode(code);

            using (var connection = _db.GetConnection())
            {
                connection.Open();
                using (var cmd = new MySqlCommand(
                    "SELECT id FROM recovery_codes WHERE " +
                    "user_id = (SELECT id FROM users WHERE login = @login) AND " +
                    "used = 0 AND " +
                    "code = @code",
                    connection))
                {
                    cmd.Parameters.AddWithValue("@login", login);
                    cmd.Parameters.AddWithValue("@code", hashedCode);
                    return cmd.ExecuteScalar() != null;
                }
            }
        }

        public void Disable2FA(string login)
        {
            using (var connection = _db.GetConnection())
            {
                connection.Open();
                using (var cmd = new MySqlCommand(
                    "UPDATE users SET twofa_secret = NULL WHERE login = @login;" +
                    "DELETE FROM recovery_codes WHERE user_id = (SELECT id FROM users WHERE login = @login)",
                    connection))
                {
                    cmd.Parameters.AddWithValue("@login", login);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        public static string HashRecoveryCode(string code)
        {
            code = code.Trim().ToUpper();
            using (var sha256 = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(code);
                byte[] hashBytes = sha256.ComputeHash(bytes);
                return Convert.ToBase64String(hashBytes);
            }
        }
    }
}