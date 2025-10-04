namespace SeaBattle.Ships
{
    public class Boat : Ship
    {
        public override int Size => 1;
        public override int MaxCount => 4;

        public Boat()
        {
            Type = ShipTypes.Boat;
        }
    }
}
