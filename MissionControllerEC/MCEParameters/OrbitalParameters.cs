using System;
using UnityEngine;
using Contracts;
using KSP;
using KSPAchievements;
using FinePrint;
using FinePrint.Utilities;

namespace MissionControllerEC.MCEParameters
{

    #region ApA OrbitGaol
    public class ApAOrbitGoal : ContractParameter
    {
        private CelestialBody targetBody;
        private double ApA = 0.0;
        private bool updated = false;
        private bool LockOut = false;
        private string OrbitType = "Orbit";
        private bool HasBeNewVessel = true;

        public ApAOrbitGoal()
        {
        }

        public ApAOrbitGoal(CelestialBody target, double maxapA,string typeOfOrbit)
        {
            this.targetBody = target;
            this.ApA = maxapA;
            this.LockOut = false;
            this.OrbitType = typeOfOrbit;
        }

        public ApAOrbitGoal(CelestialBody target, double maxapA, bool lockout,string typeOfOrbit)
        {
            this.targetBody = target;
            this.ApA = maxapA;
            this.LockOut = lockout;
            this.OrbitType = typeOfOrbit;
        }
        public ApAOrbitGoal(CelestialBody target, double maxapA, bool lockout, string typeOfOrbit,bool HasBeNewVessel)
        {
            this.targetBody = target;
            this.ApA = maxapA;
            this.LockOut = lockout;
            this.OrbitType = typeOfOrbit;
            this.HasBeNewVessel = HasBeNewVessel;
        }
        protected override string GetHashString()
        {
            return targetBody.bodyName + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Reach Target Apoapsis around " + targetBody.bodyName + " (" + OrbitType + " ApA: " + ApA.ToString("N0") + " m, ±" + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits.ToString("N0") + " m)";
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active && !LockOut)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING)
                {
                    if (this.state == ParameterState.Incomplete)
                    {
                        Orbits(FlightGlobals.ActiveVessel);
                    }
                    if (this.state == ParameterState.Complete && !LockOut)
                    {
                        OffOrbits(FlightGlobals.ActiveVessel);
                    }
                }
            }
        }

        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");          
            Tools.ContractLoadCheck(node, ref ApA, 71000, ApA , "aPa");           
            Tools.ContractLoadCheck(node, ref LockOut, true, LockOut, "lockout");
            Tools.ContractLoadCheck(node,ref OrbitType,"Orbit",OrbitType,"typeorbit");
            Tools.ContractLoadCheck(node, ref HasBeNewVessel, false, HasBeNewVessel, "HasToBeNewVessel");

        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            double ApAID = ApA;
            node.AddValue("aPa", ApAID);           
            node.AddValue("lockout", LockOut);
            node.AddValue("typeorbit", OrbitType);
            node.AddValue("HasToBeNewVessel", HasBeNewVessel);
        }

        public void Orbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted || HasBeNewVessel == false)
            {
                if (vessel.isActiveVessel && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                {
                    double minApA = ApA - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    double maxApA = ApA + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    if (vessel.orbit.ApA >= minApA && vessel.orbit.ApA <= maxApA)
                    {
                        base.SetComplete();
                    }
                }
            }
        }
        public void OffOrbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted || HasBeNewVessel == false)
            {
                if (vessel.isActiveVessel && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                {
                    double minApA = ApA - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    double maxApA = ApA + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    if (vessel.orbit.ApA < minApA || vessel.orbit.ApA > maxApA)
                    {
                        base.SetIncomplete();
                    }
                }
            }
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
    #region  Sat ApA OrbitGaol
    public class SatApAOrbitGoal : ContractParameter
    {
        private CelestialBody targetBody;
        private double ApA = 0.0;
        private bool updated = false;
        private bool LockOut = false;
        private string OrbitType = "Orbit";

        public SatApAOrbitGoal()
        {
        }

        public SatApAOrbitGoal(CelestialBody target, double mapA,string typeOfOrbit)
        {
            this.targetBody = target;
            this.ApA = mapA;
            this.LockOut = false;
            this.OrbitType = typeOfOrbit;
        }

        public SatApAOrbitGoal(CelestialBody target, double mapA, bool lockout,string typeOfOrbit)
        {
            this.targetBody = target;
            this.ApA = mapA;
            this.LockOut = lockout;
            this.OrbitType = typeOfOrbit;
        }
        protected override string GetHashString()
        {
            return targetBody.bodyName + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Reach Target Apoapsis around " + targetBody.bodyName + " (" + OrbitType + " ApA: " + ApA.ToString("N0") + " m, ±" + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits.ToString("N0") + " m)";
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active && !LockOut)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING)
                {
                    if (this.state == ParameterState.Incomplete)
                    {
                        Orbits(FlightGlobals.ActiveVessel);
                    }
                    if (this.state == ParameterState.Complete && !LockOut && FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING)
                    {
                        OffOrbits(FlightGlobals.ActiveVessel);
                    }
                }
            }
        }

        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");          
            Tools.ContractLoadCheck(node, ref ApA, 71000, ApA , "aPa");           
            Tools.ContractLoadCheck(node, ref LockOut, true, LockOut, "lockout");
            Tools.ContractLoadCheck(node,ref OrbitType,"Orbit",OrbitType,"typeorbit");

        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("aPa", ApA);
            node.AddValue("lockout", LockOut);
            node.AddValue("typeorbit", OrbitType);
        }
        satelliteCoreCheck sc = new satelliteCoreCheck();
        public void Orbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                {
                    double minApA = ApA - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    double maxApA = ApA + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    if (vessel.orbit.ApA >= minApA && vessel.orbit.ApA <= maxApA)
                    {
                        base.SetComplete();
                        sc.SetApaBoolSatelliteCoreValue(true);
                    }
                }             
            }
        }
        public void OffOrbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                {
                    double minApA = ApA - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    double maxApA = ApA + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    if (vessel.orbit.ApA < minApA || vessel.orbit.ApA > maxApA)
                    {
                        base.SetIncomplete();
                    }
                }              
            }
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
    #region InOrbit Goal
    public class InOrbitGoal : ContractParameter
    {
        public CelestialBody targetBody;

        public InOrbitGoal()
        {
        }

        public InOrbitGoal(CelestialBody target)
        {
            this.targetBody = target;
        }
        protected override string GetHashString()
        {
            return "InOrbitGoal" + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Enter Orbit Around Goal: " + targetBody.bodyName;
        }
       
        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.orbit != null && FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                {
                    InOrbit(FlightGlobals.ActiveVessel);
                }              
            }              
        }

        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");          
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
        }

        public void InOrbit(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (FlightGlobals.ActiveVessel)
                {
                    base.SetComplete();
                    //ScreenMessages.PostScreenMessage("You Have achieved Orbit of Target Body: " + targetBody.theName);
                }
            }
        }             
    }
    #endregion

    #region Station Crew Capacity Goal
    // MC3-REVIEW: Require newly launched station in orbit (never on pad or from pre-existing stations).
    public class StationCrewCapacityGoal : ContractParameter
    {
        private CelestialBody targetBody;
        private int requiredSeats = 1;

        public StationCrewCapacityGoal()
        {
        }

        public StationCrewCapacityGoal(CelestialBody target, int seats)
        {
            this.targetBody = target;
            this.requiredSeats = Math.Max(1, seats);
        }

        protected override string GetHashString()
        {
            return "StationCrewCapacityGoal" + (targetBody != null ? targetBody.bodyName : "") + requiredSeats + (Root != null ? Root.MissionSeed.ToString() : "");
        }

        protected override string GetTitle()
        {
            return string.Format("Have a newly launched station in orbit supporting at least {0} kerbals", requiredSeats);
        }

        protected override void OnRegister()
        {
            base.OnRegister();
            this.disableOnStateChange = false;
        }

        protected override void OnUpdate()
        {
            if (Root == null || Root.ContractState != Contract.State.Active)
                return;

            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null || FlightGlobals.ActiveVessel.orbit == null)
            {
                if (this.State == ParameterState.Complete)
                    base.SetIncomplete();
                return;
            }

            Vessel v = FlightGlobals.ActiveVessel;
            bool met = v.launchTime > Root.DateAccepted
                && v.situation == Vessel.Situations.ORBITING
                && (targetBody == null || v.orbit.referenceBody.Equals(targetBody))
                && v.GetCrewCapacity() >= requiredSeats;

            if (met && this.State != ParameterState.Complete)
                base.SetComplete();
            else if (!met && this.State == ParameterState.Complete)
                base.SetIncomplete();
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref requiredSeats, 1, requiredSeats, "requiredSeats");
        }

        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody != null ? targetBody.flightGlobalsIndex : 1;
            node.AddValue("targetBody", bodyID);
            node.AddValue("requiredSeats", requiredSeats);
        }
    }
    #endregion
    #region PeA OrbitGoal
    public class PeAOrbitGoal : ContractParameter
    {
        private CelestialBody targetBody;
        private double PeA = 0.0;
        private bool updated = false;
        private bool lockOut = false;
        private string orbitType = "Orbit";
        private bool HasToBeNewVessel = true;

        public PeAOrbitGoal()
        {
        }

        public PeAOrbitGoal(CelestialBody target, double maxpeA,string typeOrbit)
        {
            this.targetBody = target;
            this.PeA = maxpeA;
            this.lockOut = false;
            this.orbitType = typeOrbit;
        }

        public PeAOrbitGoal(CelestialBody target, double maxpeA, bool lockout,string typeOrbit)
        {
            this.targetBody = target;
            this.PeA = maxpeA;
            this.lockOut = lockout;
            this.orbitType = typeOrbit;
        }
        public PeAOrbitGoal(CelestialBody target, double maxpeA, bool lockout, string typeOrbit,bool HasToBeNewVessel)
        {
            this.targetBody = target;
            this.PeA = maxpeA;
            this.lockOut = lockout;
            this.orbitType = typeOrbit;
            this.HasToBeNewVessel = HasToBeNewVessel;
        }

        protected override string GetHashString()
        {
            return targetBody.bodyName + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Reach Target Periapsis around " + targetBody.bodyName + " (" + orbitType + " PeA: " + PeA.ToString("N0") + " m, ±" + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits.ToString("N0") + " m)";
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active && !lockOut)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING)
                {
                    if (FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                    {
                        if (this.state == ParameterState.Incomplete)
                        {
                            Orbits(FlightGlobals.ActiveVessel);
                        }
                        if (this.state == ParameterState.Complete && !lockOut)
                        {
                            OffOrbits(FlightGlobals.ActiveVessel);
                        }
                    }
                }
            }

            //if (HighLogic.LoadedSceneIsFlight && HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEReadoutHelpAllow == true)
            //{
            //    Tools.ObitalPeriodHelper(FlightGlobals.ActiveVessel);
            //}
        }

        protected override void OnLoad(ConfigNode node)
        {                     
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref PeA, 71000, PeA, "pea");
            Tools.ContractLoadCheck(node, ref lockOut, true, lockOut, "lockout");
            Tools.ContractLoadCheck(node, ref orbitType, "orbit", orbitType, "orbittype");
            Tools.ContractLoadCheck(node, ref HasToBeNewVessel, false, HasToBeNewVessel, "HasToBeNewVessel");

        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("pea", PeA);
            node.AddValue("lockout", lockOut);
            node.AddValue("orbittype", orbitType);
            node.AddValue("HasToBeNewVessel", HasToBeNewVessel);
        }

        public void Orbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted || HasToBeNewVessel == false)
            {
                if (vessel.isActiveVessel)
                {
                    double minPeA = PeA - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    double maxPeA = PeA + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    if (vessel.orbit.PeA >= minPeA && vessel.orbit.PeA <= maxPeA)
                    {
                        base.SetComplete();
                    }
                }
            }
        }
        public void OffOrbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted || HasToBeNewVessel == false)
            {
                if (vessel.isActiveVessel)
                {
                    double minPeA = PeA - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    double maxPeA = PeA + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    if (vessel.orbit.PeA < minPeA || vessel.orbit.PeA > maxPeA)
                    {
                        base.SetIncomplete();
                    }
                }
            }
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
    #region Sat PeA OrbitGoal
    public class SatPeAOrbitGoal : ContractParameter
    {
        private CelestialBody targetBody;
        private double PeA = 0.0;
        private bool updated = false;
        private bool lockOut = false;
        private string orbitType = "Orbit";

        public SatPeAOrbitGoal()
        {
        }

        public SatPeAOrbitGoal(CelestialBody target, double maxpeA, string typeOrbit)
        {
            this.targetBody = target;
            this.PeA = maxpeA;
            this.lockOut = false;
            this.orbitType = typeOrbit;
        }

        public SatPeAOrbitGoal(CelestialBody target, double maxpeA, bool lockout, string typeOrbit)
        {
            this.targetBody = target;
            this.PeA = maxpeA;
            this.lockOut = lockout;
            this.orbitType = typeOrbit;
        }

        protected override string GetHashString()
        {
            return targetBody.bodyName + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Reach Target Periapsis around " + targetBody.bodyName + " (" + orbitType + " PeA: " + PeA.ToString("N0") + " m, ±" + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits.ToString("N0") + " m)";
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active && !lockOut)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING)
                {
                    if (FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                    {
                        if (this.state == ParameterState.Incomplete)
                        {
                            Orbits(FlightGlobals.ActiveVessel);
                        }
                        if (this.state == ParameterState.Complete && !lockOut)
                        {
                            OffOrbits(FlightGlobals.ActiveVessel);
                        }
                    }
                }
            }

            //if (HighLogic.LoadedSceneIsFlight && HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEReadoutHelpAllow == true)
            //{
            //    Tools.ObitalPeriodHelper(FlightGlobals.ActiveVessel);
            //}
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref PeA, 71000, PeA, "maxpEa");
            Tools.ContractLoadCheck(node, ref lockOut, true, lockOut, "lockout");
            Tools.ContractLoadCheck(node, ref orbitType, "orbit", orbitType, "orbittype");

        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("maxpEa", PeA);
            node.AddValue("lockout", lockOut);
            node.AddValue("orbittype", orbitType);
        }
        satelliteCoreCheck sc = new satelliteCoreCheck();
        public void Orbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel)
                {
                    double minPeA = PeA - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    double maxPeA = PeA + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    if (vessel.orbit.PeA >= minPeA && vessel.orbit.PeA <= maxPeA)
                    {
                        base.SetComplete();
                        sc.SetPeABoolSatelliteCoreValue(true);
                    }
                }
            }
        }
        public void OffOrbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel)
                {
                    double minPeA = PeA - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    double maxPeA = PeA + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorOrbits;
                    if (vessel.orbit.PeA < minPeA || vessel.orbit.PeA > maxPeA)
                    {
                        base.SetIncomplete();
                    }
                }
            }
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
    #region inclinationGoal

    public class Inclination : ContractParameter
    {
        CelestialBody targetBody;
        private double InclinationValue = 0.0;
        private bool updated = false;
        private bool lockOut = false;

        public Inclination()
        {
        }

        public Inclination(CelestialBody body ,double minInc)
        {
            this.InclinationValue = minInc;
            this.targetBody = body;
            this.lockOut = false;
        }

        public Inclination(CelestialBody body, double minInc, bool lockout)
        {
            this.InclinationValue = minInc;
            this.targetBody = body;
            this.lockOut = lockout;
        }

        protected override string GetHashString()
        {
            return "Launch to Inclination" + InclinationValue + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Reach an inclination of: " + InclinationValue + ". You have a margin of error of " + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorInclintation;
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active && !lockOut)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                GameEvents.onTimeWarpRateChanged.Add(flightReady);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
                GameEvents.onTimeWarpRateChanged.Remove(flightReady);
            }
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.orbit != null && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                {
                    if (FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING)
                    {
                        if (this.state == ParameterState.Incomplete)
                            CheckInclination(FlightGlobals.ActiveVessel);
                        else if (this.state == ParameterState.Complete && !lockOut)
                            OffCheckInclination(FlightGlobals.ActiveVessel);
                    }
                    else if (this.state == ParameterState.Complete && !lockOut)
                    {
                        base.SetIncomplete();
                    }
                }
            }
        }

        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref InclinationValue, 70500, InclinationValue, "minincID");
            Tools.ContractLoadCheck(node, ref lockOut, true, lockOut, "lockout");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);           
            double minincID = InclinationValue;
            node.AddValue("minincID", InclinationValue);
            node.AddValue("lockout", lockOut);
        }

        public void CheckInclination(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (FlightGlobals.ActiveVessel)
                {
                    double maxInclination = InclinationValue + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorInclintation;
                    double minInclination = InclinationValue - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorInclintation;
                    if (vessel.orbit.inclination <= maxInclination && vessel.orbit.inclination >= minInclination)
                        base.SetComplete();
                }
            }
        }
        public void OffCheckInclination(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (FlightGlobals.ActiveVessel)
                {
                    double maxInclination = InclinationValue + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorInclintation;
                    double minInclination = InclinationValue - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorInclintation;
                    if (vessel.orbit.inclination > maxInclination || vessel.orbit.inclination < minInclination)
                        base.SetIncomplete();
                }
            }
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
    #region EccentricGoal

    public class EccentricGoal : ContractParameter
    {
        CelestialBody targetBody;
        private double eccentricity = 0.0;
        private bool updated = false;
        private bool lockOut = false;

        public EccentricGoal()
        {
        }

        public EccentricGoal(CelestialBody body,double minEcc)
        {
            this.eccentricity = minEcc;
            this.targetBody = body;
            this.lockOut = false;
        }

        public EccentricGoal(CelestialBody body, double minEcc, bool lockout)
        {
            this.eccentricity = minEcc;
            this.targetBody = body;
            this.lockOut = lockout;
        }

        protected override string GetHashString()
        {
            return "Bring vessel into target orbital eccentricity" + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Bring vessel to Target Eccentricity of " + eccentricity.ToString("F2");
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active && !lockOut)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                GameEvents.onTimeWarpRateChanged.Add(flightReady);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated && !lockOut)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
                GameEvents.onTimeWarpRateChanged.Remove(flightReady);
            }
        }

        protected override void OnUpdate()
        {
            if (this.Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                {
                    if (this.state == ParameterState.Incomplete)
                    {
                        CheckEccentricity(FlightGlobals.ActiveVessel);
                    }
                    if (this.state == ParameterState.Complete && !lockOut)
                    {
                        ReCheckEccentricity(FlightGlobals.ActiveVessel);
                    }
                }
            }
        }

        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node,ref eccentricity,0,eccentricity,"mineccn");
            Tools.ContractLoadCheck(node, ref lockOut, true, lockOut, "lockout");

        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("mineccn", eccentricity);
            node.AddValue("lockout", lockOut);
        }

        public void CheckEccentricity(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                double maxeccn = eccentricity + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorEccentric;
                double mineccn = eccentricity - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorEccentric;
                if (vessel.situation == Vessel.Situations.ORBITING && vessel.orbit.eccentricity <= maxeccn && vessel.orbit.eccentricity >= mineccn)
                    base.SetComplete();
            }
        }
        public void ReCheckEccentricity(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                double maxeccn = eccentricity + HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorEccentric;
                double mineccn = eccentricity - HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEErrorEccentric;
                if (vessel.situation == Vessel.Situations.ORBITING && (vessel.orbit.eccentricity > maxeccn || vessel.orbit.eccentricity < mineccn))
                    base.SetIncomplete();
            }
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
    #region OrbiatlPeriod Goal
    public class OrbitalPeriod : ContractParameter
    {
        CelestialBody targetBody;
        private double minOrbitalPeriod = 0.0;
        private double maxOrbitalPeriod = 0.0;
        private bool updated = false;
        private bool lockOut = false;

        public OrbitalPeriod()
        {
        }

        public OrbitalPeriod(CelestialBody body,double minOrb, double maxOrb)
        {
            this.minOrbitalPeriod = minOrb;
            this.maxOrbitalPeriod = maxOrb;
            this.targetBody = body;
            this.lockOut = false;
        }

        public OrbitalPeriod(CelestialBody body, double minOrb, double maxOrb, bool lockout)
        {
            this.minOrbitalPeriod = minOrb;
            this.maxOrbitalPeriod = maxOrb;
            this.targetBody = body;
            this.lockOut = lockout;
        }

        protected override string GetHashString()
        {
            return "Launch to Orbital Period" + maxOrbitalPeriod + minOrbitalPeriod + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Reach Orbital Period Between: " + Tools.ConvertMinsHours(minOrbitalPeriod) + " and: " + Tools.ConvertMinsHours(maxOrbitalPeriod);
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active && !lockOut)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.situation == Vessel.Situations.ORBITING)
                    if (FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                    {
                        if (this.state == ParameterState.Incomplete)
                        {
                            CheckOrbitalPeriod(FlightGlobals.ActiveVessel);
                        }
                        if (this.state == ParameterState.Complete && !lockOut)
                        {
                            OffCheckOrbitalPeriod(FlightGlobals.ActiveVessel);
                        }
                        //if (HighLogic.LoadedSceneIsFlight && HighLogic.CurrentGame.Parameters.CustomParams<MCE_IntergratedSettings3>().MCEReadoutHelpAllow == true)
                        //{
                        //    Tools.ObitalPeriodHelper(FlightGlobals.ActiveVessel);
                        //}
                    }             
            }
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref maxOrbitalPeriod, 10000, maxOrbitalPeriod, "maxOrbID");
            Tools.ContractLoadCheck(node, ref minOrbitalPeriod, 95000, minOrbitalPeriod, "minOrbID");
            Tools.ContractLoadCheck(node, ref lockOut, true, lockOut, "lockout");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            double maxOrbID = maxOrbitalPeriod;
            node.AddValue("maxOrbID", maxOrbitalPeriod);
            double minOrbID = minOrbitalPeriod;
            node.AddValue("minOrbID", minOrbitalPeriod);
            node.AddValue("lockout", lockOut);
        }

        public void CheckOrbitalPeriod(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel)
                {
                    if (vessel.orbit.period <= maxOrbitalPeriod && vessel.orbit.period >= minOrbitalPeriod)
                        base.SetComplete();
                }
            }
        }
        public void OffCheckOrbitalPeriod(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel)
                {
                    if (vessel.orbit.period > maxOrbitalPeriod || vessel.orbit.period < minOrbitalPeriod)
                        base.SetIncomplete();
                }
            }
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
    #region AltitudeGoal
    public class AltitudeGoal : ContractParameter
    {
        private CelestialBody targetBody;
        private double minAlt = 0.0;
        private bool updated = false;
        private bool lockOut = false;

        public AltitudeGoal()
        {
        }

        public AltitudeGoal(CelestialBody target, double minapA)
        {
            this.targetBody = target;
            this.minAlt = minapA;
            this.lockOut = false;
        }

        public AltitudeGoal(CelestialBody target, double minapA, bool lockout)
        {
            this.targetBody = target;
            this.minAlt = minapA;
            this.lockOut = lockout;
        }
        protected override string GetHashString()
        {
            return targetBody.bodyName + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Achieve an altitude of at least: " + minAlt.ToString("N0");
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active && !lockOut)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
            else { }
        }

        protected override void OnUnregister()
        {
            if (updated && !lockOut)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
            else { }
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                {
                    if (this.state == ParameterState.Incomplete)
                    {
                        Orbits(FlightGlobals.ActiveVessel);
                    }
                    if (this.state == ParameterState.Complete && !lockOut)
                    {
                        OffOrbits(FlightGlobals.ActiveVessel);
                    }
                    else { }
                }
                else { }
            }
            else { }
        }

        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref minAlt, 71000, minAlt, "alt");
            Tools.ContractLoadCheck(node, ref lockOut, true, lockOut, "lockout");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);

            node.AddValue("alt", minAlt);
            node.AddValue("lockout", lockOut);
        }

        public void Orbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel)
                {
                    if (vessel.orbit.altitude >= minAlt)
                    {
                        base.SetComplete();
                    }
                    else { }
                }
                else { }
            }
            else { }
        }
        public void OffOrbits(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel)
                {
                    if (vessel.orbit.altitude <= minAlt)
                    {
                        base.SetIncomplete();
                    }
                    else { }
                }
                else { }
            }
            else { }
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
    #region Agena In Orbit Goal
    public class AgenaInOrbit : ContractParameter
    {
        private CelestialBody targetBody;
        private string vesselID = "none";
        private bool updated = false;

        public AgenaInOrbit()
        {
        }

        public AgenaInOrbit(CelestialBody target)
        {
            this.targetBody = target;
        }
        protected override string GetHashString()
        {
            return targetBody.bodyName + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Build and Launch Agena Target Vehicle\n" +
                "Your current active vehicle at launch will be\n" +
                "Recorded as the Agena Vehicle";
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            updated = false;
            if (Root.ContractState == Contract.State.Active)
            {
                GameEvents.onFlightReady.Add(flightReady);
                GameEvents.onVesselChange.Add(vesselChange);
                updated = true;
            }
            else { }
        }

        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onFlightReady.Remove(flightReady);
                GameEvents.onVesselChange.Remove(vesselChange);
            }
            else { }
        }

        protected override void OnUpdate()
        {
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.situation != Vessel.Situations.PRELAUNCH)
                launchAgena(FlightGlobals.ActiveVessel);
            else { }
        }

        protected override void OnLoad(ConfigNode node)
        {         
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref vesselID, "DefaultLoaded", vesselID, "vesselid");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("vesselid", vesselID);
        }

        public void launchAgena(Vessel vessel)
        {
            if (vessel.isActiveVessel)
            {
                base.SetComplete();
            }
            else { }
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
    #region Crash Goal
    public class CrashGoal : ContractParameter
    {
        private CelestialBody targetBody;
        private bool ReadyToCrash = false;
        private bool updated = false;

        public CrashGoal()
        {
        }

        public CrashGoal(CelestialBody target)
        {
            this.targetBody = target;
        }
        protected override string GetHashString()
        {
            return targetBody.bodyName + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "Crash your vessel into " + targetBody;
        }

        protected override void OnUpdate()
        {
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.orbit != null && FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
            {
                ReadyToCrash = true;
            }
            else { }
        }

        protected override void OnRegister()
        {
            updated = false;
            if (Root.ContractState == Contract.State.Active)
            {
                GameEvents.onCrash.Add(crashGoal);
                updated = true;
            }
            else { }

        }
        protected override void OnUnregister()
        {
            if (updated)
            {
                GameEvents.onCrash.Remove(crashGoal);
            }
            else { }
        }

        protected override void OnLoad(ConfigNode node)
        {           
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref ReadyToCrash, false, ReadyToCrash, "readybool");
        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            node.AddValue("readybool", ReadyToCrash);
        }

        public void crashGoal(EventReport ev)
        {
            if (ReadyToCrash)
                base.SetComplete();
            else { }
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
    #region Flyby Goal
    public class FlyByCelestialBodyGoal : ContractParameter
    {
        private CelestialBody targetBody;
        private double maxheight = 0.0;
        private double minheight = 0.0;
        private bool lockOut = false;

        public FlyByCelestialBodyGoal()
        {
        }

        public FlyByCelestialBodyGoal(CelestialBody target, double maxpeA, double minpeA)
        {
            this.targetBody = target;
            this.maxheight = maxpeA;
            this.minheight = minpeA;
            this.lockOut = false;
        }

        public FlyByCelestialBodyGoal(CelestialBody target, double maxpeA, double minpeA, bool lockout)
        {
            this.targetBody = target;
            this.maxheight = maxpeA;
            this.minheight = minpeA;
            this.lockOut = lockout;
        }

        protected override string GetHashString()
        {
            return targetBody.bodyName + this.Root.MissionSeed.ToString();
        }
        protected override string GetTitle()
        {
            return "FlyBy: " + targetBody.bodyName + "  Between an altitude of: " + maxheight + "  And: " + minheight;
        }

        protected override void OnUpdate()
        {
            if (Root.ContractState == Contract.State.Active)
            {
                if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.orbit != null)
                {
                    if (FlightGlobals.ActiveVessel.orbit.referenceBody.Equals(targetBody))
                    {
                        if (this.state == ParameterState.Incomplete)
                        {
                            flyby(FlightGlobals.ActiveVessel);
                        }
                        else { }
                    }
                    else { }
                }
                else { }
            }
            else { }                 
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
            Tools.ContractLoadCheck(node, ref maxheight, 71000, maxheight, "maxpEa");
            Tools.ContractLoadCheck(node, ref minheight, 70500, minheight, "minpEa");
            Tools.ContractLoadCheck(node, ref lockOut, true, lockOut, "lockout");

        }
        protected override void OnSave(ConfigNode node)
        {
            int bodyID = targetBody.flightGlobalsIndex;
            node.AddValue("targetBody", bodyID);
            double maxPpAID = maxheight;
            node.AddValue("maxpEa", maxPpAID);
            double MinPeAID = minheight;
            node.AddValue("minpEa", MinPeAID);
            node.AddValue("lockout", lockOut);
        }

        public void flyby(Vessel vessel)
        {
            if (vessel.launchTime > this.Root.DateAccepted)
            {
                if (vessel.isActiveVessel)
                {

                    if (vessel.orbit.altitude >= minheight && vessel.orbit.altitude <= maxheight)
                    {
                        base.SetComplete();
                    }
                    else { }
                }
                else { }
            }
            else { }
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

    #region Kerbin Flight Bonus Goal
    public enum KerbinFlightBonusTier
    {
        Suborbital = 0,
        Orbit = 1,
        DeepSpace = 2
    }

    // MC3-REVIEW: Optional milestone bonuses for Kerbin Surface Landing missions (Suborbital -> Orbit -> Deep Space).
    public class KerbinFlightBonusGoal : ContractParameter
    {
        private int tierValue = 0;

        internal int TierValue => tierValue;

        public KerbinFlightBonusGoal()
        {
        }

        public KerbinFlightBonusGoal(KerbinFlightBonusTier tier)
        {
            this.tierValue = (int)tier;
        }

        protected override string GetHashString()
        {
            return "KerbinFlightBonus_" + tierValue + "_" + (Root != null ? Root.MissionSeed.ToString() : "0");
        }

        protected override string GetTitle()
        {
            CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
            string homeName = home != null ? home.bodyName : "Kerbin";
            double highKm = (home != null && home.scienceValues != null && home.scienceValues.spaceAltitudeThreshold > 0
                ? home.scienceValues.spaceAltitudeThreshold
                : 250000.0) / 1000.0;

            switch ((KerbinFlightBonusTier)tierValue)
            {
                case KerbinFlightBonusTier.Suborbital:
                    return "Bonus: Reach Suborbital Spaceflight (above atmosphere)";
                case KerbinFlightBonusTier.Orbit:
                    return "Bonus: Achieve Orbit around " + homeName;
                case KerbinFlightBonusTier.DeepSpace:
                    return string.Format("Bonus: Reach High {0} Orbit (> {1:0.#} km)", homeName, highKm);
                default:
                    return "Bonus: Spaceflight Milestone";
            }
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = true;
        }

        protected override void OnUpdate()
        {
            if (this.State == ParameterState.Complete || Root == null || Root.ContractState != Contract.State.Active)
                return;
            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.ActiveVessel == null)
                return;

            Vessel v = FlightGlobals.ActiveVessel;
            if (!v.isActiveVessel || v.launchTime <= Root.DateAccepted || v.situation == Vessel.Situations.PRELAUNCH)
                return;
            if (v.GetCrewCount() <= 0)
                return;

            CelestialBody home = Planetarium.fetch != null ? Planetarium.fetch.Home : null;
            bool reached = false;

            switch ((KerbinFlightBonusTier)tierValue)
            {
                case KerbinFlightBonusTier.Suborbital:
                    reached = home != null && v.mainBody == home &&
                        (v.situation == Vessel.Situations.SUB_ORBITAL || v.situation == Vessel.Situations.ORBITING);
                    break;
                case KerbinFlightBonusTier.Orbit:
                    reached = home != null && v.mainBody == home &&
                        v.situation == Vessel.Situations.ORBITING;
                    break;
                case KerbinFlightBonusTier.DeepSpace:
                    if (home != null && v.mainBody == home && v.situation == Vessel.Situations.ORBITING)
                    {
                        double highAlt = home.scienceValues != null && home.scienceValues.spaceAltitudeThreshold > 0
                            ? home.scienceValues.spaceAltitudeThreshold
                            : 250000.0;
                        reached = v.altitude >= highAlt;
                    }
                    break;
            }

            if (reached)
                base.SetComplete();
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref tierValue, 0, tierValue, "tier");
        }

        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("tier", tierValue);
        }
    }
    #endregion
}
