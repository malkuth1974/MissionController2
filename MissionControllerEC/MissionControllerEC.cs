
using KSP.Localization;
using KSP.UI.Screens;
using MCE_KacWrapper;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ToolbarControl_NS;
using UnityEngine;
using static MissionControllerEC.RegisterToolbar;


namespace MissionControllerEC
{

    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.SPACECENTER, GameScenes.EDITOR, GameScenes.FLIGHT, GameScenes.TRACKSTATION)]
    public class MissionControllerData : ScenarioModule
    {
        #region ScenarioModule Loading and Saving
        // used TacLife Support by Taranis Elsu way of loading Components for the MissionControllerEC Component 
        private readonly List<Component> mcechildren = new List<Component>();

        private bool stockRecoverySubscribed;

        public override void OnAwake()
        {
            if (!stockRecoverySubscribed)
            {
                GameEvents.onVesselRecoveryProcessingComplete.Add(OnStockVesselRecoveryComplete);
                stockRecoverySubscribed = true;
            }

            if (HighLogic.LoadedScene == GameScenes.SPACECENTER || HighLogic.LoadedScene == GameScenes.FLIGHT || HighLogic.LoadedScene == GameScenes.EDITOR)
            {
                if (gameObject.GetComponent<MissionControllerEC>() == null)
                {
                    var c = gameObject.AddComponent<MissionControllerEC>();
                    mcechildren.Add(c);
                }
            }
        }

        public override void OnSave(ConfigNode node)
        {
            base.OnSave(node);
            MCE_DataStorage mceData = new MCE_DataStorage();
            node.AddNode(mceData.AsConfigNode());
            StageRecoveryEngine.SaveHistory(node);
            MC3Api.SaveLedgerAndRefunds(node);
            MC3Api.SaveResourceTarget(node);
        }
        public override void OnLoad(ConfigNode node)
        {
            base.OnLoad(node);
            MCE_DataStorage mceData = new MCE_DataStorage();
            ConfigNode CN = node.GetNode(mceData.GetType().Name);
            if (CN != null)
                ConfigNode.LoadObjectFromConfig(mceData, CN);
            StageRecoveryEngine.LoadHistory(node);
            MC3Api.LoadLedgerAndRefunds(node);
            MC3Api.LoadResourceTarget(node);
            MC3ContractPayoutTracker.TryAutoBackfillFinishedContracts();
        }

        void OnDestroy()
        {
            // Bug fix — Lesson learned: Reset MC3LedgerService loaded state on scenario teardown so
            // exiting to Main Menu or switching saves cannot leak or overwrite another save's ledger.
            MC3LedgerService.OnScenarioDestroyed();
            if (stockRecoverySubscribed)
            {
                GameEvents.onVesselRecoveryProcessingComplete.Remove(OnStockVesselRecoveryComplete);
                stockRecoverySubscribed = false;
            }
            foreach (Component c in mcechildren)
            {
                Destroy(c);
            }
            mcechildren.Clear();
        }

        private void OnStockVesselRecoveryComplete(ProtoVessel pv, KSP.UI.Screens.MissionRecoveryDialog dialog, float recoveryFactor)
        {
            if (HighLogic.CurrentGame == null || HighLogic.CurrentGame.Mode != Game.Modes.CAREER)
                return;
            if (dialog == null || double.IsNaN(dialog.fundsEarned) || double.IsInfinity(dialog.fundsEarned) || dialog.fundsEarned <= 0.0)
                return;

            double ut = Planetarium.fetch != null ? Planetarium.GetUniversalTime() : 0.0;
            string vesselKey = pv != null ? pv.vesselID.ToString() : (dialog.GetInstanceID().ToString());
            if (!MC3LedgerService.TryClaimStockRecovery(vesselKey, ut))
                return;

            string name = pv != null && !string.IsNullOrEmpty(pv.vesselName) ? pv.vesselName : "Recovered Vessel";
            double pct = Math.Max(0.0, Math.Min(100.0, recoveryFactor * 100.0));
            double gross = recoveryFactor > 0.0001f ? dialog.fundsEarned / recoveryFactor : dialog.fundsEarned;

            MC3Api.NotifyStageRecovered(new StageRecoveryRefundInfo
            {
                VesselName = name,
                StageName = name,
                RecoveredFunds = dialog.fundsEarned,
                GrossValue = gross,
                RecoveryPercent = pct,
                RecoveryMethod = "StockRecovery",
                IsStockRecovery = true,
                UT = ut,
                DistanceKm = 0.0
            });
        }
        #endregion
    }

    // Instantiated per scene (SPACECENTER, FLIGHT, EDITOR) by MissionControllerData ScenarioModule.
    public partial class MissionControllerEC : MonoBehaviour
    {
        #region Types + variables
        public static List<RepairPanel> RepairUIParts = new List<RepairPanel>();

        internal static ToolbarControl toolbarControl_MCEButton;
        internal static ToolbarControl toolbarControl_MCEFlight;
        internal static ToolbarControl toolbarControl_MCEEditor;
#if MC3_DEV
        // MC3-REVIEW: dev-only toolbar button for the test menu (compiled out of Release builds).
        internal static ToolbarControl toolbarControl_MCEDev;
#endif

        private int id = new System.Random().Next(int.MaxValue);
        // Special thanks to Magico13 Of Kerbal Construction Time for showing me how to Get Scenario Persistance.
        public static AssemblyName assemblyName;
        public static String versionCode;

        public static GUIStyle StyleBold, styleBlueBold, styleGreenBold;
        internal static BodySelection bodySelWin;

        Settings settings = new Settings("Config.cfg");
        private bool isSceneController;
        #endregion
#region Start/Awake/Instance Stuff
        void Start()
        {
            if (!isSceneController)
                return;

            Log.Info("MissionControllerEC.Start()");
            MC3ContractPayoutTracker.TryAutoBackfillFinishedContracts();

            if (HighLogic.CurrentGame == null)
                return;
            ProtoScenarioModule scenario = HighLogic.CurrentGame.scenarios.Find(s => s.moduleName == typeof(MissionControllerData).Name);
            if (scenario == null)
            {
                try
                {
                    HighLogic.CurrentGame.AddProtoScenarioModule(typeof(MissionControllerData), new GameScenes[] { GameScenes.FLIGHT, GameScenes.SPACECENTER, GameScenes.EDITOR, GameScenes.TRACKSTATION });
                    Debug.LogWarning("[MCE] Adding InternalModule scenario to game '" + HighLogic.CurrentGame.Title + "'");
                    // the game will add this scenario to the appropriate persistent file on save from now on
                }
                catch (ArgumentException ae)
                {
                    Debug.LogException(ae);
                }
                catch
                {
                    Debug.LogWarning("[MCE] Unknown failure while adding scenario.");
                }
            }
            else
            {
                if (!scenario.targetScenes.Contains(GameScenes.SPACECENTER))
                    scenario.targetScenes.Add(GameScenes.SPACECENTER);
                if (!scenario.targetScenes.Contains(GameScenes.FLIGHT))
                    scenario.targetScenes.Add(GameScenes.FLIGHT);
                if (!scenario.targetScenes.Contains(GameScenes.EDITOR))
                    scenario.targetScenes.Add(GameScenes.EDITOR);
                if (!scenario.targetScenes.Contains(GameScenes.TRACKSTATION))
                    scenario.targetScenes.Add(GameScenes.TRACKSTATION);
            }

            KACWrapper.InitKACWrapper();
            if (KACWrapper.APIReady)
            {
                //MCE KACWrapper Loaded
                Debug.Log(KACWrapper.KAC.Alarms.Count);
            }
            KACHelper.OnSceneStart();

            RevertWindow.ApplyPendingChargeIfNeeded();
            if (HighLogic.LoadedSceneIsFlight)
                StageRecoveryEngine.ResetFlightTracking();
        }

        public void Awake()
        {
            // RepairUICanvas adds MissionControllerEC solely for UI drag callbacks; only the ScenarioModule instance owns scene state & toolbar buttons.
            isSceneController = GetComponent<MissionControllerData>() != null;
            if (!isSceneController)
                return;

            assemblyName = Assembly.GetExecutingAssembly().GetName();
            versionCode = assemblyName.Version.Major.ToString() + assemblyName.Version.Minor.ToString();
            loadFiles();
            GameEvents.Contract.onContractsLoaded.Add(this.onContractLoaded);
            GameEvents.Contract.onAccepted.Add(this.OnContractAccepted);
            GameEvents.Contract.onDeclined.Add(this.OnContractFilterRefresh);
            GameEvents.Contract.onCompleted.Add(this.OnContractCompleted);
            GameEvents.Contract.onParameterChange.Add(this.OnContractParameterChange);
            GameEvents.Contract.onCancelled.Add(this.OnContractFilterRefresh);
            GameEvents.Contract.onFailed.Add(this.OnContractFilterRefresh);
            GameEvents.OnGameSettingsApplied.Add(this.OnGameSettingsApplied);
            GameEvents.onVesselWillDestroy.Add(this.OnVesselWillDestroy);
            GameEvents.onVesselUnloaded.Add(this.OnVesselUnloaded);
            GameEvents.onVesselRecovered.Add(this.OnVesselRecovered);
            GameEvents.onVesselTerminated.Add(this.OnVesselTerminated);
            GameEvents.onPartDie.Add(this.OnPartDie);
            GameEvents.onVesselCreate.Add(this.OnVesselCreate);
            GameEvents.onLaunch.Add(this.OnVesselLaunched);
            getSupplyList(false);
            MceCreateButtons();
            Log.Info("MCE MissionControllerEC Main Awake called");
            //this creates a callback so that whenever the scene is changed we can destroy the UI
            GameEvents.onGameSceneSwitchRequested.Add(OnRepairSceneChange);
            GameEvents.onGameSceneLoadRequested.Add(OnGameSceneLoadRequested);
        }

        private void Update()
        {
            if (!isSceneController)
                return;

            KACHelper.FlushPendingStockAlarms();
            MCEParameters.ContractTimerUI.TickNonFlightTimers();
        }

        private void OnGameSettingsApplied()
        {
            ContractFilterManager.SyncFromDifficultySettings();
            ContractFilterManager.ApplyFilters();
        }

        private void OnContractAccepted(Contracts.Contract contract)
        {
            KACHelper.CreateStockContractDeadlineAlarm(contract);
            MC3ContractPayoutTracker.RecordContractAccepted(contract);
        }

        // MC3-REVIEW: Re-apply contract filters and clean up any Stock Alarm Clock reminders when a contract leaves the board.
        private void OnContractFilterRefresh(Contracts.Contract contract)
        {
            KACHelper.RemoveStockContractAlarms(contract);
            ContractFilterManager.ApplyFilters();
        }

        private void OnContractCompleted(Contracts.Contract contract)
        {
            MC3TelemetryTracker.OnContractCompleted(contract);
            MC3ContractPayoutTracker.RecordContractCompleted(contract);
            OnContractFilterRefresh(contract);
        }

        private void OnContractParameterChange(Contracts.Contract contract, Contracts.ContractParameter parameter)
        {
            MC3ContractPayoutTracker.RecordParameterCompleted(contract, parameter);
        }

        private void OnVesselRecovered(ProtoVessel pv, bool quick)
        {
            if (pv != null && pv.vesselRef != null)
                StageRecoveryEngine.MarkVesselIgnored(pv.vesselRef);
        }

        private void OnVesselTerminated(ProtoVessel pv)
        {
            if (pv != null && pv.vesselRef != null)
                StageRecoveryEngine.MarkVesselIgnored(pv.vesselRef);
        }

        private void OnPartDie(Part part)
        {
            StageRecoveryEngine.OnPartDied(part);
        }

        private void OnVesselCreate(Vessel vessel)
        {
            StageRecoveryEngine.OnVesselCreated(vessel);
        }

        private void OnVesselLaunched(EventReport report)
        {
            Vessel v = FlightGlobals.ActiveVessel ?? (report != null && report.origin != null ? report.origin.vessel : null);
            StageRecoveryEngine.RecordLaunch(v);
            MC3TelemetryTracker.RecordVesselLaunch(v);
        }

        private void OnVesselWillDestroy(Vessel vessel)
        {
            StageRecoveryEngine.TryProcessDestroyedVessel(vessel);
        }

        private void OnVesselUnloaded(Vessel vessel)
        {
            StageRecoveryEngine.TryProcessOrbitalStageUnload(vessel);
        }

        private void OnGameSceneLoadRequested(GameScenes scene)
        {
            if (HighLogic.LoadedSceneIsFlight && scene != GameScenes.FLIGHT)
                StageRecoveryEngine.ProcessSuborbitalStagesOnSceneExit();
        }
#endregion
#region GUI Events
        //If we don't get rid of the UI, it'll stay where it is indefinitely.  So, every time the scene is changed, we need to get rid of it.
        void OnRepairSceneChange(GameEvents.FromToAction<GameScenes, GameScenes> fromToScenes)
        {
            if (PopUpGUI.RepairMiniGameWindow.IsOpen)
            {
                RepairUIDestroy();
            }
        }

        public static void RepairUIDestroy()
        {
            PopUpGUI.RepairMiniGameWindow.Close();
            foreach (RepairPanel thisPart in RepairUIParts)
            {
                if (thisPart != null)
                    thisPart.openUI = false;
            }
        }
#endregion
#region GuiShow Codes
        public static void RepairShowGUI(RepairPanel panel = null)
        {
            PopUpGUI.RepairMiniGameWindow.Open(panel);
        }

        public static void RepairUpdateText(string message)
        {
            PopUpGUI.RepairMiniGameWindow.UpdateStatus(message);
        }
#endregion
        void OnDestroy()
        {
            if (!isSceneController)
                return;

            Log.Info("MissionControllerEC.OnDestroy");
            KACHelper.OnSceneSwitch();
            GameEvents.Contract.onContractsLoaded.Remove(this.onContractLoaded);
            GameEvents.Contract.onAccepted.Remove(this.OnContractAccepted);
            GameEvents.Contract.onDeclined.Remove(this.OnContractFilterRefresh);
            GameEvents.Contract.onCompleted.Remove(this.OnContractCompleted);
            GameEvents.Contract.onParameterChange.Remove(this.OnContractParameterChange);
            GameEvents.Contract.onCancelled.Remove(this.OnContractFilterRefresh);
            GameEvents.Contract.onFailed.Remove(this.OnContractFilterRefresh);
            GameEvents.OnGameSettingsApplied.Remove(this.OnGameSettingsApplied);
            GameEvents.onVesselWillDestroy.Remove(this.OnVesselWillDestroy);
            GameEvents.onVesselUnloaded.Remove(this.OnVesselUnloaded);
            GameEvents.onVesselRecovered.Remove(this.OnVesselRecovered);
            GameEvents.onVesselTerminated.Remove(this.OnVesselTerminated);
            GameEvents.onPartDie.Remove(this.OnPartDie);
            GameEvents.onVesselCreate.Remove(this.OnVesselCreate);
            GameEvents.onLaunch.Remove(this.OnVesselLaunched);
            GameEvents.onGameSceneSwitchRequested.Remove(OnRepairSceneChange);
            GameEvents.onGameSceneLoadRequested.Remove(OnGameSceneLoadRequested);

            MceDestroyButtons();
            ContractBuilderWindow.Close();
            RevertWindow.Close();
            SatelliteCoreWindow.Close();
            StageRecoveryEditorWindow.Close();
            BodySelection.CloseIfOpen();
            PopUpGUI.RepairMiniGameWindow.Close();
        }
    }

    public class RepairPanel : PartModule
    {
#region variables
        [KSPField]
        string DoorAnimation = "mceanim";

        [KSPField(isPersistant = false)]
        public static bool repair = false;

        [KSPField(isPersistant = true)]
        public double currentRepair = 1;

        [KSPField(isPersistant = true)]
        public static string vesselId = "Test";

        [KSPField(isPersistant = true)]
        public static string vesselName = "TestName";

        // Bug fix — Lesson learned: Vessel.id changes when a tug docks or Klaw-grabs the target craft;
        // tracking the repaired part's immutable flightID lets RepairPanelPartCheck match the exact panel.
        public static uint repairedFlightId = 0;

        [KSPField(isPersistant = false)]
        public double repairRate = 1;

        public bool startrepair = false;

        public bool openUI = false;

        private const string EvaRepairKitPartName = "evaRepairKit";

        private bool RepairGamewin = false, GameSlider1 = false, GameSlider2 = false, GameSlider3 = false;
        private int GameSwitchChange;
        public Animation GetDeployDoorAnim
        {
            get
            {
                return part.FindModelAnimators(DoorAnimation)[0];
            }
        }

        private void PlayOpenAnimation(int speed, float time)
        {
            print("Opening");
            GetDeployDoorAnim[DoorAnimation].speed = speed;
            GetDeployDoorAnim[DoorAnimation].normalizedTime = time;
            GetDeployDoorAnim.Play(DoorAnimation);
        }

        [KSPField(guiName = "Battery Coolant", guiActiveEditor = false, guiActive = false, isPersistant = true),
        UI_ProgressBar(minValue = 0f, maxValue = 1f, scene = UI_Scene.All)]
        public float PartUICoolSlider = 0.0f;

        [KSPField(guiName = "Air Pressure Purge", guiActiveEditor = false, guiActive = false, isPersistant = true),
        UI_ProgressBar(minValue = 0f, maxValue = 1f, scene = UI_Scene.All)]
        public float PartUICoolSlider2 = 0.0f;

        [KSPField(guiName = "HMI Reset", guiActiveEditor = false, guiActive = false, isPersistant = true),
        UI_ProgressBar(minValue = 0f, maxValue = 1f, scene = UI_Scene.All)]
        public float PartUICoolSlider3 = 0.0f;

        [KSPField(isPersistant = true, guiActive = true, guiName = "Ready To Repair")]
        public static bool readyRep = false;

#endregion
#region Methods

        [KSPEvent(externalToEVAOnly = true, unfocusedRange = 4f, guiActiveUnfocused = true, guiIcon = "Engineer CheckSystems", guiName = "Engineer CheckSystems", active = false)]
        public void CheckSystems()
        {
            if (FlightGlobals.ActiveVessel == null)
                return;

            List<ProtoCrewMember> protoCrewMembers = FlightGlobals.ActiveVessel.GetVesselCrew();
            bool hasEngineer = protoCrewMembers != null && protoCrewMembers.Any(c =>
                c != null && c.experienceTrait != null && c.experienceTrait.Effects != null &&
                c.experienceTrait.Effects.Any(exp => exp.ToString() == "Experience.Effects.RepairSkill"));

            if (hasEngineer)
            {
                Log.Info("Current kerbal is a Engineer you have passed");
                readyRep = true;
                Log.Info("Vessel Id For PartModule is " + vesselId + " Name is " + vesselName);
                ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000250"), 15f);          // #autoLOC_MissionController2_1000250 = Your engineer has Prepared the vessel for Repair Open the panel, Then conduct the repair
                if (GameSlider2)
                    MissionControllerEC.RepairUpdateText("Purge Air System");
                if (GameSlider1)
                    MissionControllerEC.RepairUpdateText("Purge Battery Coolant");
                if (GameSlider3)
                    MissionControllerEC.RepairUpdateText("Reset The HMI");
            }
            else
            {
                Log.Info("Current kerbal is NOT an Engineer you don't pass... Bad boy!");
                ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000251"), 15f);      // #autoLOC_MissionController2_1000251 = You need an Engineer to fix this Vessel!
            }
        }

        // =========================================================================
        // EVA Repair Kit Inventory Helpers
        // =========================================================================

        /// <summary>
        /// Returns how many stock EVA Repair Kits the active EVA Kerbal is carrying.
        /// </summary>
        internal int GetEvaRepairKitCount()
        {
            Vessel active = FlightGlobals.ActiveVessel;
            if (active == null || !active.isEVA)
                return 0;

            List<ModuleInventoryPart> inventories = active.FindPartModulesImplementing<ModuleInventoryPart>();
            if (inventories == null)
                return 0;

            int total = 0;
            for (int i = 0; i < inventories.Count; i++)
            {
                if (inventories[i] != null)
                    total += inventories[i].TotalAmountOfPartStored(EvaRepairKitPartName);
            }
            return total;
        }

        /// <summary>
        /// Attempts to consume 1 stock EVA Repair Kit from the active EVA Kerbal's inventory.
        /// </summary>
        private bool TryConsumeEvaRepairKit()
        {
            Vessel active = FlightGlobals.ActiveVessel;
            if (active == null || !active.isEVA)
                return false;

            List<ModuleInventoryPart> inventories = active.FindPartModulesImplementing<ModuleInventoryPart>();
            if (inventories == null)
                return false;

            for (int i = 0; i < inventories.Count; i++)
            {
                ModuleInventoryPart inv = inventories[i];
                if (inv != null && inv.TotalAmountOfPartStored(EvaRepairKitPartName) >= 1)
                {
                    // KSP's RemoveNPartsFromInventory handles stack decrement and plays the inventory sound.
                    return inv.RemoveNPartsFromInventory(EvaRepairKitPartName, 1, true);
                }
            }
            return false;
        }

        [KSPEvent(externalToEVAOnly = true, unfocusedRange = 4f, guiActiveUnfocused = true, guiName = "Start Repairs", active = false)]
        public void EnableRepair()
        {
            if (!readyRep || currentRepair <= 0)
            {
                ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000253"), 5f);		// #autoLOC_MissionController2_1000253 = You need an Engineer class kerbal to conduct this repair!
                MissionControllerEC.RepairUpdateText("Run Test Systems (Engineer) first.");
                return;
            }

            if (!RepairGamewin)
            {
                ScreenMessages.PostScreenMessage("Complete the diagnostic slider (100%) before completing repairs.", 5f);
                MissionControllerEC.RepairUpdateText("Slide the requested system to 100% first.");
                return;
            }

            if (!TryConsumeEvaRepairKit())
            {
                ScreenMessages.PostScreenMessage("You need at least 1 EVA Repair Kit in your Engineer's EVA inventory!", 8f);
                MissionControllerEC.RepairUpdateText("Missing EVA Repair Kit in EVA inventory!");
                return;
            }

            repair = true;
            repairedFlightId = this.part != null ? this.part.flightID : 0u;
            Log.Info("repairEnabled (1 evaRepairKit consumed, flightID=" + repairedFlightId + ")");
            ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000252"), 5f);		// #autoLOC_MissionController2_1000252 = Your engineer has repaired this vessel.  Good job!
            readyRep = false;
            MissionControllerEC.RepairUpdateText("Repair Complete!!");
        }

        [KSPEvent(externalToEVAOnly = true, unfocusedRange = 4f, guiActiveUnfocused = true, guiName = "Open Door", active = true, guiActiveEditor = false)]
        public void OpenDoor()
        {
            vesselId = this.part.vessel.id.ToString();
            repairedFlightId = 0;
            Log.Info(vesselId.ToString());
            vesselName = this.part.vessel.name;
            Log.Info(vesselName.ToString());
            Log.Info("Vessel Name and ID Got Past This point");
            Events["OpenDoor"].active = false;
            Events["EnableRepair"].active = true;
            Events["closeDoor"].active = true;
            Events["CheckSystems"].active = true;
            if (!PopUpGUI.RepairMiniGameWindow.IsOpen)
            {
                MissionControllerEC.RepairShowGUI(this);
                PlayOpenAnimation(1, 0);
                openUI = true;
                MissionControllerEC.RepairUpdateText("Press Test Systems");
            }
            else
            {
                MissionControllerEC.RepairUIDestroy();
                PlayOpenAnimation(-1, 1);
                openUI = false;
                MissionControllerEC.RepairUpdateText("Press Test Systems");
            }
        }

        [KSPEvent(externalToEVAOnly = true, unfocusedRange = 4f, guiActiveUnfocused = true, guiName = "Close Door", active = false, guiActiveEditor = false)]
        public void closeDoor()
        {
            Events["OpenDoor"].active = true;
            Events["EnableRepair"].active = false;
            Events["closeDoor"].active = false;
            Events["CheckSystems"].active = false;
            if (!PopUpGUI.RepairMiniGameWindow.IsOpen && RepairGamewin)
            {
                MissionControllerEC.RepairShowGUI(this);
                PlayOpenAnimation(1, 0);
                openUI = true;
                PartUICoolSlider2 = 0;
                MissionControllerEC.RepairUpdateText("Press Test Systems.");
            }
            else
            {
                MissionControllerEC.RepairUIDestroy();
                PlayOpenAnimation(-1, 1);
                openUI = false;
                MissionControllerEC.RepairUpdateText("Press Test Systems..");
            }
        }

        private void GameSwitch()
        {
            switch (GameSwitchChange)
            {
                case 1:
                    GameSlider1 = true;
                    GameSlider2 = false;
                    GameSlider3 = false;
                    break;
                case 2:
                    GameSlider2 = true;
                    GameSlider1 = false;
                    GameSlider3 = false;
                    break;
                case 3:
                    GameSlider3 = true;
                    GameSlider2 = false;
                    GameSlider1 = false;
                    break;
                default:
                    GameSlider1 = false;
                    GameSlider2 = false;
                    GameSlider3 = false;
                    break;

            }
        }

#endregion
#region OnStart + Fixed Stuff
        public override void OnStart(PartModule.StartState state)
        {
            this.part.force_activate();
            GameSwitchChange = Tools.RandomNumber(1, 4);
            GameSwitch();
        }

        public void FixedUpdate()
        {
            if (PopUpGUI.RepairMiniGameWindow.IsOpen)
            {
                Events["OpenDoor"].active = false;
                Events["closeDoor"].active = true;
            }
            else
            {
                Events["OpenDoor"].active = true;
                Events["closeDoor"].active = false;
                return;
            }

            // Bug fix — Lesson learned: Only announce "Ready! Click Complete Repair" on the transition
            // into the ready state so FixedUpdate does not overwrite "Repair Complete!!" or error
            // messages ("Missing EVA Repair Kit...", "Run Test Systems...") on every physics tick.
            bool sliderReady =
                (PartUICoolSlider >= 0.999f && GameSlider1) ||
                (PartUICoolSlider2 >= 0.999f && GameSlider2) ||
                (PartUICoolSlider3 >= 0.999f && GameSlider3);

            if (sliderReady && !RepairGamewin)
                MissionControllerEC.RepairUpdateText("Ready! Click Complete Repair");

            RepairGamewin = sliderReady;
        }

        private void OnDestroy()
        {
            if (openUI)
                PopUpGUI.RepairMiniGameWindow.Close();
        }
#endregion
    }

    public class MCESatelliteCore : PartModule
    {
        public static readonly string[] SattypeList = { "Communication", "Navigation", "Weather", "Research" };

        public static string GroundStationLockedText = "Not Needed";

        [KSPField(isPersistant = true, guiActive = false)]
        public int sattypenumber = 0;

        [KSPField(isPersistant = true, guiActive = true, guiName = "MC Data Locked")]
        public bool dataLocked = false;

        public bool haveAnimation = false;
        public string animationName = "None";

        [KSPField(guiName = "MC Satellite Panel", guiActiveEditor = true, guiActive = true, isPersistant = false),
        UI_Toggle(controlEnabled = true, disabledText = "Closed", enabledText = "Open", invertButton = false, scene = UI_Scene.All)]
        public bool openSatUI = false;

        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "MC Satellite Type")]
        public string satTypeDisplay = "Communication";

        [KSPField(isPersistant = true, guiActive = false)]
        public float frequencyModulation = 1f;

        [KSPField(isPersistant = true, guiActive = false)]
        public float moduleTypeChange = 1f;

        public bool AreControlsLocked
        {
            get
            {
                if (dataLocked)
                    return true;
                if (HighLogic.LoadedSceneIsEditor)
                    return false;
                Vessel v = vessel != null ? vessel : FlightGlobals.ActiveVessel;
                return v == null || v.situation != Vessel.Situations.PRELAUNCH;
            }
        }

        private void PlaySatelliteCoreAnimation(int speed, float time)
        {
            if (part == null || string.IsNullOrEmpty(animationName) || animationName == "None")
                return;

            Animation[] anims = part.FindModelAnimators(animationName);
            if (anims == null || anims.Length == 0 || anims[0] == null || anims[0][animationName] == null)
                return;

            Log.Info("Running animation for MCESatelliteCore");
            anims[0][animationName].speed = speed;
            anims[0][animationName].normalizedTime = time;
            anims[0].Play(animationName);
        }

        public void RefreshDisplay()
        {
            sattypenumber = Mathf.Clamp(sattypenumber, 0, SattypeList.Length - 1);
            frequencyModulation = Mathf.Clamp((float)Math.Round(frequencyModulation, 1), 1f, 50f);
            satTypeDisplay = SattypeList[sattypenumber];
        }

        public void AdjustFrequency(float delta)
        {
            if (dataLocked)
                return;

            frequencyModulation = Mathf.Clamp((float)Math.Round(frequencyModulation + delta, 1), 1f, 50f);
            if (HighLogic.LoadedSceneIsFlight)
                MCEParameters.GroundStationPostion.SetActiveFrequency(frequencyModulation);
        }

        public void StepSatelliteType(int delta)
        {
            if (AreControlsLocked)
            {
                ScreenMessages.PostScreenMessage(
                    dataLocked
                        ? Localizer.Format("#autoLOC_MissionController2_1000242")
                        : "Vessel has launched — Satellite Type is now locked!",
                    10f);
                return;
            }

            sattypenumber = Tools.CycleIndex(sattypenumber, delta, SattypeList.Length);
            RefreshDisplay();
        }

        public void ApplyContractTarget(string targetType, float targetFreq)
        {
            if (dataLocked)
            {
                ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000242"), 10f);
                return;
            }

            frequencyModulation = Mathf.Clamp((float)Math.Round(targetFreq, 1), 1f, 50f);
            if (HighLogic.LoadedSceneIsFlight)
                MCEParameters.GroundStationPostion.SetActiveFrequency(frequencyModulation);

            int typeIdx = Array.FindIndex(SattypeList, t => string.Equals(t, targetType, StringComparison.OrdinalIgnoreCase));
            if (!AreControlsLocked && typeIdx >= 0)
            {
                sattypenumber = typeIdx;
                RefreshDisplay();
            }
            else if (AreControlsLocked && !string.Equals(satTypeDisplay, targetType, StringComparison.OrdinalIgnoreCase))
            {
                ScreenMessages.PostScreenMessage("Frequency synced, but Satellite Type locked at launch.", 8f);
            }
        }

        public void TryTransmitData()
        {
            if (dataLocked)
            {
                ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000242"), 10f);
                return;
            }

            Vessel active = vessel != null ? vessel : FlightGlobals.ActiveVessel;
            if (!HighLogic.LoadedSceneIsFlight || active == null || active.situation != Vessel.Situations.ORBITING)
            {
                ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000243"), 10f);
                return;
            }

            RefreshDisplay();
            MCEParameters.GroundStationPostion.SetActiveFrequency(frequencyModulation);
            MCEParameters.satelliteCoreCheck.SubmitPacket(satTypeDisplay, moduleTypeChange, frequencyModulation);

            dataLocked = true;
            openSatUI = false;
            GroundStationLockedText = "Not Needed";

            ScreenMessages.PostScreenMessage(Localizer.Format("#autoLOC_MissionController2_1000241"), 10f);
            if (haveAnimation)
            {
                PlaySatelliteCoreAnimation(1, 0);
                PlaySatelliteCoreAnimation(-1, 1);
            }

            SatelliteCoreWindow.Close();
        }

        public override void OnStart(PartModule.StartState state)
        {
            GroundStationLockedText = "Not Needed";
            int cfgTypeIdx = Array.IndexOf(SattypeList, satTypeDisplay);
            if (cfgTypeIdx >= 0)
                sattypenumber = cfgTypeIdx;

            RefreshDisplay();
            openSatUI = SatelliteCoreWindow.CurrentTarget == this && !dataLocked;

            BaseField toggleField = Fields[nameof(openSatUI)];
            if (toggleField != null)
            {
                if (toggleField.uiControlEditor != null)
                    toggleField.uiControlEditor.onFieldChanged = OnOpenSatUiToggled;
                if (toggleField.uiControlFlight != null)
                    toggleField.uiControlFlight.onFieldChanged = OnOpenSatUiToggled;
            }
        }

        private void OnOpenSatUiToggled(BaseField field, object oldValue)
        {
            if (dataLocked)
            {
                openSatUI = false;
                ScreenMessages.PostScreenMessage("You Are Locked Out Of This System. Mission Controlled Locked", 10f);
                return;
            }

            if (openSatUI)
            {
                SatelliteCoreWindow.Open(this);
            }
            else if (SatelliteCoreWindow.CurrentTarget == this)
            {
                SatelliteCoreWindow.Close();
            }
        }

        public override void OnUpdate()
        {
            bool shouldBeOpen = SatelliteCoreWindow.CurrentTarget == this && !dataLocked;
            if (openSatUI != shouldBeOpen)
                openSatUI = shouldBeOpen;

            if (shouldBeOpen && HighLogic.LoadedSceneIsFlight)
                MCEParameters.GroundStationPostion.SetActiveFrequency(frequencyModulation);
        }
    }

    public class MCE_DataStorage : ConfigNodeStorage
    {
        [Persistent] public bool ComSatOn = false;

        [Persistent] public string supplyVesselName = "None";
        [Persistent] public string supplyVesselId = "none";
        [Persistent] public string supplyResource = "none";
        [Persistent] public string supplyContractName = "none";
        [Persistent] public int supplybodyIDX;
        [Persistent] public bool supplyContractOn = false;
        [Persistent] public double supplyResAmount = 0;

        [Persistent] public int LandingOrbitCrew;
        [Persistent] public string LandingOrbitDescription = "Place Title Here";
        [Persistent] public int LandingOrbitIDX;
        [Persistent] public string LandingOrbitName = "Title Here";
        [Persistent] public bool isOrbitLanding = false;
        [Persistent] public bool OrbitLandingOn = false;
        [Persistent] public bool OrbitCiviliansOn = false;
        [Persistent] public int LandingOrbitCivilians = 0;

        [Persistent] public string crewtransfername = "crew transfer";
        [Persistent] public string crewvesname = "none";
        [Persistent] public string crewvesId = "none";
        [Persistent] public int crewamount = 0;
        [Persistent] public double crewtime = 0;
        [Persistent] public int crewbodyIDX = 0;
        [Persistent] public bool crewcontracton = false;
        [Persistent] public bool crewCiviliansOn = false;
        [Persistent] public string transfercrewDesc = "Place Description Here";
        [Persistent] public int transferTouristAmount = 0;
        [Persistent] public int crewtransferMode = 0;

        [Persistent] public bool noOrbitalContract = false;
        [Persistent] public bool noLandingContract = false;
        [Persistent] public bool noSatelliteContract = false;
        [Persistent] public bool noRepairContract = false;
        [Persistent] public bool noOrbitalPeriodContract = false;
        [Persistent] public bool noHistoricContracts = false;
        [Persistent] public bool noCivilianContracts = false;

        [Persistent] internal bool com_Sat_Start_Building = false;
        [Persistent] internal double com_Sat_maxOrbP = 70000;
        [Persistent] internal double com_Sat_minOrbP = 0;
        [Persistent] internal string com_Sat_contractName = "Deliever COMSAT Satellite";
        [Persistent] internal int com_Sat_bodyNumber = 1;
        [Persistent] internal bool hardcoreOn = true;

        [Persistent] public bool BuildSpaceStationOn = false;
        [Persistent] public int BuildSpaceStationIDX = 1;
        [Persistent] public int BuildSpaceStationCrewAmount = 4;
        [Persistent] public string BuildSpaceStationName = "Orbital Station Construction";
        [Persistent] public string BuildSpaceStationDesc = "Construct and place a new space station into orbit around the target body with sufficient crew capacity.";
        [Persistent] public bool BuildStationExpandMode = false;
        [Persistent] public string BuildStationTargetVesselId = string.Empty;
        [Persistent] public string BuildStationTargetVesselName = "None Selected";
        [Persistent] public int BuildStationExpandCrewSeats = 2;
        [Persistent] public int BuildStationExpandSolarCount = 0;
        [Persistent] public int BuildStationExpandEcCapacity = 0;
        [Persistent] public int BuildStationExpandDockingPorts = 1;
        [Persistent] public int BuildStationExpandFuelCapacity = 0;
        [Persistent] public int BuildStationExpandSpecialty = 0;

        [Persistent] public bool SampleReturnOn = false;
        [Persistent] public bool SampleReturnAutomated = false;
        [Persistent] public int SampleReturnBodyIDX = 2;
        [Persistent] public int SampleReturnCrew = 1;
        [Persistent] public string SampleReturnName = "Mun Sample Return";
        [Persistent] public string SampleReturnDesc = "Land on the target body, collect surface science/samples, and return safely to Kerbin.";

        [Persistent] internal double savedroverLat = 0;
        [Persistent] internal double savedroverlong = 0;
        [Persistent] internal bool roverislanded = false;
        [Persistent] internal string roversName = "Rover Name";
        [Persistent] internal int roverBody = 6;

        [Persistent] internal string satConDescript = "Place Contract Description Here";
        [Persistent] internal string ResourceTransferConDescript = "Place Contract Description Here";

        public override void OnDecodeFromConfigNode()
        {
            SaveInfo.SatelliteConDesc = satConDescript;
            SaveInfo.ResourceTransferConDesc = ResourceTransferConDescript;
            SaveInfo.SatContractReady = ComSatOn;
            SaveInfo.ComSatContractOn = com_Sat_Start_Building;
            SaveInfo.comSatmaxOrbital = com_Sat_maxOrbP;
            SaveInfo.comSatminOrbital = com_Sat_minOrbP;
            SaveInfo.ComSatContractName = com_Sat_contractName;
            SaveInfo.comSatBodyName = com_Sat_bodyNumber;

            SaveInfo.crewContractOn = crewcontracton;
            SaveInfo.crewAmount = crewamount;
            SaveInfo.crewBodyIDX = crewbodyIDX;
            SaveInfo.crewTime = crewtime;
            SaveInfo.crewTransferName = crewtransfername;
            SaveInfo.crewVesid = crewvesId;
            SaveInfo.crewVesName = crewvesname;
            SaveInfo.TransferCrewDesc = transfercrewDesc;
            SaveInfo.transferTouristTrue = crewCiviliansOn;
            SaveInfo.transferTouristAmount = transferTouristAmount;
            int clampedCrewMode = Math.Max(0, Math.Min(2, crewtransferMode));
            SaveInfo.crewTransferMode = (SaveInfo.CrewTransferMode)clampedCrewMode;

            SaveInfo.SupplyVesName = supplyVesselName;
            SaveInfo.SupplyVesId = supplyVesselId;
            SaveInfo.ResourceName = supplyResource;
            SaveInfo.SupplyContractName = supplyContractName;
            SaveInfo.SupplyBodyIDX = supplybodyIDX;
            SaveInfo.supplyContractOn = supplyContractOn;
            SaveInfo.supplyAmount = supplyResAmount;

            SaveInfo.LandingOrbitCrew = LandingOrbitCrew;
            SaveInfo.LandingOrbitDesc = LandingOrbitDescription;
            SaveInfo.LandingOrbitIDX = LandingOrbitIDX;
            SaveInfo.LandingOrbitName = LandingOrbitName;
            SaveInfo.IsOrbitOrLanding = isOrbitLanding;
            SaveInfo.OrbitLandingOn = OrbitLandingOn;
            SaveInfo.OrbitAllowCivs = OrbitCiviliansOn;
            SaveInfo.LandingOrbitCivilians = LandingOrbitCivilians;

            SaveInfo.BuildSpaceStationOn = BuildSpaceStationOn;
            SaveInfo.BuildSpaceStationIDX = BuildSpaceStationIDX;
            SaveInfo.BuildSpaceStationCrewAmount = BuildSpaceStationCrewAmount;
            SaveInfo.BuildSpaceStationName = BuildSpaceStationName;
            SaveInfo.BuildSpaceStationDesc = BuildSpaceStationDesc;
            SaveInfo.BuildStationExpandMode = BuildStationExpandMode;
            SaveInfo.BuildStationTargetVesselId = BuildStationTargetVesselId ?? string.Empty;
            SaveInfo.BuildStationTargetVesselName = BuildStationTargetVesselName ?? "None Selected";
            SaveInfo.BuildStationExpandCrewSeats = BuildStationExpandCrewSeats;
            SaveInfo.BuildStationExpandSolarCount = BuildStationExpandSolarCount;
            SaveInfo.BuildStationExpandEcCapacity = BuildStationExpandEcCapacity;
            SaveInfo.BuildStationExpandDockingPorts = BuildStationExpandDockingPorts;
            SaveInfo.BuildStationExpandFuelCapacity = BuildStationExpandFuelCapacity;
            int clampedSpec = Math.Max(0, Math.Min(3, BuildStationExpandSpecialty));
            SaveInfo.BuildStationExpandSpecialty = (SaveInfo.StationSpecialtyType)clampedSpec;

            SaveInfo.SampleReturnOn = SampleReturnOn;
            SaveInfo.SampleReturnAutomated = SampleReturnAutomated;
            SaveInfo.SampleReturnBodyIDX = SampleReturnBodyIDX;
            SaveInfo.SampleReturnCrew = SampleReturnCrew;
            SaveInfo.SampleReturnName = SampleReturnName;
            SaveInfo.SampleReturnDesc = SampleReturnDesc;

            SaveInfo.EnsureComSatDefaults();
            SaveInfo.EnsureLandingOrbitDefaults();
            SaveInfo.EnsureBuildSpaceStationDefaults();
            SaveInfo.EnsureCrewTransferDefaults();
            SaveInfo.EnsureResourceSupplyDefaults();
            SaveInfo.EnsureSampleReturnDefaults();

            SaveInfo.SavedRoverLat = savedroverLat;
            SaveInfo.savedRoverLong = savedroverlong;
            SaveInfo.RoverLanded = roverislanded;
            SaveInfo.RoverName = roversName;
            SaveInfo.RoverBody = roverBody;
        }

        public override void OnEncodeToConfigNode()
        {
            satConDescript = SaveInfo.SatelliteConDesc;
            ResourceTransferConDescript = SaveInfo.ResourceTransferConDesc;
            ComSatOn = SaveInfo.SatContractReady;

            com_Sat_Start_Building = SaveInfo.ComSatContractOn;
            com_Sat_maxOrbP = SaveInfo.comSatmaxOrbital;
            com_Sat_minOrbP = SaveInfo.comSatminOrbital;
            com_Sat_contractName = SaveInfo.ComSatContractName;
            com_Sat_bodyNumber = SaveInfo.comSatBodyName;

            crewcontracton = SaveInfo.crewContractOn;
            crewamount = SaveInfo.crewAmount;
            crewbodyIDX = SaveInfo.crewBodyIDX;
            crewtime = SaveInfo.crewTime;
            crewtransfername = SaveInfo.crewTransferName;
            crewvesId = SaveInfo.crewVesid;
            crewvesname = SaveInfo.crewVesName;
            crewCiviliansOn = SaveInfo.transferTouristTrue;
            transfercrewDesc = SaveInfo.TransferCrewDesc;
            transferTouristAmount = SaveInfo.transferTouristAmount;
            crewtransferMode = (int)SaveInfo.crewTransferMode;


            supplyVesselName = SaveInfo.SupplyVesName;
            supplyVesselId = SaveInfo.SupplyVesId;
            supplyResource = SaveInfo.ResourceName;
            supplyContractName = SaveInfo.SupplyContractName;
            supplybodyIDX = SaveInfo.SupplyBodyIDX;
            supplyContractOn = SaveInfo.supplyContractOn;
            supplyResAmount = SaveInfo.supplyAmount;

            LandingOrbitCrew = SaveInfo.LandingOrbitCrew;
            LandingOrbitDescription = SaveInfo.LandingOrbitDesc;
            LandingOrbitIDX = SaveInfo.LandingOrbitIDX;
            LandingOrbitName = SaveInfo.LandingOrbitName;
            isOrbitLanding = SaveInfo.IsOrbitOrLanding;
            OrbitLandingOn = SaveInfo.OrbitLandingOn;
            OrbitCiviliansOn = SaveInfo.OrbitAllowCivs;
            LandingOrbitCivilians = SaveInfo.LandingOrbitCivilians;

            BuildSpaceStationOn = SaveInfo.BuildSpaceStationOn;
            BuildSpaceStationIDX = SaveInfo.BuildSpaceStationIDX;
            BuildSpaceStationCrewAmount = SaveInfo.BuildSpaceStationCrewAmount;
            BuildSpaceStationName = SaveInfo.BuildSpaceStationName;
            BuildSpaceStationDesc = SaveInfo.BuildSpaceStationDesc;
            BuildStationExpandMode = SaveInfo.BuildStationExpandMode;
            BuildStationTargetVesselId = SaveInfo.BuildStationTargetVesselId ?? string.Empty;
            BuildStationTargetVesselName = SaveInfo.BuildStationTargetVesselName ?? "None Selected";
            BuildStationExpandCrewSeats = SaveInfo.BuildStationExpandCrewSeats;
            BuildStationExpandSolarCount = SaveInfo.BuildStationExpandSolarCount;
            BuildStationExpandEcCapacity = SaveInfo.BuildStationExpandEcCapacity;
            BuildStationExpandDockingPorts = SaveInfo.BuildStationExpandDockingPorts;
            BuildStationExpandFuelCapacity = SaveInfo.BuildStationExpandFuelCapacity;
            BuildStationExpandSpecialty = (int)SaveInfo.BuildStationExpandSpecialty;

            SampleReturnOn = SaveInfo.SampleReturnOn;
            SampleReturnAutomated = SaveInfo.SampleReturnAutomated;
            SampleReturnBodyIDX = SaveInfo.SampleReturnBodyIDX;
            SampleReturnCrew = SaveInfo.SampleReturnCrew;
            SampleReturnName = SaveInfo.SampleReturnName;
            SampleReturnDesc = SaveInfo.SampleReturnDesc;


            savedroverLat = SaveInfo.SavedRoverLat;
            savedroverlong = SaveInfo.savedRoverLong;
            roverislanded = SaveInfo.RoverLanded;
            roversName = SaveInfo.RoverName;
            roverBody = SaveInfo.RoverBody;
        }


    }
}
