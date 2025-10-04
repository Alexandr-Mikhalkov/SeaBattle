namespace SeaBattle
{
    public class ServerInfo
    {
        public string Name { get; }
        public string IP { get; }
        public int Port { get; }
        public string Creator { get; }
        public int CreatorLevel { get; }
        public int CreatorRating { get; }
        public int RatingBet { get; }
        public string MapSize { get; }

        public ServerInfo(string name, string ip, int port, string creator, int creatorLevel, int creatorRating, int ratingBet, string mapSize)
        {
            Name = name;
            IP = ip;
            Port = port;
            Creator = creator;
            CreatorLevel = creatorLevel;
            CreatorRating = creatorRating;
            RatingBet = ratingBet;
            MapSize = mapSize;
        }
    }
}
