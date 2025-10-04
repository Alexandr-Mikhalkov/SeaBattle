namespace SeaBattle.Ships
{
    public class Battleship : Ship
    {
        public override int Size => 4;
        public override int MaxCount => 1;

        public Battleship()
        {
            Type = ShipTypes.Battleship;
        }
    }
}
