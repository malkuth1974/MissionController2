using System;
using Contracts;
using UnityEngine;

namespace MissionControllerEC.MCEParameters
{
    /// <summary>
    /// Completes only when a vessel is RECOVERED carrying stored science data collected on the
    /// surface (landed/splashed) of the target body. Transmitting does not count: transmitting
    /// removes the data from the vessel, so nothing is left to recover.
    /// </summary>
    public class RecoverSurfaceSample : ContractParameter
    {
        private CelestialBody targetBody;
        private bool registered;

        public RecoverSurfaceSample()
        {
        }

        public RecoverSurfaceSample(CelestialBody target)
        {
            targetBody = target;
        }

        protected override string GetHashString()
        {
            return "RecoverSurfaceSample_" + (targetBody != null ? targetBody.bodyName : "None") + "_" + (Root != null ? Root.MissionSeed.ToString() : "0");
        }

        protected override string GetTitle()
        {
            return "Recover a " + (targetBody != null ? targetBody.bodyName : "target body") +
                   " surface sample (stored experiment data; transmitting does not count)";
        }

        protected override void OnRegister()
        {
            this.disableOnStateChange = false;
            if (Root != null && Root.ContractState == Contract.State.Active && !registered)
            {
                GameEvents.onVesselRecovered.Add(OnVesselRecovered);
                registered = true;
            }
        }

        protected override void OnUnregister()
        {
            if (registered)
            {
                GameEvents.onVesselRecovered.Remove(OnVesselRecovered);
                registered = false;
            }
        }

        protected override void OnLoad(ConfigNode node)
        {
            Tools.ContractLoadCheck(node, ref targetBody, Planetarium.fetch.Home, targetBody, "targetBody");
        }

        protected override void OnSave(ConfigNode node)
        {
            node.AddValue("targetBody", targetBody != null ? targetBody.flightGlobalsIndex : 0);
        }

        private void OnVesselRecovered(ProtoVessel pv, bool quick)
        {
            if (pv == null || targetBody == null || this.State == ParameterState.Complete)
                return;
            if (Root == null || Root.ContractState != Contract.State.Active)
                return;

            int found = CountSurfaceSamples(pv);
            Debug.Log("[MCE] RecoverSurfaceSample: recovered '" + pv.vesselName + "' with " + found +
                      " " + targetBody.bodyName + " surface sample(s).");
            if (found > 0)
                base.SetComplete();
        }

        private int CountSurfaceSamples(ProtoVessel pv)
        {
            int count = 0;
            string landed = targetBody.bodyName + "SrfLanded";
            string splashed = targetBody.bodyName + "SrfSplashed";

            if (pv.protoPartSnapshots == null)
                return 0;

            foreach (ProtoPartSnapshot part in pv.protoPartSnapshots)
            {
                if (part == null || part.modules == null)
                    continue;
                foreach (ProtoPartModuleSnapshot module in part.modules)
                {
                    if (module == null || module.moduleValues == null)
                        continue;
                    foreach (ConfigNode data in module.moduleValues.GetNodes("ScienceData"))
                    {
                        string subject = data.GetValue("subjectID");
                        if (string.IsNullOrEmpty(subject))
                            continue;
                        int at = subject.IndexOf('@');
                        string situation = at >= 0 ? subject.Substring(at + 1) : subject;
                        if (situation.StartsWith(landed, StringComparison.Ordinal) ||
                            situation.StartsWith(splashed, StringComparison.Ordinal))
                            count++;
                    }
                }
            }
            return count;
        }
    }
}
