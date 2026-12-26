namespace ControllerFusion.Samples
{
    // Semantic requests for this frame. A default value means no manual preference.
    public readonly struct AirStyleInput
    {
        public readonly bool Front, Side;
        public readonly int SwingSide;

        public AirStyleInput(bool front, bool side, int swingSide)
        {
            Front = front;
            Side = side;
            SwingSide = System.Math.Sign(swingSide);
        }
    }
}
