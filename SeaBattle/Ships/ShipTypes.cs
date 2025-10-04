namespace SeaBattle.Ships
{
    public enum ShipTypes
    {
        Battleship,
        Cruiser,    
        Destroyer,  
        Boat     
    }

    public enum Orientation
    {
        Horizontal,
        Vertical
    }

    public enum CellState
    {
        Empty,
        Ship,
        Miss,
        Hit,
        Destroyed
    }
}
