using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using System.Text;
using System.IO;
using System.Reflection;
using Contracts;
using KSP.UI.Screens;
using Contracts.Parameters;

using ToolbarControl_NS;
using static MissionControllerEC.RegisterToolbar;


namespace MissionControllerEC
{
    public partial class MissionControllerEC
    {
        #region Variables
        public float resourceCost;
        public float vesselPartCost;
        public float vesseltons;
        public bool showFuel = false;
        public bool showTons = false;
        public bool showMiniTons = false;
        public float vesselResourceTons;
        public int currentContractType = 0;
        public int kerbalNumbers;
        public float kerbCost, KerbalFlatrate, kerbalMultiplier;      
        public Vessel vessel;


        public static int supplyCount;

        public static List<SupplyVesselList> SupVes = new List<SupplyVesselList>();

        public static List<string> CivName = new List<string>();

        static Tools.MC2RandomWieghtSystem.Item<int>[] RandomSatelliteContractsCheck;
        #endregion
#region Textures Main Buttons Handling

        public void loadFiles()
        {           
            if (settings.FileExists) { settings.Load(); settings.Save(); }
            else { settings.Save(); settings.Load(); }
            //Log.Error("MCE Settings Loaded");
        }

        private static void DestroyToolbarButton(ref ToolbarControl button)
        {
            if (button != null)
            {
                Destroy(button);
                button = null;
            }
        }

        public void MceDestroyButtons()
        {
            DestroyToolbarButton(ref toolbarControl_MCEButton);
            DestroyToolbarButton(ref toolbarControl_MCERevert);
            DestroyToolbarButton(ref toolbarControl_MCEEditor);
#if MC3_DEV
            DestroyToolbarButton(ref toolbarControl_MCEDev);
#endif
        }

#if MC3_DEV
        // MC3-REVIEW: dev-only test menu button (Flight scene). Not compiled in Release.
        private void MceCreateDevButton()
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT)
            {
                DestroyToolbarButton(ref toolbarControl_MCEDev);
                return;
            }
            if (toolbarControl_MCEDev != null) return;
            toolbarControl_MCEDev = gameObject.AddComponent<ToolbarControl>();
            toolbarControl_MCEDev.AddToAllToolbars(
                () => PopUpGUI.DevTestWindow.Open(toolbarControl_MCEDev),
                () => PopUpGUI.DevTestWindow.Close(),
                ApplicationLauncher.AppScenes.FLIGHT,
                MODID,
                "MCEDev_Button",
                "Missioncontroller/PluginData/MCERevert",
                "Missioncontroller/PluginData/MCERevert-24",
                MODNAME + " Dev");
        }
#endif

        public void MceCreateButtons()
        {
#if MC3_DEV
            MceCreateDevButton();
#endif
            if (HighLogic.CurrentGame != null &&
                (HighLogic.CurrentGame.Mode == Game.Modes.CAREER || HighLogic.CurrentGame.Mode == Game.Modes.SCIENCE_SANDBOX))
            {
                if (HighLogic.LoadedScene != GameScenes.SPACECENTER)
                    DestroyToolbarButton(ref toolbarControl_MCEButton);

                bool allowRevertButton = HighLogic.LoadedScene == GameScenes.FLIGHT &&
                    HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCERevertAllow;
                if (!allowRevertButton)
                    DestroyToolbarButton(ref toolbarControl_MCERevert);

                if (HighLogic.LoadedScene != GameScenes.EDITOR)
                    DestroyToolbarButton(ref toolbarControl_MCEEditor);

                if (HighLogic.LoadedScene == GameScenes.SPACECENTER && toolbarControl_MCEButton == null)
                {
                    toolbarControl_MCEButton = gameObject.AddComponent<ToolbarControl>();
                    toolbarControl_MCEButton.AddToAllToolbars(MCEOn,
                        MCEOff,
                        ApplicationLauncher.AppScenes.SPACECENTER,
                        MODID,
                         "MCESpacecenter_Button",
                         "Missioncontroller/PluginData/MCEStockToolbar",
                         "Missioncontroller/PluginData/MCEStockToolbar-24",
                        MODNAME);
                }

                if (allowRevertButton && toolbarControl_MCERevert == null)
                {
                    toolbarControl_MCERevert = gameObject.AddComponent<ToolbarControl>();
                    toolbarControl_MCERevert.AddToAllToolbars(this.RevertPress,
                        this.CloseRevertWindow,
                        ApplicationLauncher.AppScenes.FLIGHT,
                        MODID,
                         "MCEFlight_Button",
                         Path.Combine("Missioncontroller/PluginData/MCERevert"),
                         Path.Combine("Missioncontroller/PluginData/MCERevert-24"),
                        MODNAME);
                }

                if (HighLogic.LoadedScene == GameScenes.EDITOR && toolbarControl_MCEEditor == null)
                {
                    toolbarControl_MCEEditor = gameObject.AddComponent<ToolbarControl>();
                    toolbarControl_MCEEditor.AddToAllToolbars(this.OpenStageRecoveryEditor,
                        this.CloseStageRecoveryEditor,
                        ApplicationLauncher.AppScenes.VAB | ApplicationLauncher.AppScenes.SPH,
                        MODID,
                         "MCEEditor_Button",
                         "Missioncontroller/PluginData/MCEStockToolbar",
                         "Missioncontroller/PluginData/MCEStockToolbar-24",
                        MODNAME);
                }
            }
            else
            {
                MceDestroyButtons();
            }
        }
        private void MCEOn()
        {
            SaveInfo.GUIEnabled = true;
            ContractBuilderWindow.Open(toolbarControl_MCEButton);
        }

        private void MCEOff()
        {
            SaveInfo.GUIEnabled = false;
            ContractBuilderWindow.Close();
        }

        internal void RevertPress()
        {
            RevertWindow.Open(toolbarControl_MCERevert);
        }

        internal void CloseRevertWindow()
        {
            RevertWindow.Close();
        }

        internal void OpenStageRecoveryEditor()
        {
            StageRecoveryEditorWindow.Open(toolbarControl_MCEEditor);
        }

        internal void CloseStageRecoveryEditor()
        {
            StageRecoveryEditorWindow.Close();
        }
#endregion
#region Methods Etc
        public static void CheckRandomSatelliteContractTypes()
        {
            randomSatelliteContractsCheck();
            SaveInfo.SatelliteTypeChoice = Tools.MC2RandomWieghtSystem.PickOne<int>(RandomSatelliteContractsCheck);
            //Debug.LogWarning("Satellite Type Chosen Is Number " + SaveInfo.SatelliteTypeChoice);         
        }
      
        public static void randomSatelliteContractsCheck()
        {
            RandomSatelliteContractsCheck = new Tools.MC2RandomWieghtSystem.Item<int>[6];
            RandomSatelliteContractsCheck[0] = new Tools.MC2RandomWieghtSystem.Item<int>();
            RandomSatelliteContractsCheck[0].weight = 35;
            RandomSatelliteContractsCheck[0].value = 0;

            RandomSatelliteContractsCheck[1] = new Tools.MC2RandomWieghtSystem.Item<int>();
            RandomSatelliteContractsCheck[1].weight = 35;
            RandomSatelliteContractsCheck[1].value = 1;

            RandomSatelliteContractsCheck[2] = new Tools.MC2RandomWieghtSystem.Item<int>();
            RandomSatelliteContractsCheck[2].weight = 35;
            RandomSatelliteContractsCheck[2].value = 2;

            RandomSatelliteContractsCheck[3] = new Tools.MC2RandomWieghtSystem.Item<int>();
            RandomSatelliteContractsCheck[3].weight = 35;
            RandomSatelliteContractsCheck[3].value = 3;

            RandomSatelliteContractsCheck[4] = new Tools.MC2RandomWieghtSystem.Item<int>();
            RandomSatelliteContractsCheck[4].weight = 5;
            RandomSatelliteContractsCheck[4].value = 4;

            RandomSatelliteContractsCheck[5] = new Tools.MC2RandomWieghtSystem.Item<int>();
            RandomSatelliteContractsCheck[5].weight = 5;
            RandomSatelliteContractsCheck[5].value = 5;
        }

        public void onContractLoaded()
        {
            KACHelper.RequestOrphanSweep();
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                ContractFilterManager.ResetForGameLoad();
                Log.Info("MCE Contract filters applied");
            }
            else
            {
                Log.Info("MCE Debug Log, No Contracts Loaded at this time, need Game Save Loaded");
            }
        }
        
        public void getSupplyList(bool stationOnly)
        {
            bool boolStation = stationOnly;
            supplyCount = 0;
            SupVes.Clear();

            if (!stationOnly)
            {
                foreach (Vessel v in FlightGlobals.Vessels)
                {
                    if (v.vesselType == VesselType.Station || v.vesselType == VesselType.Base)
                    {
                        SupVes.Add(new SupplyVesselList(v.name.Replace("(unloaded)", ""), v.id.ToString(), v.mainBody));
                        supplyCount++;
                        //Log.Info("Found Vessel " + v.name + " " + v.vesselType + " Count is: " + supplyCount);
                    }
                }
            }
            else
            {
                foreach (Vessel v in FlightGlobals.Vessels)
                {
                    if (v.vesselType == VesselType.Station)
                    {
                        SupVes.Add(new SupplyVesselList(v.name.Replace("(unloaded)", ""), v.id.ToString(), v.mainBody));
                        supplyCount++;
                        //Log.Info("Found Vessel " + v.name + " " + v.vesselType + " Count is: " + supplyCount);
                    }
                    else { }
                }
            }
        }
#endregion
    }

    public class RepairVesselsList
    {
        public string vesselName;
        public string vesselId;
        public int bodyidx;
        public double MaxApA;
        public uint repairPanelFlightId;
        public RepairVesselsList()
        {
        }
        public RepairVesselsList(string name, string id, double maxAP, int Vbody, uint repairPanelFlightId = 0)
        {
            this.vesselName = name;
            this.vesselId = id;
            this.MaxApA = maxAP;
            this.bodyidx = Vbody;
            this.repairPanelFlightId = repairPanelFlightId;
        }
    }

    public class SupplyVesselList
    {
        public string vesselName;
        public string vesselId;
        public CelestialBody body;
        public SupplyVesselList()
        {
        }
        public SupplyVesselList(string name, string vId, CelestialBody bod)
        {
            this.vesselName = name;
            this.vesselId = vId;
            this.body = bod;
        }
    }
    public class McContractList
    {
        public string ContractName;
        public bool ContractDisabled = false;
        public McContractList() { }
        public McContractList(string ContName, bool ContDisabled)
        {
            this.ContractName = ContName;
            this.ContractDisabled = ContDisabled;
        }
        
    }   
}
