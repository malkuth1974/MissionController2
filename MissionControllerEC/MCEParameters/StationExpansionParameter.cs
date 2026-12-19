using System;
using System.Collections.Generic;
using Contracts;
using UnityEngine;

namespace MissionControllerEC.MCEParameters
{
    /// <summary>
    /// Evaluates net expansion deltas added to an existing Space Station or Surface Base
    /// (CurrentStationTotal - BaselineSnapshot >= RequiredDelta) across multi-launch docking.
    /// Tracks immutable part flight IDs so KSP root shifts on docking never lose the target station.
    /// </summary>
    public class StationExpansionParameter : ContractParameter
    {
        private string targetStationId = string.Empty;
        private string targetStationName = "Target Station";
        private uint stationAnchorFlightId = 0;
        private uint stationRootFlightId = 0;

        // Baseline snapshot captured at contract generation and refreshed on contract acceptance.
        private int baseCrewSeats = 0;
        private int baseSolarGenerators = 0;
        private double baseEcCapacity = 0.0;
        private int baseDockingPorts = 0;
        private double baseFuelCapacity = 0.0;
        private int baseSpecialtyCount = 0;

        // Required net deltas.
        private int reqCrewSeats = 0;
        private int reqSolarGenerators = 0;
        private int reqEcCapacity = 0;
        private int reqDockingPorts = 0;
        private int reqFuelCapacity = 0;
        private int specialtyType = 0;

        private bool eventsRegistered = false;
        private double lastPollTime = 0.0;

        public StationExpansionParameter()
        {
        }

        internal StationExpansionParameter(
            Vessel targetStation,
            string stationId,
            string stationName,
            StationExpansionMath.ExpansionRequirements req)
        {
            this.targetStationId = stationId ?? string.Empty;
            this.targetStationName = CrewTransferVesselHelper.CleanVesselName(stationName);
            if (string.IsNullOrEmpty(this.targetStationName))
                this.targetStationName = "Target Station";

            this.reqCrewSeats = Math.Max(0, req.CrewSeats);
            this.reqSolarGenerators = Math.Max(0, req.SolarGenerators);
            this.reqEcCapacity = Math.Max(0, req.EcCapacity);
            this.reqDockingPorts = Math.Max(0, req.DockingPorts);
            this.reqFuelCapacity = Math.Max(0, req.FuelCapacity);
            this.specialtyType = Math.Max(0, Math.Min(3, req.SpecialtyType));

            CaptureBaselineFromVessel(targetStation);
        }

        internal string TargetStationId => targetStationId;
        internal string TargetStationName => targetStationName;

        /// <summary>
        /// Refreshes the baseline snapshot when the contract is accepted so any modules docked
        /// while the offer sat in Mission Control are not counted as expansion progress.
        /// </summary>
        internal void RefreshBaselineOnAccepted()
        {
            // Bug fix — Lesson learned: never overwrite baseline or re-evaluate after completion.
            if (this.State == ParameterState.Complete)
                return;

            Vessel station = CrewTransferVesselHelper.FindStationVessel(
                stationAnchorFlightId, stationRootFlightId, targetStationId, targetStationName);
            if (station != null)
            {
                CaptureBaselineFromVessel(station);
                SyncSiblingDockingGoals(station);
            }
        }

        private void CaptureBaselineFromVessel(Vessel station)
        {
            if (station == null)
                return;

            targetStationId = station.id.ToString();
            string cleanName = CrewTransferVesselHelper.CleanVesselName(station.vesselName);
            if (!string.IsNullOrEmpty(cleanName))
                targetStationName = cleanName;

            CrewTransferVesselHelper.CaptureStationAnchorAndRoot(station, out stationAnchorFlightId, out stationRootFlightId);

            StationExpansionMath.StationMetrics m = MeasureVesselMetrics(station, specialtyType);
            baseCrewSeats = m.CrewSeats;
            baseSolarGenerators = m.SolarGenerators;
            baseEcCapacity = m.EcCapacity;
            baseDockingPorts = m.DockingPorts;
            baseFuelCapacity = m.FuelCapacity;
            baseSpecialtyCount = m.SpecialtyCount;
        }

        protected override string GetHashString()
        {
            return "StationExpansion_" + (targetStationId ?? "") + "_" + (Root != null ? Root.MissionSeed.ToString() : "0");
        }

        protected override string GetTitle()
        {
            StationExpansionMath.ExpansionRequirements req = GetRequirements();
            return string.Format("Expand {0}: {1}",
                string.IsNullOrEmpty(targetStationName) ? "Target Station" : targetStationName,
                StationExpansionMath.BuildRequirementSummary(req));
        }

        protected override void OnRegister()
        {
            // Bug fix — Lesson learned: preserve KSP's parameter lock across save/load cycles once completed.
            this.disableOnStateChange = (this.State == ParameterState.Complete);
            // Bug fix — Lesson learned: KSP invokes OnRegister() during Contract.Accept() before setting
            // Root.ContractState = Active; subscribe unconditionally and keep Active-state guards inside handlers.
            if (!eventsRegistered)
            {
                GameEvents.onPartCouple.Add(OnPartCouple);
                GameEvents.onVesselWasModified.Add(OnVesselWasModified);
                GameEvents.onVesselChange.Add(OnVesselChange);
                eventsRegistered = true;
            }
        }

        protected override void OnUnregister()
        {
            if (eventsRegistered)
            {
                GameEvents.onPartCouple.Remove(OnPartCouple);
                GameEvents.onVesselWasModified.Remove(OnVesselWasModified);
                GameEvents.onVesselChange.Remove(OnVesselChange);
                eventsRegistered = false;
            }
        }

        protected override void OnUpdate()
        {
            if (Root == null || Root.ContractState != Contract.State.Active || this.State == ParameterState.Complete)
                return;

            if (!HighLogic.LoadedSceneIsFlight)
                return;

            double now = Planetarium.GetUniversalTime();
            if (now - lastPollTime < 1.0)
                return;

            lastPollTime = now;
            EvaluateStation();
        }

        private void OnPartCouple(GameEvents.FromToAction<Part, Part> action)
        {
            if (Root == null || Root.ContractState != Contract.State.Active || this.State == ParameterState.Complete)
                return;

            EvaluateStation();
        }

        private void OnVesselWasModified(Vessel v)
        {
            if (Root == null || Root.ContractState != Contract.State.Active || this.State == ParameterState.Complete)
                return;

            if (v != null && CrewTransferVesselHelper.IsTargetStation(v, stationAnchorFlightId, stationRootFlightId, targetStationId, targetStationName))
            {
                targetStationId = v.id.ToString();
                SyncSiblingDockingGoals(v);
                EvaluateStation();
            }
        }

        private void OnVesselChange(Vessel v)
        {
            if (Root == null || Root.ContractState != Contract.State.Active || this.State == ParameterState.Complete)
                return;

            EvaluateStation();
        }

        private void EvaluateStation()
        {
            Vessel station = CrewTransferVesselHelper.FindStationVessel(
                stationAnchorFlightId, stationRootFlightId, targetStationId, targetStationName);
            if (station == null)
                return;

            // Keep GUID synced across docking root shifts and propagate to sibling TargetDockingGoal.
            targetStationId = station.id.ToString();
            SyncSiblingDockingGoals(station);

            StationExpansionMath.StationMetrics baseline = new StationExpansionMath.StationMetrics
            {
                CrewSeats = baseCrewSeats,
                SolarGenerators = baseSolarGenerators,
                EcCapacity = baseEcCapacity,
                DockingPorts = baseDockingPorts,
                FuelCapacity = baseFuelCapacity,
                SpecialtyCount = baseSpecialtyCount
            };

            StationExpansionMath.StationMetrics current = MeasureVesselMetrics(station, specialtyType);
            StationExpansionMath.ExpansionRequirements req = GetRequirements();

            if (StationExpansionMath.IsExpansionComplete(baseline, current, req))
            {
                this.disableOnStateChange = true;
                base.SetComplete();
            }
        }

        // Bug fix — Lesson learned: Keep sibling TargetDockingGoal synced with the resolved station's
        // live Vessel.id and name so visiting ships or docking root shifts do not soft-lock docking.
        internal void SyncSiblingDockingGoals(Vessel station)
        {
            if (Root == null || station == null)
                return;

            string liveId = station.id.ToString();
            string liveName = CrewTransferVesselHelper.CleanVesselName(station.vesselName);
            if (string.IsNullOrEmpty(liveName))
                liveName = targetStationName;

            for (int i = 0; i < Root.ParameterCount; i++)
            {
                if (Root.GetParameter(i) is TargetDockingGoal dockGoal)
                    dockGoal.UpdateTargetVessel(liveId, liveName);
            }
        }

        private StationExpansionMath.ExpansionRequirements GetRequirements()
        {
            return new StationExpansionMath.ExpansionRequirements
            {
                CrewSeats = reqCrewSeats,
                SolarGenerators = reqSolarGenerators,
                EcCapacity = reqEcCapacity,
                DockingPorts = reqDockingPorts,
                FuelCapacity = reqFuelCapacity,
                SpecialtyType = specialtyType
            };
        }

        internal static StationExpansionMath.StationMetrics MeasureVesselMetrics(Vessel v, int specialtyType)
        {
            StationExpansionMath.StationMetrics metrics = new StationExpansionMath.StationMetrics();
            if (v == null)
                return metrics;

            if (v.loaded && v.Parts != null)
            {
                metrics.CrewSeats = v.GetCrewCapacity();
                for (int i = 0; i < v.Parts.Count; i++)
                {
                    Part p = v.Parts[i];
                    if (p == null)
                        continue;

                    if (HasPowerGeneratorModule(p))
                        metrics.SolarGenerators++;
                    if (p.Modules != null && p.Modules.Contains("ModuleDockingNode"))
                        metrics.DockingPorts++;
                    if (MatchesSpecialty(p, specialtyType))
                        metrics.SpecialtyCount++;

                    if (p.Resources != null)
                    {
                        PartResource ec = p.Resources["ElectricCharge"];
                        if (ec != null)
                            metrics.EcCapacity += ec.maxAmount;

                        metrics.FuelCapacity += GetPartResourceMax(p, "LiquidFuel");
                        metrics.FuelCapacity += GetPartResourceMax(p, "Oxidizer");
                        metrics.FuelCapacity += GetPartResourceMax(p, "MonoPropellant");
                    }
                }
                return metrics;
            }

            if (v.protoVessel != null && v.protoVessel.protoPartSnapshots != null)
            {
                List<ProtoPartSnapshot> snapshots = v.protoVessel.protoPartSnapshots;
                for (int i = 0; i < snapshots.Count; i++)
                {
                    ProtoPartSnapshot ps = snapshots[i];
                    if (ps == null)
                        continue;

                    if (ps.partInfo != null && ps.partInfo.partPrefab != null)
                        metrics.CrewSeats += ps.partInfo.partPrefab.CrewCapacity;

                    if (ProtoHasPowerGeneratorModule(ps))
                        metrics.SolarGenerators++;
                    if (ProtoHasDockingPortModule(ps))
                        metrics.DockingPorts++;
                    if (ProtoMatchesSpecialty(ps, specialtyType))
                        metrics.SpecialtyCount++;

                    if (ps.resources != null)
                    {
                        for (int r = 0; r < ps.resources.Count; r++)
                        {
                            ProtoPartResourceSnapshot prs = ps.resources[r];
                            if (prs == null)
                                continue;

                            if (string.Equals(prs.resourceName, "ElectricCharge", StringComparison.Ordinal))
                                metrics.EcCapacity += prs.maxAmount;
                            else if (string.Equals(prs.resourceName, "LiquidFuel", StringComparison.Ordinal)
                                || string.Equals(prs.resourceName, "Oxidizer", StringComparison.Ordinal)
                                || string.Equals(prs.resourceName, "MonoPropellant", StringComparison.Ordinal))
                            {
                                metrics.FuelCapacity += prs.maxAmount;
                            }
                        }
                    }
                }
            }

            return metrics;
        }

        private static double GetPartResourceMax(Part p, string resourceName)
        {
            PartResource res = p.Resources[resourceName];
            return res != null ? res.maxAmount : 0.0;
        }

        private static bool HasPowerGeneratorModule(Part p)
        {
            if (p == null || p.Modules == null)
                return false;

            if (p.Modules.Contains("ModuleDeployableSolarPanel")
                || p.Modules.Contains("ModuleCurvedSolarPanel")
                || p.Modules.Contains("ModuleGenerator"))
                return true;

            // Bug fix — Lesson learned: only count ModuleResourceConverter when it outputs ElectricCharge
            // (e.g. Fuel Cells), so Ore->Fuel ISRU converters do not satisfy + Solar / Power.
            for (int i = 0; i < p.Modules.Count; i++)
            {
                ModuleResourceConverter converter = p.Modules[i] as ModuleResourceConverter;
                if (converter != null && ConverterOutputsElectricCharge(converter))
                    return true;
            }
            return false;
        }

        private static bool ProtoHasPowerGeneratorModule(ProtoPartSnapshot ps)
        {
            if (ps == null)
                return false;

            if (CrewTransferVesselHelper.ProtoPartHasModule(ps, "ModuleDeployableSolarPanel")
                || CrewTransferVesselHelper.ProtoPartHasModule(ps, "ModuleCurvedSolarPanel")
                || CrewTransferVesselHelper.ProtoPartHasModule(ps, "ModuleGenerator"))
                return true;

            // Check serialized OUTPUT_RESOURCE nodes first, then fall back to the part prefab's
            // ModuleResourceConverter.outputList (KSP omits cfg OUTPUT_RESOURCE nodes from ProtoVessel saves).
            if (ps.modules != null)
            {
                for (int i = 0; i < ps.modules.Count; i++)
                {
                    ProtoPartModuleSnapshot mod = ps.modules[i];
                    if (mod != null
                        && string.Equals(mod.moduleName, "ModuleResourceConverter", StringComparison.Ordinal)
                        && ConverterNodeOutputsElectricCharge(mod.moduleValues))
                    {
                        return true;
                    }
                }
            }

            if (ps.partInfo != null && ps.partInfo.partPrefab != null)
                return HasPowerGeneratorModule(ps.partInfo.partPrefab);

            return false;
        }

        private static bool ConverterOutputsElectricCharge(ModuleResourceConverter converter)
        {
            if (converter == null || converter.outputList == null)
                return false;

            List<string> outputs = new List<string>(converter.outputList.Count);
            for (int i = 0; i < converter.outputList.Count; i++)
                outputs.Add(converter.outputList[i].ResourceName);

            return StationExpansionMath.ConverterOutputsElectricCharge(outputs);
        }

        private static bool ConverterOutputsNonElectricResource(ModuleResourceConverter converter)
        {
            if (converter == null || converter.outputList == null)
                return false;

            List<string> outputs = new List<string>(converter.outputList.Count);
            for (int i = 0; i < converter.outputList.Count; i++)
                outputs.Add(converter.outputList[i].ResourceName);

            return StationExpansionMath.ConverterOutputsNonElectricResource(outputs);
        }

        private static bool ConverterNodeOutputsElectricCharge(ConfigNode moduleValues)
        {
            if (moduleValues == null)
                return false;

            ConfigNode[] outputNodes = moduleValues.GetNodes("OUTPUT_RESOURCE");
            if (outputNodes == null || outputNodes.Length == 0)
                return false;

            List<string> outputs = new List<string>(outputNodes.Length);
            for (int i = 0; i < outputNodes.Length; i++)
                outputs.Add(outputNodes[i].GetValue("ResourceName"));

            return StationExpansionMath.ConverterOutputsElectricCharge(outputs);
        }

        private static bool ConverterNodeOutputsNonElectricResource(ConfigNode moduleValues)
        {
            if (moduleValues == null)
                return false;

            ConfigNode[] outputNodes = moduleValues.GetNodes("OUTPUT_RESOURCE");
            if (outputNodes == null || outputNodes.Length == 0)
                return false;

            List<string> outputs = new List<string>(outputNodes.Length);
            for (int i = 0; i < outputNodes.Length; i++)
                outputs.Add(outputNodes[i].GetValue("ResourceName"));

            return StationExpansionMath.ConverterOutputsNonElectricResource(outputs);
        }

        private static bool ProtoHasDockingPortModule(ProtoPartSnapshot ps)
        {
            if (ps == null)
                return false;

            if (CrewTransferVesselHelper.ProtoPartHasModule(ps, "ModuleDockingNode"))
                return true;

            // Bug fix — Lesson learned: Unloaded ProtoPartSnapshots can omit MODULE subnodes
            // (e.g. ProtoVessel.CreatePartNode or post-pack patches); fall back to partPrefab
            // so unloaded stations never baseline at 0 docking ports and false-complete on load.
            if (ps.partInfo != null && ps.partInfo.partPrefab != null && ps.partInfo.partPrefab.Modules != null)
                return ps.partInfo.partPrefab.Modules.Contains("ModuleDockingNode");

            return false;
        }

        private static bool HasIsruModule(Part p)
        {
            if (p == null || p.Modules == null)
                return false;

            if (p.Modules.Contains("ModuleResourceHarvester"))
                return true;

            // Bug fix — Lesson learned: Stock FuelCell / FuelCellArray use ModuleResourceConverter
            // with ElectricCharge-only output; exclude Fuel Cells and EC-only converters from ISRU.
            string partName = p.partInfo != null ? p.partInfo.name : p.name;
            if (StationExpansionMath.IsFuelCellPartName(partName))
                return false;

            for (int i = 0; i < p.Modules.Count; i++)
            {
                ModuleResourceConverter converter = p.Modules[i] as ModuleResourceConverter;
                if (converter != null && ConverterOutputsNonElectricResource(converter))
                    return true;
            }
            return false;
        }

        private static bool ProtoHasIsruModule(ProtoPartSnapshot ps)
        {
            if (ps == null)
                return false;

            if (CrewTransferVesselHelper.ProtoPartHasModule(ps, "ModuleResourceHarvester"))
                return true;

            if (StationExpansionMath.IsFuelCellPartName(ps.partName))
                return false;

            if (ps.modules != null)
            {
                for (int i = 0; i < ps.modules.Count; i++)
                {
                    ProtoPartModuleSnapshot mod = ps.modules[i];
                    if (mod != null
                        && string.Equals(mod.moduleName, "ModuleResourceConverter", StringComparison.Ordinal)
                        && ConverterNodeOutputsNonElectricResource(mod.moduleValues))
                    {
                        return true;
                    }
                }
            }

            // Bug fix — Lesson learned: KSP omits MODULE or OUTPUT_RESOURCE subnodes on unloaded
            // ProtoPartSnapshots; fall back to partPrefab so loaded and unloaded ISRU counts match.
            if (ps.partInfo != null && ps.partInfo.partPrefab != null)
                return HasIsruModule(ps.partInfo.partPrefab);

            return false;
        }

        private static bool MatchesSpecialty(Part p, int specialtyType)
        {
            if (specialtyType <= 0 || p == null)
                return false;

            if (specialtyType == 1)
                return p.Modules != null && p.Modules.Contains("ModuleScienceLab");
            if (specialtyType == 2)
                return HasIsruModule(p);
            if (specialtyType == 3)
            {
                // Bug fix — Lesson learned: Do not match ModuleKerbNetAccess (present on stock unmanned probe cores);
                // match Cupola / crewed Observation modules by part identity instead.
                string partName = p.partInfo != null ? p.partInfo.name : p.name;
                string partTitle = p.partInfo != null ? p.partInfo.title : null;
                return StationExpansionMath.IsCupolaOrObservationPart(partName, partTitle, p.CrewCapacity);
            }

            return false;
        }

        private static bool ProtoMatchesSpecialty(ProtoPartSnapshot ps, int specialtyType)
        {
            if (specialtyType <= 0 || ps == null)
                return false;

            if (specialtyType == 1)
            {
                if (CrewTransferVesselHelper.ProtoPartHasModule(ps, "ModuleScienceLab"))
                    return true;
                // Bug fix — Lesson learned: Fall back to partPrefab when unloaded ProtoPartSnapshot lacks MODULE subnodes.
                return ps.partInfo != null && ps.partInfo.partPrefab != null && MatchesSpecialty(ps.partInfo.partPrefab, 1);
            }
            if (specialtyType == 2)
                return ProtoHasIsruModule(ps);
            if (specialtyType == 3)
            {
                string partTitle = ps.partInfo != null ? ps.partInfo.title : null;
                int crewCap = ps.partInfo != null && ps.partInfo.partPrefab != null ? ps.partInfo.partPrefab.CrewCapacity : 0;
                if (StationExpansionMath.IsCupolaOrObservationPart(ps.partName, partTitle, crewCap))
                    return true;
                return ps.partInfo != null && ps.partInfo.partPrefab != null && MatchesSpecialty(ps.partInfo.partPrefab, 3);
            }

            return false;
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetStationId, string.Empty, targetStationId, "targetstationid");
            Tools.ContractLoadCheck(node, ref targetStationName, "Target Station", targetStationName, "targetstationname");

            string anchorStr = node.GetValue("stationanchorflightid");
            if (!string.IsNullOrEmpty(anchorStr) && uint.TryParse(anchorStr, out uint parsedAnchor))
                stationAnchorFlightId = parsedAnchor;

            string rootStr = node.GetValue("stationrootflightid");
            if (!string.IsNullOrEmpty(rootStr) && uint.TryParse(rootStr, out uint parsedRoot))
                stationRootFlightId = parsedRoot;

            Tools.ContractLoadCheck(node, ref baseCrewSeats, 0, baseCrewSeats, "basecrew");
            Tools.ContractLoadCheck(node, ref baseSolarGenerators, 0, baseSolarGenerators, "basesolar");
            Tools.ContractLoadCheck(node, ref baseEcCapacity, 0.0, baseEcCapacity, "baseec");
            Tools.ContractLoadCheck(node, ref baseDockingPorts, 0, baseDockingPorts, "baseports");
            Tools.ContractLoadCheck(node, ref baseFuelCapacity, 0.0, baseFuelCapacity, "basefuel");
            Tools.ContractLoadCheck(node, ref baseSpecialtyCount, 0, baseSpecialtyCount, "basespecialty");

            Tools.ContractLoadCheck(node, ref reqCrewSeats, 0, reqCrewSeats, "reqcrew");
            Tools.ContractLoadCheck(node, ref reqSolarGenerators, 0, reqSolarGenerators, "reqsolar");
            Tools.ContractLoadCheck(node, ref reqEcCapacity, 0, reqEcCapacity, "reqec");
            Tools.ContractLoadCheck(node, ref reqDockingPorts, 0, reqDockingPorts, "reqports");
            Tools.ContractLoadCheck(node, ref reqFuelCapacity, 0, reqFuelCapacity, "reqfuel");
            Tools.ContractLoadCheck(node, ref specialtyType, 0, specialtyType, "specialtytype");
        }

        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("targetstationid", targetStationId ?? string.Empty);
            node.AddValue("targetstationname", targetStationName ?? "Target Station");
            node.AddValue("stationanchorflightid", stationAnchorFlightId);
            node.AddValue("stationrootflightid", stationRootFlightId);

            node.AddValue("basecrew", baseCrewSeats);
            node.AddValue("basesolar", baseSolarGenerators);
            node.AddValue("baseec", baseEcCapacity);
            node.AddValue("baseports", baseDockingPorts);
            node.AddValue("basefuel", baseFuelCapacity);
            node.AddValue("basespecialty", specialtyType > 0 ? baseSpecialtyCount : 0);

            node.AddValue("reqcrew", reqCrewSeats);
            node.AddValue("reqsolar", reqSolarGenerators);
            node.AddValue("reqec", reqEcCapacity);
            node.AddValue("reqports", reqDockingPorts);
            node.AddValue("reqfuel", reqFuelCapacity);
            node.AddValue("specialtytype", specialtyType);
        }
    }
}
