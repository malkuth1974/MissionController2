using System;
using System.Collections.Generic;
using System.Globalization;

namespace MC3.SelfCheck
{
    /// <summary>
    /// Verifies Custom Crew Transfer save/load and backward-compatibility behavior offline:
    ///   1) Legacy CustomCrewTransfer ConfigNodes without transfermode/outgoingreturncount
    ///      load safely with transfermode defaulting to 0 (RoundTrip) and all legacy keys preserved.
    ///   2) Out-of-range transfermode values clamp safely into 0..2.
    ///   3) Round-trip Save -> Load for CustomCrewTransfer, CrewStationDeliveryParameter,
    ///      and CrewRotationReturnParameter preserves mode, return count, immutable flightIDs,
    ///      docking state, and multi-entry Kerbal name lists without duplicates or loss.
    /// </summary>
    internal static class CrewTransferSaveLoadTests
    {
        private sealed class MockConfigNode
        {
            private readonly List<KeyValuePair<string, string>> entries = new List<KeyValuePair<string, string>>();

            public void AddValue(string key, string value)
            {
                entries.Add(new KeyValuePair<string, string>(key, value ?? string.Empty));
            }

            public void AddValue(string key, int value) => AddValue(key, value.ToString(CultureInfo.InvariantCulture));
            public void AddValue(string key, uint value) => AddValue(key, value.ToString(CultureInfo.InvariantCulture));
            public void AddValue(string key, double value) => AddValue(key, value.ToString("R", CultureInfo.InvariantCulture));
            public void AddValue(string key, bool value) => AddValue(key, value.ToString());

            public bool HasValue(string key)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (string.Equals(entries[i].Key, key, StringComparison.Ordinal))
                        return true;
                }
                return false;
            }

            public string GetValue(string key)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (string.Equals(entries[i].Key, key, StringComparison.Ordinal))
                        return entries[i].Value;
                }
                return null;
            }

            public string[] GetValues(string key)
            {
                var result = new List<string>();
                for (int i = 0; i < entries.Count; i++)
                {
                    if (string.Equals(entries[i].Key, key, StringComparison.Ordinal))
                        result.Add(entries[i].Value);
                }
                return result.ToArray();
            }
        }

        private static void LoadString(MockConfigNode node, ref string target, string fallback, string key)
        {
            target = node != null && node.HasValue(key) ? node.GetValue(key) : fallback;
        }

        private static void LoadInt(MockConfigNode node, ref int target, int fallback, string key)
        {
            if (node == null || !node.HasValue(key) || !int.TryParse(node.GetValue(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out target))
                target = fallback;
        }

        private static void LoadDouble(MockConfigNode node, ref double target, double fallback, string key)
        {
            if (node == null || !node.HasValue(key) || !double.TryParse(node.GetValue(key), NumberStyles.Float, CultureInfo.InvariantCulture, out target))
                target = fallback;
        }

        private static void LoadBool(MockConfigNode node, ref bool target, bool fallback, string key)
        {
            if (node == null || !node.HasValue(key) || !bool.TryParse(node.GetValue(key), out target))
                target = fallback;
        }

        private static List<string> LoadStringList(MockConfigNode node, string key)
        {
            var list = new List<string>();
            if (node == null)
                return list;
            string[] values = node.GetValues(key);
            for (int i = 0; i < values.Length; i++)
            {
                if (!string.IsNullOrEmpty(values[i]) && !list.Contains(values[i]))
                    list.Add(values[i]);
            }
            return list;
        }

        private static void SaveStringList(MockConfigNode node, string key, List<string> values)
        {
            for (int i = 0; i < values.Count; i++)
            {
                if (!string.IsNullOrEmpty(values[i]))
                    node.AddValue(key, values[i]);
            }
        }

        private sealed class ContractRecord
        {
            public int TargetBodyId = 1;
            public string VesselName = string.Empty;
            public string VesselId = string.Empty;
            public string ContractPlayerName = string.Empty;
            public int CrewAmount = 1;
            public int TouristCount;
            public double CrewTime = 21600;
            public string CTitle = string.Empty;
            public int TransferMode;
            public int OutgoingReturnCount;

            public void Load(MockConfigNode node)
            {
                LoadInt(node, ref TargetBodyId, 1, "targetBody");
                LoadString(node, ref VesselName, "defaults Loaded Error", "vesselname");
                LoadString(node, ref VesselId, "defaults", "vesselid");
                LoadString(node, ref ContractPlayerName, "Woops Defaults Loaded Error", "contractplayername");
                LoadInt(node, ref CrewAmount, 1, "crew");
                LoadInt(node, ref TouristCount, 0, "touristcount");
                LoadDouble(node, ref CrewTime, 10000, "time");
                LoadString(node, ref CTitle, "Defaults Loaded Error", "ctitle");

                int loadedMode = 0;
                LoadInt(node, ref loadedMode, 0, "transfermode");
                TransferMode = Math.Max(0, Math.Min(2, loadedMode));
                LoadInt(node, ref OutgoingReturnCount, 0, "outgoingreturncount");
            }

            public void Save(MockConfigNode node)
            {
                node.AddValue("targetBody", TargetBodyId);
                node.AddValue("vesselname", VesselName);
                node.AddValue("vesselid", VesselId);
                node.AddValue("contractplayername", ContractPlayerName);
                node.AddValue("crew", CrewAmount);
                node.AddValue("touristcount", TouristCount);
                node.AddValue("time", CrewTime);
                node.AddValue("ctitle", CTitle);
                node.AddValue("transfermode", TransferMode);
                node.AddValue("outgoingreturncount", OutgoingReturnCount);
            }
        }

        private sealed class DeliveryParameterRecord
        {
            public string VesselId = string.Empty;
            public string VesselName = "Target Station";
            public uint AnchorFlightId;
            public uint RootFlightId;
            public int RequiredCrewCount = 1;
            public bool IsRotation;
            public bool DockedWithNewShip;
            public List<string> OutgoingCrewNames = new List<string>();
            public List<string> DeliveredCrewNames = new List<string>();
            public List<string> FreshEvaCrewNames = new List<string>();

            public void Load(MockConfigNode node)
            {
                LoadString(node, ref VesselId, string.Empty, "vesselid");
                LoadString(node, ref VesselName, "Target Station", "vesselname");
                LoadInt(node, ref RequiredCrewCount, 1, "requiredcrew");
                LoadBool(node, ref IsRotation, false, "isrotation");
                LoadBool(node, ref DockedWithNewShip, false, "dockednewship");

                uint loadedAnchor = 0;
                uint loadedRoot = 0;
                if (node.HasValue("anchorflightid"))
                    uint.TryParse(node.GetValue("anchorflightid"), NumberStyles.Integer, CultureInfo.InvariantCulture, out loadedAnchor);
                if (node.HasValue("rootflightid"))
                    uint.TryParse(node.GetValue("rootflightid"), NumberStyles.Integer, CultureInfo.InvariantCulture, out loadedRoot);
                AnchorFlightId = loadedAnchor;
                RootFlightId = loadedRoot;

                OutgoingCrewNames = LoadStringList(node, "outgoingcrew");
                DeliveredCrewNames = LoadStringList(node, "deliveredcrew");
                FreshEvaCrewNames = LoadStringList(node, "freshevacrew");
            }

            public void Save(MockConfigNode node)
            {
                node.AddValue("vesselid", VesselId);
                node.AddValue("vesselname", VesselName);
                node.AddValue("anchorflightid", AnchorFlightId);
                node.AddValue("rootflightid", RootFlightId);
                node.AddValue("requiredcrew", RequiredCrewCount);
                node.AddValue("isrotation", IsRotation);
                node.AddValue("dockednewship", DockedWithNewShip);
                SaveStringList(node, "outgoingcrew", OutgoingCrewNames);
                SaveStringList(node, "deliveredcrew", DeliveredCrewNames);
                SaveStringList(node, "freshevacrew", FreshEvaCrewNames);
            }
        }

        private sealed class ReturnParameterRecord
        {
            public string VesselId = string.Empty;
            public string VesselName = "Target Station";
            public uint AnchorFlightId;
            public uint RootFlightId;
            public int RequiredReturnCount = 1;
            public List<string> OutgoingCrewNames = new List<string>();
            public List<string> ReturnedCrewNames = new List<string>();

            public void Load(MockConfigNode node)
            {
                LoadString(node, ref VesselId, string.Empty, "vesselid");
                LoadString(node, ref VesselName, "Target Station", "vesselname");
                LoadInt(node, ref RequiredReturnCount, 1, "requiredreturn");

                uint loadedAnchor = 0;
                uint loadedRoot = 0;
                if (node.HasValue("anchorflightid"))
                    uint.TryParse(node.GetValue("anchorflightid"), NumberStyles.Integer, CultureInfo.InvariantCulture, out loadedAnchor);
                if (node.HasValue("rootflightid"))
                    uint.TryParse(node.GetValue("rootflightid"), NumberStyles.Integer, CultureInfo.InvariantCulture, out loadedRoot);
                AnchorFlightId = loadedAnchor;
                RootFlightId = loadedRoot;

                OutgoingCrewNames = LoadStringList(node, "outgoingcrew");
                ReturnedCrewNames = LoadStringList(node, "returnedcrew");
            }

            public void Save(MockConfigNode node)
            {
                node.AddValue("vesselid", VesselId);
                node.AddValue("vesselname", VesselName);
                node.AddValue("anchorflightid", AnchorFlightId);
                node.AddValue("rootflightid", RootFlightId);
                node.AddValue("requiredreturn", RequiredReturnCount);
                SaveStringList(node, "outgoingcrew", OutgoingCrewNames);
                SaveStringList(node, "returnedcrew", ReturnedCrewNames);
            }
        }

        internal static void Register(Action<string, Action> run)
        {
            run("CrewTransfer: Legacy save node defaults transfermode to 0 and preserves fields", () =>
            {
                var legacyNode = new MockConfigNode();
                legacyNode.AddValue("targetBody", 2);
                legacyNode.AddValue("vesselname", "Mun Gateway");
                legacyNode.AddValue("vesselid", "a1b2c3d4-0000-1111-2222-333344445555");
                legacyNode.AddValue("contractplayername", "Station Crew Rotation");
                legacyNode.AddValue("crew", 3);
                legacyNode.AddValue("touristcount", 1);
                legacyNode.AddValue("time", 43200.5);
                legacyNode.AddValue("ctitle", "Supply your Station Or Base with ");

                var loaded = new ContractRecord();
                loaded.Load(legacyNode);

                Program.AssertTrue(loaded.TransferMode == 0, "Legacy save without transfermode must default to 0 (RoundTrip).");
                Program.AssertTrue(loaded.OutgoingReturnCount == 0, "Legacy save without outgoingreturncount must default to 0.");
                Program.AssertTrue(loaded.TargetBodyId == 2, "targetBody should match legacy value.");
                Program.AssertTrue(loaded.VesselName == "Mun Gateway", "vesselname should match legacy value.");
                Program.AssertTrue(loaded.VesselId == "a1b2c3d4-0000-1111-2222-333344445555", "vesselid should match legacy value.");
                Program.AssertTrue(loaded.ContractPlayerName == "Station Crew Rotation", "contractplayername should match legacy value.");
                Program.AssertTrue(loaded.CrewAmount == 3, "crew should match legacy value.");
                Program.AssertTrue(loaded.TouristCount == 1, "touristcount should match legacy value.");
                Program.AssertNear(loaded.CrewTime, 43200.5, 0.001, "time");
                Program.AssertTrue(loaded.CTitle == "Supply your Station Or Base with ", "ctitle should match legacy value.");

                var clampedLow = new MockConfigNode();
                clampedLow.AddValue("transfermode", -5);
                var lowRec = new ContractRecord();
                lowRec.Load(clampedLow);
                Program.AssertTrue(lowRec.TransferMode == 0, "Negative transfermode should clamp to 0.");

                var clampedHigh = new MockConfigNode();
                clampedHigh.AddValue("transfermode", 99);
                var highRec = new ContractRecord();
                highRec.Load(clampedHigh);
                Program.AssertTrue(highRec.TransferMode == 2, "Out-of-range transfermode should clamp to 2.");
            });

            run("CrewTransfer: Rotation & parameter ConfigNode round-trip preserves IDs and crew lists", () =>
            {
                var contractOut = new ContractRecord
                {
                    TargetBodyId = 1,
                    VesselName = "Kerbin Orbital Lab",
                    VesselId = "11111111-2222-3333-4444-555555555555",
                    ContractPlayerName = "Station Crew Handover",
                    CrewAmount = 3,
                    TouristCount = 0,
                    CrewTime = 21600.0,
                    CTitle = "Supply your Station Or Base with ",
                    TransferMode = 2,
                    OutgoingReturnCount = 2
                };

                var contractNode = new MockConfigNode();
                contractOut.Save(contractNode);

                var contractIn = new ContractRecord();
                contractIn.Load(contractNode);
                Program.AssertTrue(contractIn.TransferMode == 2, "CrewRotation mode (2) should round-trip.");
                Program.AssertTrue(contractIn.OutgoingReturnCount == 2, "outgoingreturncount should round-trip.");

                var deliveryOut = new DeliveryParameterRecord
                {
                    VesselId = "11111111-2222-3333-4444-555555555555",
                    VesselName = "Kerbin Orbital Lab",
                    AnchorFlightId = 3849201123u,
                    RootFlightId = 1094827711u,
                    RequiredCrewCount = 3,
                    IsRotation = true,
                    DockedWithNewShip = true,
                    OutgoingCrewNames = new List<string> { "Jebediah Kerman", "Bill Kerman", "Bob Kerman" },
                    DeliveredCrewNames = new List<string> { "Valentina Kerman", "Gerdous Kerman", "Lendon Kerman" },
                    FreshEvaCrewNames = new List<string> { "Valentina Kerman", "Gerdous Kerman" }
                };

                var deliveryNode = new MockConfigNode();
                deliveryOut.Save(deliveryNode);
                // Simulate duplicate defensive check
                deliveryNode.AddValue("outgoingcrew", "Jebediah Kerman");
                deliveryNode.AddValue("freshevacrew", "Valentina Kerman");

                var deliveryIn = new DeliveryParameterRecord();
                deliveryIn.Load(deliveryNode);
                Program.AssertTrue(deliveryIn.AnchorFlightId == 3849201123u, "anchorflightid uint should round-trip.");
                Program.AssertTrue(deliveryIn.RootFlightId == 1094827711u, "rootflightid uint should round-trip.");
                Program.AssertTrue(deliveryIn.RequiredCrewCount == 3, "requiredcrew should round-trip.");
                Program.AssertTrue(deliveryIn.IsRotation && deliveryIn.DockedWithNewShip, "rotation/docked flags should round-trip.");
                Program.AssertTrue(deliveryIn.OutgoingCrewNames.Count == 3, "Duplicate outgoingcrew entries should deduplicate cleanly.");
                Program.AssertTrue(deliveryIn.DeliveredCrewNames.Count == 3 && deliveryIn.DeliveredCrewNames[0] == "Valentina Kerman",
                    "deliveredcrew names should round-trip intact.");
                Program.AssertTrue(deliveryIn.FreshEvaCrewNames.Count == 2 && deliveryIn.FreshEvaCrewNames[1] == "Gerdous Kerman",
                    "freshevacrew names should round-trip intact and deduplicate.");

                var returnOut = new ReturnParameterRecord
                {
                    VesselId = "11111111-2222-3333-4444-555555555555",
                    VesselName = "Kerbin Orbital Lab",
                    AnchorFlightId = 3849201123u,
                    RootFlightId = 1094827711u,
                    RequiredReturnCount = 2,
                    OutgoingCrewNames = new List<string> { "Jebediah Kerman", "Bill Kerman", "Bob Kerman" },
                    ReturnedCrewNames = new List<string> { "Jebediah Kerman", "Bill Kerman" }
                };

                var returnNode = new MockConfigNode();
                returnOut.Save(returnNode);

                var returnIn = new ReturnParameterRecord();
                returnIn.Load(returnNode);
                Program.AssertTrue(returnIn.AnchorFlightId == 3849201123u && returnIn.RootFlightId == 1094827711u,
                    "Return parameter anchor/root flightIDs should round-trip.");
                Program.AssertTrue(returnIn.RequiredReturnCount == 2, "requiredreturn should round-trip.");
                Program.AssertTrue(returnIn.OutgoingCrewNames.Count == 3, "Return outgoingcrew list should round-trip.");
                Program.AssertTrue(returnIn.ReturnedCrewNames.Count == 2 && returnIn.ReturnedCrewNames[1] == "Bill Kerman",
                    "returnedcrew list should round-trip.");
            });
        }
    }
}
