using Contracts;
using Contracts.Predicates;
using KSP;
using KSP.Localization;
using KSPAchievements;
using MCE_KacWrapper;
using MissionControllerEC;
using MissionControllerEC.MCEParameters;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC.MCEParameters
{
    internal static class ContractTimerUI
    {
        private static readonly Dictionary<int, ScreenMessage> ActiveMessages = new Dictionary<int, ScreenMessage>();
        private static readonly Dictionary<int, float> NextScreenTick = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> NextContractTick = new Dictionary<int, float>();

        internal static void Update(ContractParameter param, string label, double remainingSeconds, bool showScreenTicker)
        {
            if (param == null || param.Root == null)
                return;

            int key = param.GetHashCode();
            float now = Time.unscaledTime;
            bool warping = TimeWarp.fetch != null && TimeWarp.CurrentRate > 1.0f;

            float nextContract;
            if (!NextContractTick.TryGetValue(key, out nextContract) || now >= nextContract)
            {
                NextContractTick[key] = now + (warping ? 3.0f : 2.0f);
                GameEvents.Contract.onParameterChange.Fire(param.Root, param);
            }

            if (!showScreenTicker || !HighLogic.LoadedSceneIsFlight)
                return;

            float nextScreen;
            if (!NextScreenTick.TryGetValue(key, out nextScreen) || now >= nextScreen)
            {
                NextScreenTick[key] = now + (warping ? 1.5f : 1.0f);
                string msgText = string.Format("MCE Timer ({0}): {1} left", label, Tools.formatTime(Math.Max(0.0, remainingSeconds)));
                ScreenMessage prev;
                if (ActiveMessages.TryGetValue(key, out prev) && prev != null)
                    ScreenMessages.RemoveMessage(prev);
                ActiveMessages[key] = ScreenMessages.PostScreenMessage(msgText, warping ? 2.0f : 1.5f, ScreenMessageStyle.UPPER_CENTER);
            }
        }

        internal static void Complete(ContractParameter param, string doneText)
        {
            if (param == null)
                return;

            int key = param.GetHashCode();
            ScreenMessage prev;
            if (ActiveMessages.TryGetValue(key, out prev) && prev != null)
            {
                ScreenMessages.RemoveMessage(prev);
                ActiveMessages.Remove(key);
            }
            NextScreenTick.Remove(key);
            NextContractTick.Remove(key);

            if (HighLogic.LoadedSceneIsFlight && !string.IsNullOrEmpty(doneText))
                ScreenMessages.PostScreenMessage(doneText, 4.0f, ScreenMessageStyle.UPPER_CENTER);
        }

        private static float nextNonFlightTick;

        // MC3-REVIEW: Stock ContractSystem only ticks OnUpdate() in Flight; tick started non-KAC timers at ~1 Hz in KSC/Tracking Station.
        // Bug Fix & Lesson: Playtesting showed orbital/scan timers froze when warping in KSC or Tracking Station because KSP
        // skips Parameter.OnUpdate() outside Flight. Polling active parameters here at 1 Hz (unscaledTime) keeps timers advancing.
        internal static void TickNonFlightTimers()
        {
            if (HighLogic.LoadedScene != GameScenes.SPACECENTER && HighLogic.LoadedScene != GameScenes.TRACKSTATION)
                return;
            if (KACWrapper.APIReady || ContractSystem.Instance == null || ContractSystem.Instance.Contracts == null)
                return;

            float now = Time.unscaledTime;
            if (now < nextNonFlightTick)
                return;
            nextNonFlightTick = now + 1.0f;

            for (int i = 0; i < ContractSystem.Instance.Contracts.Count; i++)
            {
                Contract c = ContractSystem.Instance.Contracts[i];
                if (c == null || c.ContractState != Contract.State.Active)
                    continue;

                foreach (ContractParameter p in c.AllParameters)
                {
                    if (p == null || p.State != ParameterState.Incomplete)
                        continue;

                    if (p is TimeCountdownOrbits orb)
                        orb.TickNonFlight();
                    else if (p is TimeCountdownLanding land)
                        land.TickNonFlight();
                    else if (p is TimeCountdownDocking dock)
                        dock.TickNonFlight();
                    else if (p is OrbialResearchPartCheck orbScan)
                        orbScan.TickNonFlight();
                    else if (p is LanderResearchPartCheck landScan)
                        landScan.TickNonFlight();
                }
            }
        }

        internal static string FormatTitleWithRemaining(string baseTitle, double totalTime, bool timerStarted, double elapsed, bool isComplete)
        {
            if (isComplete || !timerStarted)
                return baseTitle + Tools.formatTime(totalTime);

            double remaining = Math.Max(0.0, totalTime - elapsed);
            return string.Format("{0}{1}  [Remaining: {2}]", baseTitle, Tools.formatTime(totalTime), Tools.formatTime(remaining));
        }
    }

    #region Time Countdown Orbits
    public class TimeCountdownOrbits : ContractParameter
    {
        public CelestialBody targetBody;        
        private double diff = 0;
        private double savedTime;
        private double missionTime;
        private string contractTimeTitle = "Reach Orbit and stay for amount of Time Specified: ";
        private string vesselID = "none";
        private bool kacCheck = false;
        private Contract contractRoot;

        private bool PreFlightCheck = false;

        private bool setTime = true;
        private bool timebool = false;

        private bool AllChildOff = false;       
      
        public TimeCountdownOrbits()
        {
        }

        public TimeCountdownOrbits(CelestialBody target, double Mtime, bool childOff)
        {
            this.targetBody = target;
            this.missionTime = Mtime;
            this.AllChildOff = childOff;
        }
       
        public TimeCountdownOrbits(CelestialBody target, double Mtime, string title, bool childOff)
        {
            this.targetBody = target;
            this.missionTime = Mtime;
            this.contractTimeTitle = title;
            this.AllChildOff = true;          
        }
               
        protected override string GetHashString()
        {
            return "Orbit " + targetBody.bodyName + " and conduct research." + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return ContractTimerUI.FormatTitleWithRemaining(
                contractTimeTitle,
                missionTime,
                !setTime && !KACWrapper.APIReady,
                diff,
                this.State == ParameterState.Complete);
        }

        protected override void OnRegister()
        {
            base.OnRegister();
            contractRoot = this.Root;
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active && this.State == ParameterState.Incomplete)
            {
                ApAOrbitGoal apAParam = null;
                PeAOrbitGoal peAParam = null;
                FinePrint.Contracts.Parameters.SpecificOrbitParameter specParam = null;

                foreach (ContractParameter param in contractRoot.AllParameters)
                {
                    if (param is ApAOrbitGoal a) apAParam = a;
                    else if (param is PeAOrbitGoal p) peAParam = p;
                    else if (param is FinePrint.Contracts.Parameters.SpecificOrbitParameter sp) specParam = sp;
                }

                bool orbitGoalMet = (specParam != null && specParam.State == ParameterState.Complete)
                    || (apAParam != null && peAParam != null && apAParam.State == ParameterState.Complete && peAParam.State == ParameterState.Complete);

                if (orbitGoalMet && HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.orbit != null && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                {
                    if (FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING)
                    {
                        CheckIfOrbit(FlightGlobals.ActiveVessel);
                    }
                }

                if (orbitGoalMet || (!setTime && !KACWrapper.APIReady))
                {
                    timeCountDown();
                }
            }
        }
        private IEnumerable<T> GetChildren<T>(ContractParameter parent) where T : ContractParameter
        {
            var contractParent = parent as ContractParameter;
            if (contractParent == null) yield break;

            foreach (ContractParameter child in contractParent.GetType().GetProperty("Children",
            System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.FlattenHierarchy)
            .GetValue(contractParent) as IEnumerable<ContractParameter>)
            {
                if (child is T tParam)
                    yield return tParam;

                foreach (var nested in GetChildren<T>(child))
                    yield return nested;
            }
        }
        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref savedTime, 0, savedTime, "savedtime");
            Tools.ContractLoadCheck(node, ref missionTime, 1000, missionTime, "missiontime");
            Tools.ContractLoadCheck(node, ref diff, 0, diff, "diff");
            Tools.ContractLoadCheck(node, ref setTime, false, setTime, "settime");
            Tools.ContractLoadCheck(node, ref timebool, false, timebool, "timebool");
            Tools.ContractLoadCheck(node, ref vesselID, "Defaults Loaded", vesselID, "vesid");
            Tools.ContractLoadCheck(node, ref PreFlightCheck, false, PreFlightCheck, "preflightcheck");
            Tools.ContractLoadCheck(node, ref AllChildOff, false, AllChildOff, "AllChildOff");
            Tools.ContractLoadCheck(node, ref kacCheck, false, kacCheck, "kacCheck");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("kacCheck", kacCheck);
            node.AddValue("savedtime", savedTime);
            node.AddValue("missiontime", missionTime);
            node.AddValue("diff", diff);

            node.AddValue("settime", setTime);
            node.AddValue("timebool", timebool);
            node.AddValue("vesid", vesselID);

            node.AddValue("preflightcheck", PreFlightCheck);
            node.AddValue("AllChildOff", AllChildOff);

        }

        private void CheckIfOrbit(Vessel vessel)
        {

            if (vessel.launchTime > this.Root.DateAccepted && setTime && !vessel.isEVA)
            {
                contractSetTime();
                vesselID = vessel.id.ToString();
                KACHelper.EnsureStockParameterAlarm(
                    this,
                    string.Format("MCE Orbit Hold ({0})", targetBody != null ? targetBody.bodyName : "Target"),
                    savedTime + missionTime,
                    vessel,
                    forceRefresh: true);
            }
            else { }

        }
        internal void TickNonFlight()
        {
            if (!setTime && !KACWrapper.APIReady)
                timeCountDown();
        }

        public void timeCountDown()
        {
            if (!KACWrapper.APIReady)
            {
                if (!setTime)
                {
                    diff = Planetarium.GetUniversalTime() - savedTime;
                    bool onTargetVessel = HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.id.ToString() == vesselID;
                    if (diff >= missionTime)
                    {
                        KACHelper.RemoveStockParameterAlarm(this);
                        ContractTimerUI.Complete(this, "Orbit Timer Complete!");
                        base.SetComplete();
                    }
                    else
                    {
                        KACHelper.EnsureStockParameterAlarm(
                            this,
                            string.Format("MCE Orbit Hold ({0})", targetBody != null ? targetBody.bodyName : "Target"),
                            savedTime + missionTime,
                            onTargetVessel ? FlightGlobals.ActiveVessel : null);
                        ContractTimerUI.Update(this, targetBody != null ? targetBody.bodyName + " Orbit" : "Orbit", missionTime - diff, onTargetVessel);
                    }
                }
            }
            else
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.id.ToString() == vesselID && kacCheck == false)
                {
                    diff = Planetarium.GetUniversalTime() + missionTime;
                    KACHelper.CreateAlarmMC2(contractTimeTitle, diff);
                    kacCheck = true;
                    Log.Info("KacAlarm Loade" + contractTimeTitle + "  " + missionTime + " " + kacCheck);
                }
                if (Planetarium.GetUniversalTime() > diff)
                    base.SetComplete();
            }
        }
        public void contractSetTime()
        {
            savedTime = Planetarium.GetUniversalTime();
            setTime = false;

        }
        public void flightReady()
        {
            base.SetIncomplete();
        }
        public void vesselChange(Vessel v)
        {
            base.SetIncomplete();
        } 
    } 
     #endregion             
    #region Time Countdown Landing
    public class TimeCountdownLanding : ContractParameter
    {
        public CelestialBody targetBody;

        private double diff;
        private double savedTime;
        private double missionTime;
        private string contractTimeTitle = Localizer.Format("#autoLOC_MissionController2_1000235");		// #autoLOC_MissionController2_1000235 = Land Vessel and stay for amount of Time Specified: 
        private string vesselID = "none";
        private bool hasToBeNewVessel = true;

        private bool setTime = true;
        private bool timebool = false;

        public TimeCountdownLanding()
        {
        }

        public TimeCountdownLanding(CelestialBody target, double Mtime)
        {
            this.targetBody = target;
            this.missionTime = Mtime;
        }

        public TimeCountdownLanding(CelestialBody target, double Mtime, string title,bool newVessel)
        {
            this.targetBody = target;
            this.missionTime = Mtime;
            this.contractTimeTitle = title;
            this.hasToBeNewVessel = newVessel;
        }

        protected override string GetHashString()
        {
            return Localizer.Format("#autoLOC_MissionController2_1000236") + " " + targetBody.bodyName + Localizer.Format("#autoLOC_MissionController2_1000237") + " " + this.Root.MissionSeed.ToString();		// #autoLOC_MissionController2_1000236 = Orbit 		// #autoLOC_MissionController2_1000237 =  and conduct research.
        }
        protected override string GetTitle()
        {
            return ContractTimerUI.FormatTitleWithRemaining(
                contractTimeTitle,
                missionTime,
                !setTime && !KACWrapper.APIReady,
                diff,
                this.State == ParameterState.Complete);
        }
      
        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active && this.State == ParameterState.Incomplete)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.orbit != null &&
                    FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody) &&
                    (FlightGlobals.ActiveVessel.situation == Vessel.Situations.LANDED || FlightGlobals.ActiveVessel.situation == Vessel.Situations.SPLASHED))
                {
                    timebool = true;
                }
                if (timebool)
                {
                    CheckIfLanded(FlightGlobals.ActiveVessel);
                }
            }
        }
        protected override void OnLoad(ConfigNode node)
        {          
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref savedTime, 0, savedTime, "savedtime");
            Tools.ContractLoadCheck(node, ref missionTime, 1000, missionTime, "missiontime");
            Tools.ContractLoadCheck(node, ref diff, 0, diff, "diff");
            Tools.ContractLoadCheck(node, ref setTime, false, setTime, "settime");
            Tools.ContractLoadCheck(node, ref timebool, false, timebool, "timebool");
            Tools.ContractLoadCheck(node, ref vesselID, "Defaults Loaded", vesselID, "vesid");          
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);

            node.AddValue("savedtime", savedTime);
            node.AddValue("missiontime", missionTime);
            node.AddValue("diff", diff);

            node.AddValue("settime", setTime);
            node.AddValue("timebool", timebool);
            node.AddValue("vesid", vesselID);
        }

        internal void TickNonFlight()
        {
            if (!setTime && !KACWrapper.APIReady)
                CheckIfLanded(null);
        }

        private void CheckIfLanded(Vessel vessel)
        {
            if (!KACWrapper.APIReady)
            {
                if (!setTime)
                {
                    diff = Planetarium.GetUniversalTime() - savedTime;
                    bool onTargetVessel = HighLogic.LoadedSceneIsFlight && vessel != null && vessel.id.ToString() == vesselID;
                    if (diff >= missionTime)
                    {
                        KACHelper.RemoveStockParameterAlarm(this);
                        ContractTimerUI.Complete(this, "Surface Timer Complete!");
                        base.SetComplete();
                    }
                    else
                    {
                        KACHelper.EnsureStockParameterAlarm(
                            this,
                            string.Format("MCE Surface Stay ({0})", targetBody != null ? targetBody.bodyName : "Target"),
                            savedTime + missionTime,
                            onTargetVessel ? vessel : null);
                        ContractTimerUI.Update(this, targetBody != null ? targetBody.bodyName + " Surface" : "Surface", missionTime - diff, onTargetVessel);
                    }
                }
                else if (setTime && HighLogic.LoadedSceneIsFlight && vessel != null && (!hasToBeNewVessel || vessel.launchTime > this.Root.DateAccepted))
                {
                    // MC3-REVIEW: (Lesson Learned / Dev Find) Support both new-vessel and existing-vessel surface stay timers, and register Stock Alarm fallback.
                    contractSetTime();
                    vesselID = vessel.id.ToString();
                    KACHelper.EnsureStockParameterAlarm(
                        this,
                        string.Format("MCE Surface Stay ({0})", targetBody != null ? targetBody.bodyName : "Target"),
                        savedTime + missionTime,
                        vessel,
                        forceRefresh: true);
                }
            }
            else
            {
                if (setTime)
                {
                    KACHelper.CreateAlarmMC2(contractTimeTitle, missionTime);
                    contractSetTime();
                }
            }
        }
        public void contractSetTime()
        {
            savedTime = Planetarium.GetUniversalTime();
            setTime = false;
        }
        public void flightReady()
        {
            base.SetIncomplete();
        }
        public void vesselChange(Vessel v)
        {
            base.SetIncomplete();
        } 
    }
    #endregion             
    #region Time Countdown Docking
    public class TimeCountdownDocking : ContractParameter
    {
        public CelestialBody targetBody;

        private double diff;
        private double savedTime;
        private double missionTime;
        private string contractTimeTitle = "Dock With Station To Start Timer and wait ";
        private string vesselID = "none";
        private string vesselName = "none";
        private Contract contractRoot;

        private bool PreFlightCheck = false;
        private bool kacCheck = false;

        private bool setTime = true;
        private bool timebool = false;
        private bool updated = false;


        public TimeCountdownDocking()
        {
        }

        public TimeCountdownDocking(CelestialBody target, double Mtime, string vesId)
        {
            this.targetBody = target;
            this.missionTime = Mtime;
            this.vesselID = vesId;
        }
        
        public TimeCountdownDocking(CelestialBody target, double Mtime, string title, string vesId)
        {
            this.targetBody = target;
            this.missionTime = Mtime;
            this.contractTimeTitle = title;
            this.vesselID = vesId;
        }
        public TimeCountdownDocking(CelestialBody target, double Mtime, string title, string vesId, string vesName)
        {
            this.targetBody = target;
            this.missionTime = Mtime;
            this.contractTimeTitle = title;
            this.vesselID = vesId;
            this.vesselName = vesName;
        }

        protected override string GetHashString()
        {
            return "Dock To Target Vessel To Start Countdown" + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return ContractTimerUI.FormatTitleWithRemaining(
                contractTimeTitle,
                missionTime,
                !setTime && !KACWrapper.APIReady,
                diff,
                this.State == ParameterState.Complete);
        }

        protected override void OnRegister()
        {
            contractRoot = this.Root;
            updated = false;
            if (Root.ContractState == Contract.State.Active)
            {
                GameEvents.onPartCouple.Add(onPartCouple);
                updated = true;
            }
            else { }
        }
        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onPartCouple.Remove(onPartCouple);
            }
            else { }
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState != Contract.State.Active)
                return;
            // Look for your orbit goal parameters without LINQ
            TargetDockingGoal targetDockingGoal = null;
           
            foreach (ContractParameter param in contractRoot.AllParameters)
            {
                if (param is TargetDockingGoal p) targetDockingGoal = p;
            }
            // all the extra code just to make this behave and launch correctly.
            if (targetDockingGoal != null && targetDockingGoal.State == ParameterState.Complete)
            {
                timeCountDown();
            }
            else { }
        }
        private IEnumerable<T> GetChildren<T>(ContractParameter parent) where T : ContractParameter
        {
            //had to dig deep to get to the children for I can see if parameters are complete.  Allows to control when OnTime launches
            var contractParent = parent as ContractParameter;
            if (contractParent == null) yield break;

            foreach (ContractParameter child in contractParent.GetType().GetProperty("Children",
            System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.FlattenHierarchy)
            .GetValue(contractParent) as IEnumerable<ContractParameter>)
            {
                if (child is T tParam)
                    yield return tParam;

                foreach (var nested in GetChildren<T>(child))
                    yield return nested;
            }
        }
        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref savedTime, 0, savedTime, "savedtime");
            Tools.ContractLoadCheck(node, ref missionTime, 1000, missionTime, "missiontime");
            Tools.ContractLoadCheck(node, ref diff, 0, diff, "diff");
            Tools.ContractLoadCheck(node, ref setTime, false, setTime, "settime");
            Tools.ContractLoadCheck(node, ref timebool, false, timebool, "timebool");
            Tools.ContractLoadCheck(node, ref vesselID, "Defaults Loaded", vesselID, "vesid");
            Tools.ContractLoadCheck(node, ref vesselName, "None", vesselName, "name2");
            Tools.ContractLoadCheck(node, ref PreFlightCheck, false, PreFlightCheck, "preflightcheck");
            Tools.ContractLoadCheck(node, ref kacCheck, false, kacCheck, "kacCheck");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("kacCheck", kacCheck);
            node.AddValue("savedtime", savedTime);
            node.AddValue("missiontime", missionTime);
            node.AddValue("diff", diff);

            node.AddValue("settime", setTime);
            node.AddValue("timebool", timebool);
            node.AddValue("vesid", vesselID);
            node.AddValue("name2", vesselName);

            node.AddValue("preflightcheck", PreFlightCheck);
        }
       
        private void onPartCouple(GameEvents.FromToAction<Part, Part> action)
        {
            if ( FlightGlobals.ActiveVessel.launchTime > this.Root.DateAccepted)
            {
                Log.Info("Time Vessel Id Matches?: " + action.from.vessel.id.ToString() + " " + vesselID);
                Log.Info("Time Vessel Id Matches?: " + action.to.vessel.id.ToString() + " " + vesselID);
                Log.Info("Time Vessel Name Matches?: " + action.from.vessel.vesselName + " " + vesselName);
                Log.Info("Time Vessel Name Matches?: " + action.to.vessel.vesselName + " " + vesselName);
                if (vesselID == action.from.vessel.id.ToString() || vesselID == action.to.vessel.id.ToString() || vesselName == action.from.vessel.vesselName || vesselName == action.to.vessel.vesselName)
                {
                    ScreenMessages.PostScreenMessage("Vessel docked, time started");
                    contractSetTime();
                    string dockLabel = !string.IsNullOrEmpty(vesselName) && vesselName != "none" && vesselName != "None"
                        ? vesselName
                        : (targetBody != null ? targetBody.bodyName : "Station");
                    KACHelper.EnsureStockParameterAlarm(
                        this,
                        string.Format("MCE Docked Stay ({0})", dockLabel),
                        savedTime + missionTime,
                        FlightGlobals.ActiveVessel,
                        forceRefresh: true);
                }
                else
                {
                    ScreenMessages.PostScreenMessage("Time not started not correct docking vessel, Try Again");                    
                }              
            }
            else { }
        }
        internal void TickNonFlight()
        {
            if (!setTime && !KACWrapper.APIReady)
                timeCountDown();
        }

        public void timeCountDown()
        {
            if (!KACWrapper.APIReady)
            {
                if (!setTime)
                {
                    diff = Planetarium.GetUniversalTime() - savedTime;
                    bool onTargetVessel = HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null &&
                        (FlightGlobals.ActiveVessel.id.ToString() == vesselID || FlightGlobals.ActiveVessel.vesselName == vesselName);
                    if (diff >= missionTime)
                    {
                        KACHelper.RemoveStockParameterAlarm(this);
                        ContractTimerUI.Complete(this, "Docking Stay Complete!");
                        base.SetComplete();
                    }
                    else
                    {
                        string dockLabel = !string.IsNullOrEmpty(vesselName) && vesselName != "none" && vesselName != "None"
                            ? vesselName
                            : (targetBody != null ? targetBody.bodyName : "Station");
                        KACHelper.EnsureStockParameterAlarm(
                            this,
                            string.Format("MCE Docked Stay ({0})", dockLabel),
                            savedTime + missionTime,
                            onTargetVessel ? FlightGlobals.ActiveVessel : null);
                        ContractTimerUI.Update(this, !string.IsNullOrEmpty(vesselName) ? vesselName : "Docked Stay", missionTime - diff, onTargetVessel);
                    }
                }
            }
            else
            {
                // new code that uses KAC to do the countdown, much cleaner than the old code, doesn't flood screen.
                if (HighLogic.LoadedSceneIsFlight && kacCheck == false)
                {
                    diff = Planetarium.GetUniversalTime() + missionTime;
                    Log.Info("Mission Time Set By MCE IS " + missionTime);
                    KACHelper.CreateAlarmMC2(contractTimeTitle, diff);
                    kacCheck = true;
                    Log.Info("KacAlarm Loade" + contractTimeTitle + "  " + missionTime + " " + kacCheck);
                }
                // Final Check if Kac Countdown is done to end contract para.
                if (Planetarium.GetUniversalTime() > diff)
                    base.SetComplete();
            }
        }
        public void contractSetTime()
        {
            savedTime = Planetarium.GetUniversalTime();
            setTime = false;
        }
        public void flightReady()
        {
            base.SetIncomplete();
        }
        public void vesselChange(Vessel v)
        {
            base.SetIncomplete();
        }
    }
    #endregion         
}
