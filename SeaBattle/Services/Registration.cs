using MySql.Data.MySqlClient;
using SeaBattle.Data;
using System.Data;
using System.Windows;

namespace SeaBattle.Services
{
    public class Registration
    {
        private readonly DataBase _db = new DataBase();

        public bool Register(string username, string password, string email)
        {
            try
            {
                if (IsUserExists("login", username))
                    throw new ArgumentException("Username already taken");

                if (IsUserExists("mail", email))
                    throw new ArgumentException("Email already registered");

                string hashedPassword = PasswordHasher.HashPassword(password);

                using (MySqlConnection connection = _db.GetConnection())
                {
                    connection.Open();

                    using (MySqlCommand command = new MySqlCommand(
                        "INSERT INTO `users` (`login`, `password_hash`, `mail`, `rating`) " +
                        "VALUES (@uL, @uP, @uM, 1000)", connection))
                    {
                        command.Parameters.AddWithValue("@uL", username);
                        command.Parameters.AddWithValue("@uP", hashedPassword);
                        command.Parameters.AddWithValue("@uM", email);

                        int affectedRows = command.ExecuteNonQuery();
                        return affectedRows == 1;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBoxWindow.Show(ex.Message, "Error", MessageBoxButton.OK, MessageIcon.Error);
                return false;
            }
        }

        private bool IsUserExists(string field, string value)
        {
            using (MySqlConnection connection = _db.GetConnection())
            {
                connection.Open();

                using (MySqlCommand command = new MySqlCommand($"SELECT 1 FROM users WHERE {field} = @value LIMIT 1", connection))
                {
                    command.Parameters.AddWithValue("@value", value);

                    using (MySqlDataReader reader = command.ExecuteReader(CommandBehavior.SingleRow))
                    {
                        return reader.HasRows;
                    }
                }
            }
        }
    }
}