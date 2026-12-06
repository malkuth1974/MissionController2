# Mission Controller 3 (MC3) — Session Handoff

**Last Updated:** Dec 6, 2026  
**Target Version:** `3.4.0.8RC3` (ready for release)

## Current Version & Release Status
- `v3.4.0.8RC2` is live on GitHub and CKAN (PR #11973).
- `v3.4.0.8RC3` implementation, release docs (`README.md`, `ChangeLog.txt`), and `WhatsNewWindow.cs` are complete and verified.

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

## Next Steps / Backlog
- Package `MissionControllerEC\bin\release\Missioncontroller-3.4.0.8RC3.zip` via `buildRelease.bat` and tag/push `v3.4.0.8RC3`.
- **Future idea queued:** Stock KSP 1.12 EVA Repair Kit (`evaRepairKit`) integration & Station Repair tiers (`RepairPanel`).
