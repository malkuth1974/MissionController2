using System;
using System.Collections.Generic;
using System.Linq;
using KSP.Localization;
using KSP.UI.Screens;
using MissionControllerEC.PartModules;
using UnityEngine;

namespace MissionControllerEC
{
    internal sealed class LaunchHistoryEntry
    {
        public double LaunchUt;
        public string CraftName = string.Empty;
        public string LaunchSite = "LaunchPad";
        public double UtSeconds;
        public double LaunchCost;
    }

    internal sealed class RecoveryHistoryEntry
    {
        public double LaunchUt;
        public string CraftName = string.Empty;
        public string StageName = string.Empty;
        public int UnitCount = 1;
        public double UtSeconds;
        public string Method = "Lost"; // Powered | Parachute | Lost
        public bool IsOrbital;
        public bool Recovered;
        public double DistanceKm;
        public double GrossValue;
        public double TransportFee;
        public double ManpowerFee;
        public double CleanupFee;
        public double RefurbFee;
        public double ThermalFee;
        public int ThermalPct;
        public bool IsThermallyShielded;
        public double TotalFees;
        public double NetRefund;
        public string Reason = string.Empty;
        public string ModId = MC3LedgerService.DefaultCoreModId;
        public string Category = MC3LedgerService.DefaultStageRecoveryCategory;
    }

    internal enum RecoveryMethod
    {
        None = 0,
        Parachute = 1,
        PoweredLanding = 2
    }

    internal enum ReentryHeatTier
    {
        None = 0,
        HotSuborbital = 1,
        Orbital = 2
    }

    internal struct RequirementItem
    {
        public string Label;
        public string Detail;
        public bool IsMet;
    }

    internal class StageRecoveryProgression
    {
        public int VabLevel;
        public int VabMaxLevel;
        public int PadLevel;
        public int PadMaxLevel;
        public int TrackingLevel;
        public int TrackingMaxLevel;
        public int RecoveryTechScore;
        public int MaxTechScore;

        public bool ParachuteUnlocked;
        public bool PoweredUnlocked;
        public bool OrbitalDeorbitUnlocked;
        public bool ThermalProtectionUnlocked;

        public readonly List<RequirementItem> ParachuteRequirements = new List<RequirementItem>();
        public readonly List<RequirementItem> PoweredRequirements = new List<RequirementItem>();
        public readonly List<RequirementItem> OrbitalRequirements = new List<RequirementItem>();
        public readonly List<RequirementItem> ThermalRequirements = new List<RequirementItem>();
        public readonly List<RequirementItem> BonusTechItems = new List<RequirementItem>();
    }

    internal class StageSnapshot
    {
        public string StageLabel;
        public int StageNumber;
        public int UnitCount = 1;
        public int PartCount;
        public double DryMassTons;
        public double FuelMassTons;
        public double TotalMassTons => DryMassTons + FuelMassTons;
        public double DryCost;
        public double FuelCost;
        public double GrossValue => DryCost + FuelCost;
        public double GroupGrossValue => GrossValue * UnitCount;

        public int ParachuteCount;
        public double TotalChuteCapacityTons;

        public bool HasProbeCore;
        public int CrewSeatCount;
        public int LandingLegCount;
        public int TotalEngineCount;
        public bool HasFuelTank;
        public int ControllableEngineCount;
        public double TotalEngineThrustKn;
        public double WeightedIspSec;
        public double EngineFuelMassTons;
        public double MaxEngineFuelMassTons;
        public double DistanceFromKscKm;
        public bool IsHomeBody = true;

        public bool IsOrbitalReentry;
        public ReentryHeatTier HeatTier;
        public bool HasPhysicalHeatShield;
        public double DeorbitDeltaV;
        public bool AutoDeorbitArmed;
        public string PrimaryPartSummary = string.Empty;
        public readonly List<MCEStageRecoveryTag> EditorTagModules = new List<MCEStageRecoveryTag>();
        public readonly List<Part> EditorParts = new List<Part>();
    }

    internal class StageRecoveryAssessment
    {
        public StageSnapshot Snapshot;
        public RecoveryMethod SelectedMethod;
        public string MethodLabel;
        public string StatusReason;

        public double TerminalVelocityMs;
        public double LandingTwr;
        public double AvailableDeltaV;
        public double RequiredDeltaV = 300.0;
        public double MinFuelReservePercent;

        public bool CanAttemptParachute;
        public bool CanAttemptPowered;
        public double ParachuteReliabilityPct;
        public double PoweredReliabilityPct;
        public double ActiveReliabilityPct;

        public double RecoveryTransportFee;
        public double ManpowerFee;
        public double CleanupAndSafetyFee;
        public double RefurbishmentFee;
        public double ThermalDamageFee;
        public int ThermalDamagePercent;
        public bool IsThermallyShielded;
        public double TotalCharges => RecoveryTransportFee + ManpowerFee + CleanupAndSafetyFee + RefurbishmentFee + ThermalDamageFee;
        public double EstimatedNetRecovery;
        public double FailureCleanupFee;
        public int UnitCount => Snapshot != null ? Snapshot.UnitCount : 1;
        public double GroupNetRecovery => EstimatedNetRecovery * UnitCount;
    }

    /// <summary>
    /// Shared calculation engine for both the HAB (VAB) Stage Recovery Planner
    /// and automatic Flight atmospheric stage recovery via onVesselWillDestroy.
    /// </summary>
    internal static class StageRecoveryEngine
    {
        internal const double KerbinSurfaceGravity = 9.81;
        internal const double StandardGravity = 9.80665;
        internal const double SafeTerminalVelocityMs = 7.5;
        internal const double MaxSurvivableTerminalVelocityMs = 11.5;
        internal const double MinPoweredTwr = 1.15;
        internal const double RequiredPoweredDeltaV = 300.0;
        internal const double OrbitalLandingReserveDeltaV = 350.0;
        private const double TargetReentryPeriapsisMeters = 20000.0;
        internal const double EstimatedLkoDeorbitDeltaV = 60.0;

        private sealed class DebrisExplosionRecord
        {
            public Vector3d Position;
            public float Realtime;
        }

        private const double ExplosionProximityRadiusMeters = 150.0;
        private const float ExplosionWindowSeconds = 4.0f;

        private static readonly HashSet<Guid> IgnoredVesselIds = new HashSet<Guid>();
        private static readonly HashSet<Guid> ProcessedVesselIds = new HashSet<Guid>();
        private static readonly HashSet<Guid> ExplodedVesselIds = new HashSet<Guid>();
        private static readonly HashSet<Guid> SessionCreatedVesselIds = new HashSet<Guid>();
        private static readonly List<DebrisExplosionRecord> RecentDebrisExplosions = new List<DebrisExplosionRecord>();

        private static readonly string[] ParachuteRequiredTechs = { "start", "survivability" };
        private static readonly string[] PoweredRequiredTechs = { "heavyRocketry", "landing", "advFlightControl" };
        private static readonly string[] BonusTechNodes =
        {
            "stability",
            "flightControl",
            "advRocketry",
            "advLanding",
            "heavyLanding",
            "heavierRocketry",
            "unmannedTech",
            "specializedControl"
        };

        private const int MaxHistoryEntries = 150;
        private static readonly List<RecoveryHistoryEntry> HistoryEntries = new List<RecoveryHistoryEntry>();
        private static readonly List<LaunchHistoryEntry> LaunchEntries = new List<LaunchHistoryEntry>();

        internal static IReadOnlyList<RecoveryHistoryEntry> History => HistoryEntries;
        internal static IReadOnlyList<LaunchHistoryEntry> Launches => LaunchEntries;

        internal static void ClearHistory()
        {
            HistoryEntries.Clear();
            LaunchEntries.Clear();
        }

        // MC3-REVIEW: Record each vessel launch (via GameEvents.onLaunch) so stage recoveries link back to their launch cost.
        internal static void RecordLaunch(Vessel vessel)
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null)
                return;

            double launchUt = vessel.launchTime > 0 ? vessel.launchTime : Planetarium.GetUniversalTime();
            for (int i = 0; i < LaunchEntries.Count; i++)
            {
                if (Math.Abs(LaunchEntries[i].LaunchUt - launchUt) < 0.01)
                    return;
            }

            double totalCost = 0.0;
            if (vessel.Parts != null && vessel.Parts.Count > 0)
            {
                for (int i = 0; i < vessel.Parts.Count; i++)
                {
                    Part p = vessel.Parts[i];
                    if (p == null || p.partInfo == null) continue;
                    double partCost = Math.Max(0f, p.partInfo.cost + p.GetModuleCosts(p.partInfo.cost, ModifierStagingSituation.CURRENT));
                    double resCost = 0.0;
                    if (p.Resources != null)
                    {
                        for (int r = 0; r < p.Resources.Count; r++)
                        {
                            PartResource pr = p.Resources[r];
                            if (pr != null && pr.info != null)
                                resCost += pr.amount * pr.info.unitCost;
                        }
                    }
                    totalCost += partCost + Math.Max(0.0, resCost);
                }
            }
            else if (vessel.protoVessel != null && vessel.protoVessel.protoPartSnapshots != null)
            {
                for (int i = 0; i < vessel.protoVessel.protoPartSnapshots.Count; i++)
                {
                    ProtoPartSnapshot pps = vessel.protoVessel.protoPartSnapshots[i];
                    if (pps == null || pps.partInfo == null) continue;
                    float dry, fuel;
                    ShipConstruction.GetPartCosts(pps, pps.partInfo, out dry, out fuel);
                    totalCost += Math.Max(0f, dry) + Math.Max(0f, fuel);
                }
            }

            string site = !string.IsNullOrEmpty(FlightDriver.LaunchSiteName) ? FlightDriver.LaunchSiteName : "LaunchPad";
            LaunchEntries.Insert(0, new LaunchHistoryEntry
            {
                LaunchUt = launchUt,
                CraftName = !string.IsNullOrEmpty(vessel.vesselName) ? vessel.vesselName : "Unnamed Vessel",
                LaunchSite = site,
                UtSeconds = Planetarium.GetUniversalTime(),
                LaunchCost = Math.Round(totalCost)
            });

            if (LaunchEntries.Count > MaxHistoryEntries)
                LaunchEntries.RemoveRange(MaxHistoryEntries, LaunchEntries.Count - MaxHistoryEntries);
        }

        // MC3-REVIEW: Persist recovery ledger in Career ScenarioModule (capped at 150 entries) so reverts roll back automatically.
        internal static void SaveHistory(ConfigNode rootNode)
        {
            if (rootNode == null) return;
            ConfigNode listNode = rootNode.AddNode("MCE_RECOVERY_HISTORY");
            for (int i = 0; i < LaunchEntries.Count; i++)
            {
                LaunchHistoryEntry l = LaunchEntries[i];
                if (l == null) continue;
                ConfigNode ln = listNode.AddNode("LAUNCH");
                ln.AddValue("launchUt", l.LaunchUt);
                ln.AddValue("craft", l.CraftName ?? string.Empty);
                ln.AddValue("site", l.LaunchSite ?? "LaunchPad");
                ln.AddValue("ut", l.UtSeconds);
                ln.AddValue("cost", l.LaunchCost);
            }
            for (int i = 0; i < HistoryEntries.Count; i++)
            {
                RecoveryHistoryEntry e = HistoryEntries[i];
                if (e == null) continue;
                ConfigNode n = listNode.AddNode("ENTRY");
                n.AddValue("launchUt", e.LaunchUt);
                n.AddValue("craft", e.CraftName ?? string.Empty);
                n.AddValue("stage", e.StageName ?? string.Empty);
                n.AddValue("units", e.UnitCount);
                n.AddValue("ut", e.UtSeconds);
                n.AddValue("method", e.Method ?? "Lost");
                n.AddValue("orbital", e.IsOrbital);
                n.AddValue("recovered", e.Recovered);
                n.AddValue("dist", e.DistanceKm);
                n.AddValue("gross", e.GrossValue);
                n.AddValue("transport", e.TransportFee);
                n.AddValue("manpower", e.ManpowerFee);
                n.AddValue("cleanup", e.CleanupFee);
                n.AddValue("refurb", e.RefurbFee);
                n.AddValue("thermal", e.ThermalFee);
                n.AddValue("thermalPct", e.ThermalPct);
                n.AddValue("tps", e.IsThermallyShielded);
                n.AddValue("totalFees", e.TotalFees);
                n.AddValue("net", e.NetRefund);
                n.AddValue("reason", e.Reason ?? string.Empty);
                n.AddValue("modId", string.IsNullOrEmpty(e.ModId) ? MC3LedgerService.DefaultCoreModId : e.ModId);
                n.AddValue("category", string.IsNullOrEmpty(e.Category) ? MC3LedgerService.DefaultStageRecoveryCategory : e.Category);
            }
        }

        internal static void LoadHistory(ConfigNode rootNode)
        {
            HistoryEntries.Clear();
            LaunchEntries.Clear();
            if (rootNode == null) return;
            ConfigNode listNode = rootNode.GetNode("MCE_RECOVERY_HISTORY");
            if (listNode == null) return;

            ConfigNode[] launchNodes = listNode.GetNodes("LAUNCH");
            for (int i = 0; i < launchNodes.Length && LaunchEntries.Count < MaxHistoryEntries; i++)
            {
                ConfigNode ln = launchNodes[i];
                LaunchHistoryEntry l = new LaunchHistoryEntry();
                double d;
                if (ln.HasValue("launchUt") && double.TryParse(ln.GetValue("launchUt"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) l.LaunchUt = d;
                if (ln.HasValue("craft")) l.CraftName = ln.GetValue("craft");
                if (ln.HasValue("site")) l.LaunchSite = ln.GetValue("site");
                if (ln.HasValue("ut") && double.TryParse(ln.GetValue("ut"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) l.UtSeconds = d;
                if (ln.HasValue("cost") && double.TryParse(ln.GetValue("cost"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) l.LaunchCost = d;
                LaunchEntries.Add(l);
            }

            ConfigNode[] nodes = listNode.GetNodes("ENTRY");
            for (int i = 0; i < nodes.Length && HistoryEntries.Count < MaxHistoryEntries; i++)
            {
                ConfigNode n = nodes[i];
                RecoveryHistoryEntry e = new RecoveryHistoryEntry();
                double d;
                if (n.HasValue("launchUt") && double.TryParse(n.GetValue("launchUt"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.LaunchUt = d;
                if (n.HasValue("craft")) e.CraftName = n.GetValue("craft");
                if (n.HasValue("stage")) e.StageName = n.GetValue("stage");
                int units; if (n.HasValue("units") && int.TryParse(n.GetValue("units"), out units)) e.UnitCount = Math.Max(1, units);
                if (n.HasValue("ut") && double.TryParse(n.GetValue("ut"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.UtSeconds = d;
                if (n.HasValue("method")) e.Method = n.GetValue("method");
                bool b;
                if (n.HasValue("orbital") && bool.TryParse(n.GetValue("orbital"), out b)) e.IsOrbital = b;
                if (n.HasValue("recovered") && bool.TryParse(n.GetValue("recovered"), out b)) e.Recovered = b;
                if (n.HasValue("dist") && double.TryParse(n.GetValue("dist"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.DistanceKm = d;
                if (n.HasValue("gross") && double.TryParse(n.GetValue("gross"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.GrossValue = d;
                if (n.HasValue("transport") && double.TryParse(n.GetValue("transport"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.TransportFee = d;
                if (n.HasValue("manpower") && double.TryParse(n.GetValue("manpower"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.ManpowerFee = d;
                if (n.HasValue("cleanup") && double.TryParse(n.GetValue("cleanup"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.CleanupFee = d;
                if (n.HasValue("refurb") && double.TryParse(n.GetValue("refurb"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.RefurbFee = d;
                if (n.HasValue("thermal") && double.TryParse(n.GetValue("thermal"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.ThermalFee = d;
                int tp; if (n.HasValue("thermalPct") && int.TryParse(n.GetValue("thermalPct"), out tp)) e.ThermalPct = tp;
                if (n.HasValue("tps") && bool.TryParse(n.GetValue("tps"), out b)) e.IsThermallyShielded = b;
                if (n.HasValue("totalFees") && double.TryParse(n.GetValue("totalFees"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.TotalFees = d;
                if (n.HasValue("net") && double.TryParse(n.GetValue("net"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) e.NetRefund = d;
                if (n.HasValue("reason")) e.Reason = n.GetValue("reason");
                string modId = n.HasValue("modId") ? n.GetValue("modId") : null;
                string category = n.HasValue("category") ? n.GetValue("category") : null;
                e.ModId = string.IsNullOrWhiteSpace(modId) ? MC3LedgerService.DefaultCoreModId : modId;
                e.Category = string.IsNullOrWhiteSpace(category) ? MC3LedgerService.DefaultStageRecoveryCategory : category;
                HistoryEntries.Add(e);
            }
        }

        private static void RecordHistory(StageRecoveryAssessment eval, double launchUt, bool succeeded, double netDelta, bool unrecoverable)
        {
            if (eval == null || eval.Snapshot == null)
                return;

            StageSnapshot snap = eval.Snapshot;
            string activeCraft = (FlightGlobals.ActiveVessel != null && !string.IsNullOrEmpty(FlightGlobals.ActiveVessel.vesselName))
                ? FlightGlobals.ActiveVessel.vesselName
                : snap.StageLabel;

            string method = !succeeded || unrecoverable
                ? "Lost"
                : (eval.SelectedMethod == RecoveryMethod.PoweredLanding ? "Powered" : "Parachute");

            string reason = unrecoverable
                ? eval.StatusReason
                : (!succeeded ? string.Format("Reliability roll failed ({0:0.#}%)", eval.ActiveReliabilityPct) : eval.MethodLabel);

            RecoveryHistoryEntry entry = new RecoveryHistoryEntry
            {
                LaunchUt = launchUt,
                CraftName = activeCraft,
                StageName = snap.StageLabel,
                UnitCount = Math.Max(1, snap.UnitCount),
                UtSeconds = Planetarium.GetUniversalTime(),
                Method = method,
                IsOrbital = snap.IsOrbitalReentry,
                Recovered = succeeded && !unrecoverable,
                DistanceKm = snap.DistanceFromKscKm,
                GrossValue = snap.GrossValue,
                TransportFee = eval.RecoveryTransportFee,
                ManpowerFee = eval.ManpowerFee,
                CleanupFee = succeeded ? eval.CleanupAndSafetyFee : eval.FailureCleanupFee,
                RefurbFee = eval.RefurbishmentFee,
                ThermalFee = eval.ThermalDamageFee,
                ThermalPct = eval.ThermalDamagePercent,
                IsThermallyShielded = eval.IsThermallyShielded,
                TotalFees = (succeeded && !unrecoverable) ? eval.TotalCharges : (netDelta < 0 ? -netDelta : 0.0),
                NetRefund = netDelta,
                Reason = reason ?? string.Empty
            };

            HistoryEntries.Insert(0, entry);
            if (HistoryEntries.Count > MaxHistoryEntries)
                HistoryEntries.RemoveRange(MaxHistoryEntries, HistoryEntries.Count - MaxHistoryEntries);
        }

        internal static void MarkVesselIgnored(Vessel vessel)
        {
            if (vessel != null)
                IgnoredVesselIds.Add(vessel.id);
        }

        internal static void ResetFlightTracking()
        {
            IgnoredVesselIds.Clear();
            ProcessedVesselIds.Clear();
            ExplodedVesselIds.Clear();
            SessionCreatedVesselIds.Clear();
            RecentDebrisExplosions.Clear();
        }

        private static void PruneExpiredExplosions()
        {
            float cutoff = Time.realtimeSinceStartup - ExplosionWindowSeconds;
            RecentDebrisExplosions.RemoveAll(e => e.Realtime < cutoff);
        }

        private static bool IsStagingHardwarePart(Part part)
        {
            if (part == null) return false;
            return part.FindModuleImplementing<ModuleDecouple>() != null
                || part.FindModuleImplementing<ModuleAnchoredDecoupler>() != null
                || part.FindModuleImplementing<ModuleProceduralFairing>() != null
                || part.FindModuleImplementing<LaunchClamp>() != null;
        }

        private static bool HasIntactGuidanceAndEngine(Vessel v)
        {
            if (v == null || v.parts == null) return false;
            bool hasCmd = false, hasEng = false;
            for (int i = 0; i < v.parts.Count; i++)
            {
                Part p = v.parts[i];
                if (p == null) continue;
                if (!hasCmd && p.FindModuleImplementing<ModuleCommand>() != null) hasCmd = true;
                if (!hasEng && p.FindModuleImplementing<ModuleEngines>() != null) hasEng = true;
                if (hasCmd && hasEng) return true;
            }
            return false;
        }

        // Fired when a part explodes in Flight: marks the vessel (and any non-intact debris within 150 m)
        // as exploded so colliding boosters / debris shards are never falsely refunded as recovered stages.
        internal static void OnPartDied(Part part)
        {
            if (!HighLogic.LoadedSceneIsFlight || part == null || part.vessel == null)
                return;

            // Only track in-physics explosions on non-active, uncrewed vessels (colliding boosters / debris)
            // so active-vessel hot-staging decouplers never interfere with healthy later stages.
            Vessel src = part.vessel;
            if (!src.loaded || src == FlightGlobals.ActiveVessel || src.GetCrewCount() > 0)
                return;

            // MC3-REVIEW: Staging decouplers/fairings overheating in upper-stage exhaust must not poison intact boosters.
            if (IsStagingHardwarePart(part))
                return;

            Vector3d explosionPos = part.transform != null ? (Vector3d)part.transform.position : src.GetWorldPos3D();
            if (!HasIntactGuidanceAndEngine(src))
                ExplodedVesselIds.Add(src.id);

            PruneExpiredExplosions();
            RecentDebrisExplosions.Add(new DebrisExplosionRecord
            {
                Position = explosionPos,
                Realtime = Time.realtimeSinceStartup
            });

            // Also mark any colliding neighboring booster / newly split debris fragments within 150 m
            // (skip intact probe+engine boosters).
            if (FlightGlobals.Vessels != null)
            {
                double maxDistSq = ExplosionProximityRadiusMeters * ExplosionProximityRadiusMeters;
                for (int i = 0; i < FlightGlobals.Vessels.Count; i++)
                {
                    Vessel v = FlightGlobals.Vessels[i];
                    if (v == null || v == FlightGlobals.ActiveVessel || !v.loaded || v.GetCrewCount() > 0)
                        continue;
                    if (HasIntactGuidanceAndEngine(v))
                        continue;

                    Vector3d delta = v.GetWorldPos3D() - explosionPos;
                    if (delta.sqrMagnitude <= maxDistSq)
                        ExplodedVesselIds.Add(v.id);
                }
            }
        }

        // Bug Fix & Lesson: Found that StageRecovery previously skipped crewed vessels and relied on Vessel.GetCrewCount(),
        // which only works when loaded == true. Unloaded crewed pods/cockpits could be misread as uncrewed or silently
        // deleted by KSP without warning. Checking protoPartSnapshots when unloaded fixes detection reliably.
        internal static int GetSafeVesselCrewCount(Vessel v)
        {
            if (v == null)
                return 0;
            if (v.loaded)
                return v.GetCrewCount();
            int count = 0;
            if (v.protoVessel?.protoPartSnapshots != null)
            {
                for (int i = 0; i < v.protoVessel.protoPartSnapshots.Count; i++)
                {
                    ProtoPartSnapshot pps = v.protoVessel.protoPartSnapshots[i];
                    if (pps?.protoModuleCrew != null)
                        count += pps.protoModuleCrew.Count;
                }
            }
            return count;
        }

        // MC3-REVIEW: Soft (reflection/name-based) support for RealChute (RealChuteModule / RealChuteFAR).
        // RealChute replaces stock ModuleParachute, which would otherwise break chute detection/capacity;
        // using reflection avoids a hard DLL dependency when RealChute is not installed.
        private static bool IsRealChuteModule(PartModule pm)
        {
            if (pm == null)
                return false;
            string name = pm.moduleName;
            if (string.IsNullOrEmpty(name))
                name = pm.GetType().Name;
            return name == "RealChuteModule" || name == "RealChuteFAR";
        }

        private static bool HasRealChute(Part p)
        {
            if (p == null || p.Modules == null)
                return false;
            for (int i = 0; i < p.Modules.Count; i++)
            {
                if (IsRealChuteModule(p.Modules[i]))
                    return true;
            }
            return false;
        }

        private static bool TryReadNumericMember(object obj, string memberName, out double value)
        {
            value = 0.0;
            if (obj == null)
                return false;
            Type t = obj.GetType();
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance;

            System.Reflection.FieldInfo fi = t.GetField(memberName, flags);
            if (fi != null)
            {
                object raw = fi.GetValue(obj);
                if (raw is float f) { value = f; return true; }
                if (raw is double d) { value = d; return true; }
                if (raw is int iv) { value = iv; return true; }
            }

            System.Reflection.PropertyInfo pi = t.GetProperty(memberName, flags);
            if (pi != null && pi.CanRead)
            {
                object raw = pi.GetValue(obj, null);
                if (raw is float f) { value = f; return true; }
                if (raw is double d) { value = d; return true; }
                if (raw is int iv) { value = iv; return true; }
            }
            return false;
        }

        private static double EstimateRealChuteCapacityTons(PartModule rcModule, float partMassTons)
        {
            double area = 0.0;
            if (rcModule != null)
            {
                if (!TryReadNumericMember(rcModule, "deployedArea", out area) || area <= 0.0)
                    TryReadNumericMember(rcModule, "chuteArea", out area);

                if (area <= 0.0)
                {
                    // RealChuteModule stores canopies in a `parachutes` list with `deployedDiameter`.
                    const System.Reflection.BindingFlags flags =
                        System.Reflection.BindingFlags.Public |
                        System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance;
                    Type t = rcModule.GetType();
                    object listObj = t.GetField("parachutes", flags)?.GetValue(rcModule)
                        ?? t.GetProperty("parachutes", flags)?.GetValue(rcModule, null);
                    if (listObj is System.Collections.IEnumerable canopies)
                    {
                        foreach (object canopy in canopies)
                        {
                            if (TryReadNumericMember(canopy, "deployedArea", out double cArea) && cArea > 0.0)
                            {
                                area += cArea;
                            }
                            else if (TryReadNumericMember(canopy, "deployedDiameter", out double diam) && diam > 0.0)
                            {
                                double r = diam * 0.5;
                                area += Math.PI * r * r;
                            }
                        }
                    }
                }
            }

            double cap = area > 0.0
                ? area * 0.00306
                : (Math.Max(0.05, partMassTons) / 0.1) * 2.5;
            return Math.Max(0.4, cap);
        }

        private static void AccumulateParachutes(Part part, float partMassTons, StageSnapshot snap)
        {
            if (part == null || snap == null)
                return;

            List<ModuleParachute> chutes = part.FindModulesImplementing<ModuleParachute>();
            if (chutes != null)
            {
                foreach (ModuleParachute ch in chutes)
                {
                    snap.ParachuteCount++;
                    double cap = (ch.fullyDeployedDrag / 500.0) * (Math.Max(0.05, partMassTons) / 0.1) * 2.5;
                    snap.TotalChuteCapacityTons += Math.Max(0.4, cap);
                }
            }

            if (part.Modules != null)
            {
                for (int i = 0; i < part.Modules.Count; i++)
                {
                    PartModule pm = part.Modules[i];
                    if (IsRealChuteModule(pm))
                    {
                        snap.ParachuteCount++;
                        snap.TotalChuteCapacityTons += EstimateRealChuteCapacityTons(pm, partMassTons);
                    }
                }
            }
        }

        // Bug fix — Lesson learned: Modded landing legs (e.g., LTR-2 Landing Strut / KSPWheel / custom legs)
        // often omit stock ModuleWheelBase with WheelType.LEG and instead use KSPWheelBase, ModuleWheelSuspension,
        // or ModuleWheelDeployment; counting only WheelType.LEG caused both VAB and Flight recovery to miss them.
        /// <summary>
        /// Counts stock landing legs (ModuleWheelBase with WheelType.LEG) and modded landing legs/struts on a Part.
        /// </summary>
        internal static int CountLandingLegsOnPart(Part p)
        {
            if (p == null)
                return 0;

            int stockLegCount = 0;
            bool hasMotorizedWheel = false;
            List<ModuleWheelBase> wheels = p.FindModulesImplementing<ModuleWheelBase>();
            if (wheels != null)
            {
                for (int i = 0; i < wheels.Count; i++)
                {
                    ModuleWheelBase w = wheels[i];
                    if (w == null) continue;
                    if (w.wheelType == WheelType.LEG)
                        stockLegCount++;
                    else if (w.wheelType == WheelType.MOTORIZED)
                        hasMotorizedWheel = true;
                }
            }

            if (stockLegCount > 0)
                return stockLegCount;

            if (p.Modules == null)
                return 0;

            bool hasKspWheelBase = p.Modules.Contains("KSPWheelBase");
            bool hasModdedLegModule = p.Modules.Contains("ModuleWheelSuspension")
                || p.Modules.Contains("ModuleWheelDeployment");

            if (!hasKspWheelBase && !hasModdedLegModule)
                return 0;

            bool isGroundCategory = p.partInfo != null && p.partInfo.category == PartCategories.Ground;
            bool hasLegOrStrutName = ContainsIgnoreCase(p.partInfo != null ? p.partInfo.name : null, "leg")
                || ContainsIgnoreCase(p.partInfo != null ? p.partInfo.name : null, "strut")
                || ContainsIgnoreCase(p.partInfo != null ? p.partInfo.title : null, "leg")
                || ContainsIgnoreCase(p.partInfo != null ? p.partInfo.title : null, "strut")
                || ContainsIgnoreCase(p.name, "leg")
                || ContainsIgnoreCase(p.name, "strut");

            // Avoid counting motorized rover wheels unless explicitly named as a leg or strut.
            if (hasMotorizedWheel && !hasLegOrStrutName)
                return 0;

            if (hasKspWheelBase || isGroundCategory || hasLegOrStrutName)
                return 1;

            return 0;
        }

        /// <summary>
        /// Counts stock and modded landing legs on an unloaded/flight ProtoPartSnapshot via its prefab.
        /// </summary>
        internal static int CountLandingLegsOnProtoPart(ProtoPartSnapshot pps)
        {
            if (pps == null || pps.partInfo == null || pps.partInfo.partPrefab == null)
                return 0;

            return CountLandingLegsOnPart(pps.partInfo.partPrefab);
        }

        private static bool ContainsIgnoreCase(string text, string token)
        {
            return !string.IsNullOrEmpty(text)
                && !string.IsNullOrEmpty(token)
                && text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HasAnyParachute(Vessel v)
        {
            if (v == null || !v.loaded || v.Parts == null)
                return false;
            for (int i = 0; i < v.Parts.Count; i++)
            {
                Part p = v.Parts[i];
                if (p != null && (p.FindModuleImplementing<ModuleParachute>() != null || HasRealChute(p)))
                    return true;
            }
            return false;
        }

        // Fired when a new vessel/debris piece splits off in Flight: if it spawns within 150 m of a recent
        // explosion, mark it exploded too so bare fragments from a crash aren't evaluated for recovery.
        // Also warns immediately if a decoupled vessel has Kerbals aboard without parachutes.
        internal static void OnVesselCreated(Vessel vessel)
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || vessel == FlightGlobals.ActiveVessel)
                return;

            int crewCount = GetSafeVesselCrewCount(vessel);
            if (crewCount > 0)
            {
                if (!HasAnyParachute(vessel))
                {
                    string warn = string.Format(
                        "WARNING: '{0}' decoupled with {1} Kerbal(s) aboard and NO parachutes!",
                        vessel.vesselName, crewCount);
                    Debug.LogWarning("[MCE StageRecovery] " + warn);
                    ScreenMessages.PostScreenMessage(warn, 10f, ScreenMessageStyle.UPPER_CENTER);
                }
                else
                {
                    string notice = string.Format(
                        "Notice: '{0}' decoupled with {1} Kerbal(s) aboard (parachutes detected).",
                        vessel.vesselName, crewCount);
                    Debug.Log("[MCE StageRecovery] " + notice);
                    ScreenMessages.PostScreenMessage(notice, 6f, ScreenMessageStyle.UPPER_CENTER);
                }
                return;
            }

            SessionCreatedVesselIds.Add(vessel.id);

            PruneExpiredExplosions();
            if (RecentDebrisExplosions.Count == 0)
                return;

            Vector3d pos = vessel.GetWorldPos3D();
            double maxDistSq = ExplosionProximityRadiusMeters * ExplosionProximityRadiusMeters;
            for (int i = 0; i < RecentDebrisExplosions.Count; i++)
            {
                if ((RecentDebrisExplosions[i].Position - pos).sqrMagnitude <= maxDistSq)
                {
                    ExplodedVesselIds.Add(vessel.id);
                    return;
                }
            }
        }

        internal static StageRecoveryProgression GetProgressionStatus()
        {
            StageRecoveryProgression prog = new StageRecoveryProgression();

            prog.VabMaxLevel = GetMaxFacilityLevels(SpaceCenterFacility.VehicleAssemblyBuilding, "SpaceCenter/VehicleAssemblyBuilding");
            prog.PadMaxLevel = GetMaxFacilityLevels(SpaceCenterFacility.LaunchPad, "SpaceCenter/LaunchPad");
            prog.TrackingMaxLevel = GetMaxFacilityLevels(SpaceCenterFacility.TrackingStation, "SpaceCenter/TrackingStation");

            float vabNorm = GetNormalizedFacilityLevel(SpaceCenterFacility.VehicleAssemblyBuilding, "SpaceCenter/VehicleAssemblyBuilding");
            float padNorm = GetNormalizedFacilityLevel(SpaceCenterFacility.LaunchPad, "SpaceCenter/LaunchPad");
            float trkNorm = GetNormalizedFacilityLevel(SpaceCenterFacility.TrackingStation, "SpaceCenter/TrackingStation");

            prog.VabLevel = NormalizedToLevel(vabNorm, prog.VabMaxLevel);
            prog.PadLevel = NormalizedToLevel(padNorm, prog.PadMaxLevel);
            prog.TrackingLevel = NormalizedToLevel(trkNorm, prog.TrackingMaxLevel);

            bool isSandbox = HighLogic.CurrentGame == null || HighLogic.CurrentGame.Mode == Game.Modes.SANDBOX;
            if (isSandbox)
            {
                prog.VabLevel = prog.VabMaxLevel;
                prog.PadLevel = prog.PadMaxLevel;
                prog.TrackingLevel = prog.TrackingMaxLevel;
            }

            // Parachute Requirements: VAB >= 2, LaunchPad >= 2, first 2 parachute tiers
            bool vab2 = prog.VabLevel >= Math.Min(2, prog.VabMaxLevel);
            bool pad2 = prog.PadLevel >= Math.Min(2, prog.PadMaxLevel);
            prog.ParachuteRequirements.Add(new RequirementItem
            {
                Label = string.Format("VAB (HAB) Level {0}/{1}", prog.VabLevel, prog.VabMaxLevel),
                Detail = "Requires Level 2+ for recovery staging & crane support",
                IsMet = vab2
            });
            prog.ParachuteRequirements.Add(new RequirementItem
            {
                Label = string.Format("LaunchPad Level {0}/{1}", prog.PadLevel, prog.PadMaxLevel),
                Detail = "Requires Level 2+ for booster recovery operations",
                IsMet = pad2
            });

            bool chuteTechOk = true;
            foreach (string techId in ParachuteRequiredTechs)
            {
                bool unlocked = IsTechAvailable(techId, isSandbox);
                if (!unlocked) chuteTechOk = false;
                prog.ParachuteRequirements.Add(new RequirementItem
                {
                    Label = "Tech: " + GetTechDisplayTitle(techId),
                    Detail = techId == "start" ? "Tier 1 Parachutes (Mk16)" : "Tier 2 Parachutes (Mk2-R / Mk12-R)",
                    IsMet = unlocked
                });
            }
            prog.ParachuteUnlocked = vab2 && pad2 && chuteTechOk;

            // Powered (SpaceX) Requirements: Final VAB, Final LaunchPad, bigger engines + landing legs + guidance
            bool vabFinal = prog.VabLevel >= prog.VabMaxLevel;
            bool padFinal = prog.PadLevel >= prog.PadMaxLevel;
            prog.PoweredRequirements.Add(new RequirementItem
            {
                Label = string.Format("VAB (HAB) Final Level {0}/{1}", prog.VabLevel, prog.VabMaxLevel),
                Detail = "Requires Final Level VAB for propulsive booster refurbishment",
                IsMet = vabFinal
            });
            prog.PoweredRequirements.Add(new RequirementItem
            {
                Label = string.Format("LaunchPad Final Level {0}/{1}", prog.PadLevel, prog.PadMaxLevel),
                Detail = "Requires Final Level Pad & Drone-Ship integration",
                IsMet = padFinal
            });

            bool poweredTechOk = true;
            foreach (string techId in PoweredRequiredTechs)
            {
                bool unlocked = IsTechAvailable(techId, isSandbox);
                if (!unlocked) poweredTechOk = false;
                string detail = techId == "heavyRocketry"
                    ? "Heavy Booster Engines"
                    : techId == "landing"
                        ? "Landing Legs (LT-1) & Recovery Gear"
                        : "Automated Guidance & Telemetry";
                prog.PoweredRequirements.Add(new RequirementItem
                {
                    Label = "Tech: " + GetTechDisplayTitle(techId),
                    Detail = detail,
                    IsMet = unlocked
                });
            }
            prog.PoweredUnlocked = vabFinal && padFinal && poweredTechOk;

            // Orbital 2nd-Stage Auto-Deorbit Requirements: Radar Center (Tracking Station) Level 3/3 + Unmanned Tech + a landing method
            bool trackingFinal = prog.TrackingLevel >= prog.TrackingMaxLevel;
            bool unmannedTechOk = IsTechAvailable("unmannedTech", isSandbox);
            bool anyTouchdownUnlocked = prog.ParachuteUnlocked || prog.PoweredUnlocked;

            prog.OrbitalRequirements.Add(new RequirementItem
            {
                Label = string.Format("Tracking Station (Radar Center) Final Level {0}/{1}", prog.TrackingLevel, prog.TrackingMaxLevel),
                Detail = "Requires Level 3/3 Radar Center for orbital de-orbit telemetry & guidance",
                IsMet = trackingFinal
            });
            prog.OrbitalRequirements.Add(new RequirementItem
            {
                Label = "Tech: " + GetTechDisplayTitle("unmannedTech"),
                Detail = "Autonomous orbital de-orbit flight computer",
                IsMet = unmannedTechOk
            });
            prog.OrbitalRequirements.Add(new RequirementItem
            {
                Label = "Touchdown Recovery Method Unlocked",
                Detail = "Requires Parachute or Powered Landing unlocked for atmospheric touchdown",
                IsMet = anyTouchdownUnlocked
            });
            prog.OrbitalDeorbitUnlocked = trackingFinal && unmannedTechOk && anyTouchdownUnlocked;

            // Thermal Protection Systems (reduces re-entry scorch/heat damage from 40% to 10% orbital, 20% to 5% hot suborbital)
            bool compositesOk = IsTechAvailable("composites", isSandbox, false);
            bool heavyAeroOk = IsTechAvailable("heavyAerodynamics", isSandbox, false);
            prog.ThermalProtectionUnlocked = compositesOk || heavyAeroOk;
            prog.ThermalRequirements.Add(new RequirementItem
            {
                Label = string.Format("Tech: {0} OR {1}", GetTechDisplayTitle("composites"), GetTechDisplayTitle("heavyAerodynamics")),
                Detail = "Upgrades stage heat shielding (Orbital heat dmg 40% -> 10%, Hot Suborbital 20% -> 5%)",
                IsMet = prog.ThermalProtectionUnlocked
            });

            // Bonus science progression score
            prog.MaxTechScore = BonusTechNodes.Length;
            foreach (string techId in BonusTechNodes)
            {
                bool unlocked = IsTechAvailable(techId, isSandbox, false);
                if (unlocked) prog.RecoveryTechScore++;
                prog.BonusTechItems.Add(new RequirementItem
                {
                    Label = "Bonus Tech: " + GetTechDisplayTitle(techId),
                    Detail = "Improves automated landing reliability",
                    IsMet = unlocked
                });
            }

            return prog;
        }

        private static int GetMaxFacilityLevels(SpaceCenterFacility facility, string facilityId)
        {
            // Stock KSP facilities have 3 tiers (Lv 1..3), while GetFacilityLevelCount can report
            // 1 or 2 when facility GameObjects aren't loaded in the Editor/Flight scenes.
            int countByEnum = ScenarioUpgradeableFacilities.GetFacilityLevelCount(facility);
            int countById = ScenarioUpgradeableFacilities.GetFacilityLevelCount(facilityId);
            int maxCount = Math.Max(countByEnum, countById);
            return Math.Max(3, maxCount);
        }

        private static float GetNormalizedFacilityLevel(SpaceCenterFacility facility, string facilityId)
        {
            float level = ScenarioUpgradeableFacilities.GetFacilityLevel(facility);
            level = Mathf.Max(level, ScenarioUpgradeableFacilities.GetFacilityLevel(facilityId));

            ScenarioUpgradeableFacilities.ProtoUpgradeable proto;
            if (ScenarioUpgradeableFacilities.protoUpgradeables != null &&
                ScenarioUpgradeableFacilities.protoUpgradeables.TryGetValue(facilityId, out proto) &&
                proto != null)
            {
                level = Mathf.Max(level, proto.GetLevel());
                if (proto.configNode != null && proto.configNode.HasValue("lvl"))
                {
                    float cfgLvl;
                    if (float.TryParse(
                        proto.configNode.GetValue("lvl"),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out cfgLvl))
                    {
                        level = Mathf.Max(level, cfgLvl);
                    }
                }
            }

            return Mathf.Clamp01(level);
        }

        private static int NormalizedToLevel(float normalized, int maxLevel)
        {
            if (maxLevel <= 1)
                return 1;

            int level = (int)Math.Round(normalized * (maxLevel - 1), MidpointRounding.AwayFromZero) + 1;
            return Math.Max(1, Math.Min(maxLevel, level));
        }

        private static bool IsTechAvailable(string techId, bool isSandbox, bool allowMissingNodeFallback = true)
        {
            if (isSandbox || ResearchAndDevelopment.Instance == null)
                return true;

            return Tools.IsTechUnlocked(techId, allowMissingNodeFallback);
        }

        private static string GetTechDisplayTitle(string techId)
        {
            if (ResearchAndDevelopment.Instance != null)
            {
                string title = ResearchAndDevelopment.GetTechnologyTitle(techId);
                if (!string.IsNullOrEmpty(title))
                    return Localizer.Format(title);
            }

            switch (techId)
            {
                case "start": return "Start";
                case "survivability": return "Survivability";
                case "heavyRocketry": return "Heavy Rocketry";
                case "heavierRocketry": return "Heavier Rocketry";
                case "landing": return "Landing";
                case "advLanding": return "Advanced Landing";
                case "heavyLanding": return "Heavy Landing";
                case "advFlightControl": return "Advanced Flight Control";
                case "unmannedTech": return "Unmanned Tech";
                case "specializedControl": return "Specialized Control";
                case "composites": return "Composites";
                case "heavyAerodynamics": return "Heavy Aerodynamics";
                default: return techId;
            }
        }

        internal static double CalculateDeorbitDeltaV(Orbit orbit, CelestialBody body)
        {
            if (orbit == null || body == null || orbit.eccentricity >= 1.0 || orbit.semiMajorAxis <= 0.0)
                return EstimatedLkoDeorbitDeltaV;

            double targetPeR = body.Radius + TargetReentryPeriapsisMeters;
            if (orbit.PeR <= targetPeR)
                return 0.0;

            double rAp = Math.Max(body.Radius + 1000.0, orbit.ApR);
            double mu = body.gravParameter;
            double vAp = Math.Sqrt(Math.Max(0.0, mu * ((2.0 / rAp) - (1.0 / orbit.semiMajorAxis))));
            double newA = (rAp + targetPeR) * 0.5;
            double vNew = Math.Sqrt(Math.Max(0.0, mu * ((2.0 / rAp) - (1.0 / newA))));
            return Math.Max(15.0, Math.Round(vAp - vNew, 1));
        }

        internal static StageRecoveryAssessment AnalyzeSnapshot(
            StageSnapshot snap,
            StageRecoveryProgression prog,
            double surfaceGravity = KerbinSurfaceGravity)
        {
            double requiredPoweredDv = snap.IsOrbitalReentry
                ? snap.DeorbitDeltaV + OrbitalLandingReserveDeltaV
                : RequiredPoweredDeltaV;

            StageRecoveryAssessment result = new StageRecoveryAssessment
            {
                Snapshot = snap,
                RequiredDeltaV = requiredPoweredDv
            };

            if (snap.ParachuteCount > 0 && snap.TotalChuteCapacityTons > 0)
            {
                result.TerminalVelocityMs = 7.0 * Math.Sqrt(snap.TotalMassTons / snap.TotalChuteCapacityTons);
            }
            else
            {
                result.TerminalVelocityMs = 999.0;
            }

            if (snap.TotalEngineThrustKn > 0 && snap.TotalMassTons > 0)
            {
                result.LandingTwr = snap.TotalEngineThrustKn / (snap.TotalMassTons * surfaceGravity);
            }

            if (snap.WeightedIspSec > 0 && snap.DryMassTons > 0 && snap.EngineFuelMassTons > 0)
            {
                double massWithLandingFuel = snap.DryMassTons + snap.EngineFuelMassTons;
                result.AvailableDeltaV = snap.WeightedIspSec * StandardGravity * Math.Log(massWithLandingFuel / snap.DryMassTons);
            }

            bool hasPoweredHardware = snap.HasProbeCore && snap.LandingLegCount > 0 && snap.ControllableEngineCount > 0;
            double minCalcDv = requiredPoweredDv;
            if (snap.ParachuteCount > 0 && (!prog.PoweredUnlocked || !hasPoweredHardware))
                minCalcDv = snap.IsOrbitalReentry ? snap.DeorbitDeltaV : 0.0;

            if (snap.WeightedIspSec > 0 && snap.DryMassTons > 0 && snap.MaxEngineFuelMassTons > 0 && minCalcDv > 0)
            {
                double neededPropMass = snap.DryMassTons * (Math.Exp(minCalcDv / (snap.WeightedIspSec * StandardGravity)) - 1.0);
                result.MinFuelReservePercent = Math.Min(100.0, Math.Max(0.0, (neededPropMass / snap.MaxEngineFuelMassTons) * 100.0));
            }

            // Thermal heat stress is modeled as repair/refurbishment damage cost rather than extra RNG burnup.
            bool orbitalGateOk = !snap.IsOrbitalReentry ||
                                 (prog.OrbitalDeorbitUnlocked &&
                                  snap.HasProbeCore &&
                                  snap.ControllableEngineCount > 0 &&
                                  result.AvailableDeltaV >= snap.DeorbitDeltaV);

            // Parachute reliability (capped lower than Powered landing)
            if (snap.ParachuteCount > 0 && result.TerminalVelocityMs <= MaxSurvivableTerminalVelocityMs)
            {
                double vtFactor = result.TerminalVelocityMs <= SafeTerminalVelocityMs
                    ? 1.0
                    : Math.Max(0.25, 1.0 - ((result.TerminalVelocityMs - SafeTerminalVelocityMs) / (MaxSurvivableTerminalVelocityMs - SafeTerminalVelocityMs)) * 0.65);

                double baseChuteRel = 60.0 * vtFactor;
                double vabBonus = Math.Max(0, prog.VabLevel - 1) * 5.0; // +5% at L2, +10% at L3
                double sciBonus = Math.Min(12.0, prog.RecoveryTechScore * 1.5);
                result.ParachuteReliabilityPct = Math.Min(84.0, Math.Max(15.0, Math.Round(baseChuteRel + vabBonus + sciBonus, 1)));
                result.CanAttemptParachute = snap.IsHomeBody && prog.ParachuteUnlocked && orbitalGateOk;
            }

            // Powered SpaceX landing reliability
            bool hasPoweredPerformance = result.LandingTwr >= MinPoweredTwr && result.AvailableDeltaV >= requiredPoweredDv;
            if (hasPoweredHardware && hasPoweredPerformance)
            {
                double basePowRel = 82.0;
                double marginBonus = Math.Min(4.0, Math.Max(0.0, (result.LandingTwr - MinPoweredTwr) * 4.0))
                                   + Math.Min(3.0, Math.Max(0.0, (result.AvailableDeltaV - requiredPoweredDv) / 100.0));
                double sciBonus = Math.Min(6.0, prog.RecoveryTechScore * 0.75);
                result.PoweredReliabilityPct = Math.Min(95.0, Math.Round(basePowRel + marginBonus + sciBonus, 1));
                result.CanAttemptPowered = snap.IsHomeBody && prog.PoweredUnlocked && (!snap.IsOrbitalReentry || prog.OrbitalDeorbitUnlocked);
            }

            // Prefer Powered SpaceX landing if eligible; otherwise Parachutes
            if (result.CanAttemptPowered)
            {
                result.SelectedMethod = RecoveryMethod.PoweredLanding;
                result.MethodLabel = snap.IsOrbitalReentry ? "Orbital De-orbit + Powered Landing" : "Powered Landing (SpaceX)";
                result.ActiveReliabilityPct = result.PoweredReliabilityPct;
                result.StatusReason = snap.IsOrbitalReentry
                    ? string.Format("De-orbit {0:N0} m/s + TWR {1:0.00}, Δv {2:N0} m/s, {3} Leg(s)", snap.DeorbitDeltaV, result.LandingTwr, result.AvailableDeltaV, snap.LandingLegCount)
                    : string.Format("TWR {0:0.00}, Δv {1:N0} m/s, {2} Leg(s)", result.LandingTwr, result.AvailableDeltaV, snap.LandingLegCount);
                ComputePoweredCharges(result, prog);
            }
            else if (result.CanAttemptParachute)
            {
                result.SelectedMethod = RecoveryMethod.Parachute;
                result.RequiredDeltaV = snap.IsOrbitalReentry ? snap.DeorbitDeltaV : 0.0;
                result.MethodLabel = snap.IsOrbitalReentry ? "Orbital De-orbit + Parachutes" : "Parachute Recovery";
                result.ActiveReliabilityPct = result.ParachuteReliabilityPct;
                result.StatusReason = snap.IsOrbitalReentry
                    ? string.Format("De-orbit {0:N0} m/s, {1} Chute(s), Est. Vt {2:0.0} m/s", snap.DeorbitDeltaV, snap.ParachuteCount, result.TerminalVelocityMs)
                    : string.Format("{0} Chute(s), Est. Vt {1:0.0} m/s", snap.ParachuteCount, result.TerminalVelocityMs);
                ComputeParachuteCharges(result, prog);
            }
            else
            {
                result.SelectedMethod = RecoveryMethod.None;
                result.MethodLabel = "Unrecoverable";
                result.StatusReason = BuildUnrecoverableReason(snap, prog, result);
            }

            result.FailureCleanupFee = Math.Min(2500.0, Math.Round(snap.GrossValue * 0.05));
            return result;
        }

        private static string BuildUnrecoverableReason(StageSnapshot snap, StageRecoveryProgression prog, StageRecoveryAssessment eval)
        {
            if (!snap.IsHomeBody)
                return "Off-world stage (only Kerbin stages can be recovered).";

            if (snap.IsOrbitalReentry)
            {
                if (!prog.OrbitalDeorbitUnlocked)
                    return "Orbital de-orbit locked (needs Radar Center Lv3 + Unmanned Tech + a landing method).";
                if (!snap.HasProbeCore)
                    return "Orbital de-orbit requires a Probe Core on this stage.";
                if (snap.ControllableEngineCount == 0)
                    return "Orbital de-orbit requires a controllable liquid engine.";
                if (eval.AvailableDeltaV < snap.DeorbitDeltaV)
                    return string.Format("Insufficient fuel to de-orbit ({0:N0} / {1:N0} m/s Δv).", eval.AvailableDeltaV, snap.DeorbitDeltaV);
            }

            if (snap.ControllableEngineCount > 0 && (snap.HasProbeCore || snap.LandingLegCount > 0))
            {
                if (!prog.PoweredUnlocked && snap.ParachuteCount == 0)
                    return "Powered landing locked (needs Final VAB + Final LaunchPad + Heavy Rocketry / Landing / Adv. Flight Control).";
                if (prog.PoweredUnlocked)
                {
                    if (!snap.HasProbeCore)
                        return "Powered landing requires a Probe Core on this stage.";
                    if (snap.LandingLegCount == 0 && snap.ParachuteCount == 0)
                        return "Powered landing requires Landing Legs on this stage.";
                    if (eval.LandingTwr < MinPoweredTwr && snap.ParachuteCount == 0)
                        return string.Format("Powered TWR too low ({0:0.00} < {1:0.00}).", eval.LandingTwr, MinPoweredTwr);
                    if (eval.AvailableDeltaV < eval.RequiredDeltaV && snap.ParachuteCount == 0)
                        return string.Format("Insufficient fuel for landing burn ({0:N0} / {1:N0} m/s Δv).", eval.AvailableDeltaV, eval.RequiredDeltaV);
                }
            }

            if (snap.ParachuteCount > 0)
            {
                if (!prog.ParachuteUnlocked)
                    return "Parachute recovery locked (needs VAB Lv2, LaunchPad Lv2, Start & Survivability tech).";
                return string.Format("Not enough parachutes (Est. Vt {0:0.0} m/s > {1:0.0} m/s).", eval.TerminalVelocityMs, MaxSurvivableTerminalVelocityMs);
            }

            if (!prog.ParachuteUnlocked && !prog.PoweredUnlocked)
                return "Recovery locked (upgrade VAB & LaunchPad to Lv2 and research Survivability).";

            return "No parachutes or SpaceX powered-landing hardware on stage.";
        }

        // Applies reentry thermal damage to DryCost based on heat tier and thermal protection:
        // Orbital = 40% unshielded / 10% shielded; HotSuborbital = 20% unshielded / 5% shielded.
        private static void ComputeThermalDamage(StageRecoveryAssessment eval, StageRecoveryProgression prog)
        {
            StageSnapshot snap = eval.Snapshot;
            bool shielded = prog.ThermalProtectionUnlocked || snap.HasPhysicalHeatShield;
            eval.IsThermallyShielded = shielded;

            if (snap.HeatTier == ReentryHeatTier.Orbital)
                eval.ThermalDamagePercent = shielded ? 10 : 40;
            else if (snap.HeatTier == ReentryHeatTier.HotSuborbital)
                eval.ThermalDamagePercent = shielded ? 5 : 20;
            else
                eval.ThermalDamagePercent = 0;

            eval.ThermalDamageFee = eval.ThermalDamagePercent > 0
                ? Math.Round(snap.DryCost * (eval.ThermalDamagePercent / 100.0))
                : 0.0;
        }

        private static void ComputeParachuteCharges(StageRecoveryAssessment eval, StageRecoveryProgression prog)
        {
            StageSnapshot snap = eval.Snapshot;
            double distFactor = Math.Min(0.25, snap.DistanceFromKscKm / 4000.0);
            double vabDiscount = prog.VabLevel >= 3 ? 0.85 : prog.VabLevel >= 2 ? 0.92 : 1.0;

            eval.RecoveryTransportFee = Math.Round((snap.GrossValue * (0.08 + distFactor * 0.70)) + snap.TotalMassTons * 35.0);
            eval.ManpowerFee = Math.Round((450.0 + snap.PartCount * 35.0) * vabDiscount);
            eval.CleanupAndSafetyFee = Math.Round(snap.DryCost * 0.04 + snap.ParachuteCount * 160.0);
            eval.RefurbishmentFee = Math.Round(snap.DryCost * 0.13 * vabDiscount);
            ComputeThermalDamage(eval, prog);

            eval.EstimatedNetRecovery = Math.Max(0.0, Math.Round(snap.GrossValue, MidpointRounding.AwayFromZero) - eval.TotalCharges);
        }

        private static void ComputePoweredCharges(StageRecoveryAssessment eval, StageRecoveryProgression prog)
        {
            StageSnapshot snap = eval.Snapshot;
            double distFactor = Math.Min(0.25, snap.DistanceFromKscKm / 4000.0);
            double vabDiscount = prog.VabLevel >= 3 ? 0.85 : 1.0;

            eval.RecoveryTransportFee = Math.Round((snap.GrossValue * (0.03 + distFactor * 0.35)) + snap.TotalMassTons * 20.0);
            eval.ManpowerFee = Math.Round((300.0 + snap.PartCount * 20.0) * vabDiscount);
            eval.CleanupAndSafetyFee = Math.Round(220.0 + snap.DryCost * 0.015);
            eval.RefurbishmentFee = Math.Round(snap.DryCost * 0.08 * vabDiscount);
            ComputeThermalDamage(eval, prog);

            eval.EstimatedNetRecovery = Math.Max(0.0, Math.Round(snap.GrossValue, MidpointRounding.AwayFromZero) - eval.TotalCharges);
        }

        #region Editor Ship Tree Analysis

        private struct EditorStageSeed
        {
            public Part RootPart;
            public int DecouplerStage;
        }

        internal static double GetEditorShipTotalCost(ShipConstruct ship)
        {
            if (ship == null || ship.Parts == null)
                return 0.0;

            float dryCost;
            float fuelCost;
            ship.GetShipCosts(out dryCost, out fuelCost);
            return Math.Max(0.0, dryCost + fuelCost);
        }

        internal static List<StageRecoveryAssessment> AnalyzeEditorShip(ShipConstruct ship, double fuelReserveFraction, bool orbitalMode = false)
        {
            if (ship == null || ship.Parts == null || ship.Parts.Count == 0)
                return new List<StageRecoveryAssessment>();

            return AnalyzePartTree(ship.Parts[0], fuelReserveFraction, orbitalMode);
        }

        // Shared part-tree stage partitioning and recovery evaluation used by both the VAB/SPH planner
        // and pre-flight/launch Vessel evaluation via MC3Api.EvaluateVesselRecovery.
        internal static List<StageRecoveryAssessment> AnalyzePartTree(
            Part rootPart,
            double fuelReserveFraction,
            bool orbitalMode = false,
            StageRecoveryProgression prog = null,
            double poweredReserveFraction = 0.0)
        {
            List<StageRecoveryAssessment> results = new List<StageRecoveryAssessment>();
            if (rootPart == null)
                return results;

            StageRecoveryProgression effectiveProg = prog ?? GetProgressionStatus();

            List<EditorStageSeed> stageSeeds = new List<EditorStageSeed>();
            CollectStageSeeds(rootPart, stageSeeds);

            stageSeeds.Sort((a, b) => b.DecouplerStage.CompareTo(a.DecouplerStage));

            Dictionary<string, StageRecoveryAssessment> groupedByKey = new Dictionary<string, StageRecoveryAssessment>(StringComparer.Ordinal);

            foreach (EditorStageSeed seed in stageSeeds)
            {
                List<Part> stageParts = new List<Part>();
                CollectStageParts(seed.RootPart, stageParts);
                if (stageParts.Count == 0)
                    continue;

                StageSnapshot snap = BuildEditorSnapshot(stageParts, seed.DecouplerStage, fuelReserveFraction, orbitalMode);
                if (poweredReserveFraction > fuelReserveFraction &&
                    effectiveProg.PoweredUnlocked &&
                    snap.HasProbeCore &&
                    snap.LandingLegCount > 0 &&
                    snap.ControllableEngineCount > 0)
                {
                    snap = BuildEditorSnapshot(stageParts, seed.DecouplerStage, poweredReserveFraction, orbitalMode);
                }

                if (snap.GrossValue < 250 && snap.ParachuteCount == 0 && snap.ControllableEngineCount == 0)
                    continue;

                // Merge symmetric radial boosters from the same separation stage into one visual group
                // while preserving per-unit physics calculations and combined 3D part highlights.
                string signature = string.Format(
                    "{0}|{1}|{2}|{3}|{4}|{5}",
                    snap.StageNumber,
                    snap.PartCount,
                    Math.Round(snap.GrossValue),
                    snap.ParachuteCount,
                    snap.ControllableEngineCount,
                    snap.PrimaryPartSummary);

                StageRecoveryAssessment existing;
                if (groupedByKey.TryGetValue(signature, out existing))
                {
                    existing.Snapshot.UnitCount += 1;
                    existing.Snapshot.EditorParts.AddRange(snap.EditorParts);
                    existing.Snapshot.EditorTagModules.AddRange(snap.EditorTagModules);
                    if (snap.AutoDeorbitArmed)
                        existing.Snapshot.AutoDeorbitArmed = true;
                }
                else
                {
                    StageRecoveryAssessment assessed = AnalyzeSnapshot(snap, effectiveProg, KerbinSurfaceGravity);
                    groupedByKey[signature] = assessed;
                    results.Add(assessed);
                }
            }

            return results;
        }

        // Computes a read-only pre-flight/in-flight stage-recovery estimate for an arbitrary Vessel
        // by reusing AnalyzePartTree (for loaded vessels) or BuildFlightSnapshot (for unloaded vessels).
        internal static MC3VesselRecoveryEstimate EvaluateVesselRecovery(Vessel vessel)
        {
            MCE_IntergratedSettings3 settings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            bool isEnabled = settings != null && settings.StageRecoveryEnabled;

            MC3VesselRecoveryEstimate estimate = new MC3VesselRecoveryEstimate
            {
                IsStageRecoveryEnabled = isEnabled
            };

            if (vessel == null)
                return estimate;

            StageRecoveryProgression prog = GetProgressionStatus();

            if (vessel.loaded && vessel.Parts != null && vessel.Parts.Count > 0)
            {
                double totalDryCost = 0.0;
                for (int i = 0; i < vessel.Parts.Count; i++)
                {
                    Part p = vessel.Parts[i];
                    if (p == null || p.partInfo == null || IsLaunchSupportPart(p))
                        continue;

                    double fullResCost = 0.0;
                    if (p.Resources != null)
                    {
                        foreach (PartResource r in p.Resources)
                        {
                            if (r == null || r.info == null)
                                continue;
                            fullResCost += r.maxAmount * r.info.unitCost;
                        }
                    }

                    double partTotalCost = Math.Max(0f, p.partInfo.cost + p.GetModuleCosts(p.partInfo.cost, ModifierStagingSituation.CURRENT));
                    totalDryCost += Math.Max(0.0, partTotalCost - fullResCost);
                }

                estimate.TotalDryHardwareCost = totalDryCost;

                Part root = vessel.rootPart ?? vessel.Parts[0];
                List<StageRecoveryAssessment> assessments = AnalyzePartTree(root, 0.0, false, prog, 0.15);

                int totalUnits = 0;
                int recoverableUnits = 0;
                double recoveredFunds = 0.0;

                for (int i = 0; i < assessments.Count; i++)
                {
                    StageRecoveryAssessment eval = assessments[i];
                    if (eval == null || eval.Snapshot == null)
                        continue;

                    int units = Math.Max(1, eval.UnitCount);
                    totalUnits += units;

                    if (isEnabled && eval.SelectedMethod != RecoveryMethod.None)
                    {
                        recoverableUnits += units;
                        recoveredFunds += eval.GroupNetRecovery;
                    }
                }

                estimate.TotalStageCount = totalUnits;
                estimate.RecoverableStageCount = recoverableUnits;
                estimate.EstimatedRecoveredFunds = recoveredFunds;
            }
            else if (vessel.protoVessel != null && vessel.protoVessel.protoPartSnapshots != null)
            {
                double totalDryCost = 0.0;
                foreach (ProtoPartSnapshot pps in vessel.protoVessel.protoPartSnapshots)
                {
                    if (pps == null || pps.partInfo == null)
                        continue;

                    Part prefab = pps.partInfo.partPrefab;
                    if (prefab != null && prefab.FindModuleImplementing<LaunchClamp>() != null)
                        continue;

                    float dryCost;
                    float fuelCost;
                    ShipConstruction.GetPartCosts(pps, pps.partInfo, out dryCost, out fuelCost);
                    totalDryCost += Math.Max(0f, dryCost);
                }

                estimate.TotalDryHardwareCost = totalDryCost;

                StageSnapshot snap = BuildFlightSnapshot(vessel);
                if (snap != null)
                {
                    estimate.TotalStageCount = 1;
                    if (isEnabled)
                    {
                        double gravity = vessel.mainBody != null
                            ? Math.Max(0.1, vessel.mainBody.GeeASL * KerbinSurfaceGravity)
                            : KerbinSurfaceGravity;
                        StageRecoveryAssessment eval = AnalyzeSnapshot(snap, prog, gravity);
                        if (eval.SelectedMethod != RecoveryMethod.None)
                        {
                            estimate.RecoverableStageCount = 1;
                            estimate.EstimatedRecoveredFunds = eval.GroupNetRecovery;
                        }
                    }
                }
            }

            estimate.EstimatedRecoveryPercent = estimate.TotalDryHardwareCost > 0.0
                ? Math.Max(0.0, Math.Min(100.0, (estimate.EstimatedRecoveredFunds / estimate.TotalDryHardwareCost) * 100.0))
                : 0.0;

            return estimate;
        }

        // Excludes launch-pad stability clamps (LaunchClamp) so they don't appear as recoverable stages.
        private static bool IsLaunchSupportPart(Part p)
        {
            return p != null && p.FindModuleImplementing<LaunchClamp>() != null;
        }

        private static bool IsStageDecoupler(Part p)
        {
            if (p == null) return false;
            ModuleDecouple dec = p.FindModuleImplementing<ModuleDecouple>();
            if (dec != null && dec.stagingEnabled)
                return true;
            ModuleAnchoredDecoupler anc = p.FindModuleImplementing<ModuleAnchoredDecoupler>();
            if (anc != null && anc.stagingEnabled)
                return true;
            return false;
        }

        private static void CollectStageSeeds(Part node, List<EditorStageSeed> seeds)
        {
            if (node == null || node.children == null)
                return;

            foreach (Part child in node.children)
            {
                if (child == null || IsLaunchSupportPart(child)) continue;
                if (IsStageDecoupler(child))
                {
                    if (child.children != null && child.children.Count > 0)
                    {
                        foreach (Part subChild in child.children)
                        {
                            if (subChild == null || IsLaunchSupportPart(subChild)) continue;
                            seeds.Add(new EditorStageSeed
                            {
                                RootPart = subChild,
                                DecouplerStage = child.inverseStage
                            });
                        }
                    }
                }
                CollectStageSeeds(child, seeds);
            }
        }

        private static void CollectStageParts(Part node, List<Part> collected)
        {
            if (node == null || IsLaunchSupportPart(node)) return;
            collected.Add(node);

            if (node.children == null) return;
            foreach (Part child in node.children)
            {
                if (child == null) continue;
                if (IsStageDecoupler(child) || IsLaunchSupportPart(child))
                    continue;
                CollectStageParts(child, collected);
            }
        }

        private static StageSnapshot BuildEditorSnapshot(List<Part> parts, int stageNum, double fuelReserveFraction, bool orbitalMode)
        {
            StageSnapshot snap = new StageSnapshot
            {
                StageNumber = stageNum,
                StageLabel = string.Format("Stage {0}", stageNum),
                PartCount = parts.Count,
                DistanceFromKscKm = 80.0,
                IsHomeBody = true,
                IsOrbitalReentry = orbitalMode,
                HeatTier = orbitalMode ? ReentryHeatTier.Orbital : ReentryHeatTier.None,
                DeorbitDeltaV = orbitalMode ? EstimatedLkoDeorbitDeltaV : 0.0
            };

            HashSet<string> enginePropellants = new HashSet<string>(StringComparer.Ordinal);
            double thrustIspWeight = 0;

            foreach (Part p in parts)
            {
                if (p == null || p.partInfo == null) continue;

                snap.EditorParts.Add(p);
                snap.DryMassTons += Math.Max(0f, p.mass);

                double fullResCost = 0;
                double currentResCost = 0;
                double currentResMass = 0;

                if (p.Resources != null)
                {
                    foreach (PartResource r in p.Resources)
                    {
                        if (r == null || r.info == null) continue;
                        fullResCost += r.maxAmount * r.info.unitCost;
                        currentResMass += r.amount * r.info.density;
                        currentResCost += r.amount * r.info.unitCost;
                    }
                }

                double partTotalCost = Math.Max(0f, p.partInfo.cost + p.GetModuleCosts(p.partInfo.cost, ModifierStagingSituation.CURRENT));
                double partDryCost = Math.Max(0.0, partTotalCost - fullResCost);

                snap.DryCost += partDryCost;
                snap.FuelCost += currentResCost * fuelReserveFraction;
                snap.FuelMassTons += currentResMass * fuelReserveFraction;

                AccumulateParachutes(p, p.mass, snap);

                List<ModuleCommand> cmds = p.FindModulesImplementing<ModuleCommand>();
                if (cmds != null && cmds.Any(c => c.minimumCrew == 0))
                    snap.HasProbeCore = true;

                snap.CrewSeatCount += Math.Max(0, p.CrewCapacity);

                if (p.Modules != null && p.Modules.Contains("ModuleAblator"))
                    snap.HasPhysicalHeatShield = true;

                List<MCEStageRecoveryTag> tags = p.FindModulesImplementing<MCEStageRecoveryTag>();
                if (tags != null)
                {
                    foreach (MCEStageRecoveryTag tag in tags)
                    {
                        snap.EditorTagModules.Add(tag);
                        if (tag.autoDeorbitRecover)
                            snap.AutoDeorbitArmed = true;
                    }
                }

                snap.LandingLegCount += CountLandingLegsOnPart(p);

                List<ModuleEngines> engines = p.FindModulesImplementing<ModuleEngines>();
                if (engines != null)
                {
                    foreach (ModuleEngines eng in engines)
                    {
                        snap.TotalEngineCount++;
                        if (eng.throttleLocked)
                            continue;

                        snap.ControllableEngineCount++;
                        double thrust = Math.Max(0f, eng.maxThrust);
                        double isp = eng.atmosphereCurve != null ? Math.Max(1f, eng.atmosphereCurve.Evaluate(1f)) : 280.0;
                        snap.TotalEngineThrustKn += thrust;
                        thrustIspWeight += thrust * isp;

                        if (eng.propellants != null)
                        {
                            foreach (Propellant prop in eng.propellants)
                            {
                                if (prop != null && !string.IsNullOrEmpty(prop.name))
                                    enginePropellants.Add(prop.name);
                            }
                        }
                    }
                }
            }

            if (snap.TotalEngineThrustKn > 0)
                snap.WeightedIspSec = thrustIspWeight / snap.TotalEngineThrustKn;

            foreach (Part p in parts)
            {
                if (p?.Resources == null) continue;
                foreach (PartResource r in p.Resources)
                {
                    if (r?.info == null) continue;
                    if (enginePropellants.Contains(r.info.name))
                    {
                        snap.MaxEngineFuelMassTons += r.maxAmount * r.info.density;
                        snap.EngineFuelMassTons += r.amount * r.info.density * fuelReserveFraction;
                    }
                }
            }

            snap.PrimaryPartSummary = BuildStagePartSummary(parts);
            return snap;
        }

        private static string BuildStagePartSummary(List<Part> parts)
        {
            if (parts == null || parts.Count == 0)
                return "Empty Stage";

            Part enginePart = parts.FirstOrDefault(p => p?.FindModuleImplementing<ModuleEngines>() != null);
            Part heavyPart = parts
                .Where(p => p?.partInfo != null)
                .OrderByDescending(p => p.partInfo.cost)
                .FirstOrDefault();

            Part chosen = enginePart ?? heavyPart ?? parts[0];
            string title = chosen?.partInfo != null ? chosen.partInfo.title : "Booster Assembly";
            if (title.Length > 28)
                title = title.Substring(0, 25) + "...";

            return title;
        }

        #endregion

        #region Flight Stage Recovery (onVesselWillDestroy)

        // Main Flight entry point when KSP destroys an unloaded vessel inside an atmosphere:
        // filters out exploded debris, crewed vessels, launch clamps, and out-of-atmosphere craft before refunding.
        internal static void TryProcessDestroyedVessel(Vessel vessel)
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null)
                return;

            MCE_IntergratedSettings3 settings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            if (settings == null || !settings.StageRecoveryEnabled)
                return;

            if (HighLogic.CurrentGame.Mode != Game.Modes.CAREER && HighLogic.CurrentGame.Mode != Game.Modes.SCIENCE_SANDBOX)
                return;

            if (vessel == FlightGlobals.ActiveVessel)
                return;

            if (ExplodedVesselIds.Contains(vessel.id))
            {
                Debug.Log("[MCE StageRecovery] Skipped (exploded): " + vessel.vesselName);
                return;
            }
            if (IgnoredVesselIds.Contains(vessel.id) || !ProcessedVesselIds.Add(vessel.id))
                return;

            int crewCount = GetSafeVesselCrewCount(vessel);
            if (vessel.loaded)
            {
                Debug.Log("[MCE StageRecovery] Skipped (loaded=True, crew=" + crewCount + "): " + vessel.vesselName);
                return;
            }

            // Never process vessels/launch-clamps sitting on the pad, ground, or water.
            if (vessel.LandedOrSplashed || vessel.situation == Vessel.Situations.PRELAUNCH)
                return;

            if (vessel.vesselType == VesselType.Flag ||
                vessel.vesselType == VesselType.SpaceObject ||
                vessel.vesselType == VesselType.Unknown)
                return;

            if (vessel.mainBody == null || !vessel.mainBody.atmosphere)
                return;

            if (vessel.altitude <= 0 || vessel.altitude > vessel.mainBody.atmosphereDepth)
            {
                Debug.Log("[MCE StageRecovery] Skipped (alt=" + vessel.altitude.ToString("0") + "): " + vessel.vesselName);
                return;
            }

            // Bug Fix & Lesson: Previously, unloaded crewed vessels were skipped here, letting KSP silently kill Kerbals
            // left in decoupled pods/cockpits. Evaluating survival odds and returning crew to RosterStatus.Available
            // (or alerting on loss) keeps decoupled crew safe when recoverable and informs the player when not.
            if (crewCount > 0)
            {
                HandleCrewedVesselDestroy(vessel, crewCount, settings);
                return;
            }

            EvaluateAndApplyRecovery(vessel, settings);
        }

        private static void HandleCrewedVesselDestroy(Vessel vessel, int crewCount, MCE_IntergratedSettings3 settings)
        {
            StageSnapshot snap = BuildFlightSnapshot(vessel);
            StageRecoveryProgression prog = GetProgressionStatus();
            double gravity = Math.Max(0.1, vessel.mainBody.GeeASL * KerbinSurfaceGravity);
            StageRecoveryAssessment eval = (snap != null && snap.PartCount > 0)
                ? AnalyzeSnapshot(snap, prog, gravity)
                : null;

            bool survived = false;
            if (eval != null && eval.SelectedMethod != RecoveryMethod.None)
            {
                double roll = SaveInfo.rnd.NextDouble() * 100.0;
                survived = roll < eval.ActiveReliabilityPct;
            }

            if (survived)
            {
                List<string> crewNames = new List<string>();
                if (vessel.protoVessel?.protoPartSnapshots != null)
                {
                    for (int i = 0; i < vessel.protoVessel.protoPartSnapshots.Count; i++)
                    {
                        ProtoPartSnapshot pps = vessel.protoVessel.protoPartSnapshots[i];
                        if (pps?.protoModuleCrew == null || pps.protoModuleCrew.Count == 0)
                            continue;
                        for (int c = 0; c < pps.protoModuleCrew.Count; c++)
                        {
                            ProtoCrewMember pcm = pps.protoModuleCrew[c];
                            if (pcm == null) continue;
                            pcm.rosterStatus = ProtoCrewMember.RosterStatus.Available;
                            crewNames.Add(pcm.name);
                        }
                        pps.protoModuleCrew.Clear();
                    }
                }

                bool isCareer = HighLogic.CurrentGame.Mode == Game.Modes.CAREER && Funding.Instance != null;
                double netDelta = eval.EstimatedNetRecovery;
                if (isCareer && netDelta > 0)
                {
                    Funding.Instance.AddFunds(netDelta, TransactionReasons.VesselRecovery);
                    NotifyApiStageRecovered(eval, vessel, "CrewedEmergency", netDelta);
                }

                RecordHistory(eval, vessel.launchTime, true, isCareer ? netDelta : 0.0, false);
                SendRecoveryMail(eval, true, isCareer ? netDelta : 0.0, false);

                string msg = string.Format(
                    "Emergency Crew Recovery ({0}): {1} Kerbal(s) from '{2}' survived! (+${3:N0})",
                    eval.MethodLabel, crewCount, vessel.vesselName, isCareer ? netDelta : 0.0);
                Debug.Log("[MCE StageRecovery] " + msg + " [" + string.Join(", ", crewNames.ToArray()) + "]");
                ScreenMessages.PostScreenMessage(msg, 8f, ScreenMessageStyle.UPPER_CENTER);
            }
            else
            {
                string reason = eval != null ? eval.StatusReason : "No parachutes or recovery capability.";
                string msg = string.Format(
                    "CREW LOST: '{0}' was destroyed in {1} atmosphere with {2} Kerbal(s) aboard ({3})",
                    vessel.vesselName, vessel.mainBody.bodyName, crewCount, reason);
                Debug.LogWarning("[MCE StageRecovery] " + msg);
                ScreenMessages.PostScreenMessage(msg, 10f, ScreenMessageStyle.UPPER_CENTER);

                if (eval != null)
                {
                    RecordHistory(eval, vessel.launchTime, false, 0.0, eval.SelectedMethod == RecoveryMethod.None);
                    SendRecoveryMail(eval, false, 0.0, eval.SelectedMethod == RecoveryMethod.None);
                }
            }
        }

        // MC3-REVIEW: Process unrecovered suborbital/reentry stages on Kerbin when leaving Flight for Space Center/Tracking Station
        // so falling boosters don't vanish unpaid before hitting KSP's ~23 km atmospheric deletion altitude.
        internal static void ProcessSuborbitalStagesOnSceneExit()
        {
            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.Vessels == null)
                return;

            MCE_IntergratedSettings3 settings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            if (settings == null || !settings.StageRecoveryEnabled)
                return;

            if (HighLogic.CurrentGame.Mode != Game.Modes.CAREER && HighLogic.CurrentGame.Mode != Game.Modes.SCIENCE_SANDBOX)
                return;

            CelestialBody homeBody = Planetarium.fetch != null ? Planetarium.fetch.Home : FlightGlobals.GetHomeBody();
            if (homeBody == null || !homeBody.atmosphere)
                return;

            List<Vessel> candidates = new List<Vessel>(FlightGlobals.Vessels);
            for (int i = 0; i < candidates.Count; i++)
            {
                Vessel v = candidates[i];
                if (v == null || v == FlightGlobals.ActiveVessel || GetSafeVesselCrewCount(v) > 0)
                    continue;

                // MC3-REVIEW: Only recover suborbital stages separated during THIS flight session,
                // never pre-existing debris/satellites already in the save file.
                if (!SessionCreatedVesselIds.Contains(v.id))
                    continue;

                if (v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH)
                    continue;

                if (v.vesselType == VesselType.Flag ||
                    v.vesselType == VesselType.SpaceObject ||
                    v.vesselType == VesselType.Unknown)
                    continue;

                if (v.mainBody == null || v.mainBody != homeBody)
                    continue;

                if (v.orbit == null || v.orbit.PeA >= v.mainBody.atmosphereDepth)
                    continue;

                if (ExplodedVesselIds.Contains(v.id) || IgnoredVesselIds.Contains(v.id) || !ProcessedVesselIds.Add(v.id))
                    continue;

                if (v.loaded)
                    v.BackupVessel();

                IgnoredVesselIds.Add(v.id);
                if (EvaluateAndApplyRecovery(v, settings))
                    v.Die();
            }
        }

        private static bool EvaluateAndApplyRecovery(Vessel vessel, MCE_IntergratedSettings3 settings)
        {
            StageSnapshot snap = BuildFlightSnapshot(vessel);
            if (snap == null || snap.PartCount == 0 || snap.GrossValue < 200)
            {
                Debug.Log("[MCE StageRecovery] Skipped (low value/empty): " + vessel.vesselName);
                return false;
            }

            // Ignore detached bare nosecones/parachutes/decoupler wreckage without any engine, fuel tank, or probe core.
            if (snap.TotalEngineCount == 0 && !snap.HasProbeCore && !snap.HasFuelTank)
            {
                Debug.Log("[MCE StageRecovery] Skipped (bare fragment): " + vessel.vesselName);
                return false;
            }

            StageRecoveryProgression prog = GetProgressionStatus();
            double gravity = Math.Max(0.1, vessel.mainBody.GeeASL * KerbinSurfaceGravity);
            StageRecoveryAssessment eval = AnalyzeSnapshot(snap, prog, gravity);
            Debug.Log(string.Format("[MCE StageRecovery] Evaluated {0}: method={1}, rel={2:0.#}%, net=${3:N0}, reason={4}",
                snap.StageLabel, eval.MethodLabel, eval.ActiveReliabilityPct, eval.EstimatedNetRecovery, eval.StatusReason));

            bool hasAttemptHardware = snap.ParachuteCount > 0 || (snap.ControllableEngineCount > 0 && snap.HasProbeCore);
            if (eval.SelectedMethod == RecoveryMethod.None)
            {
                if (settings.StageRecoveryReportUnrecoverable || hasAttemptHardware)
                {
                    RecordHistory(eval, vessel.launchTime, false, 0.0, true);
                    SendRecoveryMail(eval, false, 0.0, true);
                }
                return true;
            }

            double roll = SaveInfo.rnd.NextDouble() * 100.0;
            bool succeeded = roll < eval.ActiveReliabilityPct;
            bool isCareer = HighLogic.CurrentGame.Mode == Game.Modes.CAREER && Funding.Instance != null;

            double netDelta = 0.0;
            if (succeeded)
            {
                netDelta = eval.EstimatedNetRecovery;
                if (isCareer && netDelta > 0)
                {
                    Funding.Instance.AddFunds(netDelta, TransactionReasons.VesselRecovery);
                    NotifyApiStageRecovered(eval, vessel, eval.SelectedMethod == RecoveryMethod.PoweredLanding ? "Powered" : "Parachute", netDelta);
                    ScreenMessages.PostScreenMessage(
                        string.Format("Stage Recovered ({0}): +${1:N0}", eval.MethodLabel, netDelta),
                        6f,
                        ScreenMessageStyle.UPPER_CENTER);
                }
            }
            else if (isCareer && settings.StageRecoveryFailureCleanupFee && eval.FailureCleanupFee > 0)
            {
                netDelta = -eval.FailureCleanupFee;
                Funding.Instance.AddFunds(netDelta, TransactionReasons.VesselRecovery);
                ScreenMessages.PostScreenMessage(
                    string.Format("Stage Recovery Failed ({0}): -${1:N0} Cleanup", eval.MethodLabel, eval.FailureCleanupFee),
                    6f,
                    ScreenMessageStyle.UPPER_CENTER);
            }

            RecordHistory(eval, vessel.launchTime, succeeded, netDelta, false);
            SendRecoveryMail(eval, succeeded, netDelta, false);
            return true;
        }

        private static StageSnapshot BuildFlightSnapshot(Vessel vessel)
        {
            if (vessel.protoVessel == null || vessel.protoVessel.protoPartSnapshots == null)
                return null;

            bool isHome = Planetarium.fetch != null && vessel.mainBody == Planetarium.fetch.Home;
            double distKm = 0.0;
            if (isHome && SpaceCenter.Instance != null)
            {
                Vector3d nrm = vessel.mainBody.GetRelSurfaceNVector(vessel.latitude, vessel.longitude);
                distKm = Math.Max(0.0, SpaceCenter.Instance.GreatCircleDistance(nrm) / 1000.0);
            }

            double entrySpeed = Math.Max(vessel.srfSpeed, vessel.obt_speed);
            double apAlt = vessel.orbit != null ? vessel.orbit.ApA : vessel.altitude;
            ReentryHeatTier flightHeatTier = entrySpeed >= 1800.0
                ? ReentryHeatTier.Orbital
                : (entrySpeed >= 1250.0 || apAlt >= 90000.0)
                    ? ReentryHeatTier.HotSuborbital
                    : ReentryHeatTier.None;

            StageSnapshot snap = new StageSnapshot
            {
                StageLabel = !string.IsNullOrEmpty(vessel.vesselName) ? vessel.vesselName : "Discarded Stage",
                StageNumber = 0,
                PartCount = vessel.protoVessel.protoPartSnapshots.Count,
                DistanceFromKscKm = distKm,
                IsHomeBody = isHome,
                HeatTier = flightHeatTier
            };

            HashSet<string> enginePropellants = new HashSet<string>(StringComparer.Ordinal);
            double thrustIspWeight = 0;

            foreach (ProtoPartSnapshot pps in vessel.protoVessel.protoPartSnapshots)
            {
                if (pps == null || pps.partInfo == null) continue;

                Part prefab = pps.partInfo.partPrefab;
                if (prefab != null && prefab.FindModuleImplementing<LaunchClamp>() != null)
                {
                    snap.PartCount = Math.Max(0, snap.PartCount - 1);
                    continue;
                }

                float dryCost, fuelCost;
                ShipConstruction.GetPartCosts(pps, pps.partInfo, out dryCost, out fuelCost);
                snap.DryCost += Math.Max(0f, dryCost);
                snap.FuelCost += Math.Max(0f, fuelCost);
                snap.DryMassTons += Math.Max(0f, pps.mass);

                if (pps.resources != null && PartResourceLibrary.Instance != null)
                {
                    foreach (ProtoPartResourceSnapshot res in pps.resources)
                    {
                        if (res == null) continue;
                        PartResourceDefinition def = PartResourceLibrary.Instance.GetDefinition(res.resourceName);
                        if (def != null)
                        {
                            snap.FuelMassTons += Math.Max(0.0, res.amount) * def.density;
                            if (res.maxAmount > 0 && def.density > 0.0001f)
                                snap.HasFuelTank = true;
                        }
                    }
                }

                if (prefab == null) continue;

                AccumulateParachutes(prefab, pps.mass, snap);

                List<ModuleCommand> cmds = prefab.FindModulesImplementing<ModuleCommand>();
                if (cmds != null && cmds.Any(c => c.minimumCrew == 0))
                    snap.HasProbeCore = true;

                if (prefab.Modules != null && prefab.Modules.Contains("ModuleAblator"))
                    snap.HasPhysicalHeatShield = true;

                snap.LandingLegCount += CountLandingLegsOnProtoPart(pps);

                List<ModuleEngines> engines = prefab.FindModulesImplementing<ModuleEngines>();
                if (engines != null)
                {
                    foreach (ModuleEngines eng in engines)
                    {
                        snap.TotalEngineCount++;
                        if (eng.throttleLocked)
                            continue;

                        snap.ControllableEngineCount++;
                        double thrust = Math.Max(0f, eng.maxThrust);
                        double isp = eng.atmosphereCurve != null ? Math.Max(1f, eng.atmosphereCurve.Evaluate(1f)) : 280.0;
                        snap.TotalEngineThrustKn += thrust;
                        thrustIspWeight += thrust * isp;

                        if (eng.propellants != null)
                        {
                            foreach (Propellant prop in eng.propellants)
                            {
                                if (prop != null && !string.IsNullOrEmpty(prop.name))
                                    enginePropellants.Add(prop.name);
                            }
                        }
                    }
                }
            }

            if (snap.TotalEngineThrustKn > 0)
                snap.WeightedIspSec = thrustIspWeight / snap.TotalEngineThrustKn;

            if (PartResourceLibrary.Instance != null)
            {
                foreach (ProtoPartSnapshot pps in vessel.protoVessel.protoPartSnapshots)
                {
                    if (pps?.resources == null) continue;
                    foreach (ProtoPartResourceSnapshot res in pps.resources)
                    {
                        if (res == null || !enginePropellants.Contains(res.resourceName)) continue;
                        PartResourceDefinition def = PartResourceLibrary.Instance.GetDefinition(res.resourceName);
                        if (def != null)
                        {
                            snap.MaxEngineFuelMassTons += Math.Max(0.0, res.maxAmount) * def.density;
                            snap.EngineFuelMassTons += Math.Max(0.0, res.amount) * def.density;
                        }
                    }
                }
            }

            return snap;
        }

        /// <summary>
        /// Handles Option B: when an armed orbital 2nd stage leaves physics range in Kerbin orbit,
        /// calculates the vis-viva de-orbit burn + landing, recovers it, or aborts safely if short on Δv/unlocks.
        /// </summary>
        internal static void TryProcessOrbitalStageUnload(Vessel vessel)
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null)
                return;

            MCE_IntergratedSettings3 settings = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            if (settings == null || !settings.StageRecoveryEnabled)
                return;

            if (HighLogic.CurrentGame.Mode != Game.Modes.CAREER && HighLogic.CurrentGame.Mode != Game.Modes.SCIENCE_SANDBOX)
                return;

            if (vessel == FlightGlobals.ActiveVessel || vessel.loaded || GetSafeVesselCrewCount(vessel) > 0)
                return;

            if (IgnoredVesselIds.Contains(vessel.id) || ProcessedVesselIds.Contains(vessel.id))
                return;

            if (vessel.mainBody == null || Planetarium.fetch == null || vessel.mainBody != Planetarium.fetch.Home)
                return;

            if (vessel.situation != Vessel.Situations.ORBITING || vessel.orbit == null || vessel.orbit.PeA < vessel.mainBody.atmosphereDepth)
                return;

            if (!IsVesselArmedForOrbitalRecovery(vessel))
                return;

            StageSnapshot snap = BuildFlightSnapshot(vessel);
            if (snap == null || snap.PartCount == 0)
                return;

            snap.IsOrbitalReentry = true;
            snap.HeatTier = ReentryHeatTier.Orbital;
            snap.DeorbitDeltaV = CalculateDeorbitDeltaV(vessel.orbit, vessel.mainBody);

            StageRecoveryProgression prog = GetProgressionStatus();
            double gravity = Math.Max(0.1, vessel.mainBody.GeeASL * KerbinSurfaceGravity);
            StageRecoveryAssessment eval = AnalyzeSnapshot(snap, prog, gravity);

            if (eval.SelectedMethod == RecoveryMethod.None)
            {
                DisarmOrbitalTag(vessel);
                SendOrbitalAbortedMail(snap, eval);
                return;
            }

            ProcessedVesselIds.Add(vessel.id);
            IgnoredVesselIds.Add(vessel.id);

            double roll = SaveInfo.rnd.NextDouble() * 100.0;
            bool succeeded = roll < eval.ActiveReliabilityPct;
            bool isCareer = HighLogic.CurrentGame.Mode == Game.Modes.CAREER && Funding.Instance != null;

            double netDelta = 0.0;
            if (succeeded)
            {
                netDelta = eval.EstimatedNetRecovery;
                if (isCareer && netDelta > 0)
                {
                    Funding.Instance.AddFunds(netDelta, TransactionReasons.VesselRecovery);
                    NotifyApiStageRecovered(eval, vessel, eval.SelectedMethod == RecoveryMethod.PoweredLanding ? "Powered" : "Parachute", netDelta);
                    ScreenMessages.PostScreenMessage(
                        string.Format("Orbital Stage Recovered ({0}): +${1:N0}", eval.MethodLabel, netDelta),
                        6f,
                        ScreenMessageStyle.UPPER_CENTER);
                }
            }
            else if (isCareer && settings.StageRecoveryFailureCleanupFee && eval.FailureCleanupFee > 0)
            {
                netDelta = -eval.FailureCleanupFee;
                Funding.Instance.AddFunds(netDelta, TransactionReasons.VesselRecovery);
                ScreenMessages.PostScreenMessage(
                    string.Format("Orbital Stage Failed ({0}): -${1:N0} Cleanup", eval.MethodLabel, eval.FailureCleanupFee),
                    6f,
                    ScreenMessageStyle.UPPER_CENTER);
            }

            RecordHistory(eval, vessel.launchTime, succeeded, netDelta, false);
            SendRecoveryMail(eval, succeeded, netDelta, false);
            vessel.Die();
        }

        private static void NotifyApiStageRecovered(StageRecoveryAssessment eval, Vessel vessel, string method, double recoveredFunds)
        {
            if (eval == null || eval.Snapshot == null || recoveredFunds <= 0.0)
                return;

            StageSnapshot snap = eval.Snapshot;
            string craftName = (FlightGlobals.ActiveVessel != null && !string.IsNullOrEmpty(FlightGlobals.ActiveVessel.vesselName))
                ? FlightGlobals.ActiveVessel.vesselName
                : (vessel != null && !string.IsNullOrEmpty(vessel.vesselName) ? vessel.vesselName : snap.StageLabel);

            double gross = snap.GrossValue;
            double pct = gross > 0.0 ? Math.Max(0.0, Math.Min(100.0, (recoveredFunds / gross) * 100.0)) : 0.0;

            MC3Api.NotifyStageRecovered(new StageRecoveryRefundInfo
            {
                VesselName = craftName ?? string.Empty,
                StageName = snap.StageLabel ?? string.Empty,
                RecoveredFunds = recoveredFunds,
                GrossValue = gross,
                RecoveryPercent = pct,
                RecoveryMethod = method ?? string.Empty,
                IsStockRecovery = false,
                UT = Planetarium.fetch != null ? Planetarium.GetUniversalTime() : 0.0,
                DistanceKm = snap.DistanceFromKscKm
            });
        }

        private static bool IsVesselArmedForOrbitalRecovery(Vessel vessel)
        {
            if (vessel?.protoVessel?.protoPartSnapshots == null)
                return false;

            foreach (ProtoPartSnapshot pps in vessel.protoVessel.protoPartSnapshots)
            {
                if (pps?.modules == null) continue;
                foreach (ProtoPartModuleSnapshot mod in pps.modules)
                {
                    if (mod == null || mod.moduleName != "MCEStageRecoveryTag" || mod.moduleValues == null)
                        continue;

                    string val = mod.moduleValues.GetValue("autoDeorbitRecover");
                    bool armed;
                    if (!string.IsNullOrEmpty(val) && bool.TryParse(val, out armed) && armed)
                        return true;
                }
            }
            return false;
        }

        private static void DisarmOrbitalTag(Vessel vessel)
        {
            if (vessel?.protoVessel?.protoPartSnapshots == null)
                return;

            foreach (ProtoPartSnapshot pps in vessel.protoVessel.protoPartSnapshots)
            {
                if (pps?.modules == null) continue;
                foreach (ProtoPartModuleSnapshot mod in pps.modules)
                {
                    if (mod != null && mod.moduleName == "MCEStageRecoveryTag" && mod.moduleValues != null)
                        mod.moduleValues.SetValue("autoDeorbitRecover", "False", true);
                }
            }
        }

        private static void SendOrbitalAbortedMail(StageSnapshot snap, StageRecoveryAssessment eval)
        {
            if (MessageSystem.Instance == null)
                return;

            string body = string.Format(
                "Orbital Stage: {0}\n" +
                "Estimated De-orbit Burn Required: {1:N0} m/s\n" +
                "Available Δv: {2:N0} m/s\n\n" +
                "Outcome: DE-ORBIT ABORTED (Stage remains in orbit; Auto-Recover disarmed)\n" +
                "Reason: {3}",
                snap.StageLabel,
                snap.DeorbitDeltaV,
                eval.AvailableDeltaV,
                eval.StatusReason);

            MessageSystem.Message msg = new MessageSystem.Message(
                "Orbital De-orbit Aborted: " + snap.StageLabel,
                body,
                MessageSystemButton.MessageButtonColor.ORANGE,
                MessageSystemButton.ButtonIcons.MESSAGE);
            MessageSystem.Instance.AddMessage(msg);
        }

        private static void SendRecoveryMail(StageRecoveryAssessment eval, bool succeeded, double netDelta, bool unrecoverable)
        {
            if (MessageSystem.Instance == null)
                return;

            StageSnapshot snap = eval.Snapshot;
            string title;
            MessageSystemButton.MessageButtonColor color;
            string body;

            if (unrecoverable)
            {
                title = "Stage Lost: " + snap.StageLabel;
                color = MessageSystemButton.MessageButtonColor.RED;
                body = string.Format(
                    "Stage: {0}\n" +
                    "Mass: {1:0.00} t  |  Gross Value: ${2:N0}\n" +
                    "Distance from KSC: {3:N0} km\n\n" +
                    "Outcome: UNRECOVERABLE\n" +
                    "Reason: {4}\n\n" +
                    "Net Funds Recovered: $0",
                    snap.StageLabel,
                    snap.TotalMassTons,
                    snap.GrossValue,
                    snap.DistanceFromKscKm,
                    eval.StatusReason);
            }
            else if (succeeded)
            {
                title = "Stage Recovered: " + snap.StageLabel;
                color = MessageSystemButton.MessageButtonColor.GREEN;
                string thermalLine = eval.ThermalDamageFee > 0
                    ? string.Format("Re-entry Heat Damage ({0}% {1}): -${2:N0}\n",
                        eval.ThermalDamagePercent,
                        eval.IsThermallyShielded ? "TPS Shielded" : "No Heat Shielding",
                        eval.ThermalDamageFee)
                    : string.Empty;
                body = string.Format(
                    "Stage: {0}\n" +
                    "Method: {1} (Reliability: {2:0.#}%)\n" +
                    "Telemetry: {3}\n" +
                    "Distance from KSC: {4:N0} km\n\n" +
                    "Gross Stage Value: ${5:N0}\n" +
                    "Recovery & Transport Crew: -${6:N0}\n" +
                    "Manpower & Operations: -${7:N0}\n" +
                    "{8}: -${9:N0}\n" +
                    "Refurbishment & Inspection: -${10:N0}\n" +
                    "{11}" +
                    "----------------------------\n" +
                    "Net Funds Recovered: +${12:N0}",
                    snap.StageLabel,
                    eval.MethodLabel,
                    eval.ActiveReliabilityPct,
                    eval.StatusReason,
                    snap.DistanceFromKscKm,
                    snap.GrossValue,
                    eval.RecoveryTransportFee,
                    eval.ManpowerFee,
                    eval.SelectedMethod == RecoveryMethod.PoweredLanding ? "Propellant Purge & Pad Safety" : "Cleanup & Chute Repack",
                    eval.CleanupAndSafetyFee,
                    eval.RefurbishmentFee,
                    thermalLine,
                    netDelta);
            }
            else
            {
                title = "Stage Recovery Failed: " + snap.StageLabel;
                color = MessageSystemButton.MessageButtonColor.ORANGE;
                body = string.Format(
                    "Stage: {0}\n" +
                    "Attempted Method: {1} (Reliability: {2:0.#}%)\n" +
                    "Telemetry: {3}\n" +
                    "Distance from KSC: {4:N0} km\n\n" +
                    "Outcome: Automated recovery failed and the stage was destroyed on impact.\n" +
                    "Gross Value Lost: ${5:N0}\n" +
                    "Range Cleanup & Salvage Crew Fee: {6}\n",
                    snap.StageLabel,
                    eval.MethodLabel,
                    eval.ActiveReliabilityPct,
                    eval.StatusReason,
                    snap.DistanceFromKscKm,
                    snap.GrossValue,
                    netDelta < 0 ? string.Format("-${0:N0}", Math.Abs(netDelta)) : "$0");
            }

            MessageSystem.Message msg = new MessageSystem.Message(
                title,
                body,
                color,
                MessageSystemButton.ButtonIcons.MESSAGE);
            MessageSystem.Instance.AddMessage(msg);
        }

        #endregion
    }
}
