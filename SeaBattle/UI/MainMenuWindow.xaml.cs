using System.Collections.ObjectModel;
using System.Net;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using SeaBattle.Services;
using System.ComponentModel;
using SeaBattle.Data;
using System.Net.Sockets;

namespace SeaBattle
{
    public partial class MainMenuWindow : Window, INotifyPropertyChanged
    {
        private Client _client;
        private Server _server;
        private int _rating;
        private ObservableCollection<Server> _runningServers = new ObservableCollection<Server>();
        private ObservableCollection<ServerInfo> _servers = new ObservableCollection<ServerInfo>();
        public event PropertyChangedEventHandler? PropertyChanged;
        private bool _isExiting = false;

        public string Login { get; set; }        
        public int Rating
        {
            get => _rating;
            set
            {
                _rating = value;
                OnPropertyChanged(nameof(Rating));
                OnPropertyChanged(nameof(SkillLevel));
            }
        }

        public string SkillLevel
        {
            get
            {
                return Rating switch
                {
                    < 100 => "Level 0",
                    >= 100 and <= 500 => "Level 1",
                    > 500 and <= 750 => "Level 2",
                    > 750 and <= 900 => "Level 3",
                    > 900 and <= 1050 => "Level 4",
                    > 1050 and <= 1200 => "Level 5",
                    > 1200 and <= 1350 => "Level 6",
                    > 1350 and <= 1530 => "Level 7",
                    > 1530 and <= 1750 => "Level 8",
                    > 1750 and <= 2000 => "Level 9",
                    > 2000 => "Level 10"
                };
            }
        }

        public MainMenuWindow(string login, int rating)
        {
            InitializeComponent();

            Login = login;
            _rating = rating;
            DataContext = this;
            ServerList.ItemsSource = _servers;
            
            _client = new Client();
            _client.ServerDiscovered += OnServerDiscovered;
            
            StartDiscoveryAsync();
        }

        private async Task StartDiscoveryAsync()
        {
            try
            {
                await _client.StartDiscoveryAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnServerDiscovered(ServerInfo server)
        {
            Dispatcher.Invoke(() =>
            {
                var existing = _servers.FirstOrDefault(s => s.IP == server.IP && s.Port == server.Port);
                if (existing == null)
                {
                    _servers.Add(server);
                }
                else
                {
                    _servers[_servers.IndexOf(existing)] = server;
                }
            });
        }

        public void UpdateRating(int newRating)
        {
            Rating = newRating;
            var authService = new Auth();
            authService.UpdateRating(Login, newRating);
        }

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private async void StartServer_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!IPAddress.TryParse(ServerIpBox.Text, out var newIp))
                {
                    MessageBoxWindow.Show("Invalid IP address format!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                    return;
                }

                if (!int.TryParse(ServerPortBox.Text, out int port) || port < 1 || port > 65535)
                {
                    MessageBoxWindow.Show("Port must be between 1 and 65535!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                    return;
                }

                if (!IsPortAvailable(port))
                {
                    MessageBoxWindow.Show("Port is already in use! Choose another port!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                    return;
                }

                bool serverExists = _servers.Any(s => IPAddress.Parse(s.IP).Equals(newIp) && s.Port == port) || _runningServers.Any(s => IPAddress.Parse(s.IP).Equals(newIp) && s.Port == port);

                if (serverExists)
                {
                    MessageBoxWindow.Show("A server with this address already exists!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                    return;
                }

                if (string.IsNullOrWhiteSpace(ServerNameBox.Text))
                {
                    MessageBoxWindow.Show("Server name cannot be empty!", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                    return;
                }

                _server = new Server(
                    ServerIpBox.Text,
                    port,
                    ServerNameBox.Text,
                    Login,
                    Rating
                );

                _runningServers.Add(_server);
                await _server.StartAsync();
                MessageBoxWindow.Show("Server started successfully!", "Success", MessageBoxButton.OK, MessageIcon.Info, this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                _runningServers.Remove(_server);
            }
        }

        private bool IsPortAvailable(int port)
        {
            try
            {
                using var listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                listener.Stop();
                return true;
            }
            catch (SocketException ex) when (ex.ErrorCode == 10048)
            {
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private async void ServerList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ServerList.SelectedItem is not ServerInfo selected) return;

            var result = MessageBoxWindow.Show("Are you sure you want to join the server?", "Confirmation", MessageBoxButton.OK, MessageIcon.Info, this);

            if (result != MessageBoxResult.OK) return;

            try
            {
                var success = await _client.ConnectAsync(selected.IP, selected.Port, Login);
                if (success)
                {
                    var gameWindow = new GameWindow(_client, Login);
                    gameWindow.Closed += (s, args) => this.Show();
                    gameWindow.Show();
                    this.Hide();
                }
                else
                {
                    MessageBoxWindow.Show("Connection failed", "Error", MessageBoxButton.OK, MessageIcon.Error, this);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ServerDetails_Click(object sender, RoutedEventArgs e)
        {
            if (((Button)sender).Tag is ServerInfo server)
            {
                var dialog = new ServerDetailsWindow(server)
                {
                    Owner = this.IsVisible ? this : null
                };
                dialog.ShowDialog();
            }
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            _servers.Clear();
            _client.StopDiscovery();
            await StartDiscoveryAsync();
        }

        private void Avatar_Click(object sender, RoutedEventArgs e)
        {
            var authService = new Auth();
            var email = authService.GetUserEmail(Login);

            var profileWindow = new ProfileWindow(
                Login,
                email,
                Rating,
                this
            );
            profileWindow.Owner = this;
            profileWindow.ShowDialog();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (!_isExiting)
            {
                foreach (var server in _runningServers)
                {
                    server.StopAsync().Wait();
                }
                _client?.Dispose();
                Application.Current.Shutdown();
            }
        }


        private void Port_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            var textBox = (TextBox)sender;
            var newText = textBox.Text + e.Text;
            e.Handled = !int.TryParse(newText, out int port) || port < 1 || port > 65535;
        }

        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            _isExiting = true;

            foreach (var server in _runningServers)
            {
                server.StopAsync().Wait();
            }
            _client?.Dispose();

            var authWindow = new AuthWindow();
            authWindow.Show();

            this.Close();
        }
    }
}