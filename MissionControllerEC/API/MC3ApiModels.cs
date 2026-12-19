using System;
using System.Collections.Generic;
using System.Globalization;
using Contracts;
using UnityEngine;

namespace MissionControllerEC
{
    /// <summary>
    /// Identity contract for an external Mission Controller 3 extension DLL.
    /// Extensions register via <see cref="MC3Api.RegisterExtension"/> and can add Space Center
    /// menu buttons, modular mission objectives, target markers, ledger tabs, or event listeners.
    /// </summary>
    public interface IMC3Extension
    {
        /// <summary>Unique, stable identifier for the extension (e.g., <c>"MC3-MiningLogistics"</c>).</summary>
        string Id { get; }

        /// <summary>Player-friendly display name shown in diagnostics.</summary>
        string DisplayName { get; }

        /// <summary>Semantic version string reported by the extension.</summary>
        string Version { get; }

        /// <summary>Called immediately after the extension is registered with <see cref="MC3Api"/>.</summary>
        void OnRegistered();

        /// <summary>Called when the extension is unregistered or replaced.</summary>
        void OnUnregistered();
    }

    /// <summary>
    /// Describes a button added to Mission Controller's Space Center window masthead
    /// so external extensions do not need a separate stock toolbar icon.
    /// </summary>
    public sealed class MC3MenuButton
    {
        /// <summary>Unique button identifier used for deduplication and removal.</summary>
        public string Id;

        /// <summary>Short button text displayed in the Contract Builder masthead.</summary>
        public string Label;

        /// <summary>Optional hover tooltip displayed in the Dossier footer.</summary>
        public string Tooltip;

        /// <summary>Optional 22x22 (or scalable) icon texture rendered beside <see cref="Label"/>.</summary>
        public Texture2D Icon;

        /// <summary>Optional predicate returning true when the extension's window/mode is currently open.</summary>
        public Func<bool> IsActive;

        /// <summary>Callback invoked when the player clicks the button.</summary>
        public Action OnClick;
    }

    /// <summary>
    /// Represents the player-marked resource hotspot on a scanned planet or moon.
    /// Persisted in the save file across scene changes and reloads until cleared or replaced.
    /// </summary>
    public sealed class MC3ResourceTarget
    {
        /// <summary>Default KSP ConfigNode name used inside <c>MissionControllerData</c>.</summary>
        public const string DefaultNodeName = "MCE_RESOURCE_TARGET";

        /// <summary>Default surface beacon ring radius in meters.</summary>
        public const double DefaultRadiusMeters = 350.0;

        /// <summary>Index into <see cref="FlightGlobals.Bodies"/>.</summary>
        public int BodyIndex = -1;

        /// <summary>Celestial body name associated with this hotspot.</summary>
        public string BodyName = string.Empty;

        /// <summary>Resource definition name (e.g., <c>"Ore"</c>, <c>"Karbonite"</c>).</summary>
        public string ResourceName = "Ore";

        /// <summary>Target surface latitude in degrees (<c>-90..90</c>).</summary>
        public double Latitude;

        /// <summary>Target surface longitude in degrees (<c>-180..180</c>).</summary>
        public double Longitude;

        /// <summary>Terrain altitude in meters at the marked coordinates.</summary>
        public double Altitude;

        /// <summary>Scanned resource concentration percentage (<c>0..100</c>).</summary>
        public float AbundancePercent;

        /// <summary>Surface ring radius in meters rendered in Map View and Flight HUD.</summary>
        public double RadiusMeters = DefaultRadiusMeters;

        /// <summary>Universal Time (seconds) when the spot was marked.</summary>
        public double MarkedUT;

        /// <summary>True when body index, resource name, and coordinates are valid.</summary>
        public bool IsValid =>
            BodyIndex >= 0 &&
            !string.IsNullOrEmpty(ResourceName) &&
            !double.IsNaN(Latitude) &&
            !double.IsNaN(Longitude);

        /// <summary>
        /// Returns an independent copy so callers cannot mutate MC3Api's stored target accidentally.
        /// </summary>
        public MC3ResourceTarget Clone()
        {
            return new MC3ResourceTarget
            {
                BodyIndex = BodyIndex,
                BodyName = BodyName,
                ResourceName = ResourceName,
                Latitude = Latitude,
                Longitude = Longitude,
                Altitude = Altitude,
                AbundancePercent = AbundancePercent,
                RadiusMeters = RadiusMeters,
                MarkedUT = MarkedUT
            };
        }

        /// <summary>
        /// Serializes this resource target to a KSP ConfigNode using invariant number formatting.
        /// </summary>
        public ConfigNode ToConfigNode(string nodeName = DefaultNodeName)
        {
            ConfigNode node = new ConfigNode(string.IsNullOrEmpty(nodeName) ? DefaultNodeName : nodeName);
            node.AddValue("bodyIndex", BodyIndex.ToString(CultureInfo.InvariantCulture));
            node.AddValue("bodyName", BodyName ?? string.Empty);
            node.AddValue("resourceName", ResourceName ?? "Ore");
            node.AddValue("latitude", Latitude.ToString("R", CultureInfo.InvariantCulture));
            node.AddValue("longitude", Longitude.ToString("R", CultureInfo.InvariantCulture));
            node.AddValue("altitude", Altitude.ToString("R", CultureInfo.InvariantCulture));
            node.AddValue("abundancePercent", AbundancePercent.ToString("R", CultureInfo.InvariantCulture));
            node.AddValue("radiusMeters", (RadiusMeters > 0.0 ? RadiusMeters : DefaultRadiusMeters).ToString("R", CultureInfo.InvariantCulture));
            node.AddValue("markedUT", MarkedUT.ToString("R", CultureInfo.InvariantCulture));
            return node;
        }

        /// <summary>
        /// Restores a resource target from a ConfigNode, returning null if required fields are missing or invalid.
        /// </summary>
        public static MC3ResourceTarget FromConfigNode(ConfigNode node)
        {
            if (node == null)
                return null;

            int bodyIdx;
            if (!int.TryParse(node.GetValue("bodyIndex"), NumberStyles.Integer, CultureInfo.InvariantCulture, out bodyIdx) || bodyIdx < 0)
                return null;

            string resName = node.GetValue("resourceName");
            if (string.IsNullOrEmpty(resName))
                return null;

            double lat;
            if (!double.TryParse(node.GetValue("latitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out lat) || double.IsNaN(lat) || double.IsInfinity(lat))
                return null;

            double lon;
            if (!double.TryParse(node.GetValue("longitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out lon) || double.IsNaN(lon) || double.IsInfinity(lon))
                return null;

            double alt = 0.0;
            double.TryParse(node.GetValue("altitude"), NumberStyles.Float, CultureInfo.InvariantCulture, out alt);
            if (double.IsNaN(alt) || double.IsInfinity(alt))
                alt = 0.0;

            float abundance = 0f;
            float.TryParse(node.GetValue("abundancePercent"), NumberStyles.Float, CultureInfo.InvariantCulture, out abundance);
            if (float.IsNaN(abundance) || float.IsInfinity(abundance))
                abundance = 0f;

            double radius = DefaultRadiusMeters;
            if (!double.TryParse(node.GetValue("radiusMeters"), NumberStyles.Float, CultureInfo.InvariantCulture, out radius) || radius <= 0.0 || double.IsNaN(radius) || double.IsInfinity(radius))
                radius = DefaultRadiusMeters;

            double markedUt = 0.0;
            double.TryParse(node.GetValue("markedUT"), NumberStyles.Float, CultureInfo.InvariantCulture, out markedUt);
            if (double.IsNaN(markedUt) || double.IsInfinity(markedUt))
                markedUt = 0.0;

            // Clamp latitude to [-90, 90] and wrap longitude to [-180, 180].
            if (lat < -90.0) lat = -90.0;
            if (lat > 90.0) lat = 90.0;
            lon = MC3ResourceMapBridge.NormalizeLongitude(lon);

            return new MC3ResourceTarget
            {
                BodyIndex = bodyIdx,
                BodyName = node.GetValue("bodyName") ?? string.Empty,
                ResourceName = resName,
                Latitude = lat,
                Longitude = lon,
                Altitude = alt,
                AbundancePercent = Math.Max(0f, Math.Min(100f, abundance)),
                RadiusMeters = radius,
                MarkedUT = markedUt
            };
        }
    }

    /// <summary>
    /// Dynamic Map-View and 3D Flight HUD target marker registered by an external addon.
    /// Supports both vessel targets and surface coordinate targets (with optional surface ring).
    /// </summary>
    public sealed class MC3TargetMarker
    {
        /// <summary>Unique marker identifier.</summary>
        public string Id;

        /// <summary>Label shown next to the marker reticle in Map View and Flight HUD.</summary>
        public string DisplayName;

        /// <summary>Optional short category prefix shown in brackets (e.g., <c>"Route"</c>).</summary>
        public string CategoryLabel;

        /// <summary>Marker and optional surface ring tint color.</summary>
        public Color AccentColor = new Color(1.0f, 0.78f, 0.15f, 0.95f);

        /// <summary>Whether to render this marker in Map View and the Tracking Station.</summary>
        public bool ShowInMapView = true;

        /// <summary>Whether to render this marker in the Flight 3D HUD.</summary>
        public bool ShowInFlightHud = true;

        /// <summary>When true in surface mode, renders a scaled surface ring around the target point.</summary>
        public bool ShowSurfaceRing = false;

        /// <summary>Surface ring radius in meters when <see cref="ShowSurfaceRing"/> is enabled.</summary>
        public double SurfaceRadiusMeters = 350.0;

        // Vessel mode fields
        /// <summary>Optional direct vessel reference when tracking a vessel.</summary>
        public Vessel TargetVessel;

        /// <summary>Persistent vessel ID used to resolve the vessel across scene reloads.</summary>
        public uint VesselPersistentId;

        // Surface coordinate mode fields
        /// <summary>Set to true for surface lat/lon/alt markers; false for vessel tracking.</summary>
        public bool IsSurfaceCoordinate;

        /// <summary>Index into <see cref="FlightGlobals.Bodies"/> for surface coordinate markers.</summary>
        public int BodyIndex = -1;

        /// <summary>Surface latitude in degrees.</summary>
        public double Latitude;

        /// <summary>Surface longitude in degrees.</summary>
        public double Longitude;

        /// <summary>Surface altitude in meters.</summary>
        public double Altitude;
    }

    /// <summary>
    /// Reward adjustments contributed by a registered external Modular Mission objective.
    /// </summary>
    public sealed class MC3ModularModuleReward
    {
        /// <summary>Additional funds awarded upon contract completion.</summary>
        public double CompletionFundsDelta;

        /// <summary>Additional science points awarded upon contract completion.</summary>
        public float ScienceDelta;

        /// <summary>Additional reputation awarded upon contract completion.</summary>
        public float ReputationDelta;
    }

    /// <summary>
    /// Allows external addons to plug custom objectives into Mission Controller's
    /// Modular Custom Mission builder, preview, reward math, and competing agency bids.
    /// </summary>
    public sealed class MC3ModularModule
    {
        /// <summary>Unique identifier for this modular objective.</summary>
        public string Id;

        /// <summary>Player-facing objective title displayed in the Modular Mission Builder.</summary>
        public string DisplayName;

        /// <summary>Short explanation of the objective shown in the builder UI.</summary>
        public string Description;

        /// <summary>Optional predicate determining whether this objective is available for the selected body and mode.</summary>
        public Func<CelestialBody, SaveInfo.ModularMissionMode, bool> IsAvailable;

        /// <summary>Returns whether this objective is currently toggled on in the builder.</summary>
        public Func<bool> IsEnabled;

        /// <summary>Toggles this objective on or off in the builder.</summary>
        public Action<bool> SetEnabled;

        /// <summary>Optional IMGUI callback to draw extra configuration controls when enabled.</summary>
        public Action<CelestialBody, SaveInfo.ModularMissionMode> DrawConfigUI;

        /// <summary>Optional validator returning an error message if configuration is invalid, or empty/null when valid.</summary>
        public Func<CelestialBody, SaveInfo.ModularMissionMode, string> Validate;

        /// <summary>Optional callback returning a single bulleted summary line for the contract preview.</summary>
        public Func<CelestialBody, SaveInfo.ModularMissionMode, string> BuildSummaryLine;

        /// <summary>Optional callback returning completion reward adjustments.</summary>
        public Func<CelestialBody, SaveInfo.ModularMissionMode, MC3ModularModuleReward> GetRewardDelta;

        /// <summary>Factory producing the KSP <see cref="ContractParameter"/> instances attached to the generated contract.</summary>
        public Func<Contract, CelestialBody, float, IEnumerable<ContractParameter>> CreateParameters;

        /// <summary>Optional callback to persist custom module settings into a preset ConfigNode.</summary>
        public Action<ConfigNode> SaveState;

        /// <summary>Optional callback to restore custom module settings from a preset ConfigNode.</summary>
        public Action<ConfigNode> LoadState;
    }

    /// <summary>
    /// Snapshot of flight telemetry emitted when any contract completes while a listener is attached.
    /// </summary>
    public sealed class MC3ContractTelemetry
    {
        /// <summary>The completed contract instance.</summary>
        public Contract Contract;

        /// <summary>Full CLR type name of the completed contract.</summary>
        public string ContractTypeName;

        /// <summary>Contract display title.</summary>
        public string ContractTitle;

        /// <summary>Active vessel name at completion (when in Flight).</summary>
        public string VesselName;

        /// <summary>Persistent ID of the active vessel at completion (when in Flight).</summary>
        public uint VesselPersistentId;

        /// <summary>Serialized <c>VESSEL</c> ConfigNode snapshot captured at completion.</summary>
        public ConfigNode CraftSnapshot;

        /// <summary>Elapsed mission duration in seconds.</summary>
        public double TripDurationSeconds;

        /// <summary>Estimated positive-density resources consumed since launch (resource name -> units).</summary>
        public Dictionary<string, double> ResourcesBurned;
    }

    /// <summary>
    /// Request parameters for creating an on-demand breakdown/repair contract on a specific vessel.
    /// </summary>
    public sealed class MC3RepairContractRequest
    {
        /// <summary>Live vessel reference to repair (optional if <see cref="VesselGuid"/> is provided).</summary>
        public Vessel TargetVessel;

        /// <summary>Target vessel GUID string used when <see cref="TargetVessel"/> is null.</summary>
        public string VesselGuid;

        /// <summary>Fallback vessel display name.</summary>
        public string VesselName;

        /// <summary>Celestial body index fallback (<c>-1</c> to infer from target vessel).</summary>
        public int BodyIndex = -1;

        /// <summary>Optional specific <c>RepairPanel</c> part flightID to target.</summary>
        public uint RepairPanelFlightId;

        /// <summary>Optional custom contract title.</summary>
        public string CustomTitle;

        /// <summary>Optional custom contract briefing text.</summary>
        public string CustomSynopsis;

        /// <summary>Advance funds paid on acceptance.</summary>
        public double AdvanceFunds;

        /// <summary>Completion funds paid when repaired.</summary>
        public double CompletionFunds;

        /// <summary>Penalty funds on failure.</summary>
        public double FailureFunds;

        /// <summary>Reputation awarded on completion.</summary>
        public float Reputation;

        /// <summary>When true, automatically adds, offers, and accepts the contract in <see cref="ContractSystem"/>.</summary>
        public bool AutoAccept;

        /// <summary>When true, generates a Station Repair contract instead of a Satellite Repair contract.</summary>
        public bool IsStation;
    }

    /// <summary>
    /// Read-only snapshot of an entry in Mission Controller 3's persisted Finance Ledger.
    /// </summary>
    public sealed class MC3LedgerEntry
    {
        /// <summary>Unique identifier for this ledger entry.</summary>
        public string EntryId { get; internal set; }

        /// <summary>Source mod identifier (e.g., <c>"MC3"</c> or <c>"MC3-MiningLogistics"</c>).</summary>
        public string ModId { get; internal set; }

        /// <summary>Transaction category tag (e.g., <c>"StageRecovery"</c>, <c>"Refinery"</c>, <c>"Hauling"</c>).</summary>
        public string Category { get; internal set; }

        /// <summary>Human-readable summary of the financial event.</summary>
        public string Description { get; internal set; }

        /// <summary>Signed funds change recorded for the transaction (positive income, negative expense).</summary>
        public double DeltaFunds { get; internal set; }

        /// <summary>Universal Time (seconds) when the transaction occurred.</summary>
        public double UT { get; internal set; }

        /// <summary>True when this snapshot was projected from Core MC3's Stage Recovery history.</summary>
        public bool IsStageRecovery { get; internal set; }

        /// <summary>Returns an independent copy of this ledger snapshot.</summary>
        public MC3LedgerEntry Clone()
        {
            return new MC3LedgerEntry
            {
                EntryId = EntryId,
                ModId = ModId,
                Category = Category,
                Description = Description,
                DeltaFunds = DeltaFunds,
                UT = UT,
                IsStageRecovery = IsStageRecovery
            };
        }
    }

    /// <summary>
    /// Describes a custom P&amp;L filter tab registered by an external mod in MC3's Finance Ledger window.
    /// </summary>
    public sealed class MC3LedgerTab
    {
        /// <summary>Unique identifier for this ledger tab.</summary>
        public string TabId { get; internal set; }

        /// <summary>Short title displayed on the filter pill in the Ledger window.</summary>
        public string TabTitle { get; internal set; }

        /// <summary>Case-insensitive filter matched against <see cref="MC3LedgerEntry.ModId"/> or <see cref="MC3LedgerEntry.Category"/>.</summary>
        public string CategoryOrModFilter { get; internal set; }

        /// <summary>Returns an independent copy of this tab descriptor.</summary>
        public MC3LedgerTab Clone()
        {
            return new MC3LedgerTab
            {
                TabId = TabId,
                TabTitle = TabTitle,
                CategoryOrModFilter = CategoryOrModFilter
            };
        }
    }

    /// <summary>
    /// Payload emitted by <see cref="MC3Api.OnStageRecovered"/> whenever MC3 StageRecovery
    /// or stock vessel recovery credits funds in Career mode.
    /// </summary>
    public sealed class StageRecoveryRefundInfo
    {
        /// <summary>Name of the parent launch vehicle or recovered vessel.</summary>
        public string VesselName;

        /// <summary>Stage label (or vessel name for stock recovery).</summary>
        public string StageName;

        /// <summary>Net positive funds credited to the player's Career balance.</summary>
        public double RecoveredFunds;

        /// <summary>Gross pre-recovery value of the stage or vessel in funds.</summary>
        public double GrossValue;

        /// <summary>Effective recovery percentage (<c>0..100</c>).</summary>
        public double RecoveryPercent;

        /// <summary>Recovery method label (e.g., <c>"Powered"</c>, <c>"Parachute"</c>, <c>"StockRecovery"</c>).</summary>
        public string RecoveryMethod;

        /// <summary>True if triggered by stock KSP vessel recovery; false if triggered by MC3 StageRecovery.</summary>
        public bool IsStockRecovery;

        /// <summary>Universal Time (seconds) when the refund was credited.</summary>
        public double UT;

        /// <summary>Distance from KSC in kilometers (when available).</summary>
        public double DistanceKm;

        /// <summary>Returns an independent copy of this refund payload.</summary>
        public StageRecoveryRefundInfo Clone()
        {
            return new StageRecoveryRefundInfo
            {
                VesselName = VesselName,
                StageName = StageName,
                RecoveredFunds = RecoveredFunds,
                GrossValue = GrossValue,
                RecoveryPercent = RecoveryPercent,
                RecoveryMethod = RecoveryMethod,
                IsStockRecovery = IsStockRecovery,
                UT = UT,
                DistanceKm = DistanceKm
            };
        }
    }

    /// <summary>
    /// Read-only pre-flight or in-flight stage-recovery estimate for a <see cref="Vessel"/>,
    /// computed directly by Core MC3's <c>StageRecoveryEngine</c>.
    /// </summary>
    public sealed class MC3VesselRecoveryEstimate
    {
        /// <summary>True when MC3's StageRecovery feature is enabled in Career/Game settings.</summary>
        public bool IsStageRecoveryEnabled { get; internal set; }

        /// <summary>Total number of physical stage units evaluated on the vessel.</summary>
        public int TotalStageCount { get; internal set; }

        /// <summary>Number of physical stage units predicted to be recoverable.</summary>
        public int RecoverableStageCount { get; internal set; }

        /// <summary>True when at least one stage on the vessel is predicted to be recoverable.</summary>
        public bool HasAnyRecoverableStage => RecoverableStageCount > 0;

        /// <summary>Total dry hardware cost (in funds) across all non-clamp parts on the vessel.</summary>
        public double TotalDryHardwareCost { get; internal set; }

        /// <summary>Sum of predicted net recovery refunds (in funds) across all recoverable stages.</summary>
        public double EstimatedRecoveredFunds { get; internal set; }

        /// <summary>Percentage of <see cref="TotalDryHardwareCost"/> expected to be recovered (<c>0..100</c>).</summary>
        public double EstimatedRecoveryPercent { get; internal set; }
    }
}
