namespace SeaBattle.Ships
{
    public class Destroyer : Ship
    {
        public override int Size => 2;
        public override int MaxCount => 3;

        public Destroyer()
        {
            Type = ShipTypes.Destroyer;
        }
    }
}
