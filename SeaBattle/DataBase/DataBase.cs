using System;
using System.Net;
using System.Net.Sockets;
using MySql.Data.MySqlClient;

namespace SeaBattle.Data
{
    public class DataBase
    {
        private MySqlConnection connection;

        public DataBase()
        {
            connection = new MySqlConnection(
                $"server=192.168.130.253;" +
                $"port={Config.DbPort};" +
                $"user={Config.DbUser};" +
                $"password={Config.DbPassword};" +
                $"database={Config.DbName};");
            //string localIp = GetLocalIP();
            //connection = new MySqlConnection(
            //    $"server={localIp};" +
            //    $"port={Config.DbPort};" +
            //    $"user={Config.DbUser};" +
            //    $"password={Config.DbPassword};" +
            //    $"database={Config.DbName};");
        }

        private string GetLocalIP()
        {
            string ipAddress = "";
            var host = Dns.GetHostEntry(Dns.GetHostName());

            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    if (!IPAddress.IsLoopback(ip) &&
                        ip.ToString().StartsWith("192.168."))
                    {
                        ipAddress = ip.ToString();
                        break;
                    }
                }
            }

            if (string.IsNullOrEmpty(ipAddress))
            {
                throw new Exception("IPv4 address not found in local network!");
            }

            return ipAddress;
        }

        public MySqlConnection GetConnection()
        {
            return new MySqlConnection(
                $"server=192.168.130.253;" +
                $"port={Config.DbPort};" +
                $"user={Config.DbUser};" +
                $"password={Config.DbPassword};" +
                $"database={Config.DbName};");
            //string localIp = GetLocalIP();
            //return new MySqlConnection(
            //    $"server={localIp};" +
            //    $"port={Config.DbPort};" +
            //    $"user={Config.DbUser};" +
            //    $"password={Config.DbPassword};" +
            //    $"database={Config.DbName};");
        }
    }
}