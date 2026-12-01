# Mission Controller 2 / 3 (`MissionControllerEC`)

Mission Controller 2 (MC3) is a career and science contract expansion for **Kerbal Space Program** built on top of KSP's contract system. Originally rewritten from the classic Mission Controller, it adds custom in-game contract authoring, configurable satellite missions, EVA repair contracts, rover & science contracts, live stock/mod contract filtering, automatic stage recovery, and a paid "Non-Cheat" Revert system.

---

## Dependencies & Installation

### Required Dependencies
- **ClickThroughBlocker** (`000_ClickThroughBlocker`)
- **ToolbarControl** (`001_ToolbarControl`)
- **SpaceTuxLibrary** (`SpaceTuxLibrary`)
- **ModuleManager**

### Optional
- **Kerbal Alarm Clock (KAC)** — automatically creates alarms for orbital research & timed countdown objectives when installed (falls back to built-in timers if not present).

### Install / Upgrade Steps
1. Delete any existing `GameData/Missioncontroller` (or older `MissionControllerEC`) folder first for a clean install.
2. Copy the `Missioncontroller` folder into your `<KSP>/GameData/` directory.
3. If upgrading an existing Career save, refresh offered contracts once in-game:
   - Press `Alt + F12` -> **Contracts** -> **Tools** -> **Clear Current Contracts**.

---

## How to Use Mission Controller

MCE only runs in **Career** and **Science Sandbox** modes (most economy/revert/stage-recovery Fund mechanics apply to Career).

### 1. Space Center — Custom Contract Builder & Contract Filters
Click the **MCE** button on the Space Center toolbar to open the **Contract Builder** window:
- **Custom Contract Tabs (`ComSat`, `Landing / Orbit`, `Space Station`, `Crew Transfer`, `Supply`):** Configure custom targets (including any stock or modded planetary bodies), orbital altitudes, crew/tourist counts, resource amounts, titles, and descriptions, then submit them into KSP's Mission Control offer pool.
- **Contract Filters Tab:** Enable or disable Stock KSP, Mission Controller, and other mod contract types live without restarting KSP to keep Mission Control clutter-free.

### 2. VAB / SPH — Stage Recovery Planner & Booster Recovery
MCE can automatically recover discarded boosters and stages by parachute or powered landing (`MCEStageRecoveryPatch.cfg` automatically tags uncrewed command parts):
- Click the **MCE** toolbar button in the **VAB** or **SPH** to open the **Stage Recovery Planner**.
- Inspect each stage's estimated dry/fuel mass, parachute capacity, powered-landing thrust/delta-V readiness, simulated remaining fuel %, and **Career Progression** unlock requirements (VAB, Launch Pad, Tracking Station, and tech nodes).
- *Note:* In Flight, you can optionally charge a small cleanup fee or receive mail notifications when discarded stages fail recovery (configurable in Settings).

### 3. Satellite Contracts & `MC Satellite Panel`
Satellite missions generate Communications, Weather, Navigational, Research, and 6-Satellite Network contracts:
1. Build your craft with a probe core (Stock probe cores and MCE cores both work). On Communications/Navigation contracts, bringing a **Repair Panel** or **Small Repair Panel** is an **optional bonus objective** for extra Funds (when Advanced Construction is unlocked).
2. Right-click your probe core in the **VAB/SPH** (or on the launch pad before liftoff) and toggle **MC Satellite Panel** (`Open`).
3. Under **Active Satellite Contract Targets**, click **Match** next to your contract to automatically sync the required **Satellite Type** and **Frequency** (or set them manually).
   - **Important:** **Satellite Type locks at liftoff**, while **Frequency** can still be tuned in Flight (essential for Ground Station lock and 6-Satellite Network contracts).
4. Launch into the contract's target orbit (`READY` appears in green once orbital/body checks pass).
5. If the contract requires a **Ground Station Line-of-Sight**, watch **Ground Station Lock** until it reads `Locked` (otherwise it displays `Not Needed`).
6. Click **Transmit Data** once in orbit (`1 shot` per probe core — mismatched transmissions lock that core out).

### 4. Repair, Research & Rover Contracts
- **Satellite & Station EVA Repair Contracts:** Vessels launched with a **Repair Panel** or **Small Repair Panel** can later generate Repair Contracts. Rendezvous with the target craft, EVA an **Engineer** Kerbal close to the panel, right-click it to open the panel UI, run **Test System**, and click **Repair**.
- **Orbital & Lander Research:** Attach the MCE **Ionization Scanner** (orbital scan) or **Mass Spectrometry** lander part, reach the target orbit or surface, and activate the scan for the required duration.
- **Rover & Early Campaign Contracts:** Rovers visit target waypoints on planetary surfaces; Early Campaign biome contracts provide early-game Career payouts.

### 5. Flight — Paid "Non-Cheat" Revert (`MCERevert`)
In Flight, click the **Revert (`$`)** toolbar button to open the **Mission Controller Revert** window:
- Displays an itemized revert quote before reverting to **VAB** or **SPH**:
  - **Prelaunch / Science Mode:** Free (`$0`).
  - **In Flight / High Altitude / Orbit (Career):** Base simulation % of total vessel cost plus altitude/orbit surcharges.
- Available Funds and an itemized post-revert receipt message in your KSP inbox keep everything transparent.

### 6. Difficulty & Customization Settings
Open KSP **Settings -> Difficulty Options** and check the **MissionControllerEC** sections:
- Toggle individual MCE contract categories (Repair, Rover, Satellite, Early Contracts, Civilian, etc.).
- Tune payouts, orbit/inclination/eccentricity tolerances, max simultaneous Satellite/Science contracts, Non-Cheat Revert % fee, and Stage Recovery behavior.
