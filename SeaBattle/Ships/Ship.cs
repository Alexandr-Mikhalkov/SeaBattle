namespace SeaBattle.Ships
{
    public abstract class Ship
    {
        public ShipTypes Type { get; protected set; }
        public Orientation Orientation { get; set; } = Orientation.Horizontal;
        public List<CellPosition> Positions { get; } = new List<CellPosition>();
        public abstract int Size { get; }
        public abstract int MaxCount { get; }
        
        public struct CellPosition
        {
            public int X { get; }
            public int Y { get; }

            public CellPosition(int x, int y)
            {
                X = x;
                Y = y;
            }
        }
    }
}
