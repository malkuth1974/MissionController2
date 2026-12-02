# Mission Controller 2 / 3 (`MissionControllerEC`)

Mission Controller 2 (MC3) is a career and science contract expansion for **Kerbal Space Program** built on top of KSP's contract system. Originally rewritten from classic Mission Controller, it adds custom in-game contract authoring with multi-agency bidding, configurable satellite missions, EVA repair contracts, rover & science expeditions, live stock/mod contract filtering, automatic booster/upper-stage recovery with a VAB/SPH planner, and a paid "Non-Cheat" Revert simulator.

---

## Dependencies & Installation

### Required Dependencies
- **Harmony 2 (`000_Harmony`)** — required by `000_ClickThroughBlocker` (without it, `CTBHarmonyLoader` fails and KSP's Maneuver Mode UI can throw `SoftMasking` / `0Harmony` errors)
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

*Mode note:* MCE runs in **Career** and **Science Sandbox** modes (economy, agency contracts, revert fees, and stage-recovery Fund mechanics apply to Career).

---

## Custom Contracts & Agency Bidding (Space Center)

Click the **MCE** button on the Space Center toolbar to open the **Custom Mission Dossier** (`ContractBuilderWindow`).

### Available Custom Mission Types
- **ComSat:** Launch a satellite matching a specific orbit (Altitude & Inclination) around any stock or modded planetary body, complete with a **Map-View target orbit ring**.
- **Landing / Orbit:** Land on a selected planet/moon or reach orbit and hold for a timed countdown.
- **Space Station:** Build and launch an orbital station with custom crew capacity and docking requirements.
- **Crew Transfer:** Transport Kerbals or up to 6 tourists to an existing orbital Station or Base.
- **Sample Return:** Land on any non-home solid planet or moon in either **Crewed Lander** mode or cheaper **Automated Probe** mode, gather a surface sample (Goo / Science Jr. / EVA report), and return and **recover** the vessel at Kerbin. Transmitting does not count.
- **Resource Supply:** Deliver custom amounts of resources (`LiquidFuel`, `Oxidizer`, `MonoPropellant`, etc.) to an existing Station or Base.
- **Contract Filters Tab:** Toggle Stock KSP, Mission Controller, and other mod contract types live without restarting KSP.

### Step-by-Step Directions
1. Pick a mission tab from the left sidebar (visual card tiles show live status: `ACTIVE`, `QUEUED`, or `DRAFT`).
2. Use a **Quick Preset** or configure your target body (`Select Target Planet`), orbital altitude, inclination, vessel/station target, cargo/crew counts, and mission title/notes.
   - Live target planet & orbit previews update on the right, along with live Station/Base cargo & seat telemetry.
3. Click **Request Agency Bids...** (the Custom Contract window hides automatically while the Agency Bid window is open, and returns when you close it).
4. Compare the incoming **Sponsor Agency Offers**:
   - **Reroll Offers** generates a fresh set of competing sponsors and terms.
   - **Send as Offer (MC)** places your chosen bid into Mission Control's **Available** tab so you can review or accept it later.
   - **Accept to Active** locks it straight into your **Active Contracts** and pays the **Advance** immediately.
   - **`<- Back to Builder`** returns cleanly without submitting anything.

### How Agency Bidding Works
Each time you solicit bids (or reroll), MCE rolls **2 to 5 competing KSP Agencies** (each showing its real agency logo) starting from the **same mission baseline**, then applies distinct sponsor profiles so every offer is a real strategic tradeoff:

| Sponsor Profile | Cash Pay (Funds) | Bonus Science | Reputation | Deadline |
| :--- | :--- | :--- | :--- | :--- |
| **Commercial Capital** | **+32% to +55%** Funds (high advance) | `0` | Lower (`0.45x–0.65x`) | Tighter (`0.65x–0.90x`) |
| **R&D Science Grant** | **-50% to -65%** Funds (low penalty) | **+10 to +16 Sci** (scaled by planet weight) | Moderate (`0.65x–0.85x`) | Relaxed (`1.15x–1.45x`) |
| **Prestige Showcase** | **-38% to -52%** Funds | `0` | **+80% to +130%** Rep | Very Tight (`0.60x–0.85x`) |
| **Balanced Consortium** | Balanced (`0.90x–1.05x`) | **+2 to +4 Sci** (scaled by planet weight) | Balanced (`0.88x–1.08x`) | Standard (`0.90x–1.15x`) |

*One active/offered custom contract of each mission type may be in Mission Control at a time (e.g., one active ComSat mission until it is completed or cancelled).*

---

## Stage Recovery (VAB / SPH Planner & Flight)

MCE automatically detects and recovers discarded boosters and upper stages (`MCEStageRecoveryPatch.cfg` automatically adds `Orbital Auto-Recover` support to uncrewed probe cores).

### VAB / SPH Planner Directions
1. Click the **MCE** toolbar button in the **VAB** or **SPH** to open the **HAB Stage Recovery Planner**.
2. **Ship Separation Stack (Left Column):** Lists each decoupled stage top-to-bottom. Symmetric radial boosters on the same decoupler stage are grouped cleanly into a single card (e.g., `Stage 3 (x4)`) showing combined recovery value. Launch Clamps (`TT18-A Launch Stability Enhancers`) are automatically ignored.
   - Click any stage card to **glow its parts directly on the 3D rocket** (`Green` = Powered SpaceX, `Gold` = Parachute, `Red` = Unrecoverable).
3. **Stage Inspector (Right Column):** Shows what the selected stage currently qualifies for:
   - **Verdict Banner:** Shows active method, per-unit & group net recovery, reliability %, or why the stage is currently lost (with visual status cards for **Parachute**, **Powered SpaceX**, and **Stage Lost**).
   - **Option A — Parachute Recovery:** Checks attached parachute count and estimated touchdown speed $V_t$.
   - **Option B — Powered Landing (SpaceX):** 4-point hardware checklist (**Probe Core**, **Landing Legs**, **Liquid Engine with TWR >= 1.15**, and **Landing Fuel $\Delta v$**).
   - **Itemized Payout & Fees:** Exact per-unit Dry/Fuel value, Transport/Distance, Crew/Manpower, Cleanup/Purge, Refurbishment, and any Re-entry Heat Damage fees.
4. **Top Controls:**
   - **Fuel Reserve Sim (`0%`–`100%`):** Defaults to **`0%`** (accurate for empty parachute stages). Raise it (or click **`10%`/`15%`/`25%`/`50%`**) to simulate leftover landing fuel for SpaceX powered boosters.
   - **Orbital Re-entry Toggle:** Previews orbital de-orbit $\Delta v$ and orbital re-entry heat damage inside the editor.
   - **Tech & Rules...:** Swaps the window inline into your Career Facility & R&D checklist (`<- Back to Planner` returns).
   - **Orbital Auto: ARMED / Off** (shown on probe-equipped stages): Arms the stage's Probe Core to automatically perform a de-orbit burn once separated and unloaded in stable orbit.

### Progression Unlocks (Career Mode)
*(In Sandbox mode, all recovery tiers and max facility bonuses are unlocked automatically.)*

| Recovery Tier | Facility Requirements | R&D Tech Nodes |
| :--- | :--- | :--- |
| **Parachute Recovery** | VAB Lv 2+ & LaunchPad Lv 2+ | `Start`, `Survivability` |
| **Powered Landing (SpaceX)** | Final VAB (Lv 3) & Final LaunchPad (Lv 3) | `Heavy Rocketry`, `Landing`, `Advanced Flight Control` |
| **Orbital Auto-Deorbit** | Tracking Station (Radar) Lv 3 | `Unmanned Tech` + Parachutes or Powered unlocked |
| **Re-entry Thermal Protection (TPS)** | *Optional (reduces heat damage)* | `Composites` **OR** `Heavy Aerodynamics` *(or physical `ModuleAblator` shield)* |
| **Bonus Reliability Tech** | *Improves success %* | `Stability`, `Flight Control`, `Adv. Rocketry`, `Adv. Landing`, `Heavy Landing`, `Heavier Rocketry`, `Unmanned Tech`, `Specialized Control` |

### How the Stage Recovery Math Works

#### 1. Parachute Speed & Qualification
- **Chute Capacity per Parachute:** Based on part mass and deployed drag ($\ge 0.4\text{ t}$ minimum per chute).
- **Estimated Touchdown Speed:**
  $$V_t = 7.0 \times \sqrt{\frac{\text{Total Stage Mass (t)}}{\text{Total Chute Capacity (t)}}}$$
- **Survival Threshold:** $V_t \le 11.5\text{ m/s}$ to be recoverable ($\le 7.5\text{ m/s}$ gives maximum parachute reliability).

#### 2. Powered Landing (SpaceX) Qualification
- Must have an uncrewed **Probe Core**, at least **1 Landing Leg**, and at least **1 throttleable liquid engine**.
- **Landing TWR:** Must be $\ge 1.15$ at simulated landing mass.
- **Required Fuel $\Delta v$:**
  - **Suborbital drop:** $\ge 300\text{ m/s}$ remaining.
  - **Orbital Auto-Deorbit:** Vis-viva $\text{De-orbit }\Delta v$ (to lower periapsis into atmosphere) $+\;350\text{ m/s}$ landing reserve.
- *Priority:* If a stage qualifies for **both** methods, MCE automatically chooses **Powered Landing** (higher reliability and lower fees).

#### 3. Success Probability (Reliability RNG)
Re-entry heat never causes extra RNG burnup destruction — reliability RNG strictly models touchdown/chute execution:
- **Parachutes (`15%–84%`):**
  - Base `60%` (scales down toward `15%` as $V_t$ climbs from `7.5` to `11.5 m/s`)
  - $+5\%$ at VAB Lv2, $+10\%$ at VAB Lv3
  - $+1.5\%$ per Bonus Tech node unlocked (up to $+12\%$)
- **Powered Landing (`82%–95%`):**
  - Base `82%`
  - Up to $+4\%$ for excess TWR above `1.15` + up to $+3\%$ for excess $\Delta v$
  - $+0.75\%$ per Bonus Tech node unlocked (up to $+6\%$)
- **If the recovery roll fails:** Stage is destroyed on impact; if **Range Cleanup Fee** is enabled in Difficulty Settings, you are charged $\min(\$2{,}500,\;5\%\text{ of Gross Value})$.

#### 4. Payouts, Fees & Re-entry Heat Damage
$$\text{Net Refund} = \max\big(0,\; \text{Round}(\text{Gross Value}) - \text{Total Fees}\big)$$
Where $\text{Gross Value} = \text{Dry Stage Cost} + \text{Remaining Fuel Value}$ (`LaunchClamp` pad supports excluded), and distance factor scales from KSC up to a **25% cap at 4,000+ km**:

| Fee Line Item | Parachute Recovery | Powered Landing (SpaceX) |
| :--- | :--- | :--- |
| **Transport & Distance** | $\text{Gross} \times (8\% + \text{dist} \times 0.70) + \text{Mass(t)} \times \$35$ | $\text{Gross} \times (3\% + \text{dist} \times 0.35) + \text{Mass(t)} \times \$20$ |
| **Crew / Manpower** | $(\$450 + \text{Parts} \times \$35) \times \text{VAB Discount}$ | $(\$300 + \text{Parts} \times \$20) \times \text{VAB Discount}$ |
| **Cleanup / Safety** | $4\%\text{ of Dry Cost} + \text{Chutes} \times \$160$ | $\$220 + 1.5\%\text{ of Dry Cost}$ |
| **Refurbishment** | $13\%\text{ of Dry Cost} \times \text{VAB Discount}$ | $8\%\text{ of Dry Cost} \times \text{VAB Discount}$ |

*(VAB Discount: `8%` off at VAB Lv2 for chutes/manpower; `15%` off at VAB Lv3.)*

**Re-entry Heat Damage (`ThermalDamageFee`, % of Dry Cost):**
- **Normal Booster Drop** (`< 1,250 m/s` and Apoapsis `< 90 km`): **`0%`** (`$0`).
- **Hot Suborbital** (`1,250–1,799 m/s` or Apoapsis `>= 90 km`): **`20%`** unshielded → **`5%`** with TPS Tech (`Composites` or `Heavy Aerodynamics`) or a physical Heat Shield.
- **Orbital Re-entry** (`>= 1,800 m/s`, Orbital Auto-Deorbit, or VAB Orbital preview): **`40%`** unshielded → **`10%`** with TPS Tech or a physical Heat Shield.

### What Happens to Upper Stages in Flight?
- **Stable Orbit (`Pe >= atmosphere`) & NOT Armed:** Untouched — stays safely in orbit as normal KSP vessel/debris (no loss, no payout).
- **Stable Orbit & `Orbital Auto-Recover` ARMED:** Once you move out of physics range, MCE checks unlocks, probe core, fuel $\Delta v$, and landing gear. If everything passes, it settles recovery automatically and removes the stage; if anything is missing, it **aborts safely**, disarms the probe core, leaves the stage in orbit, and sends an orange warning message.
- **Suborbital or Manually De-orbited (`Pe < atmosphere`):** Automatically picked up when the unloaded stage hits KSP's atmospheric cutoff (`~23 km`)—does **not** require `Orbital Auto-Recover` to be armed, and applies the **Hot Suborbital (`20%/5%`)** or **Orbital (`40%/10%`)** heat damage rate based on actual arrival speed!

---

## Satellite Contracts & `MC Satellite Panel`

1. Attach any Probe Core (stock or MCE) to your craft. On Communications and Navigation contracts, bringing a **Repair Panel** or **Small Repair Panel** is an optional bonus objective (`+8,000` base Funds when `Advanced Construction` is unlocked).
2. Right-click your probe core in the **VAB/SPH** or on the pad before launch and toggle **MC Satellite Panel**.
3. Click **Match** next to your active contract to sync the required **Satellite Type** and **Frequency** automatically (or configure manually).
   - **Important:** **Satellite Type locks at liftoff**; **Frequency** can still be tuned in Flight (essential for Ground Station locks and 6-Satellite Networks).
4. Reach the target orbit (`READY` turns green), acquire **Ground Station Lock** if required, and click **Transmit Data** (`1 shot` per probe core).

---

## Repair, Research & Rover Contracts

- **EVA Satellite & Station Repair:** Vessels built with a **Repair Panel** or **Small Repair Panel** can generate Repair Contracts. Rendezvous, EVA an **Engineer** close to the panel, right-click it to open the Repair UI, run **Test System**, and click **Repair**.
- **Orbital & Lander Research:** Attach the MCE **Ionization Scanner** or **Mass Spectrometry** science part, reach the target orbit or surface body (off-world bodies for landers), and run the scan for the required duration.
- **Rover & Early Campaign Contracts:** Drive rovers to generated planetary dry-land waypoints, or complete early-career biome milestones.

---

## Flight — Paid "Non-Cheat" Revert (`MCERevert`)

Click the **Revert (`$`)** toolbar button in Flight to preview an itemized simulation-rollback quote before reverting to your **Launch Facility (`VAB` or `SPH`)** or **Launchpad / Runway**:
- Automatically detects whether your vessel launched from the **VAB** or **SPH** and offers the matching **Revert to VAB / SPH** plus **Revert to Launchpad / Runway** options.
- **Prelaunch / Science Mode:** Free (`$0`).
- **In Flight (Career):** Base simulation % of total vessel value plus altitude & orbital surcharge tiers (`+5%` Low Altitude, `+10%` High Altitude above `10 km`, `+15%` Orbit), showing your current Funds and post-revert balance preview cleanly before confirming.

---

## Difficulty Settings

Open KSP **Settings -> Difficulty Options** and inspect the **MissionControllerEC** tabs to customize:
- Individual contract category toggles (Repair, Rover, Satellite, Early Contracts, Civilian, Custom Contracts) & live Contract Filters
- Payout multipliers, orbital tolerances, and max simultaneous contracts
- Non-Cheat Revert % fee
- Stage Recovery toggle, range cleanup fees, and failure mail alerts
