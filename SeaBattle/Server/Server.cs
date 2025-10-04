using SeaBattle.Ships;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Net.NetworkInformation;
using SeaBattle.Services;
using System.Windows;
using Point = System.Drawing.Point;
using MySqlX.XDevAPI;

namespace SeaBattle
{
    public class Server : IDisposable
    {
        private const int MaxClients = 2;

        private TcpListener _listener;
        private TcpClient _currentPlayer;
        private UdpClient udpBroadcaster;
        
        private ConcurrentBag<TcpClient> _clients = new ConcurrentBag<TcpClient>();
        private ConcurrentDictionary<TcpClient, bool> _playersReady = new ConcurrentDictionary<TcpClient, bool>();
        private ConcurrentDictionary<TcpClient, PlayerData> _playersData = new();
        
        private CancellationTokenSource _cts;
        private CancellationTokenSource _broadcastCts;

        private static object _lockObject = new object();
        private bool _isRunning;
        private bool _gameStarted = false;
        private const int _GridSize = 10;
        private int _creatorRating;
        private int _ratingBet;
        private string _creator;
        private static Random _rnd = new Random();

        public string ServerName { get; }
        public string IP { get; }
        public int Port { get; }

        public Server(string ip, int port, string serverName, string creator, int creatorRating)
        {
            IP = ip;
            Port = port;
            ServerName = serverName;
            _creator = creator;
            _creatorRating = creatorRating;
            _ratingBet = _rnd.Next(25, 36);
            _cts = new CancellationTokenSource();
        }

        private class PlayerData
        {
            public string PlayerName { get; set; }
            public List<ShipInfo> Ships { get; set; } = new();
            public HashSet<Point> ShotsReceived { get; } = new();
        }

        private class ShipInfo
        {
            public ShipTypes Type { get; set; }
            public List<Point> Cells { get; set; } = new();
            public HashSet<Point> DamagedCells { get; } = new();
        }

        public async Task StartAsync()
        {
            if (_isRunning) return;

            _listener = new TcpListener(IPAddress.Parse(IP), Port);
            _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _listener.Start();
            _isRunning = true;

            _ = Task.Run(() => ListenForClientsAsync(_cts.Token));

            _broadcastCts = new CancellationTokenSource();
            _ = Task.Run(() => BroadcastLoopAsync(_broadcastCts.Token));
        }

        private async Task ListenForClientsAsync(CancellationToken ct)
        {
            try
            {
                while (_isRunning && !ct.IsCancellationRequested)
                {
                    while (true)
                    {
                        if (_clients.Count == MaxClients)
                        {
                            continue;
                        }

                        var client = await _listener.AcceptTcpClientAsync(ct);
                        lock (_lockObject)
                        {
                            _clients.Add(client);
                        }
                        _ = Task.Run(() => HandleClientAsync(client, ct));
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception)
            {
            }
        }

        private async Task BroadcastLoopAsync(CancellationToken ct)
        {
            udpBroadcaster = new UdpClient();
            udpBroadcaster.EnableBroadcast = true;
            var level = CalculateLevel(_creatorRating);
            var message = Encoding.UTF8.GetBytes($"{ServerName}|{IP}|{Port}|{_creator}|{level}|{_creatorRating}|" + $"{_ratingBet}|10x10");
            var broadcastAddresses = GetBroadcastAddresses();

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    foreach (var address in broadcastAddresses)
                    {
                        var broadcastEndpoint = new IPEndPoint(address, 15000);
                        await udpBroadcaster.SendAsync(message, message.Length, broadcastEndpoint);
                    }
                    await Task.Delay(2000, ct);
                }
            }
            catch (OperationCanceledException ex) 
            {
            }
            catch (Exception ex)
            {
            }
        }

        private int CalculateLevel(int rating)
        {
            return rating switch
            {
                < 100 => 0,
                >= 100 and <= 500 => 1,
                > 500 and <= 750 => 2,
                > 750 and <= 900 => 3,
                > 900 and <= 1050 => 4,
                > 1050 and <= 1200 => 5,
                > 1200 and <= 1350 => 6,
                > 1350 and <= 1530 => 7,
                > 1530 and <= 1750 => 8,
                > 1750 and <= 2000 => 9,
                > 2000 => 10
            };
        }

        private List<IPAddress> GetBroadcastAddresses()
        {
            var broadcastAddresses = new List<IPAddress>();

            foreach (NetworkInterface networkInterface in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (networkInterface.OperationalStatus != OperationalStatus.Up ||
                    networkInterface.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                foreach (UnicastIPAddressInformation unicastAddress in
                    networkInterface.GetIPProperties().UnicastAddresses)
                {
                    if (unicastAddress.Address.AddressFamily != AddressFamily.InterNetwork)
                        continue;

                    var ipAddress = unicastAddress.Address;
                    var mask = unicastAddress.IPv4Mask;

                    var broadcastAddress = CalculateBroadcastAddress(ipAddress, mask);
                    broadcastAddresses.Add(broadcastAddress);
                }
            }

            return broadcastAddresses.Distinct().ToList();
        }

        private IPAddress CalculateBroadcastAddress(IPAddress address, IPAddress mask)
        {
            byte[] ipBytes = address.GetAddressBytes();
            byte[] maskBytes = mask.GetAddressBytes();
            byte[] broadcastBytes = new byte[ipBytes.Length];

            for (int i = 0; i < ipBytes.Length; i++)
            {
                broadcastBytes[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
            }

            return new IPAddress(broadcastBytes);
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
        {
            try
            {
                _playersData.TryAdd(client, new PlayerData());

                using (client)
                using (var stream = client.GetStream())
                {
                    var buffer = new byte[4096];

                    while (client.Connected && !ct.IsCancellationRequested)
                    {
                        var bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, ct);
                        if (bytesRead == 0) break;

                        var message = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                        if (message.StartsWith("CONNECT|"))
                        {
                            var username = message.Split('|')[1];
                            var currentPlayerData = _playersData.GetOrAdd(client, k => new PlayerData());
                            currentPlayerData.PlayerName = username;

                            await Task.Delay(1000);

                            foreach (var entry in _playersData)
                            {
                                var otherClient = entry.Key;
                                var otherData = entry.Value;

                                if (otherClient != client && !string.IsNullOrEmpty(otherData.PlayerName))
                                {
                                    if (otherClient.Connected)
                                    {
                                        SendMessage(client, $"OPPONENT|{otherData.PlayerName}");
                                    }

                                    if (client.Connected)
                                    {
                                        SendMessage(otherClient, $"OPPONENT|{username}");
                                    }
                                }
                            }
                        }
                        else if (message.StartsWith("CHAT|"))
                        {
                            await BroadcastMessageAsync(message, ct);
                        }
                        else if (message.StartsWith("READY|"))
                        {
                            if (!_playersData.TryGetValue(client, out var playerData))
                            {
                                playerData = new PlayerData();
                                _playersData[client] = playerData;
                            }

                            var shipsData = message.Substring(6).Split(';');
                            
                            foreach (var shipEntry in shipsData)
                            {
                                var parts = shipEntry.Split(',');
                                var ship = new ShipInfo
                                {
                                    Type = (ShipTypes)Enum.Parse(typeof(ShipTypes), parts[0]),
                                    Cells = ParseShipCells(parts.Skip(1).ToArray())
                                };
                                playerData.Ships.Add(ship);
                            }

                            _playersData[client] = playerData;
                            _playersReady[client] = true;
                            int readyCount = _playersReady.Count(p => p.Value);
                            await BroadcastMessageAsync($"PLAYER_READY|{readyCount}", ct);

                            if (readyCount == 2)
                            {
                                StartGame();
                            }
                        }
                        else if (message.StartsWith("SHOT|"))
                        {
                            ProcessShot(client, message);
                        }
                        else if (message == "PLAYER_LEFT")
                        {
                            HandleDisconnect(client);
                            client.Close();
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
            }
            finally
            {
                HandleDisconnect(client);
                if (_clients.TryTake(out var disconnectedClient))
                {
                    disconnectedClient.Dispose();
                }
            }
        }

        private void StartGame()
        {
            foreach (var player in _playersReady.Keys)
            {
                SendMessage(player, "START_COUNTDOWN");
            }

            Task.Delay(6000).ContinueWith(t =>
            {
                _gameStarted = true;
                _currentPlayer = _playersReady.Keys.First();

                foreach (var player in _playersReady.Keys)
                {
                    SendMessage(player, "START");
                    if (player == _currentPlayer)
                    {
                        SendMessage(player, "YOUR_TURN");
                    }
                }
            });
        }

        private async void ProcessShot(TcpClient shooter, string message)
        {
            try
            {
                var parts = message.Split('|');
                int x = int.Parse(parts[1]);
                int y = int.Parse(parts[2]);

                var target = _playersReady.Keys.First(p => p != shooter);
                bool isHit = CheckHit(target, x, y);
                bool isDestroyed = false;
                ShipTypes? destroyedType = null;

                if (isHit)
                {
                    var playerData = _playersData[target];
                    var hitShip = playerData.Ships.First(s => s.Cells.Contains(new Point(x, y)));
                    isDestroyed = hitShip.Cells.All(c => hitShip.DamagedCells.Contains(c));

                    if (isDestroyed)
                    {
                        destroyedType = hitShip.Type;
                        SendAreaAroundShip(hitShip, shooter, target);
                    }

                    _currentPlayer = shooter;
                }
                else
                {
                    _currentPlayer = _playersReady.Keys.First(p => p != shooter);
                    SendMessage(target, $"DEFENSE_MISS|{x}|{y}");
                }

                SendMessage(shooter, $"ATTACK_RESULT|{x}|{y}|{(isHit ? "HIT" : "MISS")}");
                await Task.Delay(150);
                SendMessage(_currentPlayer, "YOUR_TURN");

                if (isHit)
                {
                    SendMessage(target, $"DEFENSE_HIT|{x}|{y}|{(isDestroyed ? "DESTROYED" : "HIT")}");
                    CheckGameOver(target);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void SendAreaAroundShip(ShipInfo ship, TcpClient shooter, TcpClient target)
        {
            int minX = ship.Cells.Min(c => c.X);
            int maxX = ship.Cells.Max(c => c.X);
            int minY = ship.Cells.Min(c => c.Y);
            int maxY = ship.Cells.Max(c => c.Y);
            int size = ship.Cells.Count;
            Orientation orientation = (maxX - minX > 0) ? Orientation.Horizontal : Orientation.Vertical;

            string enemyMessage = $"ENEMY_SHIP_DESTROYED|{minX}|{minY}|{size}|{orientation}";
            SendMessage(shooter, enemyMessage);

            await Task.Delay(150);

            string myMessage = $"MY_SHIP_DESTROYED|{minX}|{minY}|{size}|{orientation}";
            SendMessage(target, myMessage);
        }

        private void CheckGameOver(TcpClient target)
        {
            try
            {
                var playerData = _playersData[target];
                bool allDestroyed = playerData.Ships.All(s => s.Cells.All(c => s.DamagedCells.Contains(c)));

                if (allDestroyed || !target.Connected)
                {
                    var winner = _playersReady.Keys.First(p => p != target);
                    var loser = target;

                    var winnerName = _playersData[winner].PlayerName;
                    var loserName = _playersData[loser].PlayerName;

                    var authService = new Auth();

                    var winnerRating = authService.GetUserRating(winnerName) + _ratingBet;
                    var loserRating = authService.GetUserRating(loserName) - _ratingBet;

                    SendMessage(winner, $"GAME_OVER|WIN|{winnerRating}");
                    SendMessage(loser, $"GAME_OVER|LOSE|{loserRating}");

                    _playersReady.Clear();
                    _playersData.Clear();
                }
            }
            catch (Exception)
            {
            }
        }

        private bool CheckHit(TcpClient target, int x, int y)
        {
            if (!_playersData.TryGetValue(target, out var playerData))
                return false;

            var point = new Point(x, y);

            if (playerData.ShotsReceived.Contains(point))
                return false;

            playerData.ShotsReceived.Add(point);

            foreach (var ship in playerData.Ships)
            {
                if (ship.Cells.Contains(point))
                {
                    ship.DamagedCells.Add(point);
                    return true;
                }
            }
            return false;
        }

        private List<Point> ParseShipCells(string[] parts)
        {
            var cells = new List<Point>();
            var orientation = (Orientation)Enum.Parse(typeof(Orientation), parts[0]);
            int x = int.Parse(parts[1]);
            int y = int.Parse(parts[2]);
            int size = int.Parse(parts[3]);

            for (int i = 0; i < size; i++)
            {
                cells.Add(orientation == Orientation.Horizontal
                    ? new Point(x + i, y)
                    : new Point(x, y + i));
            }
            return cells;
        }

        private async Task BroadcastMessageAsync(string message, CancellationToken ct)
        {
            var data = Encoding.UTF8.GetBytes(message);

            foreach (var client in _clients.ToArray())
            {
                try
                {
                    if (client.Connected)
                    {
                        await client.GetStream().WriteAsync(data, 0, data.Length, ct);
                    }
                }
                catch
                {
                    if (_clients.TryTake(out var disconnectedClient))
                    {
                        disconnectedClient.Dispose();
                    }
                }
            }
        }

        private async void SendMessage(TcpClient client, string message)
        {
            var data = Encoding.UTF8.GetBytes(message);
            await client.GetStream().WriteAsync(data, 0, data.Length);
        }

        public async Task StopAsync()
        {
            if (!_isRunning) return;
            _isRunning = false;

            _broadcastCts?.Cancel();
            udpBroadcaster?.Close();

            _cts.Cancel();
            _listener?.Stop();
            foreach (var client in _clients) client.Close();
            _clients.Clear();
        }

        private void HandleDisconnect(TcpClient client)
        {
            try
            {
                if (_gameStarted)
                {
                    var auth = new Auth();

                    var remainingPlayer = _playersData.Keys.FirstOrDefault(c => c != client);
                    if (remainingPlayer != null && _playersData.TryGetValue(remainingPlayer, out var remainingData))
                    {
                        var winnerRating = auth.GetUserRating(remainingData.PlayerName) + _ratingBet;
                        SendMessage(remainingPlayer, $"GAME_OVER|WIN|{winnerRating}");
                    }

                    if (_playersData.TryGetValue(client, out var disconnectedData))
                    {
                        var loserRating = auth.GetUserRating(disconnectedData.PlayerName) - _ratingBet;
                        auth.UpdateRating(disconnectedData.PlayerName, loserRating);
                    }
                }
                else
                {
                    var disconnectedName = _playersData[client].PlayerName;
                    foreach (var otherClient in _playersData.Keys.Where(c => c != client))
                    {
                        SendMessage(otherClient, $"OPPONENT_LEFT|{disconnectedName}");
                    }
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                _playersData.TryRemove(client, out _);
                _playersReady.TryRemove(client, out _);
            }
        }

        public void Dispose()
        {
            _broadcastCts?.Cancel();
            _cts?.Cancel();
            udpBroadcaster?.Dispose();
            _listener?.Stop();
        }
    }
}