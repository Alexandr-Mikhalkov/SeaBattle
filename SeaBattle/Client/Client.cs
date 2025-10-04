using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows;

namespace SeaBattle
{
    public class Client : IDisposable
    {
        private UdpClient _udpListener;
        private TcpClient _tcpClient;
        private NetworkStream _stream;
        private Thread _discoveryThread;
        private bool _isDiscovering;

        public event Action<ServerInfo> ServerDiscovered;
        public event Action<string> MessageReceived;

        public async Task StartDiscoveryAsync()
        {
            StopDiscovery();

            _isDiscovering = true;
            _udpListener = new UdpClient();
            _udpListener.EnableBroadcast = true;

            _udpListener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _udpListener.ExclusiveAddressUse = false;

            _udpListener.Client.Bind(new IPEndPoint(IPAddress.Any, 15000));

            _discoveryThread = new Thread(async () =>
            {
                while (_isDiscovering)
                {
                    try
                    {
                        var result = await _udpListener.ReceiveAsync();
                        string message = Encoding.UTF8.GetString(result.Buffer);
                        var parts = message.Split('|');

                        if (parts.Length == 8 && int.TryParse(parts[2], out int port) &&
                            int.TryParse(parts[4], out int level) &&
                            int.TryParse(parts[5], out int rating) &&
                            int.TryParse(parts[6], out int bet))
                        {
                            var server = new ServerInfo(
                                parts[0],
                                parts[1],
                                port,
                                parts[3],
                                level,
                                rating,
                                bet,
                                parts[7]
                            );
                            ServerDiscovered?.Invoke(server);
                        }
                    }
                    catch (Exception)
                    {
                        break;
                    }
                }
            })
            {
                IsBackground = true
            };
            _discoveryThread.Start();
        }

        public void StopDiscovery()
        {
            _isDiscovering = false;
            _udpListener?.Close();
            _discoveryThread?.Join(500);
        }

        public async Task<bool> ConnectAsync(string ip, int port, string username)
        {
            try
            {
                _tcpClient = new TcpClient();
                await _tcpClient.ConnectAsync(ip, port);
                _stream = _tcpClient.GetStream();

                await SendMessageAsync($"CONNECT|{username}");  

                _ = Task.Run(async () =>
                {
                    byte[] buffer = new byte[1024];
                    while (_tcpClient.Connected)
                    {
                        try
                        {
                            int bytesRead = await _stream.ReadAsync(buffer, 0, buffer.Length);
                            if (bytesRead == 0) break;

                            string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                            MessageReceived?.Invoke(message);
                        }
                        catch (Exception)
                        {
                            break; 
                        }
                    }
                });

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task SendMessageAsync(string message)
        {
            if (_tcpClient?.Connected != true) return;
            byte[] data = Encoding.UTF8.GetBytes(message);
            await _stream.WriteAsync(data, 0, data.Length);
        }

        public void Dispose()
        {
            StopDiscovery();
            _tcpClient?.Close();
            _stream?.Dispose();
        }
    }
}