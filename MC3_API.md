# Mission Controller 3 (`MC3Api`) — Modder SDK Guide

**Current API Version:** `3.4.5`  
**Assembly:** `MissionControllerEC.dll` (`namespace MissionControllerEC`)

Mission Controller 3 exposes a lightweight, zero-overhead public extension API (`MC3Api`) for companion expansions (such as `MC3-MiningLogistics`) and third-party KSP mods. When no external mod subscribes or registers hooks, Core MC3 pays zero per-frame cost.

---

## 1. Setup & Version Check

Reference `GameData/Missioncontroller/Plugins/MissionControllerEC.dll` in your KSP mod project (with `Copy Local = False`).  
At startup (e.g., `MainMenu` or `SpaceCentre`), check `MC3Api.ApiVersion` and register your extension via `MC3Api.RegisterExtension`:

```csharp
using MissionControllerEC;
using UnityEngine;

[KSPAddon(KSPAddon.Startup.MainMenu, true)]
public sealed class MyAddonBootstrap : MonoBehaviour, IMC3Extension
{
    public string Id => "MyMod-Addon";
    public string DisplayName => "My MC3 Addon";
    public string Version => "1.0.0";

    private void Start()
    {
        if (string.CompareOrdinal(MC3Api.ApiVersion, "3.4.5") < 0)
        {
            Debug.LogWarning("[MyMod] MC3Api 3.4.5+ required; found " + MC3Api.ApiVersion);
            return;
        }

        MC3Api.RegisterExtension(this);
    }

    public void OnRegistered()
    {
        // Register buttons, modular mission modules, ledger tabs, or event listeners here.
    }

    public void OnUnregistered()
    {
        // Clean up hooks if your addon unloads.
    }
}
```

---

## 2. Space Center Contract Builder Masthead Buttons

Instead of adding another stock toolbar icon, your extension can place a launcher button directly in MC3's Space Center Contract Builder masthead:

```csharp
MC3Api.RegisterMenuButton(new MC3MenuButton
{
    Id = "MyMod.OpenConsole",
    Label = "Logistics",
    Tooltip = "Open Mining & Logistics operations planner.",
    Icon = myIcon22x22, // optional Texture2D
    IsActive = () => MyLogisticsWindow.IsOpen,
    OnClick = () => MyLogisticsWindow.Toggle()
});
```

- Registrations are idempotent by `Id`.
- Call `MC3Api.UnregisterMenuButton("MyMod.OpenConsole")` to remove the button.

---

## 3. Modular Custom Mission Builder Objectives

External mods can inject custom checkboxes, configuration UI, validation, summary bullets, reward deltas, and `ContractParameter` instances into MC3's **Modular Custom Mission** builder (including competing agency bids):

```csharp
MC3Api.RegisterModularModule(new MC3ModularModule
{
    Id = "MyMod.OreDelivery",
    DisplayName = "Deliver Refined Ore",
    Description = "Attach an automated ore-delivery objective to this mission.",
    IsAvailable = (body, mode) => body != null && body.bodyName != "Sun",
    IsEnabled = () => myToggleState,
    SetEnabled = enabled => myToggleState = enabled,
    DrawConfigUI = (body, mode) =>
    {
        // Optional IMGUI controls drawn when the module is toggled on.
    },
    Validate = (body, mode) =>
    {
        return myTargetTons <= 0 ? "Target tonnage must be greater than zero." : string.Empty;
    },
    BuildSummaryLine = (body, mode) => $"• Deliver {myTargetTons:N0} t of refined ore to {body.bodyName}",
    GetRewardDelta = (body, mode) => new MC3ModularModuleReward
    {
        CompletionFundsDelta = 25000.0,
        ScienceDelta = 5f,
        ReputationDelta = 3f
    },
    CreateParameters = (contract, body, difficultyMult) =>
    {
        return new ContractParameter[] { new MyOreDeliveryParameter(body, myTargetTons) };
    },
    SaveState = node => node.AddValue("myTargetTons", myTargetTons),
    LoadState = node => double.TryParse(node.GetValue("myTargetTons"), out myTargetTons)
});
```

---

## 4. Resource Catalog & Map-View Resource Hotspots

### Discovering Resources & Querying Scans (`MC3ResourceCatalog` / `MC3ResourceMapBridge`)

```csharp
// Lists Ore + modded CRP/Snacks/USI/TAC-LS cargo & mineable resources (filters out EC, IntakeAir, SolidFuel, Ablator).
List<MC3ResourceCatalog.ResourceInfo> cargoResources = MC3ResourceCatalog.GetCargoResources();

// Check M700 scan status and query abundance at surface coordinates:
if (MC3ResourceMapBridge.IsPlanetScanned(minmus) &&
    MC3ResourceMapBridge.TryGetAbundancePercent(minmus, "Ore", latDeg, lonDeg, HarvestTypes.Planetary, out float pct))
{
    Debug.Log($"Minmus Ore @ ({latDeg:F2}, {lonDeg:F2}) = {pct:F1}%");
}
```

### Reading, Setting, and Subscribing to the Marked Resource Hotspot

MC3 persists the active `MC3ResourceTarget` in `persistent.sfs` (`MissionControllerData`) across scene changes and reloads:

```csharp
MC3Api.OnResourceTargetChanged += target =>
{
    if (target == null)
        Debug.Log("[MyMod] Active resource spot cleared.");
    else
        Debug.Log($"[MyMod] Resource spot marked: {target.BodyName} {target.ResourceName} ({target.AbundancePercent:F1}%)");
};

MC3ResourceTarget current = MC3Api.GetActiveResourceTarget();
if (current != null && current.IsValid)
{
    // Use current.BodyIndex, current.Latitude, current.Longitude, current.Altitude, current.ResourceName
}

// Programmatically set or clear a resource spot:
MC3Api.SetResourceTarget(new MC3ResourceTarget
{
    BodyIndex = minmus.flightGlobalsIndex,
    BodyName = minmus.bodyName,
    ResourceName = "Ore",
    Latitude = 12.5,
    Longitude = -48.2,
    Altitude = 1200.0,
    AbundancePercent = 11.4f,
    RadiusMeters = 350.0,
    MarkedUT = Planetarium.GetUniversalTime()
});
```

---

## 5. Map-View & 3D Flight HUD Target Markers

Register dynamic markers (`MC3TargetMarker`) to draw reticles in Map View / Tracking Station and 3D diamonds + off-screen directional arrows in Flight/EVA—with optional surface rings:

```csharp
MC3Api.RegisterTargetMarker(new MC3TargetMarker
{
    Id = "MyMod.DepotAlpha",
    DisplayName = "Minmus Ore Depot",
    CategoryLabel = "Logistics",
    AccentColor = new Color(0.25f, 0.90f, 0.65f, 0.95f),
    IsSurfaceCoordinate = true,
    BodyIndex = minmus.flightGlobalsIndex,
    Latitude = 12.5,
    Longitude = -48.2,
    Altitude = 1200.0,
    ShowSurfaceRing = true,
    SurfaceRadiusMeters = 350.0,
    ShowInMapView = true,
    ShowInFlightHud = true
});

// Or track a vessel by persistentId:
MC3Api.RegisterTargetMarker(new MC3TargetMarker
{
    Id = "MyMod.Hauler1",
    DisplayName = haulerVessel.vesselName,
    CategoryLabel = "Hauler",
    IsSurfaceCoordinate = false,
    VesselPersistentId = haulerVessel.persistentId
});
```

Call `MC3Api.UnregisterTargetMarker(id)` when the route or beacon is removed.

---

## 6. Extensible Finance Ledger & P&L Tabs

Expansion mods can log revenue and expense transactions directly into MC3's persisted Finance Ledger and expose their own filter pill in MC3's Ledger window without modifying Core UI:

```csharp
// 1. Register a clean P&L tab inside MC3's Ledger window (matches ModId OR Category):
MC3Api.RegisterLedgerTab("mining_pl", "Mining P&L", "MC3-MiningLogistics");

// 2. Log transactions (recording only — does NOT modify Funding.Instance):
MC3Api.RecordLedgerEntry(
    modId: "MC3-MiningLogistics",
    category: "Refinery",
    description: "Sold 450t Enriched Fuel at KSC",
    deltaFunds: 42500.0); // optional ut parameter defaults to Planetarium.GetUniversalTime()

MC3Api.RecordLedgerEntry(
    modId: "MC3-MiningLogistics",
    category: "Upkeep",
    description: "Automated Drill Maintenance (30d)",
    deltaFunds: -4800.0);

// 3. Query read-only snapshots (newest-first; pass null to include Core StageRecovery + all mods):
IReadOnlyList<MC3LedgerEntry> entries = MC3Api.GetLedgerEntries("MC3-MiningLogistics");
```

- **Accounting-Only Semantics:** `RecordLedgerEntry` logs history only. If your mod awards or deducts actual funds, call `Funding.Instance.AddFunds(...)` separately.
- **Revert-Safe Persistence:** Ledger entries are saved inside `MissionControllerData` (`persistent.sfs`, capped at 300 external entries), so KSP quickloads and reverts roll them back automatically.

---

## 7. StageRecovery & Stock Vessel Recovery Hooks

Query or subscribe to booster and vessel recovery refunds without reflecting into `StageRecoveryEngine`:

```csharp
MC3Api.OnStageRecovered += info =>
{
    Debug.Log($"[MyMod] Recovered {info.VesselName} ({info.StageName}) via {info.RecoveryMethod}: " +
              $"+${info.RecoveredFunds:N0} ({info.RecoveryPercent:F1}%), stock={info.IsStockRecovery}");
};

// Query cumulative Career funds credited by both StageRecovery and stock recovery since a start UT:
double totalRecoveredSinceContractStart = MC3Api.GetRecoveredFundsSince(contractAcceptedUT);

// Pre-flight / launch stage-recovery estimate for an entire Vessel (reuses StageRecoveryEngine math):
MC3VesselRecoveryEstimate estimate = MC3Api.EvaluateVesselRecovery(FlightGlobals.ActiveVessel);
if (estimate.IsStageRecoveryEnabled && estimate.HasAnyRecoverableStage)
{
    Debug.Log($"[MyMod] {estimate.RecoverableStageCount}/{estimate.TotalStageCount} stages recoverable: " +
              $"+${estimate.EstimatedRecoveredFunds:N0} ({estimate.EstimatedRecoveryPercent:F1}% of ${estimate.TotalDryHardwareCost:N0} dry)");
}
```

- `OnStageRecovered` fires whenever **MC3 StageRecovery** OR **stock KSP vessel recovery** (`GameEvents.onVesselRecoveryProcessingComplete`, including Flight, Space Center, and Tracking Station recoveries) credits positive funds in Career mode.
- `GetRecoveredFundsSince(startUT)` sums recorded Career refunds at or after `startUT` and is persisted in `MissionControllerData` so reverts stay consistent.
- `EvaluateVesselRecovery(Vessel)` returns a read-only `MC3VesselRecoveryEstimate` (`IsStageRecoveryEnabled`, `TotalStageCount`, `RecoverableStageCount`, `HasAnyRecoverableStage`, `TotalDryHardwareCost`, `EstimatedRecoveredFunds`, `EstimatedRecoveryPercent`) using MC3's exact stage-partitioning, parachute, landing-leg (including modded `LTR-2` / `KSPWheelBase`), and powered-landing math (dry burnout for chute stages, 15% landing reserve for powered-capable stages).

---

## 8. Contract Completion Telemetry & On-Demand Repair Contracts

### Contract Completion Telemetry

```csharp
MC3Api.OnContractCompletedTelemetry += telemetry =>
{
    Debug.Log($"Contract completed: {telemetry.ContractTitle} on {telemetry.VesselName}, " +
              $"duration={telemetry.TripDurationSeconds:F0}s");
    // telemetry.CraftSnapshot holds the ConfigNode VESSEL backup; telemetry.ResourcesBurned maps resource -> units burned.
};
```

### Requesting an On-Demand Repair Contract

```csharp
Contract repairContract = MC3Api.RequestRepairContract(new MC3RepairContractRequest
{
    TargetVessel = targetVessel,
    IsStation = targetVessel.vesselType == VesselType.Station,
    CustomTitle = "Emergency Drill Rig Repair",
    CustomSynopsis = "Dispatch an Engineer with an EVA Repair Kit to restore the damaged mining rig.",
    AdvanceFunds = 5000.0,
    CompletionFunds = 35000.0,
    FailureFunds = 10000.0,
    Reputation = 5f,
    AutoAccept = true
}, out string error);

if (repairContract == null)
    Debug.LogWarning("[MyMod] Could not create repair contract: " + error);
```

- When `CustomTitle` is provided, it overrides both the outer contract `Title` in Mission Control and the repair parameter title (persisted across save/load).
- When `CustomSynopsis` is provided, it overrides both the contract `Synopsys` and Mission Control `Description` briefing text, while `Notes` retains the EVA Repair Kit instructions.
