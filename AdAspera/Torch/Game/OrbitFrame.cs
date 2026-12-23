// For other mods: a step of a ship's flight taken outside the game's own StarSystem.Update.
namespace AdAspera
{
    /// <summary>
    /// The orbit work (CarriedGravity, AccurateStep) applies only inside a frame, which Ad Aspera opens before the game's
    /// StarSystem.Update and closes after it. A mod that flies a ship itself, as Flight Plan does through a skip, opens
    /// one of its own round each step: Open with the clock (StarSystem.fEpoch) at the start of the step; then move the
    /// clock and the bodies to its end and call the game's StarSystem.UpdateShip or UpdateDockingGroups; then Close.
    /// Never inside the game's own StarSystem.Update. With both settings off neither does anything.
    /// </summary>
    public static class OrbitFrame
    {
        public static void Open()
        {
            if (!Carry.Enabled()) { Carry.EndFrame(); return; }
            Carry.BeginFrame(StarSystem.fEpoch, Plugin.CarriedGravity != null && Plugin.CarriedGravity.Value, Plugin.AccurateStep != null && Plugin.AccurateStep.Value);
        }

        public static void Close() { Carry.EndFrame(); }
    }
}
