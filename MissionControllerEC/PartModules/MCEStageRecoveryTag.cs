namespace MissionControllerEC.PartModules
{
    /// <summary>
    /// Attached to probe cores via ModuleManager so orbital upper stages can be armed
    /// in the VAB or Flight for automatic de-orbit & recovery after payload separation.
    /// </summary>
    public class MCEStageRecoveryTag : PartModule
    {
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Orbital Auto-Recover"),
         UI_Toggle(disabledText = "Disarmed", enabledText = "Armed", scene = UI_Scene.All)]
        public bool autoDeorbitRecover = false;
    }
}
