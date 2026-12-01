using System;
using System.Collections.Generic;
using System.Linq;
using Contracts;
using Contracts.Agents;
using KSP.UI.Screens;
using UnityEngine;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC.MCEContracts
{
    internal enum BidArchetype
    {
        CommercialFunds = 0,
        ScienceGrant = 1,
        PrestigeShowcase = 2,
        BalancedSyndicate = 3
    }

    internal sealed class CustomContractBid
    {
        public Contract Contract;
        public BidArchetype Archetype;
        public string CategoryLabel;
        public string Pitch;
        public Agent SponsorAgent;
        public double TotalAdvance;
        public double TotalCompletion;
        public double TotalFailure;
        public float TotalScience;
        public float TotalReputation;
        public double DeadlineDays;
    }

    /// <summary>
    /// Generates randomized multi-sponsor Finance Committee proposals for any registered custom contract,
    /// and delivers the player's chosen contract directly into KSP's <see cref="ContractSystem"/>.
    /// </summary>
    internal static class CustomContractBidService
    {
        private const double SecondsPerKerbinDay = 21600.0;

        private sealed class BidProfile
        {
            public BidArchetype Archetype;
            public string CategoryLabel;
            public string[] Pitches;
            public float MinFundsMult;
            public float MaxFundsMult;
            public float MinAdvMult;
            public float MaxAdvMult;
            public float MinFailMult;
            public float MaxFailMult;
            public float MinScienceBonus;
            public float MaxScienceBonus;
            public float MinRepMult;
            public float MaxRepMult;
            public float MinDeadlineMult;
            public float MaxDeadlineMult;
            public Contract.ContractPrestige[] AllowedPrestiges;
        }

        private static readonly BidProfile[] Profiles =
        {
            new BidProfile
            {
                Archetype = BidArchetype.CommercialFunds,
                CategoryLabel = "COMMERCIAL CAPITAL",
                Pitches = new[]
                {
                    "Top cash payout (+32% to +55% Funds), lower Reputation, and zero Science.",
                    "Corporate underwriter offering maximum funding reserves for fast delivery.",
                    "Flush commercial contract paying heavy Funds instead of Science or prestige."
                },
                MinFundsMult = 1.32f,
                MaxFundsMult = 1.55f,
                MinAdvMult = 1.28f,
                MaxAdvMult = 1.50f,
                MinFailMult = 1.20f,
                MaxFailMult = 1.40f,
                MinScienceBonus = 0f,
                MaxScienceBonus = 0f,
                MinRepMult = 0.45f,
                MaxRepMult = 0.65f,
                MinDeadlineMult = 0.65f,
                MaxDeadlineMult = 0.90f,
                AllowedPrestiges = new[] { Contract.ContractPrestige.Trivial, Contract.ContractPrestige.Significant }
            },
            new BidProfile
            {
                Archetype = BidArchetype.ScienceGrant,
                CategoryLabel = "R&D SCIENCE GRANT",
                Pitches = new[]
                {
                    "Heavily reduced Funds (-50% to -65%) in exchange for a large R&D Science grant.",
                    "Research consortium diverting launch funding into bonus telemetry Science.",
                    "University grant offering major Science returns at a fraction of commercial pay."
                },
                MinFundsMult = 0.35f,
                MaxFundsMult = 0.50f,
                MinAdvMult = 0.35f,
                MaxAdvMult = 0.50f,
                MinFailMult = 0.40f,
                MaxFailMult = 0.60f,
                MinScienceBonus = 10f,
                MaxScienceBonus = 16f,
                MinRepMult = 0.65f,
                MaxRepMult = 0.85f,
                MinDeadlineMult = 1.15f,
                MaxDeadlineMult = 1.45f,
                AllowedPrestiges = new[] { Contract.ContractPrestige.Significant, Contract.ContractPrestige.Exceptional }
            },
            new BidProfile
            {
                Archetype = BidArchetype.PrestigeShowcase,
                CategoryLabel = "PRESTIGE SHOWCASE",
                Pitches = new[]
                {
                    "Major Reputation surge (+80% to +130%) paired with sharply reduced cash pay.",
                    "Public relations agency trading launch fees for high-profile Reputation.",
                    "Headline-making sponsorship prioritizing Reputation and tight deadlines."
                },
                MinFundsMult = 0.48f,
                MaxFundsMult = 0.62f,
                MinAdvMult = 0.45f,
                MaxAdvMult = 0.62f,
                MinFailMult = 0.65f,
                MaxFailMult = 0.85f,
                MinScienceBonus = 0f,
                MaxScienceBonus = 0f,
                MinRepMult = 1.80f,
                MaxRepMult = 2.30f,
                MinDeadlineMult = 0.60f,
                MaxDeadlineMult = 0.85f,
                AllowedPrestiges = new[] { Contract.ContractPrestige.Significant, Contract.ContractPrestige.Exceptional }
            },
            new BidProfile
            {
                Archetype = BidArchetype.BalancedSyndicate,
                CategoryLabel = "BALANCED CONSORTIUM",
                Pitches = new[]
                {
                    "Middle-ground agency offer with balanced Funds, Rep, and a small Science perk.",
                    "Competitive consortium balancing launch capital with modest Reputation and telemetry.",
                    "Standard balanced tender sitting between Commercial and Grant offers."
                },
                MinFundsMult = 0.90f,
                MaxFundsMult = 1.05f,
                MinAdvMult = 0.90f,
                MaxAdvMult = 1.05f,
                MinFailMult = 0.88f,
                MaxFailMult = 1.05f,
                MinScienceBonus = 2f,
                MaxScienceBonus = 4f,
                MinRepMult = 0.88f,
                MaxRepMult = 1.08f,
                MinDeadlineMult = 0.90f,
                MaxDeadlineMult = 1.15f,
                AllowedPrestiges = new[] { Contract.ContractPrestige.Significant }
            }
        };

        internal static List<CustomContractBid> GenerateBids(CustomContractDefinition definition, CelestialBody targetBody, out string error)
        {
            error = null;
            List<CustomContractBid> bids = new List<CustomContractBid>();

            if (definition == null || definition.ContractType == null)
            {
                error = "Invalid custom contract definition.";
                return bids;
            }

            if (ContractSystem.Instance == null)
            {
                error = "Contracts are only available in Career mode.";
                return bids;
            }

            if (definition.FindExistingContract() != null)
            {
                error = "A contract of this type is already active or offered in Mission Control.";
                return bids;
            }

            if (!definition.MeetsTechRequirement())
            {
                error = definition.TechWarning ?? "Required technology node is not unlocked yet.";
                return bids;
            }

            List<Agent> availableAgents = GatherCandidateAgents();
            HashSet<string> usedAgentNames = new HashSet<string>(StringComparer.Ordinal);
            System.Random rng = new System.Random(unchecked(Environment.TickCount ^ definition.ContractType.Name.GetHashCode() ^ Guid.NewGuid().GetHashCode()));

            float bodyWeight = (GameVariables.Instance != null && targetBody != null)
                ? Mathf.Max(0.8f, GameVariables.Instance.GetContractDestinationWeight(targetBody))
                : 1f;

            // Roll a randomized number of agency bidders (2 to 5) using shuffled/varied profiles.
            // Generate all candidates from a shared baseline seed & prestige so every archetype
            // scales from the exact same baseline Funds/Rep before applying its tradeoff multipliers.
            int bidCount = rng.Next(2, 6);
            List<BidProfile> selectedProfiles = SelectBidProfiles(bidCount, rng);
            int sharedBaselineSeed = rng.Next(100000, int.MaxValue);

            CustomContractRegistry.ActiveGeneratingType = definition.ContractType;
            try
            {
                for (int i = 0; i < selectedProfiles.Count; i++)
                {
                    BidProfile profile = selectedProfiles[i];
                    Contract generated = ContractSystem.Instance.GenerateContract(
                        sharedBaselineSeed,
                        Contract.ContractPrestige.Significant,
                        definition.ContractType);
                    if (generated == null)
                        continue;

                    Agent chosenAgent = PickDistinctAgent(availableAgents, usedAgentNames, rng, profile.Archetype, generated.Agent);
                    Contract.ContractPrestige chosenPrestige = profile.AllowedPrestiges[rng.Next(profile.AllowedPrestiges.Length)];
                    if (generated is CustomContractBase customBase)
                    {
                        if (chosenAgent != null)
                            customBase.SetSponsorAgent(chosenAgent);
                        customBase.SetBidPrestige(chosenPrestige);
                    }
                    if (chosenAgent != null)
                        usedAgentNames.Add(chosenAgent.Name);

                    ApplyBidProfile(generated, profile, rng, bodyWeight);
                    bids.Add(BuildBidSummary(generated, profile, rng));
                }
            }
            catch (Exception ex)
            {
                Log.Error("CustomContractBidService.GenerateBids failed: " + ex);
                error = "Could not generate Finance Committee bids: " + ex.Message;
            }
            finally
            {
                CustomContractRegistry.ActiveGeneratingType = null;
            }

            if (bids.Count == 0 && string.IsNullOrEmpty(error))
                error = "Contract preconditions were not met. Check target body, vessel selection, and tech requirements.";

            return bids;
        }

        internal static bool SendToMissionControl(CustomContractDefinition definition, CustomContractBid bid, bool acceptImmediately, out string statusMessage)
        {
            if (bid == null || bid.Contract == null || ContractSystem.Instance == null)
            {
                statusMessage = "Contract system is unavailable.";
                return false;
            }

            if (definition != null && definition.FindExistingContract() != null)
            {
                statusMessage = "A contract of this type is already in Mission Control.";
                return false;
            }

            if (acceptImmediately && !CanAcceptMoreContracts(out statusMessage))
                return false;

            definition?.SetPending?.Invoke(false);

            CustomContractBase mceCustom = bid.Contract as CustomContractBase;
            if (mceCustom != null && acceptImmediately)
                mceCustom.SuppressOfferedNotification = true;

            try
            {
                bid.Contract.Offer();
                ContractSystem.Instance.Contracts.Add(bid.Contract);

                if (acceptImmediately)
                {
                    bid.Contract.Accept();
                    statusMessage = string.Format("Accepted \"{0}\" ({1}) — now in Active Contracts!", bid.Contract.Title, bid.CategoryLabel);
                    Log.Info(string.Format("CustomContractBidService: Accepted custom contract '{0}' (GUID {1}, Agent {2}) directly to Active.", bid.Contract.Title, bid.Contract.ContractGuid, bid.SponsorAgent?.Name ?? "none"));
                }
                else
                {
                    statusMessage = string.Format("Sent \"{0}\" ({1}) to Mission Control (Available Offers).", bid.Contract.Title, bid.CategoryLabel);
                    Log.Info(string.Format("CustomContractBidService: Sent custom contract '{0}' (GUID {1}, Agent {2}) to Mission Control Available Offers.", bid.Contract.Title, bid.Contract.ContractGuid, bid.SponsorAgent?.Name ?? "none"));
                }

                GameEvents.Contract.onContractsListChanged.Fire();
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Failed to deliver custom contract bid to ContractSystem: " + ex);
                statusMessage = "Failed to add contract to Mission Control: " + ex.Message;
                return false;
            }
            finally
            {
                if (mceCustom != null)
                    mceCustom.SuppressOfferedNotification = false;
            }
        }

        internal static bool CanAcceptMoreContracts(out string reason)
        {
            reason = null;
            if (ContractSystem.Instance == null || GameVariables.Instance == null || ScenarioUpgradeableFacilities.Instance == null)
                return true;

            float mcLevel = ScenarioUpgradeableFacilities.GetFacilityLevel(SpaceCenterFacility.MissionControl);
            int limit = GameVariables.Instance.GetActiveContractsLimit(mcLevel);
            int activeCount = ContractSystem.Instance.GetActiveContractCount();

            if (activeCount >= limit)
            {
                reason = string.Format(
                    "Mission Control is at its active contract limit ({0}/{1}). Use 'Send to Mission Control' or finish/cancel an active contract.",
                    activeCount,
                    limit);
                return false;
            }

            return true;
        }

        private static void ApplyBidProfile(Contract c, BidProfile profile, System.Random rng, float bodyWeight)
        {
            float advMult = NextRange(rng, profile.MinAdvMult, profile.MaxAdvMult);
            float compMult = NextRange(rng, profile.MinFundsMult, profile.MaxFundsMult);
            float failMult = NextRange(rng, profile.MinFailMult, profile.MaxFailMult);
            float repMult = NextRange(rng, profile.MinRepMult, profile.MaxRepMult);
            float deadlineMult = NextRange(rng, profile.MinDeadlineMult, profile.MaxDeadlineMult);

            c.FundsAdvance = Math.Round(Math.Max(0.0, c.FundsAdvance * advMult));
            c.FundsCompletion = Math.Round(Math.Max(1000.0, c.FundsCompletion * compMult));
            c.FundsFailure = Math.Round(Math.Max(c.FundsAdvance, c.FundsFailure * failMult));

            c.ReputationCompletion = Mathf.Max(1f, Mathf.Round(c.ReputationCompletion * repMult));
            c.ReputationFailure = Mathf.Max(1f, Mathf.Round(c.ReputationFailure * Mathf.Lerp(1f, repMult, 0.4f)));

            bool allowScience = profile.MaxScienceBonus > 0.05f;
            foreach (ContractParameter p in c.AllParameters)
            {
                if (p == null)
                    continue;

                if (p.FundsCompletion > 0.0)
                    p.FundsCompletion = Math.Round(p.FundsCompletion * compMult);
                if (p.FundsFailure > 0.0)
                    p.FundsFailure = Math.Round(p.FundsFailure * failMult);
                if (p.ReputationCompletion > 0f)
                    p.ReputationCompletion = Mathf.Max(1f, Mathf.Round(p.ReputationCompletion * repMult));
                if (p.ReputationFailure > 0f)
                    p.ReputationFailure = Mathf.Max(1f, Mathf.Round(p.ReputationFailure * Mathf.Lerp(1f, repMult, 0.4f)));
                if (!allowScience)
                    p.ScienceCompletion = 0f;
            }

            if (allowScience)
            {
                float sciFactor = HighLogic.CurrentGame?.Parameters?.Career?.ScienceGainMultiplier ?? 1f;
                float baseSciBonus = NextRange(rng, profile.MinScienceBonus, profile.MaxScienceBonus);
                float scaledSciBonus = Mathf.Max(1f, Mathf.Round(baseSciBonus * Mathf.Clamp(bodyWeight, 0.8f, 2.2f) * sciFactor));
                c.ScienceCompletion = Mathf.Max(0f, Mathf.Round(c.ScienceCompletion + scaledSciBonus));
            }
            else
            {
                c.ScienceCompletion = 0f;
            }

            if (c.TimeDeadline > 0.0)
                c.TimeDeadline = Math.Max(SecondsPerKerbinDay * 5.0, Math.Round(c.TimeDeadline * deadlineMult));
        }

        private static CustomContractBid BuildBidSummary(Contract c, BidProfile profile, System.Random rng)
        {
            double paramCompFunds = 0.0;
            float paramSci = 0f;
            float paramRep = 0f;

            foreach (ContractParameter p in c.AllParameters)
            {
                if (p == null)
                    continue;

                paramCompFunds += p.FundsCompletion;
                paramSci += p.ScienceCompletion;
                paramRep += p.ReputationCompletion;
            }

            string pitch = profile.Pitches != null && profile.Pitches.Length > 0
                ? profile.Pitches[rng.Next(profile.Pitches.Length)]
                : string.Empty;

            return new CustomContractBid
            {
                Contract = c,
                Archetype = profile.Archetype,
                CategoryLabel = profile.CategoryLabel,
                Pitch = pitch,
                SponsorAgent = c.Agent,
                TotalAdvance = Math.Round(c.FundsAdvance),
                TotalCompletion = Math.Round(c.FundsCompletion + paramCompFunds),
                TotalFailure = Math.Round(c.FundsFailure),
                TotalScience = Mathf.Round(c.ScienceCompletion + paramSci),
                TotalReputation = Mathf.Round(c.ReputationCompletion + paramRep),
                DeadlineDays = c.TimeDeadline > 0.0 ? Math.Round(c.TimeDeadline / SecondsPerKerbinDay) : 0.0
            };
        }

        private static List<BidProfile> SelectBidProfiles(int count, System.Random rng)
        {
            List<BidProfile> shuffled = Profiles.OrderBy(_ => rng.Next()).ToList();
            List<BidProfile> selected = new List<BidProfile>();

            for (int i = 0; i < count; i++)
            {
                if (i < shuffled.Count)
                    selected.Add(shuffled[i]);
                else
                    selected.Add(Profiles[rng.Next(Profiles.Length)]);
            }

            return selected;
        }

        private static List<Agent> GatherCandidateAgents()
        {
            List<Agent> withLogos = new List<Agent>();
            List<Agent> allValid = new List<Agent>();
            if (AgentList.Instance == null || AgentList.Instance.Agencies == null)
                return allValid;

            foreach (Agent a in AgentList.Instance.Agencies)
            {
                if (a == null || string.IsNullOrEmpty(a.Name))
                    continue;

                allValid.Add(a);
                if (a.LogoScaled != null || a.Logo != null)
                    withLogos.Add(a);
            }

            return withLogos.Count > 0 ? withLogos : allValid;
        }

        private static Agent PickDistinctAgent(List<Agent> allAgents, HashSet<string> usedNames, System.Random rng, BidArchetype archetype, Agent fallback)
        {
            if (allAgents == null || allAgents.Count == 0)
                return fallback ?? Tools.GetMalkuthAgent();

            List<Agent> unused = allAgents.Where(a => !usedNames.Contains(a.Name)).ToList();
            List<Agent> pool = unused.Count > 0 ? unused : allAgents;
            return pool[rng.Next(pool.Count)];
        }

        private static float NextRange(System.Random rng, float min, float max)
        {
            return min + ((float)rng.NextDouble() * (max - min));
        }
    }
}
