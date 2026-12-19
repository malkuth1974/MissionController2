<p>
  <a href="https://github.com/malkuth1974/MissionController2"><img src="docs/images/ckan_badge.png" alt="Available on CKAN" height="28"></a>
  <a href="https://github.com/malkuth1974/MissionController2/releases"><img src="docs/images/github_badge.png" alt="MCE3 on GitHub" height="28"></a>
  <a href="https://github.com/malkuth1974/MissionController2/issues"><img src="docs/images/bugs_badge.png" alt="Report Bugs - Include KSP.log" height="28"></a>
  <a href="https://github.com/malkuth1974/MissionController2/blob/master/LICENSE.md"><img src="docs/images/license_badge.png" alt="Source and License - GPL-3.0" height="28"></a>
</p>

![Mission Controller 3 Banner](docs/images/mce3_banner.jpg)

# Mission Controller 3 (`MissionControllerEC`)

**Mission Controller 3 (MC3)** is a career, science, and stage-recovery expansion for **Kerbal Space Program 1.12.5 and KSP 1.13.0 Retooled**. Built on top of KSP's stock contract system, it lets you design custom missions—including a **Modular Mix-and-Match** builder—and put them out for competing KSP agencies to bid on. It also features a full **Stage Recovery** suite (parachute and SpaceX-style powered booster landings, orbital auto-deorbit, a live VAB/SPH HAB Planner with 3D part highlighting, and a Career Savings & Mission Payouts Ledger), **Constellation Phasing**, **Kessler Orbital Debris Cleanup**, **Universal Target Markers**, **Interactive Research Scan Zones**, a **Flight Command Active Contracts Reader**, live stock/mod contract filtering, and a paid "Non-Cheat" Revert simulator.

> **Author's Note on Coding & AI (Malkuth):**  
> Mission Controller Extended 2 was originally 100% coded by me after KSP contracts came out (with a few helping hands along the way)—and if any real programmer ever looked at the old source code, they could tell right away I was an amateur who learned C# from forum posts and YouTube videos. The core of the mod is still that original MCE foundation; I just used modern AI tools to help clean up the rough edges and build out the newer, more complex systems I couldn't figure out on my own.
>
> I know people have mixed feelings about AI in coding, and honestly, I get it: if you blindly generate code without understanding or testing it, it can make a real mess. For me, though, 100% of the vision, design, and mechanics still come straight from me: I come up with every feature, review every change, catch and fix the bad ones, and playtest everything in real Career saves—checking logs and edge cases—until it feels right in-game. Having AI as a coding partner just helps me untangle my old spaghetti code, navigate KSP's quirks, and bring ideas to life that used to be out of reach, all while keeping the full source open on GitHub alongside the great community dependencies MCE relies on.
>
> Like it or not, AI-assisted coding is part of the future. Should it replace the creator? Hell no. Help the creator? Hell yes.

---

## Dependencies & Installation

### Required Dependencies
- **Harmony 2 (`000_Harmony`)** — required by Mission Controller 3 and `000_ClickThroughBlocker`
- **ClickThroughBlocker (`000_ClickThroughBlocker`)**
- **ToolbarControl (`001_ToolbarControl`)**
- **SpaceTuxLibrary (`SpaceTuxLibrary`)**
- **ModuleManager**

### Optional
- **Kerbal Alarm Clock (KAC)** — automatically sets alarms for orbital research and timed countdown objectives when installed. When KAC is not installed, MCE automatically falls back to **Stock KSP 1.12 Alarm Clock** with 1-day contract deadline warnings.

### Install / Upgrade Steps
1. Delete any existing `GameData/Missioncontroller` (or older `MissionControllerEC`) folder first for a clean install.
2. Copy the `Missioncontroller` folder into your `<KSP>/GameData/` directory.
3. If upgrading an existing Career save, refresh offered contracts once in-game:
   - Press `Alt + F12` -> **Contracts** -> **Tools** -> **Clear Current Contracts**.

*Mode note:* MCE works in both **Career** and **Science Sandbox** modes (cash payouts, agency bidding, revert fees, and stage recovery refunds apply to Career). When updating to a new release, a once-per-update **"What's New"** summary pops up on your first Space Center visit (and can be re-opened anytime from the Space Center MCE header).

> **Author's Note on Dependencies & Special Thanks to LinuxGuruGamer (Malkuth):**  
> A huge shoutout and thank you has to go to **LinuxGuruGamer** for keeping *Mission Controller 2* alive, updated, and maintained for the KSP community while I was away—and for fixing plenty of bugs along the way. On top of watching over MCE, his core modding libraries (**ToolbarControl**, **ClickThroughBlocker**, and **SpaceTuxLibrary**) are what actually made most of the modern UI upgrades in MCE3 possible in the first place.
>
> Big thanks also go out to **pardeike** for **Harmony** and **sarbian** for **ModuleManager**—without the rock-solid foundation these community tools provide, half the features in MCE3 wouldn't exist.

---

## Custom Contracts & Agency Bidding (Space Center)

> **Author's Note on Custom Contracts & Agency Bidding (Malkuth):**  
> When stock contracts first arrived in **KSP 0.24**, the original *Mission Controller* was pretty much done, so I started rebuilding from scratch with MCE. **Arsonide** beat me to the punch with *Fine Print*—so good that Squad hired him as a dev and folded his work straight into stock KSP—and soon after, **nightingale** dropped *Contract Configurator*, an absolute modding-god toolkit that let creators build incredible contracts from `.cfg` files.
>
> With MCE3 (funny how MCE2 grew into MCE3), I wanted to take the opposite, in-game approach: letting players roleplay running their own space agency by building custom contracts right inside KSP—no external `.cfg` files or text editors needed—and weighing competing sponsor offers in the **Custom Mission Dossier**.
>
> It's still limited compared to *Contract Configurator* and won't let you build contracts as deep as CC can, but it's good enough for me—and having modern AI tools to help bounce ideas off of and handle the heavy UI lifting finally let me expand that old push-button concept into the system I always pictured.

Click the **MCE** button on the Space Center toolbar to open the **Custom Mission Dossier**.

### What Missions Can You Build?
- **ComSat:** Launch a satellite into a specific orbit (Altitude & Inclination) around any stock or modded planet/moon, complete with a **Map-View target orbit ring**, optional **2–15 day ComSat hold timers**, and **Constellation Phasing** support.
- **Landing / Orbit:** Land on a selected planet/moon or hold orbit for a timed countdown. (Kerbin missions can also earn optional Suborbital, Orbit, and High Orbit bonus payouts.)
- **Space Station (New Station or Expand Existing):** Build and launch a brand-new orbital station with custom crew capacity and docking requirements (extra crew seats earn an over-capacity bonus), **or** switch to **Expand Existing Station (`Add-On` mode)** to launch and dock new modules onto a station already in orbit—reliably tracking your station's structure even as ships dock and undock.
- **Crew Transfer:** Fly Kerbals—or up to 6 tourists—to an existing orbital Station or Base.
- **Sample Return:** Land on any non-home solid planet or moon in either **Crewed Lander** mode or cheaper **Automated Probe** mode, gather a surface sample (Goo / Science Jr. / EVA report), and **recover** the craft back at Kerbin. (Transmitting does not count.)
- **Resource Supply:** Deliver custom amounts of fuel or resources (`LiquidFuel`, `Oxidizer`, `MonoPropellant`, etc.) to an existing Station or Base.
- **Modular Mission:** Build your own custom contract from scratch by mixing and matching MCE and stock KSP objectives on one screen—see the dedicated **Modular Custom Mission** section below!

At the top-right of the window, you also have quick buttons for:
- **Filters:** Turn Stock KSP, Mission Controller, and other mod contract types on or off live without restarting KSP.
- **Ledger:** View your Career **Stage Recovery History**, **Mission Payouts**, and net launch/recovery numbers.
- **Add-Ons:** Quick-access menu for compatible companion expansions.
- **What's New:** Re-read the latest release highlights anytime.

![All-Mod Contract Filters](docs/images/contract_filters.jpg)

### How to Send a Custom Mission
1. Pick a mission type from the left sidebar (cards show whether that type is `READY`, `OFFERED IN MC`, `ACTIVE IN MC`, or `TECH LOCKED`).
2. Use a **Quick Preset** or pick your target planet, orbit, crew/cargo, and title. Live planet/orbit previews and Station/Base telemetry update on the right.
3. Click **Request Agency Bids...** to see what KSP's agencies are willing to pay.
4. Pick an offer:
   - **Send as Offer (MC)** puts the contract into Mission Control's **Available** tab so you can accept it later.
   - **Accept to Active** starts the contract immediately and pays out the **Advance** right away.

### How Agency Bidding Works (In Plain English)
Every KSP day, MCE generates **2 to 5 competing agency offers** for your mission (locked for that day so you can't endlessly reroll for free money). All offers start from the same baseline mission value, then each agency puts its own spin on the deal:

- **Commercial Capital:** Pays the **most cash** (roughly a third to half more Funds than baseline, with a big upfront advance), gives **no Science**, lower Reputation, and a **tighter deadline**. Great when you just need Funds fast.
- **R&D Science Grant:** Pays **about half the normal cash**, but throws in **bonus Science** (scaled to how hard the planet is to reach) and gives you a **more relaxed deadline**. Great early in Career when you need tech nodes.
- **Prestige Showcase:** Pays **less cash** and **no Science**, on a **tight deadline**, in exchange for **roughly double the Reputation**. Great for pushing your space program's reputation bar.
- **Balanced Consortium:** A middle-of-the-road deal—standard cash, a **small Science bonus**, normal Reputation, and a normal deadline.

*Note: You can have one custom contract of each mission type active or offered in Mission Control at a time.*

---

## Modular Custom Mission (Mix-and-Match Builder)

![Modular Custom Mission Builder](docs/images/modular_mission_builder.jpg)

Want to invent your own mission instead of picking a fixed template? The **Modular** tab in the Custom Mission Dossier lets you assemble a one-of-a-kind contract from scratch—combining **both MCE and stock KSP objectives** on a single screen, then putting the whole package out for competing **Agency Bids**.

### 1. Pick Your Destination & Flight Profile
Choose any stock or modded planet/moon and one of four flight profiles:
- **Flyby:** Thread the needle past a planet or moon between your safe minimum altitude and Max Flyby altitude.
- **Orbit:** Reach a stable orbit around the target body (with live planet & orbit preview).
- **Landing:** Touch down safely on any solid-surface body.
- **Landing + Return:** Land on the target body and bring your craft or samples back home to Kerbin.

### 2. Mix & Match 1 to 4 Objectives
Combine up to **4 objectives** in a single mission (incompatible combos are automatically grayed out so you can't build an impossible contract):
- **Orbit Hold Timer:** Stay in orbit for `6h` to `3 days`.
- **Satellite Spec & Frequency Lock:** Equip an `MC Satellite Panel` probe core, match the required Type & Frequency, and transmit.
- **Orbital Docking (Existing Target or 2-Launch Rendezvous):** Dock with an existing in-flight Station/Base, **or** pick **2-Launch Rendezvous** (Gemini-style) to launch two separate rockets after accepting the contract and dock them in orbit—great early in Career before you have a station! *(Requires a Docking Port unlocked in R&D, and warns if RCS thrusters aren't unlocked yet.)*
- **Stock Science (`Stock Sci`):** Run any stock KSP science experiment (Space in Flyby/Orbit, Surface on Landing—transmit or recover).
- **MCE Science & Sample Return:** Run an **Ionization Scan**, **Mass Spec Scan**, or **Sample Return** (must be recovered at Kerbin).
- **Crew, Tourists, or Uncrewed Probe:** Require an uncrewed probe (`0` crew), `1–6` Kerbals, or `1–6` VIP Tourists with a safe return home.
- **Plant a Flag (Stock):** Plant a flag on any non-home solid body.
- **Return Home (Land & Recover on Kerbin):** Add a safe return-to-Kerbin requirement to any **Flyby**, **Orbit**, or **Landing** mission (great for Apollo 8–style lunar orbit/flyby returns!).
- **EVA Attach Part (Stock):** Pick any existing orbiting satellite, probe, or station and EVA-attach a part (solar panel, antenna, radiator, battery, thermometer) using an Engineer.
- **Optional Repair Panel Bonus:** Bring an MCE Repair Panel for bonus cash when unlocked.

![2-Launch Orbital Docking Rendezvous](docs/images/two_launch_docking.jpg)

### 3. Add Challenge Modifiers & Save Your Own Presets
- **Challenge Modifiers:** Crank up the difficulty—and the payout—with **Tight Orbit Tolerance** (`+25%` Funds/Rep), **Rush Deadline** (`+20%` Funds/Rep in half the time), or **Over-Capacity Bonus** for bringing extra crew seats.
- **Reusable User Presets:** Save your favorite custom mission setups right to `GameData/Missioncontroller/PluginData/ModularMissionPresets.cfg` and reload them anytime.
- **Built-In Player Guide:** Click **`How It Works / Guide...`** inside the Modular tab anytime for a quick in-game reference.

---

## NEW in v3.4.5: Modern UI, Flight Command, Station Expansion & Mission Payouts

- **Dual-Theme Modern UI & Tooltips:** Clean, unified window chrome with two selectable themes (**MC3 Modern** and **Classic Dark**), crisp custom icons across tabs and objective cards, subtle animations, and non-blocking hover tooltips.
- **Flight Command (Active Contracts Reader) & Add-Ons Menu:** Click the **MCE** toolbar button in Flight to open a read-only **Active Contracts Reader** showing all active contracts, live deadline countdowns, checkmarks for completed objectives, and a quick **Revert Quote** button—plus an **Add-Ons** extension menu for companion mods.
- **Expand Existing Station (`Add-On` Mode):** Launch new crew, lab, or power modules to expand an existing orbital station, with structural anchor tracking that stays locked onto the right station through docking and undocking.
- **Quickload-Safe Mission Payouts Ledger & Companion Mod Support:** The Career Ledger now includes a **Mission Payouts** tab that automatically tracks contract advances, objective milestones, and completions in a dedicated per-save ledger file that stays accurate across quickloads and reverts, alongside new extension hooks for companion expansions.

---

## NEW in v3.4.0.8RC3 / RC4: Guided Missions, EVA Repairs & Paid Revert

### EVA Repair Kits, Native Repair Window & Klaw Support (RC4)
![EVA Satellite Repair with Klaw](docs/images/satellite_repair_klaw.jpg)

- **Stock EVA Repair Kit Integration:** Satellite and Station Repair contracts now use KSP 1.12's **EVA Repair Kit**—pack at least 1 kit in your Engineer's inventory before heading out on EVA.
- **Native Repair Panel Window:** Replaced the legacy Repair Panel popup with a clean native in-game diagnostics window styled to match all 3 MC3 UI themes.
- **Klaw & Relay Hardening:** Repair contracts reliably track the target Repair Panel even after grabbing a satellite with a Klaw or docking, and **Relay** satellites now qualify for repair missions too.
- **Paid Revert Interception:** Clicking **Revert Flight** from KSP's pause menu or post-crash summary screen now routes straight into MC3's Paid Simulation Revert window in Career and Science modes.
- **Custom Tech Tree Support:** Automatically recognizes unlocked capabilities (parachutes, landing legs, probes, rovers, solar panels, docking ports, and repair panels) when playing with overhaul tech trees that rename stock nodes.

### Constellation Phasing
![Constellation Phasing Map View](docs/images/constellation_phase_map.jpg)

Build properly spaced multi-satellite networks (`180°`, `120°`, or `90°` angular separation) in nearly circular orbits:
- **Map-View Ghost Slot, Tolerance Wedge & Clock Hands:** Shows your target ghost slot, `±6°` Tolerance Wedge, and live orbital clock hands directly in Map View.
- **Period Match & Stabilization Lock:** Match the anchor satellite's orbital period within `±0.5%` and hold position for a 15-minute stabilization lock. Available both as procedural contracts and inside the ComSat / Modular Mission builders.

![Constellation Phase Locked](docs/images/constellation_phase_locked.jpg)

### Kessler Orbital Debris Cleanup
![Kessler Debris Cleanup](docs/images/kessler_debris_cleanup.jpg)

Clean up real orbital junk from your own Career save (orbital debris weighing `0.5t` or more around Kerbin, Mun, or Minmus):
- **Klaw-Safe Tracking:** Keeps tracking the debris reliably even after grabbing and releasing it with a Klaw.
- **Flexible Disposal:** Complete contracts either by de-orbiting debris for burn-up/impact or by bringing it down intact with **Stage Recovery** salvage.

![Kessler Debris Approach](docs/images/kessler_debris_approach.jpg)

### Universal Target Markers & Active Target HUD
![Kessler Debris Flight Marker](docs/images/kessler_debris_flight_marker.jpg)

Never lose track of a contract target in space or on EVA:
- **Map-View Reticles & 3D Flight/EVA Markers:** Displays target reticles, Map-View debris orbit rings, 3D diamonds, and **off-screen directional edge arrows** across target contracts.
- **Active Target HUD:** Optional cyan navigation pointer for any vessel or target you select in Flight.

### Interactive Orbital & Surface Scan Zones
![Orbital Scan Zone Map View](docs/images/orbital_scan_zone_map.jpg)

- **Orbital Ionization Scan:** Renders a live `±15°` (`30°` total) true-anomaly Green Scan Zone arc in Map View—fly into the zone and hold inside it while the countdown ticks (pauses outside the zone and auto-resumes on re-entry across multiple orbital passes).
- **Surface Ground Scan:** Generates slope-checked (`< 15°`), ocean-free landing circles (`250 m–500 m`) with Map-View crosshairs and Flight/EVA 3D beacons when within `100 km`.

![Orbital Scan Zone Active](docs/images/orbital_scan_zone_active.jpg)

---

## Stage Recovery (VAB / SPH Planner & Flight)

> **Author's Note on Stage Recovery & the HAB Planner (Malkuth):**  
> Stage recovery in KSP goes all the way back to the original Mission Controller days in 2013 before stock KSP even had contracts or missions—built on the original foundation created by nobody44 and expanded alongside NathanKell, who helped write the early recycling and recovery code (and if he still remembers our old email threads, he'd definitely vouch for how terrible at math and coding I am!). Those early ideas were later carried forward by standalone mods like magico13's StageRecovery and DebRefund, and bringing that legacy back to where it all started—Mission Controller—with a full VAB/SPH recovery planner, SpaceX-style powered landings, and a Career savings ledger is something I've wanted to do for years.

MCE automatically recovers discarded boosters and upper stages—just like real-world reusable rockets. A built-in ModuleManager patch automatically adds `Orbital Auto-Recover` support to uncrewed probe cores.

### Using the VAB / SPH Recovery Planner

![HAB Stage Recovery Planner in the VAB](docs/images/stage_recovery_planner.jpg)

1. Click the **MCE** button in the **VAB** or **SPH** to open the **HAB Stage Recovery Planner**.
2. **Left Column (Your Stages):** Shows each decoupled stage from top to bottom. Radial boosters on the same decoupler are grouped together (e.g., `Stage 3 (x4)`) with their combined refund value. Launch clamps are automatically ignored.
   - Click any stage card to **highlight its parts right on your rocket**: **Green** = Powered SpaceX landing, **Gold** = Parachute landing, **Red** = Lost.
3. **Right Column (Stage Inspector):** Shows whether the stage will survive, how it will land, your estimated reliability %, and a full itemized receipt (part value, fuel left, transport, crew, refurbishment, and re-entry heat fees).
4. **Top Controls:**
   - **Fuel Reserve Sim (`0%`–`100%`):** Defaults to `0%` for empty parachute boosters. Bump it to `10%`–`25%` to see if your SpaceX booster has enough fuel left to land.
   - **Orbital Re-entry Toggle:** Previews the extra fuel and heat-damage cost if the stage is coming down from orbit.
   - **History... / Tech & Rules... / Guide...:** Open your Career Recovery Ledger, check your KSP Facility & R&D unlock checklist, or read the built-in Stage Recovery Player Guide (`<- Back to Planner` returns).
   - **Orbital Auto: ARMED / Off:** Arms a probe-equipped upper stage to automatically de-orbit and recover itself once you separate from it in orbit.

### Career Unlocks
*(In Sandbox mode, everything is unlocked from the start.)*

![Stage Recovery Tech and Facility Checklist](docs/images/stage_recovery_tech_rules.jpg)

- **Parachute Recovery:** VAB Lv 2 + LaunchPad Lv 2, plus `Start` and `Survivability`.
- **Powered Landing (SpaceX):** VAB Lv 3 + LaunchPad Lv 3, plus `Heavy Rocketry`, `Landing`, and `Advanced Flight Control`.
- **Orbital Auto-Deorbit:** Tracking Station Lv 3 + `Unmanned Tech` (plus either Parachutes or Powered Landing unlocked).
- **Heat Protection (TPS):** Optional—unlocking `Composites` or `Heavy Aerodynamics` (or strapping on an actual Heat Shield) cuts re-entry heat damage way down.
- **Extra Reliability:** Unlocking flight, landing, rocketry, and control nodes steadily boosts your recovery success rate.

### How Stage Recovery Math Works (Simple Version)

#### 1. Parachute vs. Powered (SpaceX) Landing
- **Parachutes:** MCE looks at how heavy your dropped stage is versus how many chutes you attached. You want an estimated touchdown speed of **11.5 m/s or slower** to survive—and **7.5 m/s or slower** for the best reliability.
- **Powered Landing (SpaceX):** Needs an uncrewed **Probe Core**, **Landing Legs**, a **throttleable liquid engine** strong enough to hover/land (`TWR >= 1.15`), and enough leftover **fuel** (~`300 m/s` for suborbital boosters, or de-orbit fuel + `350 m/s` from orbit).
- If a stage qualifies for **both**, MCE automatically picks **Powered Landing** because it's more reliable and costs less to refurbish.

#### 2. Success Chance (Reliability)
- **Parachutes:** Roughly **60%–84%** when your touchdown speed is gentle (`<= 7.5 m/s`), dropping down toward **15%** if you're coming in hot (`~11.5 m/s`). Upgrading your VAB and unlocking tech nodes pushes this up.
- **Powered Landing:** Starts at **82%** and climbs up to **95%** when you have extra TWR, extra landing fuel, and better tech.
- **If a recovery roll fails:** The stage is lost on impact. If **Range Cleanup Fee** is enabled in Difficulty Settings, you'll pay a small cleanup fee (5% of the stage's value, capped at `$2,500`).

#### 3. What You Get Paid (Refunds, Fees & Heat Damage)
Your refund starts with the **cost of the dry parts + any leftover fuel**, then MCE subtracts realistic recovery costs:
- **Recovery & Refurbishment Fees:** Transport (scales with how far from KSC the stage lands, capping at 4,000 km), recovery crew, cleanup/repacking chutes, and refurbishment. **Powered SpaceX landings** have noticeably lower transport, crew, and refurbishment fees than parachute landings, and upgrading your VAB gives up to a **15% discount** on crew and refurbishment.
- **Re-entry Heat Damage:**
  - **Normal booster drop** (slow & low, under `1,250 m/s` and `< 90 km` apoapsis): **`0%` heat damage** (completely free).
  - **Hot suborbital drop** (`1,250–1,799 m/s` or `>= 90 km` apoapsis): **`20%` of dry part cost** (`5%` if you have TPS tech or a Heat Shield).
  - **Full orbital re-entry** (`>= 1,800 m/s` or Orbital Auto-Deorbit): **`40%` of dry part cost** (`10%` with TPS tech or a Heat Shield).

### What Happens to Upper Stages in Flight?
![Stage Recovery Orbital Reentry](docs/images/reentry_hero.jpg)

- **Left in a stable orbit (not armed):** MCE leaves it alone—it stays in orbit like normal.
- **Left in a stable orbit with `Orbital Auto-Recover` ARMED:** Once you fly out of physics range, MCE checks fuel, gear, and unlocks. If everything checks out, it de-orbits and refunds you automatically. If something is missing, it aborts safely, disarms the probe, leaves the stage in orbit, and warns you.
- **Dropped suborbitally or de-orbited manually:** Automatically recovered when it hits Kerbin's lower atmosphere (`~23 km`)—no `Orbital Auto-Recover` switch needed—with heat damage based on how fast it was actually going.

---

## Recovery History Ledger

![Career Recovery History Ledger](docs/images/recovery_ledger.jpg)

Track how much money your rockets and contracts are making and saving you across your Career save (with Stage Recovery storing up to 150 stages and Mission Payouts stored safely per save so quickloads and reverts never leave stale entries). You can open the **Ledger** from either the top-right **Ledger** button in the Space Center / Flight **Custom Mission Dossier** or inside the VAB/SPH **HAB Stage Recovery Planner**:

- **Top Summary Strip:** Shows your total **Credits / Revenue**, **Expenses**, **Net Profit / Loss**, and **Recorded Entries** (plus a two-click **Clear History** button).
- **Filter Pills:** Switch between **All**, **Stage Recovery** (plus **Launches**, **All Stages**, **Recovered**, **Powered**, **Parachute**, and **Lost**), **Mission Payouts** (contract advances, objective milestones, and completions), and any installed **Add-On** tabs.
- **Expandable Rows:** Click any launch or stage entry to expand the full breakdown—landing method, distance from KSC, itemized fees, re-entry heat damage, and net refund.

---

## Satellite Contracts & `MC Satellite Panel`

1. Attach any Probe Core (stock or MCE) to your craft. On Communications and Navigation contracts, bringing a **Repair Panel** or **Small Repair Panel** earns an optional bonus (`+8,000` base Funds once `Advanced Construction` is unlocked).
2. Right-click your probe core in the **VAB/SPH** or on the pad before launch and toggle **MC Satellite Panel**.
3. Click **Match** next to your active contract to copy the required **Satellite Type** and **Frequency** (or set them manually).
   - **Important:** **Satellite Type locks at liftoff**; **Frequency** can still be tuned in Flight (handy for Ground Station locks and 6-Satellite Networks). If your Type or Frequency doesn't match the contract, the panel warns you before you transmit.
4. Reach the target orbit (`READY` turns green), get a **Ground Station Lock** if required, and click **Transmit Data**.

---

## Repair, Research & Rover Contracts

- **EVA Satellite & Station Repair:** Vessels built with a **Repair Panel** or **Small Repair Panel** (including Relay satellites) can generate Repair Contracts. Rendezvous (or grab with a Klaw), EVA an **Engineer** carrying at least 1 **EVA Repair Kit**, right-click the panel, select **Open Door**, click **1. Test Systems (Engineer Check)**, slide the requested system to `100%`, and click **2. Complete Repair**.
- **Orbital & Lander Research:** Attach the MCE **Ionization Scanner** or **Mass Spectrometry** part, reach the target orbit or surface body (inside the **Map-View Scan Zone** or **Surface Survey Zone**), and start the scan. Countdowns keep ticking even while you're in the **Space Center** or **Tracking Station**, and **Stock KSP 1.12 Alarm Clock** alarms are set automatically when KAC is not installed.
- **Rover & Early Campaign Contracts:** Drive rovers to generated planetary waypoints, or complete early-career biome milestones.

---

## Flight — Paid "Non-Cheat" Revert

![Mission Controller Revert Simulation Window](docs/images/mce_revert.jpg)

Click the **Revert (`$`)** toolbar button—or click **Revert Flight** in KSP's pause menu or post-crash summary—to see a simulation-rollback quote before reverting to your **VAB / SPH** or **Launchpad / Runway**:
- Automatically detects whether you launched from the **VAB** or **SPH**.
- **Prelaunch / Science Mode:** Free (`$0`).
- **In Flight (Career):** Charges a small base % of your vessel's value, plus a small extra tier fee the higher you fly (Low Altitude, High Altitude above `10 km`, or Orbit), and shows your post-revert Funds balance before you confirm.

---

## Difficulty Settings

Open KSP **Settings -> Difficulty Options** and check the **MissionControllerEC** tabs to customize:
- Contract category toggles (Repair, Rover, Satellite, Early Contracts, Civilian, Custom Contracts) & live Contract Filters
- Payout multipliers, orbital tolerances, and max simultaneous contracts
- Non-Cheat Revert % fee
- Stage Recovery toggle, range cleanup fees, and failure alerts
- Active Target HUD pointer toggle
- Dedicated **MCE UI Style** tab with 2 selectable themes (**MC3 Modern** and **Classic Dark**)

---

## Reporting Bugs

If you run into a bug, weird contract behavior, or an error, please open an issue on the **[GitHub Issues](https://github.com/malkuth1974/MissionController2/issues)** page and include:
1. **What happened:** A brief description of the issue and what you were doing when it occurred.
2. **Your `KSP.log`:** Attach the `KSP.log` file (located in your main `<KSP>/` folder) from the playtest session where the issue happened—that's usually all that's needed to track it down.

---

## Author's Closing Notes

> **Author's Note — From MCE to MCE2 to MCE3 (Malkuth):**
>
> People sometimes ask why the numbers keep changing from **MCE** to **MCE2** and now **MCE3** (okay, nobody actually asks—I just wanted to clear it up in case anyone cares!), and each jump marks a completely different era of *Kerbal Space Program*.
>
> It all started back on **July 31, 2013**, when I took over **nobody44**'s original *Mission Controller* (with a lot of help from **NathanKell**) and launched **Mission Controller Extended (MCE)** during KSP 0.21–0.23, back when stock KSP didn't even have Funds, budgets, or contracts yet.
>
> When Squad dropped **KSP 0.24** in July 2014 and introduced stock contracts, the old MCE economy became obsolete overnight. So I built **Mission Controller 2 (MCE2)** by hand from scratch on top of KSP's new contract system—which is why the internal plugin folder is still named `MissionControllerEC` to this day.
>
> Watching **Arsonide**'s *Fine Print* (later folded into stock) and **nightingale**'s *Contract Configurator* push KSP contracts forward around that time is what originally sparked the idea for MCE2's first in-game Custom Contracts feature back in late 2014 / early 2015, giving players a way to design their own missions without touching `.cfg` files—a run that eventually carried MCE2 all the way to version `3.2.0` in 2021.
>
> Now, coming back to KSP years later with modern AI coding tools at my side, I finally got to take that early custom-contract spark and the rest of the mod to the next level—expanding it into the **Custom Mission Dossier** with competing agency bids, alongside the **HAB Stage Recovery Planner** and **Career Savings Ledger**. With that much new life breathed into an old favorite, calling it **MCE3** just felt right.
>
> Thanks to everyone who has flown with Mission Controller over the years—grab a contract, build something crazy, and go have some fun.

---

## Credits & How MCE Was Updated

- **Created & Directed by Malkuth (`malkuth1974`):** Original creator of *Mission Controller Extended* and *Mission Controller 2*, and designer/playtester of every feature, mechanic, and Career balance pass in **MCE3**.
- **Community Foundations & Maintenance:**
  - **nobody44** — original *Mission Controller* foundation (2013)
  - **NathanKell** — early MCE recycling & recovery code
  - **LinuxGuruGamer** — long-term MCE2 maintenance and core UI/modding libraries (`ToolbarControl`, `ClickThroughBlocker`, `SpaceTuxLibrary`)
  - **pardeike** (`Harmony 2`) & **sarbian** (`ModuleManager`)
- **How MCE2 Was Modernized Into MCE3:** Built on top of the original `MissionControllerEC` C# codebase with AI coding assistance (**Antigravity / Gemini**) used as a pair-programmer—helping refactor legacy systems, build the multi-panel IMGUI windows (Custom Mission Dossier, Modular Builder, Agency Bidding, HAB Stage Recovery Planner, Career Ledger, and UI Themes), and trace `KSP.log` bugs across real Career playtests.
