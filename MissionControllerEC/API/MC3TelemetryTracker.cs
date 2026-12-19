using System;
using System.Collections.Generic;
using Contracts;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Captures launch propellant totals and emits contract completion telemetry
    /// (craft snapshot, trip duration, and resources burned) when external listeners
    /// are subscribed to MC3Api.OnContractCompletedTelemetry.
    /// </summary>
    internal static class MC3TelemetryTracker
    {
        private const int MaxTrackedLaunches = 32;

        private sealed class LaunchSnapshot
        {
            public double LaunchUT;
            public Dictionary<string, double> InitialResources;
        }

        private static readonly Dictionary<uint, LaunchSnapshot> LaunchSnapshots = new Dictionary<uint, LaunchSnapshot>();
        private static readonly Queue<uint> LaunchOrder = new Queue<uint>();

        /// <summary>
        /// Snapshots a vessel's initial positive-density resources on launch for later burn calculation.
        /// </summary>
        internal static void RecordVesselLaunch(Vessel v)
        {
            if (v == null || v.persistentId == 0)
                return;

            Dictionary<string, double> totals = CaptureVesselResources(v);
            LaunchSnapshots[v.persistentId] = new LaunchSnapshot
            {
                LaunchUT = Planetarium.GetUniversalTime(),
                InitialResources = totals
            };

            LaunchOrder.Enqueue(v.persistentId);
            while (LaunchOrder.Count > MaxTrackedLaunches)
            {
                uint oldest = LaunchOrder.Dequeue();
                if (LaunchSnapshots.Count > MaxTrackedLaunches)
                    LaunchSnapshots.Remove(oldest);
            }
        }

        /// <summary>
        /// Builds and dispatches telemetry for a completed contract if any external subscriber is listening.
        /// </summary>
        internal static void OnContractCompleted(Contract contract)
        {
            if (!MC3Api.HasTelemetrySubscribers || contract == null)
                return;

            MC3ContractTelemetry telemetry = new MC3ContractTelemetry
            {
                Contract = contract,
                ContractTypeName = contract.GetType().FullName,
                ContractTitle = contract.Title,
                ResourcesBurned = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            };

            Vessel v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            if (v != null)
            {
                telemetry.VesselName = v.vesselName;
                telemetry.VesselPersistentId = v.persistentId;
                telemetry.TripDurationSeconds = v.missionTime > 0.0
                    ? v.missionTime
                    : Math.Max(0.0, Planetarium.GetUniversalTime() - v.launchTime);

                try
                {
                    ConfigNode craftNode = new ConfigNode("VESSEL");
                    ProtoVessel pv = v.BackupVessel();
                    if (pv != null)
                    {
                        pv.Save(craftNode);
                        telemetry.CraftSnapshot = craftNode;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MC3TelemetryTracker] Failed saving craft snapshot: " + ex.Message);
                }

                Dictionary<string, double> current = CaptureVesselResources(v);
                LaunchSnapshot launch;
                if (LaunchSnapshots.TryGetValue(v.persistentId, out launch) && launch.InitialResources != null)
                {
                    foreach (KeyValuePair<string, double> kvp in launch.InitialResources)
                    {
                        double nowAmt;
                        current.TryGetValue(kvp.Key, out nowAmt);
                        double burned = kvp.Value - nowAmt;
                        if (burned > 0.01)
                            telemetry.ResourcesBurned[kvp.Key] = burned;
                    }
                }
                else
                {
                    // Fallback after save/reload: estimate propellant consumed from maxAmount - amount.
                    Dictionary<string, double> maxTotals = CaptureVesselMaxResources(v);
                    foreach (KeyValuePair<string, double> kvp in maxTotals)
                    {
                        double nowAmt;
                        current.TryGetValue(kvp.Key, out nowAmt);
                        double burned = kvp.Value - nowAmt;
                        if (burned > 0.01)
                            telemetry.ResourcesBurned[kvp.Key] = burned;
                    }
                }
            }

            MC3Api.NotifyContractCompletedTelemetry(telemetry);
        }

        internal static void Clear()
        {
            LaunchSnapshots.Clear();
            LaunchOrder.Clear();
        }

        private static Dictionary<string, double> CaptureVesselResources(Vessel v)
        {
            Dictionary<string, double> totals = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (v == null || v.Parts == null)
                return totals;

            for (int i = 0; i < v.Parts.Count; i++)
            {
                Part p = v.Parts[i];
                if (p == null || p.Resources == null)
                    continue;

                for (int r = 0; r < p.Resources.Count; r++)
                {
                    PartResource res = p.Resources[r];
                    if (res == null || string.IsNullOrEmpty(res.resourceName) || res.info == null || res.info.density <= 0f)
                        continue;

                    double prev;
                    totals.TryGetValue(res.resourceName, out prev);
                    totals[res.resourceName] = prev + res.amount;
                }
            }
            return totals;
        }

        private static Dictionary<string, double> CaptureVesselMaxResources(Vessel v)
        {
            Dictionary<string, double> totals = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (v == null || v.Parts == null)
                return totals;

            for (int i = 0; i < v.Parts.Count; i++)
            {
                Part p = v.Parts[i];
                if (p == null || p.Resources == null)
                    continue;

                for (int r = 0; r < p.Resources.Count; r++)
                {
                    PartResource res = p.Resources[r];
                    if (res == null || string.IsNullOrEmpty(res.resourceName) || res.info == null || res.info.density <= 0f)
                        continue;

                    double prev;
                    totals.TryGetValue(res.resourceName, out prev);
                    totals[res.resourceName] = prev + res.maxAmount;
                }
            }
            return totals;
        }
    }
}
