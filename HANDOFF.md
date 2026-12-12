# Mission Controller 3 (MC3) — Session Handoff

**Last Updated:** Dec 9, 2026  
**Active Branch:** `v3.4.5-resource-api` (branched cleanly from `master` @ `ababa1b`)  
**Target Version:** `3.4.5` (in progress — Resource Hotspot Targeting & full `MC3Api v3.4.5` SDK complete)

## Current Version & Release Status
- `v3.4.0.8RC2` is live on GitHub and CKAN (PR #11973).
- `v3.4.0.8RC4` implementation, pre-release audit fixes, release docs (`README.md`, `ChangeLog.txt`), `WhatsNewWindow.cs`, Debug/Release builds (0 errors), `SelfCheck` (9/9 passed), and `Missioncontroller-3.4.0.8RC4.zip` are complete and verified.

## Features Completed & Compiled (0 errors)
1. **Stock KSP 1.12 Alarm Clock Fallback (`KACHelper.cs`):**
   - Native `AlarmClockScenario` (`AlarmTypeRaw`) support when Kerbal Alarm Clock (KAC) is absent.
   - 1-day contract deadline warnings.
   - Removed legacy green on-screen timer (`TimedParameters.cs`).
   - Expanded ComSat hold timers to 2–15 Kerbin days (`CC-BuildComNetwork.cs`).
2. **Constellation Phasing (`PhaseAngleParameter.cs`, `ConstellationMapRenderer.cs`, `MCE_Constellation_Contract.cs`):**
   - Circular-orbit (`ecc <= 0.03`) angular separation (180°, 120°, 90°), ±6° Tolerance Wedge, ±0.5% period match, and 15-minute stabilization lock (`DisableOnStateChange = true`).
   - Body-local ScaledSpace + `Camera.onPreCull` Map-View visuals.
   - Procedural contracts (max 2) and ComSat/Modular Builder integration.
3. **Universal Target Marker (`MCETargetMarkerRenderer.cs`):**
   - Map-View reticles + ScaledSpace debris orbit ring.
   - Flight/EVA 3D diamonds & off-screen directional edge arrows across all 6 target contract types.
   - Selectable `ShowActiveTargetHUD` Cyan nav pointer for any player-selected target (`FlightGlobals.fetch.VesselTarget`).
4. **Procedural Kessler Debris Cleanup (`MCE_DebrisSalvage_Contract.cs`):**
   - Scans real player `VesselType.Debris` (>= 0.5t) around Kerbin/Mun/Minmus.
   - Tracks immutable `Part.flightID` across Klaw grab-and-release.
   - Completes on suborbital burn-up/impact or intact Stage Recovery salvage.
5. **Interactive Orbital Scan Zone & Surface Survey Zone (`OrbitalScanZoneParameter.cs`, `SurfaceSurveyZoneParameter.cs`, `ScanZoneMapRenderer.cs`, `ScanZoneMath.cs`):**
   - Any progression-appropriate body (`FlightGlobals.Bodies`, excluding Sun; solid-surface check for ground scans) while preserving original MCE lore & flavor text.
   - Orbital Ionization Scan: `±15°` (30° total) true-anomaly scan window rendered on `body.scaledBody.transform` in `Camera.onPreCull`; supports cumulative pause outside / auto-resume on re-entry across multiple orbital passes.
   - Surface Ground Scan: `250 m–500 m` landing circle with `< 15°` 4-point slope check (25 attempts max) and ocean avoidance; Map-View crosshair + ring and `< 100 km` Flight/EVA 3D diamond, edge arrow, and ground beacon ring.
   - Safeguards: `IsOccludedByBody()`, `body.Radius` line-width scaling, `body.atmosphereDepth * 0.35`, IVA/null-camera `OnGUI()` guard, `MC3DevTestWindow` quick-spawn buttons, and `tests/SelfCheck` unit tests.
6. **What's New Popup & `v3.4.0.8RC3` Release Docs (`WhatsNewWindow.cs`, `README.md`, `ChangeLog.txt`):**
   - Once-per-version Space Center popup (`[KSPAddon(KSPAddon.Startup.SpaceCentre, false)]`) saving `lastSeenVersion = "3.4.0.8RC3"` to `GameData/Missioncontroller/PluginData/whatsnew.cfg` on `"Got It"`, closing cleanly on `GameEvents.onGameSceneSwitchRequested`.
   - Wired `"What's New"` into `ContractBuilderWindow.cs` masthead and `"Preview What's New"` into `#if MC3_DEV` `MC3DevTestWindow.cs`.
   - Finalized `README.md` with all `docs/images/` screenshots and clickable badges (removed `PreReleaseReadme.md`), and updated `ChangeLog.txt` with `3.4.0.8RC3`.

7. **v3.5 Prep — AssetBundle-Free Native IMGUI Repair Window (`RepairMiniGameWindow.cs`, `MissionControllerEC.cs`, `BodySelection.cs`):**
   - Replaced legacy `mceuipanels.dat` Unity 2019 AssetBundle (`MCEUILoader` / `RepairUICanvas`) with native `ClickThruBlocker.GUILayoutWindow` `RepairMiniGameWindow.cs`, preserving the exact 3-slider EVA Repair mini-game and Engineer check.
   - Replaced `FindObjectsOfType(typeof(CelestialBody))` in `BodySelection.cs` with `FlightGlobals.Bodies` for clean Unity 6 / KSP Retooled compatibility.
   - Fixed `MC3DevTestWindow.cs` repair contract spawners (`MCE_Repair_Goal` & `MCE_Repair_Station`) and added `Preview Repair Mini-Game`.
8. **Custom Tech Tree Resilience (`Tools.IsTechUnlocked`, `StageRecoveryEngine.cs`, Contract Tech Checks):**
   - Added `Tools.IsTechUnlocked(techId, allowMissingNodeFallback)` so Stock/CTT/PBC trees behave identically, while total-overhaul trees that rename/remove stock node IDs fall back to checking unlocked representative capability parts (`ModuleParachute`, `ModuleLandingLeg`, probe `ModuleCommand`, `ModuleWheelBase`, `ModuleDeployableSolarPanel`, `RepairPanel`).
   - Optional Stage Recovery TPS & reliability bonus nodes keep `allowMissingNodeFallback = false`.
   - Added `TechTreeFallbackTests` to `tests/SelfCheck`.
9. **Paid Simulation Revert Interception (`HarmonyRevertPatch.cs`, `RevertWindow.cs`, `MissionControllerEC.csproj`):**
   - Added `000_Harmony` (`0Harmony.dll`) reference and one-time `[KSPAddon(KSPAddon.Startup.MainMenu, true)]` `HarmonyRevertBootstrap` (`Harmony.PatchAll`).
   - Intercepts `PauseMenu.drawRevertOptions`, `FlightDriver.RevertToLaunch`, and `FlightDriver.RevertToPrelaunch` in Career and Science modes when `MCERevertAllow` is enabled, cleanly closing `PauseMenu` and `FlightResultsDialog` (post-crash summary) before opening `RevertWindow`.
   - Leaves Stock Revert untouched in Sandbox mode or when `MCERevertAllow` is disabled, and guards `RevertWindow` approved reverts with `IsExecutingApprovedRevert`.
   - Built `MissionControllerEC.sln` (Debug) with 0 errors.

10. **Stock EVA Repair Kit Integration (`MissionControllerEC.cs`, `RepairMiniGameWindow.cs`, `RepairContracts.cs`, `refactor.cfg`):**
   - Wired stock KSP 1.12 EVA Repair Kit (`evaRepairKit`) checks into `RepairPanel` (`GetEvaRepairKitCount`, `TryConsumeEvaRepairKit` via `ModuleInventoryPart.TotalAmountOfPartStored` and `RemoveNPartsFromInventory`).
   - `EnableRepair()` now requires an Engineer (`readyRep`), completed diagnostic slider (`RepairGamewin`), and at least 1 `evaRepairKit` in the active EVA Kerbal's inventory (consuming 1 kit on completion, or showing a clear status/screen message if missing).
   - Updated `RepairMiniGameWindow.cs` to display live EVA Repair Kit count and updated both **Repair Satellite** (`refactor.cfg` `#autoLOC_MissionController2_1000188`/`189`) and **Repair Station** (`RepairContracts.cs`) briefings/notes with the full EVA Repair Kit + Repair Panel steps.
   - Built `MissionControllerEC.sln` (Debug) with 0 errors.

11. **Target Celestial Body in All Contract Titles & Parameter Text (`Tools.cs`, `MCEContracts/*.cs`, `PartParameters.cs`):**
   - Added `Tools.GetCleanBodyName(CelestialBody)` (strips KSP's `^N` suffix) and `Tools.AppendBodyIfMissing(string, CelestialBody)`.
   - Updated all contract `GetTitle()` methods (`MCE_Repair_Goal`, `MCE_Repair_Station`, `RoverContractsDrive`, `MCE_Rover_Contracts`, `CustomBuildStation`, `CustomCrewTransfer`, `CustomSupply`, `CustomLandingOrbit`, `CustomModularMission`, `CustomSampleReturn`, `BuildComNetwork`, `MCE_Constellation_Contract`, `MCE_DebrisSalvage_Contract`, `MCE_orbital_Scan_Contract`, `MCE_Lander_Research_Scan`, `MCE_Satellite_Contracts`, `EarlyContracts`) and `RepairPanelPartCheck` / `OrbialResearchPartCheck` / `LanderResearchPartCheck` parameter titles to include clean, null-safe target body names.
   - Built `MissionControllerEC.sln` (Debug) with 0 errors and deployed to `GameData\Missioncontroller\Plugins\MissionControllerEC.dll`.
12. **Repair Contract Klaw & Docking Hardening (`Instructions.cs`, `MissionControllerEC.cs`, `RepairContracts.cs`, `PartParameters.cs`, `MCETargetMarkerRenderer.cs`):**
   - Captured immutable `RepairPanel` `Part.flightID` (`repairPanelFlightId`) in `RepairVesselsList`, `MCE_Repair_Goal`, `MCE_Repair_Station`, and `RepairPanelPartCheck` (saved/loaded as `repairpanelflightid` with `0` fallback + lazy backfill for legacy saves).
   - Recorded `RepairPanel.repairedFlightId` in `RepairPanel.EnableRepair()` (cleared on `OpenDoor()` and `MessageCompleted()`).
   - Subscribed `RepairPanelPartCheck` to `GameEvents.onVesselWasModified` and matched completion by `repairPanelFlightId` (with `ShipVesselID`/`SavedOriginalID` and combined-vessel ownership fallbacks), while guarding `flightReady()`/`vesselChange()` from resetting an already-completed parameter.
   - Updated `MCETargetMarkerRenderer` (`FindRepairTargetVessel`, `ResolveFlightTargetWorldPos`) to fall back to `RepairPanelPartCheck.FindVesselByPartFlightId` across `FlightGlobals.Vessels` and pinpoint the exact `RepairPanel` part by `flightID` when docked or Klaw-grabbed.
   - Built `MissionControllerEC.sln` (Debug) with 0 errors and deployed to `GameData\Missioncontroller\Plugins\MissionControllerEC.dll`.
13. **Playtest Log Cleanup & Map-View All-Body Occlusion (`MissionControllerEC.cs`, `RepairContracts.cs`, `MCETargetMarkerRenderer.cs`):**
   - Changed the Engineer-check trace in `MissionControllerEC.cs` from `Log.Error` to `Log.Info` so normal repair checks do not log as `[ERR]`.
   - Deduplicated the vessel-name fallback log in `RepairContracts.cs` (`NameBackOriginal`, `changeNameRepairVes`) to log at most once after the `FlightGlobals.Vessels` loop.
   - Extended `MCETargetMarkerRenderer.DrawMapViewMarkers()` (`IsOccludedByAnyBody`) to test `ScanZoneMath.IsOccludedByBody` across all `FlightGlobals.Bodies` so `[MCE Target]` Map-View diamonds and labels hide behind any planet or moon, leaving Flight/EVA markers untouched.
   - Built `MissionControllerEC.sln` (Debug) with 0 errors and deployed to `GameData\Missioncontroller\Plugins\MissionControllerEC.dll`.
14. **v3.4.0.8RC4 Pre-Release Audit Fixes, Cleanups & Packaging (`MissionControllerEC.cs`, `RepairMiniGameWindow.cs`, `WhatsNewWindow.cs`, `Tools.cs`, `HarmonyRevertPatch.cs`, `PartParameters.cs`, `CrewTypeParameters.cs`, `BodySelection.cs`, `MissionControllerEC.csproj`, `buildRelease.bat`, `ChangeLog.txt`, `README.md`):**
   - Fixed `RepairPanel.FixedUpdate()` to only update status text on the transition to ready so completion/error messages are not overwritten every physics tick.
   - Assigned `GUI.skin` every `OnGUI()` pass in `RepairMiniGameWindow` and `WhatsNewWindow`, and closed `RepairMiniGameWindow` cleanly if its live target panel is destroyed/unloaded.
   - Added `"spaceExploration"` (`ModuleDockingNode`) capability fallback in `Tools.HasFallbackCapabilityUnlocked()` + unit test in `TechTreeFallbackTests.cs`.
   - Added `ref DialogGUIBase[] __result` initialization in `PauseMenuDrawRevertOptionsPatch.Prefix()`, plus null guards in `RepairPanelPartCheck.onPartCouple`, `EvaGoal.OnSave()`, and `BodySelection` (`celestialBodies.Clear()`, `Tools.GetCleanBodyName`).
   - Removed unused `mcesatelliteui.dat`, `UnityEngine.AssetBundleModule` reference, and 4 root `.jpg` screenshots; scrubbed programmer jargon from `README.md`; bumped release suffix and `WhatsNewWindow` to `3.4.0.8RC4`.
   - Built `MissionControllerEC.sln` (Debug & Release, 0 errors), ran `SelfCheck` (9/9 passed), and packaged `MissionControllerEC\bin\release\Missioncontroller-3.4.0.8RC4.zip`.
15. **3-Mode Custom Crew Transfer: Round-Trip Visit, One-Way Delivery & Crew Rotation (`CrewRotationParameters.cs`, `CC-CustomCrewTransfer.cs`, `SaveInfo.cs`, `MissionControllerEC.cs`, `ContractBuilderWindow.cs`, `CustomContractRegistry.cs`):**
   - Added `SaveInfo.CrewTransferMode` (`RoundTrip = 0`, `OneWayDelivery = 1`, `CrewRotation = 2`), persisted across `MissionControllerEC` settings and `CustomCrewTransfer` (`transfermode`, defaulting to `0` for full backward compatibility).
   - Created modular `CrewRotationParameters.cs` (`CrewTransferVesselHelper`, `CrewStationDeliveryParameter`, `CrewRotationReturnParameter`) tracking individual non-tourist Kerbal names and immutable station anchor/root `Part.flightID` across docking/undocking and loaded/unloaded scenes.
   - **One-Way Delivery:** Launches fresh crew (`launchTime > DateAccepted`), docks at target station/base, runs optional arrival timer (`crewTime > 0`), and completes right on station with scaled ~75% funds/rep.
   - **Crew Rotation (Station Handover):** Snapshots original station crew (`outgoingCrewNames`) and station anchor ID at acceptance, delivers `N` fresh relief crew, runs optional handover overlap timer, keeps `N` relief crew aboard the station, and verifies `Math.Min(N, S)` outgoing crew return safely to Kerbin (on either the new ship or a previously docked return craft, via Flight landing/splashdown or `onVesselRecovered`).
   - Updated `ContractBuilderWindow` with a 3-way mode selector, quick presets (`7-Day Visit`, `Staff Station`, `ISS Handover (3)`, `VIP Visit (+2)`), live handover/seat advisories, and `CustomContractRegistry` mode-aware previews & validation.
   - Added `tests/SelfCheck/CrewTransferSaveLoadTests.cs` (wired into `Program.cs`) verifying legacy `ConfigNode` backward compatibility (`transfermode` defaults to `0`, all legacy keys preserved, out-of-range clamping) and full `CustomCrewTransfer` / `CrewStationDeliveryParameter` / `CrewRotationReturnParameter` save/load round-trips.
   - Built `MissionControllerEC.sln` (Debug, 0 errors) and `SelfCheck.csproj` (0 errors); deployed to `GameData\Missioncontroller\Plugins\MissionControllerEC.dll`; ran `SelfCheck.exe` (11/11 passed).

16. **MCE Timer Banner Removal, One-Way Delivery & EVA Boarding Fixes (`TimedParameters.cs`, `CC-CustomCrewTransfer.cs`, `ContractBuilderWindow.cs`, `CustomContractRegistry.cs`, `CrewRotationParameters.cs`):**
    - Removed the repeating yellow `"MCE Timer (...)"` `ScreenMessages` banner from `ContractTimerUI.Update` in `TimedParameters.cs`, keeping `GameEvents.Contract.onParameterChange.Fire(...)`, Stock Alarm Clock integration, and one-shot start/complete messages intact.
    - Updated `CC-CustomCrewTransfer.cs`, `ContractBuilderWindow.cs`, and `CustomContractRegistry.cs` so **One-Way Delivery** never attaches `TimeCountdownDocking` and hides the stay-duration timer controls, and switching to **Crew Rotation** resets `SaveInfo.crewTime = 0` so a Round-Trip stay timer doesn't carry over.
    - Added `GameEvents.onCrewOnEva` + `GameEvents.onCrewBoardVessel` tracking (`freshevacrew` persisted in `OnSave`/`OnLoad`) to `CrewStationDeliveryParameter` so fresh crew who EVA from the arriving ship and board the station directly before docking still count toward delivered crew once the ship docks.
    - Added `freshevacrew` persistence/deduplication assertions to `tests/SelfCheck/CrewTransferSaveLoadTests.cs`; built `MissionControllerEC.sln` (Debug, 0 errors) and `SelfCheck.csproj` (0 errors), deployed DLL, and ran `SelfCheck.exe` (11/11 passed).

17. **Short, Truncated Stock Alarm Clock Titles (`KACHelper.cs`, `TimedParameters.cs`, `PartParameters.cs`, `tests/SelfCheck/StockAlarmTitleTests.cs`):**
    - Added standardized short Stock Alarm Clock titles (`MCE: Docked Stay`, `MCE: Orbit Stay`, `MCE: Surface Stay`, `MCE: Orbital Scan`, `MCE: Ground Scan`, `MCE: Deadline`, `MCE: Mission Timer`) and `KACHelper.TruncateAlarmTitle(..., 26)` enforced in `ApplyStockAlarmNow`, `EnsureStockParameterAlarm`, and `CreateAlarmMC2`.
    - Kept full contract title, station/vessel name, and target body details in `AlarmTypeRaw.description` while preserving `[MCE:<ContractGuid>:<Key>]` tag matching.
    - Updated `CreateStockContractDeadlineAlarm` (`KACHelper.cs`), `TimedParameters.cs` (`TimeCountdown`, `TimeCountdownLanding`, `TimeCountdownDocking`), and `PartParameters.cs` (`OrbialResearchPartCheck`, `LanderResearchPartCheck`).
    - Added `tests/SelfCheck/StockAlarmTitleTests.cs` (wired into `Program.cs`); built `MissionControllerEC.sln` (Debug, 0 errors) and `SelfCheck.csproj` (0 errors), deployed DLL, and ran `SelfCheck.exe` (12/12 passed).

18. **Dev-Only Flight Quick-Test Helpers (`MC3DevFlightHelpers.cs`, `MC3DevTestWindow.cs`, `MissionControllerEC.csproj`):**
    - Added `#if MC3_DEV` modular `MC3DevFlightHelpers.cs` (omitted from Release builds) wired into `MC3DevTestWindow.cs`:
      - **Spawn Test Station (100 km LKO, 2 Crew):** Spawns a `VesselType.Station` in 100 km equatorial Kerbin orbit (`Large_Crewed_Lab` or `mk1-3pod` with 2 `Assigned` crew, `probeStackLarge` control, `rtg` power, `dockingPort2`, and `dockingPort3`).
      - **Fast-Forward Active Timers (-10m / -1d):** Advances running MC3 contract timers (`TimeCountdownOrbits`, `TimeCountdownLanding`, `TimeCountdownDocking`, `OrbialResearchPartCheck`, `LanderResearchPartCheck`, `PhaseAngleParameter`) without high timewarp.
    - Built `MissionControllerEC.sln` (Debug & Release, 0 errors) and deployed Debug DLL to `GameData\Missioncontroller\Plugins\MissionControllerEC.dll`.

19. **`v3.4.5` Map-View Resource Hotspot Targeting & Thin Extension API (`MC3Api`):**
    - **Resource Discovery & Map Bridge (`API/MC3ResourceCatalog.cs`, `API/MC3ResourceMapBridge.cs`):** Unified cargo/mineable resource discovery via `PartResourceLibrary` + `ResourceMap` (stock `Ore` + modded CRP/Snacks/USI/TAC-LS, filtering out `ElectricCharge`, `IntakeAir`, `SolidFuel`, `Ablator`, etc.) plus M700 scan checks, `OverlayGenerator` inspection, `AbundanceRequest` percentage lookup, and analytic ScaledSpace ray-sphere click conversion.
    - **Map-View & Tracking Station Resource Hotspot (`ResourceHotspotMapController.cs`, `SurfaceRingDrawHelper.cs`, `ScanZoneMapRenderer.cs`):** Compact `ClickThruBlocker` toggle bar (`Mark Resource Spot` / `Clear Resource Spot`) when viewing a scanned body's M700 overlay, one-shot non-drag surface click placement, amber/gold Map-View ring + `[MCE <Resource> Target: <X.X>%]` label with all-body occlusion, `< 100 km` Flight 3D terrain beacon + HUD pointer, and persistent `MCE_RESOURCE_TARGET` save/load in `MissionControllerData`.
    - **Public Extension Hooks (`API/MC3Api.cs`, `API/MC3ApiModels.cs`, `API/MC3TelemetryTracker.cs`):** Zero-overhead hooks for external addons (`MC3-MiningLogistics` in `v3.4.6`) covering `RegisterExtension`, `RegisterMenuButton` (Space Center masthead in `ContractBuilderWindow.cs`), `GetActiveResourceTarget`/`SetResourceTarget`/`ClearResourceTarget`/`OnResourceTargetChanged`, `RegisterModularModule` (integrated into `CC-CustomModularMission.cs`, `CustomContractRegistry.cs`, and `SaveInfo.cs`), `RegisterTargetMarker` (integrated into `MCETargetMarkerRenderer.cs` + `ResourceHotspotMapController.cs` + `ScanZoneMapRenderer.cs`), `OnContractCompletedTelemetry` (craft snapshot, trip duration, resources burned), and `RequestRepairContract` (on-demand `MCE_Repair_Goal` / `MCE_Repair_Station` via `RepairContracts.cs`), plus `#if MC3_DEV` diagnostics in `MC3DevTestWindow.cs`.
    - **Verification:** Added `tests/SelfCheck/ResourceApiTests.cs` (`16/16` passing), verified `MissionControllerEC.sln` Release & Debug builds (`0 errors`), and deployed Debug DLL to `GameData\Missioncontroller\Plugins\MissionControllerEC.dll`.

20. **`v3.4.5` Extensible Finance Ledger, StageRecovery Refund Hook, UI/Dev Polish & Modder SDK (`MC3Api v3.4.5`):**
    - **Extensible Finance Ledger (`API/MC3LedgerService.cs`, `API/MC3Api.cs`, `API/MC3ApiModels.cs`, `MissionControllerEC.cs`, `StageRecoveryEngine.cs`, `RecoveryHistoryUI.cs`):**
      - Bumped `MC3Api.ApiVersion` to `"3.4.5"` and added `RecordLedgerEntry`, `RegisterLedgerTab`, `UnregisterLedgerTab`, `GetRegisteredLedgerTabs`, and `GetLedgerEntries(modIdOrCategory)` returning read-only `MC3LedgerEntry` snapshots.
      - Persisted external entries under `MCE_LEDGER_ENTRIES` (`MissionControllerData.OnSave`/`OnLoad`, capped at 300 entries, revert-safe) with backward-compatible `ModId = "MC3"` / `Category = "StageRecovery"` defaults for legacy `MCE_RECOVERY_HISTORY` entries.
      - Added dynamic P&L filter tabs and Income/Expenses/Net P&L strip to `RecoveryHistoryUI` (rendered only when external tabs or entries exist).
    - **StageRecovery & Stock Recovery Hook (`API/MC3Api.cs`, `API/MC3LedgerService.cs`, `StageRecoveryEngine.cs`, `MissionControllerEC.cs`):**
      - Added `event Action<StageRecoveryRefundInfo> MC3Api.OnStageRecovered` (per-subscriber exception isolation) and `MC3Api.GetRecoveredFundsSince(double startUT)`, fired on positive Career refunds from both `StageRecoveryEngine` and stock `GameEvents.onVesselRecoveryProcessingComplete` (Flight, Space Center, and Tracking Station), persisted under `MCE_RECOVERY_REFUNDS` with legacy StageRecovery history backfill.
    - **UI & `#if MC3_DEV` Polish (`ContractBuilderWindow.cs`, `ContractBuilderVisuals.cs`, `MC3DevFlightHelpers.cs`, `DevTestWindow.cs`, `MC3DevTestWindow.cs`):**
      - Added greyed-out `"Add-Ons"` masthead placeholder button + footer hover tooltip rendering when no external menu buttons are registered.
      - Added `MC3DevFlightHelpers.EaseVesselToSurface` using `pqsController.GetSurfaceHeight`, collider bottom-bounds offset, zeroed rotating-frame velocities, and a short bounce-damping settle guard (wired into `DevTestWindow.LandAt` and `MC3DevTestWindow`).
    - **Modder SDK Docs & Tests (`MC3_API.md`, `tests/SelfCheck/LedgerAndRecoveryApiTests.cs`, `tests/SelfCheck/UiStressTests.cs`):**
      - Added complete `/// <summary>` XML documentation across `MC3Api` and `MC3ApiModels`, created `MC3_API.md` at repo root, and added Ledger/Recovery + UI Stress checks (`22/22` passing in `SelfCheck`).
      - Added UI overflow protection (`RecoveryHistoryUI.cs`, `ContractBuilderWindow.cs`, `StageRecoveryEditorWindow.cs`, `MC3Api.cs`, `MC3LedgerService.cs`): flow-wrapping pill/button rows against `availableWidth` with a 3-row scroll cap, responsive `DrawCustomLedgerList` columns (`ExpandWidth` description + compact mode `< 700f` hiding `ModId`), and one-time `Debug.LogWarning` when >20 external tabs or menu buttons register.
      - Built `MissionControllerEC.sln` in Release & Debug (`0 errors`) and deployed Debug DLL to `GameData\Missioncontroller\Plugins\MissionControllerEC.dll`.

21. **Targeted Repair Contract Outer Title/Briefing Overrides & `MC3ApiModels` Audit (`RepairContracts.cs`, `MC3ApiModels.cs`):**
    - Updated `MCE_Repair_Goal` and `MCE_Repair_Station` (`GenerateTargeted`, `GenerateTargetedStation`, `GetTitle`, `GetDescription`, `GetSynopsys`, `OnLoad`, `OnSave`) to store and persist `customContractTitle` (`customtitle`) and `customContractSynopsis` (`customsynopsis`), overriding the outer contract's `Title`, `Synopsys`, and `Description` when `request.CustomTitle` / `request.CustomSynopsis` are provided (instead of only the inner `RepairPanelPartCheck` parameter title).
    - Audited `MC3MenuButton`, `MC3ModularModule`, `MC3ResourceTarget`, `MC3TargetMarker`, and `MC3LedgerTab` across `ContractBuilderWindow.cs`, `CC-CustomModularMission.cs`, `MCETargetMarkerRenderer.cs`, `ResourceHotspotMapController.cs`, `RecoveryHistoryUI.cs`, and `MC3Api.cs` — confirmed all active fields/callbacks are wired to their intended consumers.
    - Verified `MissionControllerEC.sln` Debug & Release builds (`0 errors`) and `SelfCheck` (`22/22` passed).
22. **Modded Landing Leg Detection in StageRecovery (`StageRecoveryEngine.cs`):**
    - Added shared `CountLandingLegsOnPart(Part)` and `CountLandingLegsOnProtoPart(ProtoPartSnapshot)` helpers used by both `BuildEditorSnapshot` (VAB/SPH planner) and `BuildFlightSnapshot` (flight/unloaded vessels).
    - Counts stock `ModuleWheelBase` (`WheelType.LEG`) as well as modded landing legs/struts (such as `LTR-2 Landing Strut`) using `KSPWheelBase`, `ModuleWheelSuspension`, or `ModuleWheelDeployment` when paired with `PartCategories.Ground` or `"leg"`/`"strut"` in part name/title (excluding motorized rover wheels unless explicitly named as a leg/strut).
    - Verified `MissionControllerEC.sln` Debug & Release builds (`0 errors`) and `SelfCheck` (`22/22` passed).
23. **Pre-Flight/Launch Vessel Recovery Evaluation API (`MC3ApiModels.cs`, `StageRecoveryEngine.cs`, `MC3Api.cs`, `MC3_API.md`, `LedgerAndRecoveryApiTests.cs`):**
    - Added read-only `MC3VesselRecoveryEstimate` (`IsStageRecoveryEnabled`, `TotalStageCount`, `RecoverableStageCount`, `HasAnyRecoverableStage`, `TotalDryHardwareCost`, `EstimatedRecoveredFunds`, `EstimatedRecoveryPercent`).
    - Factored `StageRecoveryEngine.AnalyzeEditorShip` into shared `AnalyzePartTree(...)` and added `EvaluateVesselRecovery(Vessel)` (evaluating loaded vessels dry first and re-evaluating powered-capable stages with a `0.15` landing fuel reserve, with `BuildFlightSnapshot` fallback for unloaded vessels and safe zeroed output when `null` or disabled).
    - Exposed `MC3Api.EvaluateVesselRecovery(Vessel)` with full XML docs and updated `MC3_API.md`.
    - Added `VesselRecoveryEstimate` test case to `tests/SelfCheck/LedgerAndRecoveryApiTests.cs`, ran `SelfCheck` (`23/23` passed), and verified `MissionControllerEC.sln` Debug & Release builds (`0 errors`).
24. **Custom Mission & Modular Builder UI Redesign (`ContractBuilderModularUI.cs`, `ContractBuilderWindow.cs`, `MissionControllerEC.csproj`):**
    - Replaced the `222px` left sidebar with a full-width horizontal template tab bar (`DrawTemplateTabBar`) and expanded the window from `840 × 760` to `940 × 800` (clamped to screen bounds), increasing usable content width from `~560px` to `~880px` and eliminating horizontal clipping.
    - Extracted Modular Custom Mission UI into `ContractBuilderModularUI.cs` (`partial class ContractBuilderWindow`) with a pill filter bar (`All`, `Enabled (N)`, `Core`, `Add-Ons (M)`), `Core Objectives` / `Add-On Objectives` gold group headers, and full-width objective cards (`DrawModularObjectiveCard`) featuring green titles, muted subtitles, and right-aligned `Enable` / `Enabled ✓` and `Configure ▾` / `Hide ▴` buttons.
    - Pinned the Mission Summary, Payout Strip (including `BaseScience` when `> 0`), validation status, and `Request Agency Bids...` action buttons to the bottom of the pane outside `bodyScrollPos` with a `Details ▾` / `Hide ▴` breakdown toggle.
25. **Dossier UI Overhaul, Procedural 2D Icons & 2-Theme Consolidation (`ContractBuilderIcons.cs`, `ContractBuilderWindow.cs`, `ContractBuilderModularUI.cs`, `ContractBuilderVisuals.cs`, `IntergratedSettings.cs`):**
    - Retired `MalkuthOldCrappyUi` save-safely (`UseMalkuthOldCrappyUi` preserved hidden for `persistent.sfs` compatibility and migrated automatically to `AiCodedUi`; all 6 UI windows now standardize on `HighLogic.Skin` with `AiCodedUi` vs `VanillaKspUi`).
    - Created `ContractBuilderIconSet` (`ContractBuilderIcons.cs`) generating theme-adapted `20×20` and `18×18` procedural `Texture2D` icons once per theme in `InitStyles()` and disposing cleanly in `OnDestroy()` (template tabs, masthead controls, all 11 core modular objectives + add-ons, and `Ready` / `Active` / `Warning` status badges).
    - Fixed `DrawWindow` vertical budget (`GUILayout.Height(h)` + `ExpandHeight(true)` on `bodyScrollPos` + fixed swapped `historyUI.Draw` arguments) so the pinned Mission Summary, Payout Strip, `Request Agency Bids...` CTA, and footer never clip off the bottom.
    - Upgraded `AiCodedUi` with bordered 9-slice dark-slate cards, sleek flat buttons, emerald CTA, crimson top-right `X` close button, colored status pills, compact 2-column body/parameter layouts across all template tabs, and scrubbed all UTF-8 mojibake (`â€”`, `â€¢`, `Â°`, `â€“`).
    - Verified `MissionControllerEC.sln` Debug & Release builds (`0 errors`), deployed Debug DLL, and ran `SelfCheck` (`23/23` passed).
26. **Unified Dark Title-Bar Chrome, Finance Ledger KPI Overhaul, Stage Recovery, Revert & Agency Bids UI Polish (`MceUiThemeKit.cs`, `RecoveryHistoryUI.cs`, `StageRecoveryEditorWindow.cs`, `RevertWindow.cs`, `ContractBidWindow.cs`, `ContractBuilderWindow.cs`, `MissionControllerEC.csproj`):**
    - Extracted shared 9-slice bordered panel/button helpers, 28 px dark title-bar frame (`MakeWindowFrameTex` + `DrawTitleBarOverlay` with left-aligned gold title and top-right crimson `X` close button), and procedural pixel primitives into `MceUiThemeKit.cs`.
    - Overhauled `RecoveryHistoryUI.cs` with a 4-card dynamic Top KPI Summary Strip (`Total Credits / Revenue`, `Total Debits / Expenses`, `Net Profit / Loss`, `Recorded Entries`), procedural `16×16` / `18×18` category and row icons, unified `All` + `Stage Recovery` + flow-wrapped `MC3Api` Add-On P&L pills, scannable `wordWrap` transaction rows with right-aligned dates & amounts, and a sleek 1-line footer (`Clear History` two-click confirm + `Close`). Widened `ContractBuilderWindow` standalone Finance Ledger to `1040×680`.
    - Upgraded `StageRecoveryEditorWindow.cs` (`900×680`, preserving existing `RecoveryParachute.png`/`RecoveryPowered.png`/`RecoveryLost.png` artwork while adding procedural `16×16` icons, bordered status pills, and `ExpandHeight` scroll views across Planner, History, Tech & Rules, Guide, and UI Style views), `RevertWindow.cs` (`500px` wide with dark title bar, procedural action/warning icons, bordered tier cards, and themed CTA buttons), and `ContractBidWindow.cs` (`840×640` with dark title bar, 2-column bordered agency bid cards, archetype pills, procedural `16×16`/`18×18` reward/action icons, and emerald `Accept to Active` CTA).
    - Verified `MissionControllerEC.sln` Debug & Release builds (`0 errors`), deployed Debug DLL, and ran `SelfCheck` (`23/23` passed).
27. **Lightweight IMGUI Animations Across All Overhauled Windows (`MceUiThemeKit.cs`, `ContractBuilderVisuals.cs`, `ContractBuilderWindow.cs`, `StageRecoveryEditorWindow.cs`, `RevertWindow.cs`, `ContractBidWindow.cs`):**
    - Added zero-allocation `Time.unscaledTime` animation primitives in `MceUiThemeKit.cs` (`BeginWindowFadeIn`, `DrawMastheadScanline`, `DrawRectBorderGlow`, `DrawAnimatedBar`, `DrawGlowDot`, `DrawGlowRing`, `DrawPulsingIcon`).
    - **Custom Mission Dossier (`ContractBuilderVisuals.cs`, `ContractBuilderWindow.cs`):** Live 3D-occluded orbiting satellite + signal ring and surface landing beacon pulse on planet previews (`DrawAnimatedBodyPreview`), `0.16s` window fade-in, masthead telemetry scanline, and pulsing status icons (`Ready` / `Active`).
    - **Stage Recovery HAB Planner (`StageRecoveryEditorWindow.cs`):** Window fade-in + masthead scanlines across views, smoothly interpolated recovery efficiency bar (`DrawAnimatedBar`), gentle parachute sway (`GUIUtility.RotateAroundPivot`) when `CanAttemptParachute`, and flickering nozzle thruster glow (`DrawGlowDot`) when `CanAttemptPowered`.
    - **Simulation Rollback (`RevertWindow.cs`):** Window fade-in, masthead scanline, rotating/rocking masthead rollback icon with pulsing orbital telemetry ring and orbiting blip, plus breathing border glow (`DrawRectBorderGlow`) on the active surcharge tier card.
    - **Agency Bids (`ContractBidWindow.cs`):** Window fade-in, masthead scanline, plus pulsing `"TOP OFFER"` pill and breathing gold border glow (`DrawRectBorderGlow`) on the highest-value sponsor bid card.
    - Verified `MissionControllerEC.sln` Debug & Release (`Missioncontroller-3.4.0.8RC4.zip`) builds (`0 errors`) and ran `SelfCheck.exe` (`23/23` passed).
28. **Flight Toolbar MCE Operations Hub & Read-Only Active Contracts Reader (`Instructions.cs`, `MissionControllerEC.cs`, `HarmonyRevertPatch.cs`, `ContractBuilderIcons.cs`, `ContractBuilderWindow.cs`, `ContractBuilderFlightReader.cs`, `MissionControllerEC.csproj`):**
    - Replaced the Flight toolbar Revert button (`toolbarControl_MCERevert` / `MCERevert` icon) with the standard MCE toolbar button (`toolbarControl_MCEFlight` / `MCEFlight_Button` using `MCEStockToolbar`), wired to open/close `ContractBuilderWindow` in Flight (Career & Science modes). Updated `HarmonyRevertPatch.TryRedirectToPaidRevert()` to call `RevertWindow.Open(null)` so ESC Pause Menu Revert and post-crash Flight Results Revert continue opening Paid Simulation Revert cleanly.
    - Unlocked `ContractBuilderWindow.Open()` for `GameScenes.FLIGHT` while keeping `CustomContractBase.Generate()` and `ContractBidWindow.Open()` strictly blocked outside `GameScenes.SPACECENTER`.
    - Added procedural `16×16` Green Checkmark (`CheckOk`), Red X (`CheckFail`), and `20×20` `Contracts` / `Revert` icons to `ContractBuilderIconSet`.
    - Added modular `ContractBuilderFlightReader.cs` (`partial class ContractBuilderWindow`): in Flight, hides contract creation tabs and opens directly onto a read-only **Active Contracts Reader** showing all active contracts (`All Active` / `MC3 Contracts`, `Expand All` / `Collapse All`, agency logos, prestige pills, live deadline countdowns, briefing/story toggles, recursive objective trees with Green Checkmarks & Red X icons, and read-only payout summaries) alongside Masthead access to `Filters`, `Ledger`, `What's New`, `Add-Ons` (`MC3Api`), `UI Style...`, and a conditional `Revert Quote...` footer button.
    - Verified `MissionControllerEC.sln` Debug & Release (`Missioncontroller-3.4.0.8RC4.zip`) builds (`0 errors`) and ran `SelfCheck.exe` (`23/23` passed).
29. **Mission Payouts Finance Ledger Tab, Live Contract Payout Tracking & `#if MC3_DEV` Backfill (`API/MC3ContractPayoutTracker.cs`, `API/MC3LedgerService.cs`, `MissionControllerEC.cs`, `PopUpGUI/RecoveryHistoryUI.cs`, `MissionControllerEC.csproj`, `tests/SelfCheck/LedgerAndRecoveryApiTests.cs`):**
    - Subscribed instance-bound `MissionControllerEC` `GameEvents.Contract` hooks (`onAccepted`, `onCompleted`, `onParameterChange`) to log Career `FundsAdvance > 0` (`Contract Advance`), `FundsCompletion > 0` (`Contract Completion`), and `ParameterState.Complete` milestones (`Objective Milestone`) into `MC3LedgerService` under `mission_payouts` (`ModId = "MC3"`), persisting in `MCE_LEDGER_ENTRIES` and feeding into the `All` tab KPI Gross Income / Net Profit totals.
    - Added the **Mission Payouts** tab and matching `16×16` procedural `Texture2D` icon (disposed in `DestroyTextures()`) to `RecoveryHistoryUI.cs`, displaying payout type badge, contract title, UT date, and `+Funds`, with scoped `Clear History` (`ClearMissionPayouts`).
    - Added `#if MC3_DEV` `"Import Finished Contracts"` footer button in `RecoveryHistoryUI.cs` backed by `MC3ContractPayoutTracker.BackfillFinishedContracts()` scanning `ContractSystem.Instance.ContractsFinished` (`Title`, `DateFinished`, `FundsCompletion`, and completed parameter `FundsCompletion > 0`) with `ContractGuid` and `Title + DateFinished` deduplication.
    - Added `Mission Payouts` deduplication & KPI unit test to `tests/SelfCheck/LedgerAndRecoveryApiTests.cs`, verified `MissionControllerEC.sln` Debug & Release builds (`0 errors`), and ran `SelfCheck` (`24/24` passed).
30. **Quickload-Safe Per-Save External Finance Ledger & Automatic One-Time Backfill (`API/MC3LedgerService.cs`, `API/MC3ContractPayoutTracker.cs`, `MissionControllerEC.cs`, `Instructions.cs`, `tests/SelfCheck/LedgerAndRecoveryApiTests.cs`):**
    - Moved `MCE_LEDGER_ENTRIES` and `finishedContractsImported` persistence out of `persistent.sfs` into `saves/<HighLogic.SaveFolder>/MC3_FinanceLedger.cfg` (`MC3_FINANCE_LEDGER` node); `ScenarioModule.OnLoad` merges any legacy `.sfs` `MCE_LEDGER_ENTRIES` (deduplicated by `EntryId`), while `OnSave` no longer writes `MCE_LEDGER_ENTRIES` back to `.sfs`.
    - Added F9 Quickload / flight-revert timeline pruning on load (`UT > Planetarium.GetUniversalTime() + 1.0`).
    - Enabled automatic one-time backfill (`TryAutoBackfillFinishedContracts()` in `MissionControllerEC.Start()` and `Instructions.onContractLoaded()`) once `ContractSystem.Instance != null`, importing `ContractsFinished` into `mission_payouts` (deduplicated by `ContractGuid`), setting `finishedContractsImported = true`, and saving `MC3_FinanceLedger.cfg`.
    - Added external-storage merge & quickload pruning test to `tests/SelfCheck/LedgerAndRecoveryApiTests.cs`, verified Debug & Release builds (`0 errors`), and ran `SelfCheck` (`25/25` passed).

## Next Steps / Backlog
- Live in-game playtest: Minmus Klaw + `RepairMiniGameWindow` + `evaRepairKit` + One-Way Delivery / Crew Rotation + Map-View Resource Hotspot ring (`Mark Resource Spot` / `Clear Resource Spot` in Map View & Tracking Station, plus Flight 3D beacon), plus visual inspection of Flight toolbar MCE button, read-only Active Contracts Reader, and UI animations.
- Update `MissionController3.version`, `WhatsNewWindow.cs`, `ChangeLog.txt`, and `README.md` to `v3.4.5`, then run `buildRelease.bat` for final `v3.4.5` packaging.
- **Future (`v3.4.6`):** Build standalone `MC3-MiningLogistics` in its own repository against `MC3Api`.
