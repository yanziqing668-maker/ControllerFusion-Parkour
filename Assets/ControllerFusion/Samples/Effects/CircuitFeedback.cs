namespace ControllerFusion.Samples
{
    // One channel per player. The lens owns the preference, the active track publishes motion.
    public sealed class CircuitFeedback
    {
        private object owner;
        internal void Bind(object source) => owner = source ?? throw new System.ArgumentNullException(nameof(source));
        internal bool Owns(object source) => owner != null && ReferenceEquals(owner, source);

        public bool DynamicLens { get; set; } = true;
        public bool Active { get; internal set; }
        public float Speed { get; internal set; }
        public float Burst { get; internal set; }
        public float Landing { get; internal set; }
        public float SlidePhase { get; internal set; }
        public bool Gripping { get; internal set; }
        public bool Sliding { get; internal set; }
        public SlideLens Slide { get; internal set; }

        internal void Stop(object source)
        {
            if (!Owns(source)) return;
            owner = null;
            Active = Gripping = Sliding = false;
            Speed = Burst = Landing = SlidePhase = 0;
            Slide = null;
        }
    }
}
