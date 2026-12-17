// Night School is now part of Able Spacer. This empty plugin replaces the old NightSchool.dll so the two do not
// both run; the file can simply be deleted.
using BepInEx;

namespace NightSchool
{
    [BepInPlugin("com.badmojo.ostranauts.nightschool", "Night School (retired)", "0.2.0")]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake() { Logger.LogInfo("Night School is now part of Able Spacer (AbleSpacer.dll). This file does nothing and can be deleted."); }
    }
}
