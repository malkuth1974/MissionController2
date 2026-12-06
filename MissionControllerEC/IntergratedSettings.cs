using System;
using System.Collections.Generic;
using System.Reflection;

namespace MissionControllerEC
{
    // Selects the visual theme for MCE3's IMGUI windows (Dossier, HAB Stage Recovery, Flight Revert) and procedural icons.
    public enum MceUiTheme
    {
        AiCodedUi = 0,
        VanillaKspUi = 1,
        MalkuthOldCrappyUi = 2
    }
    public class MCE_IntergratedSettings : GameParameters.CustomParameterNode
    {
        public override GameParameters.GameMode GameMode { get { return GameParameters.GameMode.CAREER; } }
        public override string Title { get { return "Mission Controller Contracts"; } }
        public override string Section { get { return "MissionControllerEC"; } }
        public override string DisplaySection { get { return "MissionControllerEC"; } }
        public override int SectionOrder { get { return 1; } }
        public override bool HasPresets { get { return true; } }
        public override void SetDifficultyPreset(GameParameters.Preset preset) { }

        [GameParameters.CustomParameterUI("MCE Satellite Contracts Enabled?", toolTip = "Do you want to play MCE Satellite Missions These use the MCE Part Cores.")]
        public bool SatelliteContracts = true;
        [GameParameters.CustomParameterUI("MCE Orbital Science Contracts Enabled?", toolTip = "These are contracts that use the MCE part Ionization Chamber.")]
        public bool OrbitalScienceContracts = true;
        [GameParameters.CustomParameterUI("MCE Ground Science Contracts Enabled?", toolTip = "These are contracts that use the MCE part Mass Spectrometry Tube.")]
        public bool GroundScienceContracts = true;
        [GameParameters.CustomParameterUI("MCE Repair Contracts Enabled?", toolTip = "These are the MCE repair contracts that use the Repair Panel and are generated using Satellite Contract Data.")]
        public bool RepairContracts = true;
        [GameParameters.CustomParameterUI("MCE Early Mission Enabled?", toolTip = "These are missions that come early in career and are biome based around kerbin.")]
        public bool EarlyMCEContracts = true;
        [GameParameters.CustomParameterUI("MCE Rover Contracts Enabled?", toolTip = "These are random rover missions that MCE will send you on.")]
        public bool MCERoverContracts = true;
        [GameParameters.CustomParameterUI("MCE Constellation Phasing Contracts Enabled?", toolTip = "Procedural contracts to phase new relays into existing circular satellite constellations.")]
        public bool ConstellationContracts = true;
        [GameParameters.CustomParameterUI("MCE Kessler Debris Cleanup Enabled?", toolTip = "Procedural contracts to de-orbit or salvage real player orbital debris (>= 0.5 t) around Kerbin, Mun, and Minmus.")]
        public bool DebrisSalvageContracts = true;
        [GameParameters.CustomParameterUI("HUD Pointer for Any Target", toolTip = "Show MCE's 3D HUD diamond and off-screen edge arrow for any vessel or docking port you set as Target in KSP (even outside MCE contracts).")]
        public bool ShowActiveTargetHUD = true;
    }

    public class MCE_IntergratedSettings2 : GameParameters.CustomParameterNode
    {
        public override GameParameters.GameMode GameMode { get { return GameParameters.GameMode.CAREER; } }
        public override string Title { get { return "Stock & Mod Contract Filters"; } }
        public override string Section { get { return "MissionControllerEC"; } }
        public override string DisplaySection { get { return "MissionControllerEC"; } }
        public override int SectionOrder { get { return 2; } }
        public override bool HasPresets { get { return true; } }
        public override void SetDifficultyPreset(GameParameters.Preset preset) { }

        [GameParameters.CustomStringParameterUI("All-Mod Filter Tip", autoPersistance = false, lines = 2, toolTip = "Use the Mission Controller toolbar button in Space Center -> Contract Filters tab to disable any Stock, MCE, or Mod contract type.")]
        public string FilterTip = "Open Space Center -> MCE -> 'Contract Filters' to filter ALL Stock & Mod contracts.";

        [GameParameters.CustomParameterUI("Rescue Kerbal Contracts Enabled?", toolTip = "Do you want to play the default rescue kerbal contracts?")]
        public bool RescueKerbalContracts = true;
        [GameParameters.CustomParameterUI("Part Test Contracts Enabled?", toolTip = "Do you want to play the default part test contracts?")]
        public bool PartTestContracts = true;
        [GameParameters.CustomParameterUI("KSP Default Satellite Contracts", toolTip = "Do you want to play the default satellite contracts?")]
        public bool FPSatelliteContracts = true;
        [GameParameters.CustomParameterUI("Exploration Contracts", toolTip = "Do you want to play the default Exploration contracts?")]
        public bool FPExplorationContracts = true;
        [GameParameters.CustomParameterUI("Comet Contracts", toolTip = "Do you want to play the default Comet contracts?")]
        public bool FPCometGo = true;
        [GameParameters.CustomParameterUI("Survey Contracts", toolTip = "Do you want to play the default survey contracts?")]
        public bool FPSurveyContracts = true;
        [GameParameters.CustomParameterUI("Station Contracts", toolTip = "Do you want to play the default Station Build contracts?")]
        public bool FPStationContracts = true;
        [GameParameters.CustomParameterUI("Base Contracts", toolTip = "Do you want to play the default Base Build contracts?")]
        public bool FPBaseContracts = true;
        [GameParameters.CustomParameterUI("ISRU Contracts", toolTip = "Do you want to play the default ISRU contracts?")]
        public bool FPISRUContracts = true;
        [GameParameters.CustomParameterUI("Tourism Contracts", toolTip = "Do you want to play the default Tourism Ridealong contracts?")]
        public bool FPTouricsmContracts = true;
        [GameParameters.CustomParameterUI("Grand Tour Contracts", toolTip = "Do you want to play the default Grand Tour contracts?")]
        public bool FPGrandTourContracts = true;

        /// <summary>
        /// Dynamic set of disabled Contract type FullNames (Stock, MCE, and any installed mods),
        /// persisted inside KSP's in-game GameParameters block in persistent.sfs.
        /// </summary>
        internal readonly HashSet<string> DisabledContractTypes = new HashSet<string>(StringComparer.Ordinal);
        internal bool HasSavedDynamicFilter = false;

        public override void OnSave(ConfigNode node)
        {
            base.OnSave(node);
            node.AddValue("hasDynamicFilter", true);
            foreach (string fullName in DisabledContractTypes)
            {
                if (!string.IsNullOrEmpty(fullName))
                    node.AddValue("disabledContract", fullName);
            }
        }

        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            DisabledContractTypes.Clear();
            HasSavedDynamicFilter = false;

            if (node == null)
                return;

            bool hasDynamic = false;
            if (node.HasValue("hasDynamicFilter"))
                bool.TryParse(node.GetValue("hasDynamicFilter"), out hasDynamic);
            HasSavedDynamicFilter = hasDynamic;

            string[] savedDisabled = node.GetValues("disabledContract");
            if (savedDisabled != null)
            {
                foreach (string entry in savedDisabled)
                {
                    if (!string.IsNullOrEmpty(entry))
                        DisabledContractTypes.Add(entry.Trim());
                }
            }
        }
    }

    public class MCE_IntergratedSettings3 : GameParameters.CustomParameterNode
    {
        public override GameParameters.GameMode GameMode { get { return GameParameters.GameMode.CAREER; } }
        public override string Title { get { return "MCE Difficulty Options"; } }
        public override string Section { get { return "MissionControllerEC"; } }
        public override string DisplaySection { get { return "MissionControllerEC"; } }
        public override int SectionOrder { get { return 3; } }
        public override bool HasPresets { get { return true; } }
        public override void SetDifficultyPreset(GameParameters.Preset preset) { }

        [GameParameters.CustomParameterUI("MCE Revert Cost Enabled?", toolTip = "Do you want to be charged when using revert?")]
        public bool MCERevertAllow = true;
        [GameParameters.CustomIntParameterUI("Revert Cost", maxValue = 100)]
        public int MCERevertCost = 10;
        [GameParameters.CustomParameterUI("MCE Stage Recovery Enabled?", toolTip = "Automatically attempt Parachute or Powered (SpaceX) recovery on discarded stages.")]
        public bool StageRecoveryEnabled = true;
        [GameParameters.CustomParameterUI("Charge Cleanup Fee on Failed Recovery?", toolTip = "Charge a small range/environmental cleanup fee when a stage recovery attempt fails.")]
        public bool StageRecoveryFailureCleanupFee = true;
        [GameParameters.CustomParameterUI("Report Unrecoverable Stages in Mail?", toolTip = "Send an inbox message even when a stage had no recovery hardware.")]
        public bool StageRecoveryReportUnrecoverable = false;
        [GameParameters.CustomParameterUI("MCE Vessel Must Survive Enabled?", toolTip = "If vessel is destroyed in MCE contract you will fail?")]
        public bool VesselMustSurvive = true;
        [GameParameters.CustomParameterUI("MCE Contract Chance For Other Planets?", toolTip = "Chance of Planets other than Kerbin for Satellite Contracts.  Higher Number Less chance!")]
        public int MCESatOwPercentChance = 60;
        [GameParameters.CustomParameterUI("MCE Contract Repair Chances?", toolTip = "Chance To Get Repair Contracts.  Lower Number More chance!")]
        public int MCEReapairPercent = 60;
        [GameParameters.CustomIntParameterUI("Max Number Satellite Contracts At Time", maxValue = 5)]
        public int SatelliteContractNumbers = 2;
        [GameParameters.CustomIntParameterUI("Max Number Science Contracts At Time", maxValue = 5)]
        public int ScienceContractNumbers = 1;
        [GameParameters.CustomFloatParameterUI("MCE Contract Payout Multiplier", maxValue = 10)]
        public float MCEContractPayoutMult = 1;
        [GameParameters.CustomIntParameterUI("Orbit Margin Error Contracts", maxValue = 10000)]
        public int MCEErrorOrbits = 5000;
        [GameParameters.CustomIntParameterUI("Inclination Margin Error Contracts", maxValue = 8)]
        public int MCEErrorInclintation = 2;
        [GameParameters.CustomFloatParameterUI("Eccentric Margin Error Contracts", minValue = 0, maxValue = 2)]
        public float MCEErrorEccentric = .5f;
    }

    // MC3-REVIEW: Dedicated UI Style settings node with 3 mutually-exclusive theme toggles.
    public class MCE_UIThemeSettings : GameParameters.CustomParameterNode
    {
        public override GameParameters.GameMode GameMode { get { return GameParameters.GameMode.ANY; } }
        public override string Title { get { return "MCE UI Style"; } }
        public override string Section { get { return "MCE UI Style"; } }
        public override string DisplaySection { get { return "MCE UI Style"; } }
        public override int SectionOrder { get { return 1; } }
        public override bool HasPresets { get { return false; } }

        [GameParameters.CustomParameterUI("AI Coded UI (Default)", toolTip = "Sleek dark-navy MCE3 HUD with neon-cyan accents.")]
        public bool UseAiCodedUi = true;

        [GameParameters.CustomParameterUI("Vanilla KSP UI", toolTip = "Native KSP HighLogic.Skin window colors with KSP charcoal-gray beveled icons.")]
        public bool UseVanillaKspUi = false;

        [GameParameters.CustomParameterUI("Malkuths Old Crappy Style UI", toolTip = "Classic 2014 Unity GUI.skin retro grey boxes and old-school green/yellow labels!")]
        public bool UseMalkuthOldCrappyUi = false;

        private MceUiTheme lastTheme = MceUiTheme.AiCodedUi;

        public override bool Enabled(MemberInfo member, GameParameters parameters)
        {
            SyncMutuallyExclusiveToggles();
            return true;
        }

        // KSP GameParameters only renders individual checkboxes (no radio group), so we compare against
        // lastTheme on each UI refresh to keep exactly one theme toggle active at a time.
        private void SyncMutuallyExclusiveToggles()
        {
            if (UseVanillaKspUi && lastTheme != MceUiTheme.VanillaKspUi)
            {
                UseAiCodedUi = false;
                UseMalkuthOldCrappyUi = false;
                lastTheme = MceUiTheme.VanillaKspUi;
            }
            else if (UseMalkuthOldCrappyUi && lastTheme != MceUiTheme.MalkuthOldCrappyUi)
            {
                UseAiCodedUi = false;
                UseVanillaKspUi = false;
                lastTheme = MceUiTheme.MalkuthOldCrappyUi;
            }
            else if (UseAiCodedUi && lastTheme != MceUiTheme.AiCodedUi)
            {
                UseVanillaKspUi = false;
                UseMalkuthOldCrappyUi = false;
                lastTheme = MceUiTheme.AiCodedUi;
            }
            else if (!UseAiCodedUi && !UseVanillaKspUi && !UseMalkuthOldCrappyUi)
            {
                UseAiCodedUi = lastTheme == MceUiTheme.AiCodedUi;
                UseVanillaKspUi = lastTheme == MceUiTheme.VanillaKspUi;
                UseMalkuthOldCrappyUi = lastTheme == MceUiTheme.MalkuthOldCrappyUi;
            }
        }

        internal MceUiTheme GetActiveTheme()
        {
            SyncMutuallyExclusiveToggles();
            if (UseVanillaKspUi) return MceUiTheme.VanillaKspUi;
            if (UseMalkuthOldCrappyUi) return MceUiTheme.MalkuthOldCrappyUi;
            return MceUiTheme.AiCodedUi;
        }

        internal void SetActiveTheme(MceUiTheme theme)
        {
            UseAiCodedUi = theme == MceUiTheme.AiCodedUi;
            UseVanillaKspUi = theme == MceUiTheme.VanillaKspUi;
            UseMalkuthOldCrappyUi = theme == MceUiTheme.MalkuthOldCrappyUi;
            lastTheme = theme;
        }
    }
}
