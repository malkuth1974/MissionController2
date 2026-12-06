#if MC3_DEV
// MC3-DEV: Developer-only test menu. Compiled ONLY when MC3_DEV is defined (Debug config in the .csproj).
// Release builds do not contain any of this code.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Contracts;
using FinePrint;
using ToolbarControl_NS;
using UnityEngine;

namespace MissionControllerEC.PopUpGUI
{
    internal class DevTestWindow : MonoBehaviour
    {
        private static DevTestWindow instance;
        private static Rect windowRect = new Rect(60, 80, 420, 560);
        private ToolbarControl toolbarButton;
        private Vector2 scroll;
        private string status = "Ready.";

        // Manual orbit inputs
        private int bodyIdx;
        private string altKm = "";
        private string incDeg = "0";
        private string eccStr = "0";

        // Manual landing inputs
        private string latStr = "0";
        private string lonStr = "0";
        private string clearStr = "5";

        private GUIStyle titleStyle, statusStyle, headStyle;
        private Texture2D bgTex;

        internal static void Open(ToolbarControl btn)
        {
            if (instance != null) { instance.toolbarButton = btn; return; }
            GameObject host = new GameObject("MC3_DevTestWindow");
            instance = host.AddComponent<DevTestWindow>();
            instance.toolbarButton = btn;
            if (FlightGlobals.currentMainBody != null)
                instance.bodyIdx = FlightGlobals.currentMainBody.flightGlobalsIndex;
            instance.ResetAlt();
        }

        internal static void Close()
        {
            if (instance == null) return;
            DevTestWindow closing = instance;
            instance = null;
            if (closing.toolbarButton != null) closing.toolbarButton.SetFalse();
            Destroy(closing.gameObject);
        }

        private void Awake() { GameEvents.onGameSceneSwitchRequested.Add(OnScene); }
        private void OnDestroy()
        {
            GameEvents.onGameSceneSwitchRequested.Remove(OnScene);
            if (bgTex != null) Destroy(bgTex);
            if (instance == this) instance = null;
        }
        private void OnScene(GameEvents.FromToAction<GameScenes, GameScenes> d) { Close(); }

        private CelestialBody Body { get { return FlightGlobals.Bodies[Mathf.Clamp(bodyIdx, 0, FlightGlobals.Bodies.Count - 1)]; } }

        private static double DefaultAlt(CelestialBody b)
        {
            double a = b.atmosphere ? b.atmosphereDepth + 20000.0 : 30000.0;
            return Math.Max(a, 10000.0);
        }

        private void ResetAlt() { altKm = (DefaultAlt(Body) / 1000.0).ToString("0.#", CultureInfo.InvariantCulture); }

        private void InitStyles()
        {
            if (titleStyle != null) return;
            bgTex = new Texture2D(1, 1);
            bgTex.SetPixel(0, 0, new Color(0.07f, 0.09f, 0.13f, 0.97f));
            bgTex.Apply();
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.4f, 0.9f, 1f) } };
            headStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.8f, 0.3f) } };
            statusStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = new Color(0.7f, 1f, 0.7f) } };
        }

        private void OnGUI()
        {
            GUI.skin = HighLogic.Skin;
            InitStyles();
            GUIStyle ws = new GUIStyle(GUI.skin.window);
            ws.normal.background = bgTex;
            ws.onNormal.background = bgTex;
            windowRect = GUILayout.Window(GetInstanceID(), windowRect, Draw, "", ws);
        }

        private void Draw(int id)
        {
            GUILayout.Label("MC3 DEV TEST MENU", titleStyle);
            if (GUILayout.Button("Open MC3 QA & Spawner Console"))
                MC3DevTestWindow.Open();
            Vessel v = FlightGlobals.ActiveVessel;
            if (HighLogic.LoadedScene != GameScenes.FLIGHT || v == null)
            {
                GUILayout.Label("Enter flight with a vessel to use this menu.");
                GUI.DragWindow();
                return;
            }
            GUILayout.Label(string.Format("Vessel: {0}  ({1}, {2})", v.vesselName, v.mainBody.bodyName, v.situation));

            scroll = GUILayout.BeginScrollView(scroll);

            // ---- Active contracts ----
            GUILayout.Label("Active Contracts", headStyle);
            bool any = false;
            if (ContractSystem.Instance != null)
            {
                foreach (Contract c in ContractSystem.Instance.GetCurrentActiveContracts<Contract>())
                {
                    any = true;
                    GUILayout.BeginVertical(GUI.skin.box);
                    GUILayout.Label(c.Title);
                    CelestialBody tb;
                    OrbitTarget ot;
                    if (FindOrbitTarget(c, out ot))
                    {
                        double apKm = (ot.sma * (1 + ot.ecc) - ot.body.Radius) / 1000.0;
                        double peKm = (ot.sma * (1 - ot.ecc) - ot.body.Radius) / 1000.0;
                        GUILayout.Label(string.Format("Match: {0}  Ap {1:0.#} km  Pe {2:0.#} km  inc {3:0.#}\u00b0  ecc {4:0.####}", ot.body.bodyName, apKm, peKm, ot.inc, ot.ecc));
                        if (GUILayout.Button("Match Contract Orbit")) JumpToOrbit(ot.body, ot.sma, ot.ecc, ot.inc, ot.lan, ot.argPe);
                    }
                    else if (FindBody(c, out tb))
                    {
                        double a = tb.Radius + DefaultAlt(tb);
                        GUILayout.Label("Target body: " + tb.bodyName);
                        if (GUILayout.Button("Jump to Low Orbit of " + tb.bodyName)) JumpToOrbit(tb, a, 0, 0, 0, 0);
                    }
                    foreach (Waypoint wp in GetContractWaypoints(c))
                    {
                        CelestialBody wb = FlightGlobals.Bodies.Find(b => b.bodyName == wp.celestialName);
                        GUILayout.Label(string.Format("Waypoint '{0}' on {1}: {2:0.000}, {3:0.000}", wp.name, wp.celestialName, wp.latitude, wp.longitude));
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button("Land Near (500 m)")) LandAt(wb, wp.latitude, wp.longitude, 500.0, 5.0);
                        if (GUILayout.Button("Land Near (50 m)")) LandAt(wb, wp.latitude, wp.longitude, 50.0, 5.0);
                        if (GUILayout.Button("Land On It")) LandAt(wb, wp.latitude, wp.longitude, 0.0, 5.0);
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.EndVertical();
                }
            }
            if (!any) GUILayout.Label("(none)");

            // ---- Manual orbit ----
            GUILayout.Space(6);
            GUILayout.Label("Manual Orbit", headStyle);
            DrawBodyPicker();
            Row("Altitude (km)", ref altKm);
            Row("Inclination (\u00b0)", ref incDeg);
            Row("Eccentricity", ref eccStr);
            if (GUILayout.Button("Set Orbit"))
            {
                double alt = Parse(altKm, 100) * 1000.0, inc = Parse(incDeg, 0), ecc = Parse(eccStr, 0);
                JumpToOrbit(Body, Body.Radius + alt, ecc, inc, 0, 0);
            }

            // ---- Manual land ----
            GUILayout.Space(6);
            GUILayout.Label("Manual Landing (selected body)", headStyle);
            Row("Latitude", ref latStr);
            Row("Longitude", ref lonStr);
            Row("Clearance (m)", ref clearStr);
            if (GUILayout.Button("Land At Lat/Lon"))
                LandAt(Body, Parse(latStr, 0), Parse(lonStr, 0), 0.0, Parse(clearStr, 5));
            if (GUILayout.Button("Use Current Position")) { latStr = v.latitude.ToString("0.0000", CultureInfo.InvariantCulture); lonStr = v.longitude.ToString("0.0000", CultureInfo.InvariantCulture); }

            // ---- Time / money ----
            GUILayout.Space(6);
            GUILayout.Label("Time & Resources", headStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+1 Hour")) Skip(3600);
            if (GUILayout.Button("+1 Day")) Skip(6 * 3600);
            if (GUILayout.Button("+10 Days")) Skip(60 * 3600);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+100k Funds") && Funding.Instance != null) { Funding.Instance.AddFunds(100000, TransactionReasons.None); status = "Added 100k funds."; }
            if (GUILayout.Button("+100 Sci") && ResearchAndDevelopment.Instance != null) { ResearchAndDevelopment.Instance.AddScience(100, TransactionReasons.None); status = "Added 100 science."; }
            GUILayout.EndHorizontal();

            GUILayout.EndScrollView();
            GUILayout.Label(status, statusStyle);
            if (GUILayout.Button("Close")) Close();
            GUI.DragWindow();
        }

        private void DrawBodyPicker()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Body: " + Body.bodyName, GUILayout.Width(160));
            if (GUILayout.Button("<", GUILayout.Width(30))) { bodyIdx = (bodyIdx - 1 + FlightGlobals.Bodies.Count) % FlightGlobals.Bodies.Count; ResetAlt(); }
            if (GUILayout.Button(">", GUILayout.Width(30))) { bodyIdx = (bodyIdx + 1) % FlightGlobals.Bodies.Count; ResetAlt(); }
            GUILayout.EndHorizontal();
        }

        private static void Row(string label, ref string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(140));
            value = GUILayout.TextField(value);
            GUILayout.EndHorizontal();
        }

        private static double Parse(string s, double fallback)
        {
            double r;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out r) ? r : fallback;
        }

        private void Skip(double seconds)
        {
            TimeWarp.fetch.WarpTo(Planetarium.GetUniversalTime() + seconds);
            status = "Warping +" + (seconds / 3600.0).ToString("0.#") + " h";
        }

        // ---------------- Orbit / landing actions ----------------

        private void JumpToOrbit(CelestialBody body, double sma, double ecc, double inc, double lan, double argPe)
        {
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || body == null) return;
            if (v.Landed || v.Splashed)
            {
                status = "Vessel is landed/splashed - launch first (orbit jump needs a flying vessel).";
                return;
            }
            try
            {
                if (double.IsNaN(ecc) || double.IsInfinity(ecc)) ecc = 0.0;
                ecc = Math.Max(0.0, Math.Min(0.95, ecc));
                double minPeR = body.Radius + (body.atmosphere ? body.atmosphereDepth + 1000.0 : 5000.0);
                double minSma = minPeR / (1.0 - ecc);
                if (double.IsNaN(sma) || double.IsInfinity(sma) || sma < minSma) sma = minSma;
                if (double.IsNaN(inc) || double.IsInfinity(inc)) inc = 0.0;
                if (double.IsNaN(lan) || double.IsInfinity(lan)) lan = 0.0;
                if (double.IsNaN(argPe) || double.IsInfinity(argPe)) argPe = 0.0;

                FlightGlobals.fetch.SetShipOrbit(body.flightGlobalsIndex, ecc, sma, inc, lan, argPe, 0.0, Planetarium.GetUniversalTime());
                status = string.Format("Orbit set: {0} alt {1:0.#} km inc {2:0.#}\u00b0 ecc {3:0.###}", body.bodyName, (sma - body.Radius) / 1000.0, inc, ecc);
            }
            catch (Exception ex) { status = "Orbit jump failed: " + ex.Message; Debug.Log("[MC3 Dev] orbit jump failed: " + ex); }
        }

        /// <summary>Teleports the active vessel to a spot on the surface. distanceM &gt; 0 offsets that many meters south of the target.</summary>
        private void LandAt(CelestialBody body, double lat, double lon, double distanceM, double clearance)
        {
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || body == null) return;
            if (v.mainBody != body)
            {
                status = "Vessel is not at " + body.bodyName + ". Use Jump to Orbit for that body first.";
                return;
            }
            try
            {
                double dLat = distanceM / (body.Radius * Math.PI / 180.0);
                lat = Math.Max(-85, lat - dLat);
                double terrain = body.TerrainAltitude(lat, lon, true);
                if (body.ocean && terrain < 0) terrain = 0;
                Vector3d pos = body.GetWorldSurfacePosition(lat, lon, terrain + clearance);
                v.SetPosition(pos, true);
                v.SetWorldVelocity(body.getRFrmVel(pos));
                v.angularVelocity = Vector3.zero;
                v.angularMomentum = Vector3.zero;
                v.SetRotation(Quaternion.FromToRotation(Vector3.up, body.GetSurfaceNVector(lat, lon)));
                status = string.Format("Placed at {0:0.000}, {1:0.000} on {2} ({3:0} m offset).", lat, lon, body.bodyName, distanceM);
            }
            catch (Exception ex) { status = "Land failed: " + ex.Message; Debug.Log("[MC3 Dev] land failed: " + ex); }
        }

        // ---------------- Contract inspection ----------------

        private struct OrbitTarget { public CelestialBody body; public double sma, ecc, inc, lan, argPe; }

        // MC3-REVIEW: "Match" gathers EVERY orbit goal in the contract (ApA, PeA, Inclination, Eccentricity,
        // Altitude, stock SpecificOrbit) and builds one orbit that satisfies all of them.
        private class OrbitScan
        {
            public CelestialBody body;
            public bool hasApA, hasPeA, hasInc, hasEcc, hasAlt, hasSpecific;
            public double apA, peA, inc, ecc, alt, sma, lan, argPe;
        }

        private static bool FindOrbitTarget(Contract c, out OrbitTarget ot)
        {
            ot = default(OrbitTarget);
            OrbitScan s = new OrbitScan();
            for (int i = 0; i < c.ParameterCount; i++)
                ScanOrbit(c.GetParameter(i), s);

            if (s.body == null) return false;
            if (!(s.hasSpecific || s.hasApA || s.hasPeA || s.hasInc || s.hasEcc || s.hasAlt)) return false;

            double R = s.body.Radius;
            ot.body = s.body;
            ot.inc = s.hasInc ? s.inc : 0.0;
            ot.lan = s.lan;
            ot.argPe = s.argPe;

            if (s.hasSpecific)
            {
                ot.sma = s.sma; ot.ecc = s.ecc;
                if (ot.sma < R + 1000.0) ot.sma = R + DefaultAlt(s.body);
                if (s.hasInc) ot.inc = s.inc;
            }
            else if (s.hasApA || s.hasPeA)
            {
                double ap = s.hasApA ? s.apA : s.peA;
                double pe = s.hasPeA ? s.peA : s.apA;
                if (pe > ap) { double t = pe; pe = ap; ap = t; }
                double minSafe = s.body.atmosphere ? s.body.atmosphereDepth + 1000.0 : 5000.0;
                if (pe < minSafe) pe = minSafe;
                if (ap < pe) ap = pe;
                ot.sma = R + (ap + pe) * 0.5;
                ot.ecc = (ap - pe) / (ap + pe + 2.0 * R);
            }
            else if (s.hasEcc)
            {
                double pe = DefaultAlt(s.body);
                ot.ecc = Math.Min(s.ecc, 0.95);
                ot.sma = (R + pe) / (1.0 - ot.ecc);
            }
            else
            {
                ot.sma = R + Math.Max(s.alt, DefaultAlt(s.body));
                ot.ecc = 0.0;
            }
            return true;
        }

        private static void ScanOrbit(ContractParameter p, OrbitScan s)
        {
            CelestialBody b = GetField<CelestialBody>(p, "targetBody") ?? GetField<CelestialBody>(p, "TargetBody");
            if (b != null && s.body == null) s.body = b;

            if (p is FinePrint.Contracts.Parameters.SpecificOrbitParameter)
            {
                s.hasSpecific = true;
                Orbit o = GetField<Orbit>(p, "orbit");
                if (o != null)
                {
                    if (o.referenceBody != null && s.body == null) s.body = o.referenceBody;
                    s.sma = o.semiMajorAxis;
                    s.ecc = o.eccentricity;
                    s.inc = o.inclination;
                    s.hasInc = true;
                    s.lan = o.LAN;
                    s.argPe = o.argumentOfPeriapsis;
                }
                else
                {
                    s.sma = GetField<double>(p, "sma");
                    s.ecc = GetField<double>(p, "eccentricity");
                    s.inc = GetField<double>(p, "inclination");
                    s.hasInc = true;
                    s.lan = GetField<double>(p, "lan");
                    s.argPe = GetField<double>(p, "argumentOfPeriapsis");
                }
            }
            else
            {
                string n = p.GetType().Name;
                if (n == "ApAOrbitGoal" || n == "SatApAOrbitGoal") { s.apA = GetField<double>(p, "ApA"); s.hasApA = true; }
                else if (n == "PeAOrbitGoal" || n == "SatPeAOrbitGoal") { s.peA = GetField<double>(p, "PeA"); s.hasPeA = true; }
                else if (n == "Inclination") { s.inc = GetField<double>(p, "InclinationValue"); s.hasInc = true; }
                else if (n == "EccentricGoal") { s.ecc = GetField<double>(p, "eccentricity"); s.hasEcc = true; }
                else if (n == "AltitudeGoal") { s.alt = GetField<double>(p, "minAlt"); s.hasAlt = true; }
            }

            for (int i = 0; i < p.ParameterCount; i++)
                ScanOrbit(p.GetParameter(i), s);
        }

        private static bool FindBody(Contract c, out CelestialBody body)
        {
            body = GetField<CelestialBody>(c, "targetBody");
            if (body != null) return true;
            for (int i = 0; i < c.ParameterCount; i++)
                if (ScanBody(c.GetParameter(i), out body)) return true;
            return false;
        }

        private static bool ScanBody(ContractParameter p, out CelestialBody body)
        {
            body = GetField<CelestialBody>(p, "targetBody");
            if (body != null) return true;
            for (int i = 0; i < p.ParameterCount; i++)
                if (ScanBody(p.GetParameter(i), out body)) return true;
            return false;
        }

        private static List<Waypoint> GetContractWaypoints(Contract c)
        {
            List<Waypoint> list = new List<Waypoint>();
            if (WaypointManager.Instance() != null)
            {
                foreach (Waypoint wp in WaypointManager.Instance().Waypoints)
                    if (wp != null && wp.contractReference == c) list.Add(wp);
            }
            if (list.Count == 0 && c != null)
            {
                for (int i = 0; i < c.ParameterCount; i++)
                    ScanWaypoints(c.GetParameter(i), list);
            }
            return list;
        }

        private static void ScanWaypoints(ContractParameter p, List<Waypoint> list)
        {
            if (p == null) return;
            Waypoint wp = GetField<Waypoint>(p, "wp");
            if (wp != null && !string.IsNullOrEmpty(wp.celestialName) && !list.Contains(wp))
            {
                list.Add(wp);
            }
            else
            {
                CelestialBody tb = GetField<CelestialBody>(p, "targetBody");
                double lat = GetField<double>(p, "SavedLat");
                double lon = GetField<double>(p, "SavedLong");
                if (tb != null && (lat != 0.0 || lon != 0.0))
                {
                    string name = GetField<string>(p, "LandingName") ?? GetField<string>(p, "GroundWaypointName") ?? "Target";
                    list.Add(new Waypoint
                    {
                        celestialName = tb.name,
                        latitude = lat,
                        longitude = lon,
                        name = name
                    });
                }
            }
            for (int i = 0; i < p.ParameterCount; i++)
                ScanWaypoints(p.GetParameter(i), list);
        }

        private static T GetField<T>(object o, string name)
        {
            if (o == null) return default(T);
            for (Type t = o.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (f != null && f.FieldType == typeof(T)) return (T)f.GetValue(o);
            }
            return default(T);
        }
    }
}
#endif
