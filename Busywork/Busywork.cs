// Busywork is now Able Spacer. This empty plugin replaces the old Busywork.dll so the two do not
// both run; the file can simply be deleted.
using BepInEx;

namespace Busywork
{
    [BepInPlugin("com.badmojo.ostranauts.busywork", "Busywork (retired)", "0.3.0")]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake() { Logger.LogInfo("Busywork is now Able Spacer (AbleSpacer.dll). This file does nothing and can be deleted."); }
    }
}
