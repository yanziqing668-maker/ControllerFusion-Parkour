namespace ControllerFusion.Samples
{
    // Only the overlay and legacy capture tools need formatted labels.
    internal sealed class CircuitDisplay
    {
        private int lastTick;
        private float displaySeconds;
        private string section, help, title, label;
        internal string Cue { get; private set; }
        internal string Title => title ??= FormatTitle(section, displaySeconds);
        internal string Label => label ??= lastTick < 0 ? $"{Title}    /    {Cue}" : $"{Title}    /    {Cue}    /    {help}";

        internal void Reset(CircuitMode mode)
        {
            string name = mode switch
            {
                CircuitMode.Weave => "WEAVE",
                CircuitMode.Spire => "SPIRE",
                CircuitMode.Summit => "SUMMIT",
                _ => "SKYLINE"
            };
            string hint = mode switch
            {
                CircuitMode.Weave => "Shift + W    /    8 retry    F7 back",
                CircuitMode.Spire => "Shift + W    /    7 retry    F7 back",
                CircuitMode.Summit => "Shift + W    /    6 restart    F7 back",
                _ => "Shift + W    /    Jump at gold    /    I restart    F7 back"
            };
            Show(name, hint);
        }

        private void Show(string heading, string hint)
        {
            lastTick = -1;
            title = heading;
            Cue = hint;
            label = null;
        }

        internal bool NeedsRefresh(float seconds) => (int)(seconds * 10) != lastTick;

        internal void Update(float seconds, bool inSpire, bool summit, string cue)
        {
            lastTick = (int)(seconds * 10);
            section = inSpire ? "SPIRE" : summit ? "SUMMIT" : "SKYLINE";
            help = inSpire ? "8 weave" : summit ? "6 retry" : "F12 air practice";
            displaySeconds = seconds;
            Cue = cue;
            title = label = null;
        }

        private static string RetryKey(CircuitMode mode) => mode switch
        {
            CircuitMode.Weave => "8",
            CircuitMode.Spire => "7",
            CircuitMode.Summit => "6",
            CircuitMode.AirRelay => "F12",
            _ => "I"
        };

        internal void Miss(CircuitMode mode)
        {
            Show("MISSED", mode is CircuitMode.Full or CircuitMode.AirRelay
                ? "I retry    F12 air practice    F7 back"
                : $"{RetryKey(mode)} retry    F7 back");
        }

        internal void Finish(CircuitMode mode, float seconds, float best)
        {
            Show($"FINISH    {seconds:F2}s    BEST    {best:F2}s", $"{RetryKey(mode)} retry    F7 back");
        }

        // Format directly into the title buffer to avoid boxing the timer on each HUD tick.
        private static string FormatTitle(string section, float seconds)
        {
            System.Span<char> text = stackalloc char[48];
            int prefix = (section?.Length ?? 0) + 4;
            if (prefix >= text.Length || !seconds.TryFormat(text.Slice(prefix, text.Length - prefix - 1), out int digits, "F1"))
                return $"{section}    {seconds:F1}s";

            System.MemoryExtensions.AsSpan(section).CopyTo(text);
            text.Slice(prefix - 4, 4).Fill(' ');
            text[prefix + digits] = 's';
            return new string(text.Slice(0, prefix + digits + 1));
        }
    }
}
