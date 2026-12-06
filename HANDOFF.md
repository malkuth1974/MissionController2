# Mission Controller 3 (MC3) — Session Handoff

**Last Updated:** Dec 6, 2026  
**Target Version:** `3.4.0.8RC3` (prep)

## Current Version & Release Status
- `v3.4.0.8RC2` is live on GitHub and CKAN (PR #11973).
- Currently preparing `v3.4.0.8RC3`.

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

## Next Steps / Backlog
- Update `MissionController3.version`, `ChangeLog.txt`, and `README.md` for `v3.4.0.8RC3` and cut Release build.
- **Future idea queued:** Stock KSP 1.12 EVA Repair Kit (`evaRepairKit`) integration & Station Repair tiers (`RepairPanel`).
