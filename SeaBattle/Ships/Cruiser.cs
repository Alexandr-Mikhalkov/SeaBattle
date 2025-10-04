namespace SeaBattle.Ships
{
    public class Cruiser : Ship
    {
        public override int Size => 3;
        public override int MaxCount => 2;

        public Cruiser()
        {
            Type = ShipTypes.Cruiser;
        }
    }
}
