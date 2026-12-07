using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC
{
    class Tools
    {
        public static CelestialBody GetSafeBody(int index)
        {
            if (FlightGlobals.Bodies != null && index >= 0 && index < FlightGlobals.Bodies.Count && FlightGlobals.Bodies[index] != null)
                return FlightGlobals.Bodies[index];

            return Planetarium.fetch != null ? Planetarium.fetch.Home : null;
        }

        /// <summary>
        /// Returns a clean, player-friendly body name with KSP's ^N localization suffix stripped.
        /// </summary>
        public static string GetCleanBodyName(CelestialBody body)
        {
            if (body == null)
                return "Unknown Body";
            string raw = !string.IsNullOrEmpty(body.displayName) ? body.displayName : body.name;
            if (string.IsNullOrEmpty(raw))
                return "Unknown Body";
            int caretIdx = raw.IndexOf('^');
            return caretIdx >= 0 ? raw.Substring(0, caretIdx) : raw;
        }

        /// <summary>
        /// Appends " (BodyName)" to a contract title unless the body name is already present.
        /// </summary>
        public static string AppendBodyIfMissing(string title, CelestialBody body)
        {
            string safeTitle = string.IsNullOrEmpty(title) ? "Mission" : title.Trim();
            if (body == null)
                return safeTitle;
            string bodyName = GetCleanBodyName(body);
            if (safeTitle.IndexOf(bodyName, StringComparison.OrdinalIgnoreCase) >= 0)
                return safeTitle;
            if (!string.IsNullOrEmpty(body.name) && safeTitle.IndexOf(body.name, StringComparison.OrdinalIgnoreCase) >= 0)
                return safeTitle;
            return safeTitle + " (" + bodyName + ")";
        }

        // =========================================================================
        // Custom Tech Tree Resilience (Fallback When Stock Node IDs Are Renamed)
        // =========================================================================

        private static HashSet<string> cachedTreeNodeIds;

        /// <summary>
        /// Checks whether a stock tech node is unlocked, with an automatic fallback for
        /// custom tech trees (e.g. RP-1 / Tetrix) that rename or remove stock node IDs.
        /// If the node exists in the active TechTree, standard Career locking applies.
        /// </summary>
        internal static bool IsTechUnlocked(string techId, bool allowMissingNodeFallback = true)
        {
            if (string.IsNullOrEmpty(techId) || ResearchAndDevelopment.Instance == null)
                return true;

            if (ResearchAndDevelopment.GetTechnologyState(techId) == RDTech.State.Available)
                return true;

            if (!allowMissingNodeFallback)
                return false;

            if (DoesTechNodeExistInActiveTree(techId))
                return false;

            return HasFallbackCapabilityUnlocked(techId);
        }

        private static bool DoesTechNodeExistInActiveTree(string techId)
        {
            if (cachedTreeNodeIds == null || cachedTreeNodeIds.Count == 0)
            {
                var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (GameDatabase.Instance != null)
                {
                    ConfigNode[] trees = GameDatabase.Instance.GetConfigNodes("TechTree");
                    if (trees != null)
                    {
                        foreach (ConfigNode tree in trees)
                        {
                            ConfigNode[] nodes = tree?.GetNodes("RDNode");
                            if (nodes == null) continue;
                            foreach (ConfigNode node in nodes)
                            {
                                string id = node?.GetValue("id");
                                if (!string.IsNullOrEmpty(id))
                                    ids.Add(id);
                            }
                        }
                    }
                }

                if (PartLoader.LoadedPartsList != null)
                {
                    foreach (AvailablePart ap in PartLoader.LoadedPartsList)
                    {
                        if (ap != null && !string.IsNullOrEmpty(ap.TechRequired))
                            ids.Add(ap.TechRequired);
                    }
                }

                if (ids.Count == 0)
                    return true; // Fail safe: don't auto-unlock if tech tree hasn't loaded yet.

                cachedTreeNodeIds = ids;
            }

            return cachedTreeNodeIds.Contains(techId);
        }

        private static bool HasFallbackCapabilityUnlocked(string techId)
        {
            switch (techId)
            {
                case "survivability":
                    return IsAnyPartWithModuleUnlocked("ModuleParachute", false);
                case "landing":
                    return IsAnyPartWithModuleUnlocked("ModuleLandingLeg", false);
                case "unmannedTech":
                    return IsAnyPartWithModuleUnlocked("ModuleCommand", true);
                case "fieldScience":
                    return IsAnyPartWithModuleUnlocked("ModuleWheelBase", false);
                case "electrics":
                    return IsAnyPartWithModuleUnlocked("ModuleDeployableSolarPanel", false);
                case "advConstruction":
                    return IsAnyPartWithModuleUnlocked("RepairPanel", false);
                // Bug fix — Lesson learned: CustomBuildStation requires "spaceExploration"; fall back to
                // unlocked docking ports on custom/overhaul tech trees that rename stock node IDs.
                case "spaceExploration":
                    return IsAnyPartWithModuleUnlocked("ModuleDockingNode", false);
                case "start":
                case "basicScience":
                case "basicRocketry":
                case "heavyRocketry":
                case "advFlightControl":
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsAnyPartWithModuleUnlocked(string moduleName, bool requireZeroMinCrew)
        {
            if (PartLoader.LoadedPartsList == null)
                return false;

            foreach (AvailablePart ap in PartLoader.LoadedPartsList)
            {
                if (ap == null || ap.partPrefab == null || ap.partPrefab.Modules == null)
                    continue;

                if (!ResearchAndDevelopment.PartTechAvailable(ap))
                    continue;

                if (!ap.partPrefab.Modules.Contains(moduleName))
                    continue;

                if (requireZeroMinCrew)
                {
                    ModuleCommand cmd = ap.partPrefab.Modules.GetModule<ModuleCommand>();
                    if (cmd == null || cmd.minimumCrew > 0)
                        continue;
                }

                return true;
            }

            return false;
        }

        internal static Contracts.Agents.Agent GetMalkuthAgent()
        {
            if (Contracts.Agents.AgentList.Instance == null)
                return null;

            return Contracts.Agents.AgentList.Instance.GetAgent("Malkuth Industries")
                ?? Contracts.Agents.AgentList.Instance.GetAgentbyTitle("Malkuth Industries Space Division");
        }

        // MC3-REVIEW: Shared optional repair-panel goal for all satellite/station orbit contracts (never mandatory).
        internal static void TryAddOptionalRepairPanel(Contracts.Contract contract, CelestialBody targetBody, float bonusFunds = 8000f)
        {
            if (contract == null || targetBody == null)
                return;

            if (!IsTechUnlocked("advConstruction"))
                return;

            MCE_IntergratedSettings s1 = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings>();
            if (s1 != null && !s1.RepairContracts)
                return;

            float payMult = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>()?.MCEContractPayoutMult ?? 1f;
            Contracts.ContractParameter repairGoal = contract.AddParameter(
                new MCEParameters.PartGoal("Repair Panel", "Small Repair Panel", 1, true, true), null);
            repairGoal.Optional = true;
            repairGoal.SetFunds(bonusFunds * payMult, targetBody);
        }

        // MC3-REVIEW: (Lesson Learned / Dev Find) Stock KSP's ParameterStateChange event can miss
        // completing a contract when an optional parameter (e.g., Repair Panel) is Incomplete.
        // Calling this from OnUpdate() guarantees Active contracts complete once all required parameters pass.
        internal static void TryCompleteIfAllNonOptionalParametersComplete(Contracts.Contract contract)
        {
            if (contract == null || contract.ContractState != Contracts.Contract.State.Active)
                return;

            if (contract.AllParameters == null)
                return;

            bool hasParameter = false;
            foreach (Contracts.ContractParameter p in contract.AllParameters)
            {
                hasParameter = true;
                if (!p.Optional && p.State != Contracts.ParameterState.Complete)
                    return;
            }

            if (hasParameter)
                contract.Complete();
        }

        public static int GetSafeBodyIndex(int index)
        {
            CelestialBody body = GetSafeBody(index);
            return body != null ? body.flightGlobalsIndex : 1;
        }

        public static int CycleIndex(int current, int delta, int count, int minIndex = 0)
        {
            if (count <= minIndex)
                return minIndex;

            int span = count - minIndex;
            int offset = ((current - minIndex + delta) % span + span) % span;
            return minIndex + offset;
        }

        public static int RandomNumber(int range1, int range2)
        {
            range1 = Math.Abs(range1);
            range2 = Math.Abs(range2);
            int value = UnityEngine.Random.Range(range1, range2);
            Log.Info("range 1 Is = " + range1 + ", Range 2 is = " + range2 + ", Total Value is = " + value);            
            return value;
        }
        public static float FloatRandomNumber(float range1, float range2)
        {
            float value = UnityEngine.Random.Range(range1, range2);

            return value;
        }

        public static double NormalizeLongitude(double lon)
        {
            while (lon > 180.0) lon -= 360.0;
            while (lon < -180.0) lon += 360.0;
            return lon;
        }

        public static double ClampLatitude(double lat, double maxAbs = 85.0)
        {
            return Math.Max(-maxAbs, Math.Min(maxAbs, lat));
        }

        public static double GetAngularDistanceDeg(double lat1Deg, double lon1Deg, double lat2Deg, double lon2Deg)
        {
            double lat1 = lat1Deg * Mathf.Deg2Rad;
            double lat2 = lat2Deg * Mathf.Deg2Rad;
            double dLat = (lat2Deg - lat1Deg) * Mathf.Deg2Rad;
            double dLon = NormalizeLongitude(lon2Deg - lon1Deg) * Mathf.Deg2Rad;

            double sinHalfLat = Math.Sin(dLat * 0.5);
            double sinHalfLon = Math.Sin(dLon * 0.5);
            double a = (sinHalfLat * sinHalfLat) + (Math.Cos(lat1) * Math.Cos(lat2) * sinHalfLon * sinHalfLon);
            double c = 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0.0, 1.0 - a)));
            return c * Mathf.Rad2Deg;
        }

        internal static CelestialBody GetReachedSolidBody(List<CelestialBody> reached, bool preferNonHome = true)
        {
            if (reached == null || reached.Count == 0)
                return null;

            List<CelestialBody> solid = new List<CelestialBody>();
            foreach (CelestialBody body in reached)
            {
                if (body != null && body.hasSolidSurface)
                    solid.Add(body);
            }

            if (solid.Count == 0)
                return null;

            if (preferNonHome && Planetarium.fetch != null && Planetarium.fetch.Home != null)
            {
                List<CelestialBody> offWorld = new List<CelestialBody>();
                foreach (CelestialBody body in solid)
                {
                    if (!body.Equals(Planetarium.fetch.Home))
                        offWorld.Add(body);
                }
                if (offWorld.Count > 0)
                    return offWorld[SaveInfo.rnd.Next(offWorld.Count)];
            }

            return solid[SaveInfo.rnd.Next(solid.Count)];
        }

        internal static bool FindDryLandingCoordinates(CelestialBody body, out double lat, out double lon, double maxAbsLat = 65.0)
        {
            lat = 0.0;
            lon = 0.0;
            if (body == null || !body.hasSolidSurface)
                return false;

            for (int attempt = 0; attempt < 25; attempt++)
            {
                double candidateLat = (SaveInfo.rnd.NextDouble() * 2.0 - 1.0) * maxAbsLat;
                double candidateLon = (SaveInfo.rnd.NextDouble() * 360.0) - 180.0;
                if (!body.ocean || body.TerrainAltitude(candidateLat, candidateLon) > 25.0)
                {
                    lat = Math.Round(candidateLat, 2);
                    lon = Math.Round(candidateLon, 2);
                    return true;
                }
            }

            return false;
        }

        internal static bool FindNearbyDryWaypoint(CelestialBody body, double baseLat, double baseLon, double minOffsetDeg, double maxOffsetDeg, out double outLat, out double outLon)
        {
            outLat = ClampLatitude(baseLat, 80.0);
            outLon = NormalizeLongitude(baseLon);
            if (body == null || !body.hasSolidSurface)
                return false;

            for (int attempt = 0; attempt < 25; attempt++)
            {
                double angle = SaveInfo.rnd.NextDouble() * Math.PI * 2.0;
                double dist = minOffsetDeg + (SaveInfo.rnd.NextDouble() * (maxOffsetDeg - minOffsetDeg));
                double candidateLat = ClampLatitude(baseLat + (Math.Sin(angle) * dist), 80.0);
                double cosLat = Math.Max(0.25, Math.Cos(candidateLat * Mathf.Deg2Rad));
                double candidateLon = NormalizeLongitude(baseLon + ((Math.Cos(angle) * dist) / cosLat));

                if (!body.ocean || body.TerrainAltitude(candidateLat, candidateLon) > 15.0)
                {
                    outLat = Math.Round(candidateLat, 2);
                    outLon = Math.Round(candidateLon, 2);
                    return true;
                }
            }

            return false;
        }

        public static double GetRandomLongOrLat(double BaseLatitude, int MaxDistance)
        {
            double NLatitude = BaseLatitude;
            int NegMaxDistance = 0 - MaxDistance;
            int minDist = Math.Min(NegMaxDistance, MaxDistance);
            int maxDist = Math.Max(NegMaxDistance, MaxDistance);
            BaseLatitude = NLatitude + UnityEngine.Random.Range(minDist, maxDist);
            //Log.Info("Base Latitude is: " + NLatitude + "New Value is: " + BaseLatitude);
            return BaseLatitude;
        }
       
        public static double ConvertDays(double seconds)
        {
            double newValue;
            newValue = seconds / 86400;
            return newValue;
        }
        public static String ConvertMinsHours(double seconds)
        {
            int h = (int)(seconds / (60.0 * 60.0));
            seconds = seconds % (60.0 * 60.0);
            int m = (int)(seconds / (60.0));
            seconds = seconds % (60.0);

            List<String> count = new List<String>();

            if (h > 0)
            {
                count.Add(String.Format("{0}:hours ", h));
            }

            if (m > 0)
            {
                count.Add(String.Format("{0}:mins ", m));
            }

            if (seconds > 0)
            {
                count.Add(String.Format("{0:00}:secs ", seconds));
            }

            if (count.Count > 0)
            {
                return String.Join(" ", count.ToArray());
            }
            else
            {
                return "0s";
            }

        }
        
        public static String formatTime(double seconds)
        {
            int y = (int)(seconds / (6.0 * 60.0 * 60.0 * 426.08));
            seconds = seconds % (6.0 * 60.0 * 60.0 * 426.08);
            int d = (int)(seconds / (6.0 * 60.0 * 60.0));
            seconds = seconds % (6.0 * 60.0 * 60.0);
            int h = (int)(seconds / (60.0 * 60.0));
            seconds = seconds % (60.0 * 60.0);
            int m = (int)(seconds / (60.0));
            seconds = seconds % (60.0);

            List<String> count = new List<String>();

            if (y > 0)
            {
                count.Add(String.Format("{0}:year ", y));
            }

            if (d > 0)
            {
                count.Add(String.Format("{0}:days ", d));
            }

            if (h > 0)
            {
                count.Add(String.Format("{0}:hours ", h));
            }

            if (m > 0)
            {
                count.Add(String.Format("{0}:mins ", m));
            }

            if (seconds > 0)
            {
                count.Add(String.Format("{0:00}:secs ", seconds));
            }

            if (count.Count > 0)
            {
                return String.Join(" ", count.ToArray());
            }
            else
            {
                return "0s";
            }
        }
        
        public static double getAOPCalc(double a, double b)
        {
            double result = a / b;
            return result;
        }
        public static double DeltaVCalc(double isp, double Fmass, double Emass)
        {
            double GravityCon = 9.807;
            double DeltaVCal = 0;
            DeltaVCal = Math.Round(isp * GravityCon * Math.Log(Fmass / Emass));
            return DeltaVCal;
        }

        /// <summary>
        /// Males for the Orbit and Landing Contracts.
        /// </summary>
        /// <param name="KerbNumbers"></param>
        public static void SpawnCivilianKerbMCE(int KerbNumbers)
        {
            int TestCivs = 1;                
            foreach (string name2 in SaveInfo.TourisNames)
            {
                if (TestCivs <= KerbNumbers)
                {
                    ProtoCrewMember newKerb = HighLogic.CurrentGame.CrewRoster.GetNewKerbal(ProtoCrewMember.KerbalType.Tourist);
                    newKerb.rosterStatus = ProtoCrewMember.RosterStatus.Available;
                    newKerb.ChangeName(name2);
                    TestCivs++;
                    //Log.Info("MCE Created Civilian " + newKerb.name + " " + newKerb.gender);
                }
            }

        }
        /// <summary>
        /// Females for the Station Transfers Contracts
        /// </summary>
        /// <param name="KerbNumbers"></param>
        public static void SpawnCivilianKerbMCE2(int KerbNumbers)
        {
            int TestCivs = 1;            
            foreach (string name2 in SaveInfo.TourisNames2)
            {
                if (TestCivs <= KerbNumbers)
                {
                    ProtoCrewMember newKerb = HighLogic.CurrentGame.CrewRoster.GetNewKerbal(ProtoCrewMember.KerbalType.Tourist);
                    newKerb.rosterStatus = ProtoCrewMember.RosterStatus.Available;
                    newKerb.ChangeName(name2);
                    TestCivs++;
                    //Log.Info("MCE Created Civilian " + newKerb.name + " " + newKerb.gender);
                }
            }

        }
        /// <summary>
        /// Both males and females are stored in sepeate list.
        /// </summary>
        public static void CivilianGoHome()
        {
            SaveInfo.TourisNames.Clear();
            CivilianName();         
            foreach (string name2 in SaveInfo.TourisNames)
            {
                HighLogic.CurrentGame.CrewRoster.Remove(name2);
                //Log.Info("MCE Removed Civilian " + name2);
            }
        }
        public static void CivilianGoHome2()
        {
            SaveInfo.TourisNames2.Clear();
            CivilianName2();
            foreach (string name2 in SaveInfo.TourisNames2)
            {               
                HighLogic.CurrentGame.CrewRoster.Remove(name2);
                //Log.Info("MCE Removed Civilian " + name2);
            }
        }
      
        public static void CivilianName()
        {
            SaveInfo.TourisNames.Add("Sam Kerbman");
            SaveInfo.TourisNames.Add("Tim Kerbman");
            SaveInfo.TourisNames.Add("Jean Kerbman");
            SaveInfo.TourisNames.Add("Frank Kerbman");
            SaveInfo.TourisNames.Add("Jackson Kerbman");
            SaveInfo.TourisNames.Add("Hoogan Kerbman");
            SaveInfo.TourisNames.Add("Dean Kerbman");
            SaveInfo.TourisNames.Add("John Kerbman");
            SaveInfo.TourisNames.Add("Fredrick Kerbman");
            SaveInfo.TourisNames.Add("Hillbilly Kerbman");
            SaveInfo.TourisNames.Add("Sampson Kerbman");
            SaveInfo.TourisNames.Add("Dick Kerbman");
            SaveInfo.TourisNames.Add("Eliot Kerbman");
            SaveInfo.TourisNames.Add("Father Kerbman");
            SaveInfo.TourisNames.Add("George Kerbman");
            SaveInfo.TourisNames.Add("Obama Kerbman");
            SaveInfo.TourisNames.Add("Hick Kerbman");
            SaveInfo.TourisNames.Add("Rude Kerbman");

           
        }
        public static void CivilianName2()
        {
            SaveInfo.TourisNames2.Add("Lisa Kerbet");
            SaveInfo.TourisNames2.Add("Kara Kerbet");
            SaveInfo.TourisNames2.Add("Wendy Kerbet");
            SaveInfo.TourisNames2.Add("Frita Kerbet");
            SaveInfo.TourisNames2.Add("Janet Kerbet");
            SaveInfo.TourisNames2.Add("Kitty Kerbet");
            SaveInfo.TourisNames2.Add("Frienda Kerbet");
            SaveInfo.TourisNames2.Add("Jill Kerbet");
            SaveInfo.TourisNames2.Add("Jane Kerbet");
            SaveInfo.TourisNames2.Add("Gloria Kerbet");
            SaveInfo.TourisNames2.Add("Glop Kerbet");
            SaveInfo.TourisNames2.Add("Hotstuff Kerbet");
            SaveInfo.TourisNames2.Add("Elizabeth Kerbet");
            SaveInfo.TourisNames2.Add("Michelle Kerbet");
            SaveInfo.TourisNames2.Add("Brenda Kerbet");
            SaveInfo.TourisNames2.Add("Orana Kerbet");
            SaveInfo.TourisNames2.Add("Hiedi Kerbet");
            SaveInfo.TourisNames2.Add("Kat Kerbet");

            
        }      

        public static void GroundStationRangeHelper(Vessel v, string GstationName, bool inRangeTF)
        {
            ScreenMessages.PostScreenMessage("Ground Station " + GstationName + "In range? " + inRangeTF, .001f);
        }

        public static void ContractLoadCheck<t>(ConfigNode node, ref t value, t backupDefault, string valueName, string savedFile)
        {
            if (node == null || !node.HasValue(savedFile))
            {
                value = backupDefault;
                return;
            }
            try
            {
                string i = node.GetValue(savedFile);
                value = (t)(object)i;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("MCE Exeption failed to load contract saved value for strings " + valueName + " " + savedFile + "Backup Loaded: " + backupDefault + " Node Name: " + node.name);
                Debug.LogWarning(ex.Message + " " + ex.StackTrace);
                value = backupDefault;

            }
        }
      
        public static void ContractLoadCheck<t>(ConfigNode node, ref t value, t backupDefault, float valueName, string savedFile)
        {
            if (node == null || !node.HasValue(savedFile))
            {
                value = backupDefault;
                return;
            }
            try
            {
                float i = float.Parse(node.GetValue(savedFile), CultureInfo.InvariantCulture);
                value = (t)(object)i;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("MCE Exeption failed to load contract saved value for floats " + valueName + " " + savedFile + "Backup Loaded " + backupDefault + " Node Name: " + node.name);
                Debug.LogWarning(ex.Message + " " + ex.StackTrace);
                value = backupDefault;

            }
        }
        public static void ContractLoadCheck<t>(ConfigNode node, ref t value, t backupDefault, int valueName, string savedFile)
        {
            if (node == null || !node.HasValue(savedFile))
            {
                value = backupDefault;
                return;
            }
            try
            {
                int i = int.Parse(node.GetValue(savedFile), CultureInfo.InvariantCulture);
                value = (t)(object)i;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("MCE Exeption failed to load contract saved value for intergers " + valueName + " " + savedFile + "Backup Loaded " + backupDefault + " Node Name: " + node.name);
                Debug.LogWarning(ex.Message + " " + ex.StackTrace);
                value = backupDefault;
            }
        }
        public static void ContractLoadCheck<t>(ConfigNode node, ref t value, t backupDefault, double valueName, string savedFile)
        {
            if (node == null || !node.HasValue(savedFile))
            {
                value = backupDefault;
                return;
            }
            try
            {
                double i = double.Parse(node.GetValue(savedFile), CultureInfo.InvariantCulture);
                value = (t)(object)i;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("MCE Exeption failed to load contract saved value for doubles " + valueName + " " + savedFile + "Backup Loaded " + backupDefault + " Node Name: " + node.name);
                Debug.LogWarning(ex.Message + " " + ex.StackTrace);
                value = backupDefault;
            }
        }
        public static void ContractLoadCheck<t>(ConfigNode node, ref t value, t backupDefault, bool valueName, string savedFile)
        {
            if (node == null || !node.HasValue(savedFile))
            {
                value = backupDefault;
                return;
            }
            try
            {
                bool i = bool.Parse(node.GetValue(savedFile));
                value = (t)(object)i;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("MCE Exeption failed to load contract saved value for Bools " + valueName + " " + savedFile + " Backup Loaded " + backupDefault + " Node Name: " + node.name);
                Debug.LogWarning(ex.Message + " " + ex.StackTrace);
                value = backupDefault;
            }
        }
        public static void ContractLoadCheck<t>(ConfigNode node, ref t value,t backupDefault,CelestialBody valueName, string savedFile)
        {
            if (node == null || !node.HasValue(savedFile) || FlightGlobals.Bodies == null)
            {
                value = backupDefault;
                return;
            }
            try
            {
                int bodyID = int.Parse(node.GetValue(savedFile), CultureInfo.InvariantCulture);
                CelestialBody cb = (bodyID >= 0 && bodyID < FlightGlobals.Bodies.Count) ? FlightGlobals.Bodies[bodyID] : null;
                if (cb == null)
                {
                    value = backupDefault;
                }
                else
                    value = (t)(object)cb;
                
            }
            catch (Exception ex)
            {
                Debug.LogWarning("MCE Exeption failed to load contract saved value For Celestrail Bodies " + savedFile + " Backup Loaded " + backupDefault + " Node Name: " + node.id);
                Debug.LogWarning("MCE CelestrialBody Failed Load " + valueName);
                Debug.LogWarning(ex.Source + " " + ex.TargetSite);
                value = backupDefault;
                Debug.LogWarning("MCE Set value to default of " + backupDefault);

            }           
        }

        public class MC2RandomWieghtSystem
        {
            public class Item<T>
            {
                public T value;
                public float weight;

                public static float GetTotalWeight<GT>(Item<GT>[] p_itens)
                {
                    float __toReturn = 0;
                    foreach (var item in p_itens)
                    {
                        __toReturn += item.weight;
                    }

                    return __toReturn;
                }
            }

            public static T PickOne<T>(Item<T>[] p_itens)
            {
                if (p_itens == null || p_itens.Length == 0)
                {
                    return default(T);
                }

                float __randomizedValue = (float)SaveInfo.rnd.NextDouble() * (Item<T>.GetTotalWeight(p_itens));
                float __adding = 0;
                for (int i = 0; i < p_itens.Length; i++)
                {
                    float __cacheValue = p_itens[i].weight + __adding;
                    if (__randomizedValue <= __cacheValue)
                    {
                        return p_itens[i].value;
                    }

                    __adding = __cacheValue;
                }

                return p_itens[p_itens.Length - 1].value;

            }

            
        }      
    }
                
}
