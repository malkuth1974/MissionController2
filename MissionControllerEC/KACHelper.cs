using System;
using System.Collections.Generic;
using System.Linq;
using Contracts;
using MCE_KacWrapper;
using UnityEngine;
using static MissionControllerEC.RegisterToolbar;

namespace MissionControllerEC
{
    // MC3-REVIEW: (Lesson Learned / Dev Find) Here I go again — been playing and testing for weeks and never
    // realized Stock KSP 1.12 had its own built-in Alarm Clock (AlarmClockScenario)! Could have saved my precious
    // time if I was smart enough to look down at the toolbar and wonder why there's an alarm clock sitting right there!
    // Thankfully AI Tiny Tim helped me figure it all out... well, he did most of the figuring, I kinda helped.
    // Preserves KAC priority whenever KACWrapper.APIReady is true, falls back to Stock AlarmClockScenario otherwise,
    // embeds [MCE:<ContractGuid>:<Key>] tags in alarm descriptions to prevent duplicates across scene loads,
    // and cleans up alarms automatically when timers or contracts complete, fail, or cancel.
    public static class KACHelper
    {
        private const string MceTagPrefix = "[MCE:";
        private const double MaxFiniteDeadlineSpanSeconds = 20.0 * 426.0 * 6.0 * 3600.0; // ~20 Kerbin years (skips 700-yr pseudo-infinite deadlines)
        private const double DeadlineWarningLeadSeconds = 6.0 * 3600.0; // 1 Kerbin day warning prior to contract deadline

        internal const int MaxStockAlarmTitleLength = 26;
        internal const string TitleDefault = "MCE: Mission Timer";
        internal const string TitleDeadline = "MCE: Deadline";
        internal const string TitleDockedStay = "MCE: Docked Stay";
        internal const string TitleOrbitStay = "MCE: Orbit Stay";
        internal const string TitleSurfaceStay = "MCE: Surface Stay";
        internal const string TitleOrbitalScan = "MCE: Orbital Scan";
        internal const string TitleGroundScan = "MCE: Ground Scan";

        // Bug fix — Lesson learned: Stock Alarm Clock titles longer than ~26 characters overflow into the
        // right-hand countdown timer in KSP's Alarm Clock UI; enforce a strict cap while keeping details in description.
        internal static string TruncateAlarmTitle(string title, int maxLength = MaxStockAlarmTitleLength)
        {
            string clean = string.IsNullOrWhiteSpace(title) ? TitleDefault : title.Trim();
            if (maxLength <= 0)
                return string.Empty;
            if (clean.Length <= maxLength)
                return clean;
            if (maxLength <= 3)
                return clean.Substring(0, maxLength);

            string head = clean.Substring(0, maxLength - 3).TrimEnd();
            return head + "...";
        }

        private struct PendingStockAlarm
        {
            public string TagKey;
            public string Title;
            public string Description;
            public double TargetUT;
            public uint VesselPersistentId;
            public string VesselName;
            public bool ForceRefresh;
        }

        private static readonly Dictionary<string, uint> TrackedStockAlarmIds = new Dictionary<string, uint>();
        private static readonly HashSet<string> SessionSyncedTags = new HashSet<string>();
        private static readonly List<PendingStockAlarm> PendingQueue = new List<PendingStockAlarm>();
        private static bool sceneReadyForAlarms;
        private static bool pendingOrphanSweep;

        public static void CreateAlarmMC2(string title, double duration)
        {
            if (KACWrapper.APIReady)
            {
                // Create a raw KAC alarm at target UT and get the ID back
                String aID = KACWrapper.KAC.CreateAlarm(KACWrapper.KACAPI.AlarmTypeEnum.Raw, title, duration);

                if (!string.IsNullOrEmpty(aID))
                {
                    KACWrapper.KACAPI.KACAlarm a = KACWrapper.KAC.Alarms.FirstOrDefault(z => z.ID == aID);
                    if (a != null)
                    {
                        a.Notes = "Mission Controller Alarm For Missions";
                        a.AlarmAction = KACWrapper.KACAPI.AlarmActionEnum.DoNothingDeleteWhenPassed;
                    }
                }
                return;
            }

            string cleanTitle = TruncateAlarmTitle(title, MaxStockAlarmTitleLength);
            string tagKey = "Raw:" + cleanTitle;
            string desc = string.Format("Mission Controller Alarm For Missions\n{0}{1}]", MceTagPrefix, tagKey);
            EnqueueOrApplyStockAlarm(tagKey, cleanTitle, desc, duration, 0u, string.Empty, forceRefresh: true);
        }

        internal static void OnSceneStart()
        {
            sceneReadyForAlarms = true;
            FlushPendingStockAlarms();
        }

        internal static void OnSceneSwitch()
        {
            sceneReadyForAlarms = false;
        }

        internal static void RequestOrphanSweep()
        {
            pendingOrphanSweep = true;
        }

        internal static void EnsureStockParameterAlarm(ContractParameter param, string title, double targetUT, Vessel vessel = null, bool forceRefresh = false, string detailLabel = null)
        {
            if (KACWrapper.APIReady || param == null || param.Root == null)
                return;

            string tagKey = BuildParameterTagKey(param);
            if (!forceRefresh && SessionSyncedTags.Contains(tagKey))
                return;

            double now = Planetarium.GetUniversalTime();
            if (targetUT <= now + 1.0)
                return;

            string cleanTitle = TruncateAlarmTitle(title, MaxStockAlarmTitleLength);
            string contractTitle = !string.IsNullOrEmpty(param.Root.Title) ? param.Root.Title : "MCE Mission";
            string contextNote = !string.IsNullOrWhiteSpace(detailLabel)
                ? string.Format(" ({0})", detailLabel.Trim())
                : string.Empty;
            string desc = string.Format("Mission Controller timer for \"{0}\"{1}\n{2}{3}]", contractTitle, contextNote, MceTagPrefix, tagKey);
            uint vId = vessel != null ? vessel.persistentId : 0u;
            string vName = vessel != null ? vessel.GetDisplayName() : string.Empty;

            EnqueueOrApplyStockAlarm(tagKey, cleanTitle, desc, targetUT, vId, vName, forceRefresh);
        }

        internal static void RemoveStockParameterAlarm(ContractParameter param)
        {
            if (param == null || param.Root == null)
                return;

            string tagKey = BuildParameterTagKey(param);
            SessionSyncedTags.Remove(tagKey);
            PendingQueue.RemoveAll(p => p.TagKey == tagKey);
            DeleteStockAlarmByExactTag(tagKey);
        }

        internal static void CreateStockContractDeadlineAlarm(Contract contract)
        {
            if (KACWrapper.APIReady || contract == null || !IsMceContract(contract))
                return;

            if (contract.ContractState != Contract.State.Active)
                return;

            double now = Planetarium.GetUniversalTime();
            double start = contract.DateAccepted > 0.0 ? contract.DateAccepted : now;
            double span = contract.DateDeadline - start;
            if (contract.DateDeadline <= now + 60.0 || span <= 0.0 || span > MaxFiniteDeadlineSpanSeconds)
                return;

            double lead = span > DeadlineWarningLeadSeconds * 3.0 ? DeadlineWarningLeadSeconds : 0.0;
            double alarmUT = Math.Max(now + 30.0, contract.DateDeadline - lead);
            string tagKey = string.Format("{0}:Deadline", contract.ContractGuid);
            string contractTitle = !string.IsNullOrEmpty(contract.Title) ? contract.Title : "MCE Contract";
            string title = TruncateAlarmTitle(TitleDeadline, MaxStockAlarmTitleLength);
            string desc = lead > 0.0
                ? string.Format("Mission Controller contract deadline warning (1 day remaining): \"{0}\"\n{1}{2}]", contractTitle, MceTagPrefix, tagKey)
                : string.Format("Mission Controller contract deadline: \"{0}\"\n{1}{2}]", contractTitle, MceTagPrefix, tagKey);

            EnqueueOrApplyStockAlarm(tagKey, title, desc, alarmUT, 0u, string.Empty, forceRefresh: true);
        }

        internal static void RemoveStockContractAlarms(Contract contract)
        {
            if (contract == null)
                return;

            string guidPrefix = contract.ContractGuid.ToString() + ":";
            PendingQueue.RemoveAll(p => p.TagKey != null && p.TagKey.StartsWith(guidPrefix, StringComparison.Ordinal));
            SessionSyncedTags.RemoveWhere(k => k != null && k.StartsWith(guidPrefix, StringComparison.Ordinal));

            List<string> trackedToRemove = null;
            foreach (KeyValuePair<string, uint> kvp in TrackedStockAlarmIds)
            {
                if (kvp.Key.StartsWith(guidPrefix, StringComparison.Ordinal))
                {
                    if (AlarmClockScenario.Instance != null && AlarmClockScenario.AlarmExists(kvp.Value))
                        AlarmClockScenario.DeleteAlarm(kvp.Value);

                    if (trackedToRemove == null)
                        trackedToRemove = new List<string>();
                    trackedToRemove.Add(kvp.Key);
                }
            }
            if (trackedToRemove != null)
            {
                for (int i = 0; i < trackedToRemove.Count; i++)
                    TrackedStockAlarmIds.Remove(trackedToRemove[i]);
            }

            DeleteStockAlarmsBySubstring(MceTagPrefix + guidPrefix);
        }

        internal static void FlushPendingStockAlarms()
        {
            if (!sceneReadyForAlarms)
                return;

            if (KACWrapper.APIReady)
            {
                PendingQueue.Clear();
                pendingOrphanSweep = false;
                return;
            }

            if (AlarmClockScenario.Instance == null || AlarmClockScenario.Instance.alarms == null)
                return;

            if (PendingQueue.Count > 0)
            {
                for (int i = 0; i < PendingQueue.Count; i++)
                {
                    PendingStockAlarm item = PendingQueue[i];
                    ApplyStockAlarmNow(item.TagKey, item.Title, item.Description, item.TargetUT, item.VesselPersistentId, item.VesselName, item.ForceRefresh);
                }
                PendingQueue.Clear();
            }

            if (pendingOrphanSweep && ContractSystem.Instance != null && ContractSystem.Instance.Contracts != null)
            {
                pendingOrphanSweep = false;
                PruneOrphanedStockAlarms();
            }
        }

        private static void EnqueueOrApplyStockAlarm(string tagKey, string title, string description, double targetUT, uint vesselPersistentId, string vesselName, bool forceRefresh)
        {
            if (sceneReadyForAlarms && !KACWrapper.APIReady && AlarmClockScenario.Instance != null && AlarmClockScenario.Instance.alarms != null)
            {
                ApplyStockAlarmNow(tagKey, title, description, targetUT, vesselPersistentId, vesselName, forceRefresh);
                return;
            }

            for (int i = 0; i < PendingQueue.Count; i++)
            {
                if (PendingQueue[i].TagKey == tagKey)
                {
                    PendingQueue[i] = new PendingStockAlarm
                    {
                        TagKey = tagKey,
                        Title = title,
                        Description = description,
                        TargetUT = targetUT,
                        VesselPersistentId = vesselPersistentId,
                        VesselName = vesselName,
                        ForceRefresh = PendingQueue[i].ForceRefresh || forceRefresh
                    };
                    return;
                }
            }

            if (PendingQueue.Count < 64)
            {
                PendingQueue.Add(new PendingStockAlarm
                {
                    TagKey = tagKey,
                    Title = title,
                    Description = description,
                    TargetUT = targetUT,
                    VesselPersistentId = vesselPersistentId,
                    VesselName = vesselName,
                    ForceRefresh = forceRefresh
                });
            }
        }

        private static void ApplyStockAlarmNow(string tagKey, string title, string description, double targetUT, uint vesselPersistentId, string vesselName, bool forceRefresh)
        {
            if (KACWrapper.APIReady || AlarmClockScenario.Instance == null || AlarmClockScenario.Instance.alarms == null)
                return;

            double now = Planetarium.GetUniversalTime();
            if (targetUT <= now + 1.0)
                return;

            string exactToken = MceTagPrefix + tagKey + "]";
            AlarmTypeBase existing = FindExistingStockAlarm(tagKey, exactToken);
            if (existing != null)
            {
                TrackedStockAlarmIds[tagKey] = existing.Id;
                SessionSyncedTags.Add(tagKey);

                if (!forceRefresh || Math.Abs(existing.ut - targetUT) <= 2.0)
                    return;

                if (AlarmClockScenario.AlarmExists(existing.Id))
                    AlarmClockScenario.DeleteAlarm(existing.Id);
            }
            else if (!forceRefresh && SessionSyncedTags.Contains(tagKey))
            {
                return;
            }

            string safeTitle = TruncateAlarmTitle(title, MaxStockAlarmTitleLength);
            AlarmTypeRaw raw = new AlarmTypeRaw
            {
                title = safeTitle,
                description = description,
                ut = targetUT,
                timeEntry = Math.Max(1.0, targetUT - now)
            };
            raw.actions.warp = AlarmActions.WarpEnum.KillWarp;
            raw.actions.message = AlarmActions.MessageEnum.Yes;
            raw.actions.deleteWhenDone = true;
            raw.actions.playSound = true;

            if (vesselPersistentId != 0u)
            {
                raw.vesselId = vesselPersistentId;
                raw.vesselName = vesselName ?? string.Empty;
            }

            if (AlarmClockScenario.AddAlarm(raw))
            {
                TrackedStockAlarmIds[tagKey] = raw.Id;
                SessionSyncedTags.Add(tagKey);
                Log.Info(string.Format("[MCE StockAlarm] Added '{0}' (id={1}, ut={2:F1})", safeTitle, raw.Id, targetUT));
            }
        }

        private static AlarmTypeBase FindExistingStockAlarm(string tagKey, string exactToken)
        {
            uint trackedId;
            AlarmTypeBase found;
            if (TrackedStockAlarmIds.TryGetValue(tagKey, out trackedId) &&
                AlarmClockScenario.TryGetAlarm(trackedId, out found) &&
                found != null &&
                !string.IsNullOrEmpty(found.description) &&
                found.description.IndexOf(exactToken, StringComparison.Ordinal) >= 0)
            {
                return found;
            }

            int count = AlarmClockScenario.Instance.alarms.Count;
            for (int i = 0; i < count; i++)
            {
                AlarmTypeBase candidate = AlarmClockScenario.Instance.alarms.At(i);
                if (candidate != null &&
                    !string.IsNullOrEmpty(candidate.description) &&
                    candidate.description.IndexOf(exactToken, StringComparison.Ordinal) >= 0)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static void DeleteStockAlarmByExactTag(string tagKey)
        {
            uint trackedId;
            if (TrackedStockAlarmIds.TryGetValue(tagKey, out trackedId))
            {
                if (AlarmClockScenario.Instance != null && AlarmClockScenario.AlarmExists(trackedId))
                    AlarmClockScenario.DeleteAlarm(trackedId);
                TrackedStockAlarmIds.Remove(tagKey);
            }

            DeleteStockAlarmsBySubstring(MceTagPrefix + tagKey + "]");
        }

        private static void DeleteStockAlarmsBySubstring(string token)
        {
            if (AlarmClockScenario.Instance == null || AlarmClockScenario.Instance.alarms == null || string.IsNullOrEmpty(token))
                return;

            List<uint> idsToDelete = null;
            int count = AlarmClockScenario.Instance.alarms.Count;
            for (int i = 0; i < count; i++)
            {
                AlarmTypeBase alarm = AlarmClockScenario.Instance.alarms.At(i);
                if (alarm != null &&
                    !string.IsNullOrEmpty(alarm.description) &&
                    alarm.description.IndexOf(token, StringComparison.Ordinal) >= 0)
                {
                    if (idsToDelete == null)
                        idsToDelete = new List<uint>();
                    idsToDelete.Add(alarm.Id);
                }
            }

            if (idsToDelete != null)
            {
                for (int i = 0; i < idsToDelete.Count; i++)
                {
                    if (AlarmClockScenario.AlarmExists(idsToDelete[i]))
                        AlarmClockScenario.DeleteAlarm(idsToDelete[i]);
                }
            }
        }

        private static void PruneOrphanedStockAlarms()
        {
            if (AlarmClockScenario.Instance == null || AlarmClockScenario.Instance.alarms == null ||
                ContractSystem.Instance == null || ContractSystem.Instance.Contracts == null)
            {
                return;
            }

            HashSet<Guid> activeContractGuids = new HashSet<Guid>();
            for (int i = 0; i < ContractSystem.Instance.Contracts.Count; i++)
            {
                Contract c = ContractSystem.Instance.Contracts[i];
                if (c != null && c.ContractState == Contract.State.Active)
                    activeContractGuids.Add(c.ContractGuid);
            }

            List<uint> orphanIds = null;
            int count = AlarmClockScenario.Instance.alarms.Count;
            for (int i = 0; i < count; i++)
            {
                AlarmTypeBase alarm = AlarmClockScenario.Instance.alarms.At(i);
                if (alarm == null || string.IsNullOrEmpty(alarm.description))
                    continue;

                int startIdx = alarm.description.IndexOf(MceTagPrefix, StringComparison.Ordinal);
                if (startIdx < 0)
                    continue;

                int guidStart = startIdx + MceTagPrefix.Length;
                int colonIdx = alarm.description.IndexOf(':', guidStart);
                if (colonIdx <= guidStart)
                    continue;

                string guidPart = alarm.description.Substring(guidStart, colonIdx - guidStart);
                Guid parsedGuid;
                if (Guid.TryParse(guidPart, out parsedGuid) && !activeContractGuids.Contains(parsedGuid))
                {
                    if (orphanIds == null)
                        orphanIds = new List<uint>();
                    orphanIds.Add(alarm.Id);
                }
            }

            if (orphanIds != null)
            {
                for (int i = 0; i < orphanIds.Count; i++)
                {
                    if (AlarmClockScenario.AlarmExists(orphanIds[i]))
                        AlarmClockScenario.DeleteAlarm(orphanIds[i]);
                }
            }
        }

        private static string BuildParameterTagKey(ContractParameter param)
        {
            int index = 0;
            if (param.Root != null && param.Root.AllParameters != null)
            {
                int i = 0;
                foreach (ContractParameter p in param.Root.AllParameters)
                {
                    if (ReferenceEquals(p, param))
                    {
                        index = i;
                        break;
                    }
                    i++;
                }
            }
            return string.Format("{0}:Timer:{1}:{2}", param.Root.ContractGuid, index, param.GetType().Name);
        }

        private static bool IsMceContract(Contract contract)
        {
            return contract != null && contract.GetType().Assembly == typeof(MissionControllerEC).Assembly;
        }
    }
}
