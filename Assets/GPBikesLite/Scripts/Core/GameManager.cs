using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GPBikesLite
{
    public enum GameState { Menu, Countdown, Racing, Paused, Crashed }

    /// <summary>
    /// Session orchestration: builds track + bike, menu/countdown/race states,
    /// lap & sector timing at Portimao, crash/reset flow, telemetry recording.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public GameState State { get; private set; } = GameState.Menu;

        TrackSurface track;
        MotorcyclePhysics bike;
        RiderInput input;
        RaceCamera raceCam;
        EngineAudio engineAudio;
        GameUI ui;
        TouchControls touch;
        Light sunLight;
        Quaternion sunBaseRot;

        int builtLiveryIndex = -1;
        float countdownTimer;
        float sessionTime;
        // laps
        int lapNumber = 1;
        float lapStartTime = -1f;
        float sectorStartTime;
        float lastLap = -1f, bestLap = -1f;
        string lastSector = "";
        float prevRelToStart;
        bool lapTimingStarted;
        bool wasCountdownBeforePause;
        float telemTimer;
        List<string> telemetry = new List<string>();
        float wrongWayTimer;
        float menuOrbit;

        const float GridBehindStart = 130f;

        void Start()
        {
            Application.targetFrameRate = 60;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;

            EnsureEventSystem();

            // ---- track ----
            GameObject trackGO = new GameObject("TrackSurface");
            trackGO.transform.SetParent(transform, false);
            track = trackGO.AddComponent<TrackSurface>();
            track.BuildSamples();
            var builderGO = new GameObject("PortimaoBuilder");
            builderGO.transform.SetParent(transform, false);
            builderGO.AddComponent<PortimaoTrackBuilder>().Build(track);

            var sunGO = GameObject.Find("Sun");
            if (sunGO != null) { sunLight = sunGO.GetComponent<Light>(); sunBaseRot = sunGO.transform.rotation; }

            // ---- input ----
            input = gameObject.AddComponent<RiderInput>();

            // ---- camera ----
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGO = new GameObject("Main Camera");
                camGO.tag = "MainCamera";
                mainCam = camGO.AddComponent<Camera>();
            }
            mainCam.farClipPlane = 8000f;
            mainCam.nearClipPlane = 0.08f;
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.45f, 0.62f, 0.85f);
            raceCam = mainCam.gameObject.AddComponent<RaceCamera>();

            // ---- UI canvas ----
            GameObject canvasGO = new GameObject("UI Canvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.MatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGO.AddComponent<GraphicRaycaster>();

            ui = gameObject.AddComponent<GameUI>();
            // touch default detection before menu build so toggles reflect reality
            touch = gameObject.AddComponent<TouchControls>();
            ui.Settings.ShowTouchControls = touch.ShouldShowDefault();
            ui.Build(canvasGO.transform);
            ui.Hud.InitMinimap(track);
            ui.Hud.SetVisible(false);

            touch.Build(canvasGO.transform, input);
            touch.OnCamera = () => { if (raceCam != null) raceCam.Cycle(); };
            touch.OnReset = () => ResetToTrack();
            touch.OnPause = () => TogglePause(true);
            touch.SetVisible(false);

            // ---- audio ----
            engineAudio = gameObject.AddComponent<EngineAudio>();

            WireUI();
            BuildBikeIfNeeded(ui.Settings.LiveryIndex, force: true);
            PlaceBikeOnGrid(parked: true);
            EnterMenu();

            Debug.Log("[GP Bikes Lite] Portimao ready. Track length=" + track.TrackLength.ToString("F0") + "m StartS=" + track.StartS.ToString("F0"));
        }

        void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() == null)
            {
                var go = new GameObject("EventSystem");
                go.AddComponent<EventSystem>();
                go.AddComponent<StandaloneInputModule>();
            }
        }

        void WireUI()
        {
            ui.OnStartPressed = () => StartRace();
            ui.OnResumePressed = () => TogglePause(false);
            ui.OnRestartPressed = () => { ui.ShowPause(false); Time.timeScale = 1f; StartRace(); };
            ui.OnResetPressed = () => { ui.ShowPause(false); Time.timeScale = 1f; if (State == GameState.Paused) State = GameState.Racing; ResetToTrack(); };
            ui.OnCameraPressed = () => raceCam.Cycle();
            ui.OnExportPressed = () => ExportTelemetry();
            ui.OnQuitToMenuPressed = () => { ui.ShowPause(false); Time.timeScale = 1f; EnterMenu(); };
            ui.OnStyleChanged = idx => ApplySettingsToBike();
            ui.OnSettingsLiveChanged = () => { ApplySettingsToBike(); ApplyTouchVisibility(); };
        }

        void BuildBikeIfNeeded(int liveryIndex, bool force = false)
        {
            if (!force && liveryIndex == builtLiveryIndex && bike != null) return;
            if (bike != null) Destroy(bike.gameObject);

            var liv = Liveries.All[liveryIndex];
            BikeModel model = BikeBuilder.Build(liv, transform);
            bike = model.Root.AddComponent<MotorcyclePhysics>();
            bike.Model = model;
            bike.Track = track;
            bike.InputRef = input;
            bike.Livery = liv;
            builtLiveryIndex = liveryIndex;

            if (raceCam != null) raceCam.Bike = bike;
            if (engineAudio != null)
            {
                if (engineAudioEnabledOnce) engineAudio.Rebind(bike);
                else { engineAudio.Init(bike); engineAudioEnabledOnce = true; }
            }
        }
        bool engineAudioEnabledOnce;

        void ApplySettingsToBike()
        {
            if (bike == null) return;
            var s = ui.Settings;
            bike.ApplyStyle(RidingStyles.All[s.StyleIndex]);
            bike.BrakeBias = s.BrakeBias;
            bike.TractionControl = s.TractionControl;
            bike.EngineBraking = s.EngineBraking;
            bike.Compound = s.Compound;
            bike.ManualGears = s.ManualGears;
            input.ManualGears = s.ManualGears;
        }

        void ApplyTouchVisibility()
        {
            bool show = ui.Settings.ShowTouchControls && (State == GameState.Racing || State == GameState.Countdown || State == GameState.Crashed);
            touch.SetVisible(show);
        }

        float GridS() => Mathf.Repeat(track.StartS - GridBehindStart, track.TrackLength);

        void PlaceBikeOnGrid(bool parked)
        {
            if (bike == null) return;
            bike.ResetToTrackPoint(GridS(), 3.2f);
            bike.EngineOn = !parked;
            bike.CountdownHold = false;
            prevRelToStart = TrackSurface.CircularDistance(bike.LastQuery.s, track.StartS, track.TrackLength);
        }

        void EnterMenu()
        {
            State = GameState.Menu;
            Time.timeScale = 1f;
            if (bike != null) { bike.EngineOn = false; bike.CountdownHold = false; }
            PlaceBikeOnGrid(parked: true);
            ui.ShowMenu(true);
            ui.ShowHud(false);
            ui.ShowPause(false);
            touch.SetVisible(false);
            raceCam.SetMode(CamMode.Chase);
        }

        void StartRace()
        {
            BuildBikeIfNeeded(ui.Settings.LiveryIndex);
            ApplySettingsToBike();
            PlaceBikeOnGrid(parked: false);
            bike.EngineOn = true;
            bike.CountdownHold = true;

            lapNumber = 1; lapTimingStarted = false; lapStartTime = -1f;
            lastLap = bestLap = -1f; lastSector = "";
            telemetry.Clear();
            telemetry.Add("time,speed_kmh,rpm,gear,lean_deg,slide_deg,pitch_deg,throttle,brake_f,brake_r,temp_f,temp_r,mu,track_s");
            sessionTime = 0f; telemTimer = 0f;

            State = GameState.Countdown;
            countdownTimer = 3.6f;
            ui.ShowMenu(false);
            ui.ShowPause(false);
            ui.ShowHud(true);
            ApplyTouchVisibility();
            UpdateInfoText();
        }

        void ResetToTrack()
        {
            if (bike == null || track == null) return;
            if (State == GameState.Menu) return;
            var q = bike.LastQuery;
            float lat = Mathf.Clamp(q.lateral, -(q.halfWidth - 2.5f), q.halfWidth - 2.5f);
            bike.ResetToTrackPoint(q.s, lat);
            bike.EngineOn = true;
            bike.CountdownHold = false;
            if (State == GameState.Crashed) State = GameState.Racing;
            prevRelToStart = TrackSurface.CircularDistance(bike.LastQuery.s, track.StartS, track.TrackLength);
            lapTimingStarted = prevRelToStart > 10f ? lapTimingStarted : lapTimingStarted; // keep simple: continue timing
            ui.Hud.SetCenter("", "");
        }

        void TogglePause(bool pause)
        {
            if (pause && (State == GameState.Racing || State == GameState.Countdown || State == GameState.Crashed))
            {
                wasCountdownBeforePause = State == GameState.Countdown;
                State = GameState.Paused;
                Time.timeScale = 0f;
                ui.ShowPause(true);
                touch.SetVisible(false);
            }
            else if (!pause && State == GameState.Paused)
            {
                State = wasCountdownBeforePause ? GameState.Countdown : (bike != null && bike.Crashed ? GameState.Crashed : GameState.Racing);
                Time.timeScale = 1f;
                ui.ShowPause(false);
                ApplyTouchVisibility();
            }
        }

        void ExportTelemetry()
        {
            string path = System.IO.Path.Combine(Application.persistentDataPath, "gp-bikes-lite-telemetry.csv");
            try
            {
                System.IO.File.WriteAllText(path, string.Join("\n", telemetry.ToArray()));
                ui.Hud.SetCenter("TELEMETRY SAVED", path);
            }
            catch (System.Exception ex)
            {
                ui.Hud.SetCenter("EXPORT FAILED", ex.Message);
            }
        }

        static string FmtTime(float t)
        {
            if (t < 0f) return "—";
            int m = Mathf.FloorToInt(t / 60f);
            float s = t - m * 60f;
            return m.ToString() + ":" + s.ToString("00.000");
        }

        void UpdateInfoText()
        {
            var s = ui.Settings;
            ui.Hud.SetInfo("#" + Liveries.All[s.LiveryIndex].Number + " " + Liveries.All[s.LiveryIndex].Name +
                           "\n" + RidingStyles.All[s.StyleIndex].Name + " • " + s.Compound.ToString() + " tyre" +
                           "\nPortimão 4.592 km");
        }

        void Update()
        {
            if (bike == null || input == null) return;

            // --- global keys ---
            if (input.PausePressed)
            {
                if (State == GameState.Paused) TogglePause(false);
                else TogglePause(true);
            }
            if (input.CameraPressed && State != GameState.Menu && State != GameState.Paused) raceCam.Cycle();
            if (input.ResetPressed && (State == GameState.Racing || State == GameState.Crashed || State == GameState.Countdown))
                ResetToTrack();

            switch (State)
            {
                case GameState.Menu:
                    break;
                case GameState.Countdown:
                    {
                        countdownTimer -= Time.deltaTime;
                        int n = Mathf.CeilToInt(countdownTimer - 0.6f);
                        if (countdownTimer > 0.6f)
                            ui.Hud.SetCenter(Mathf.Max(1, n).ToString(), "Get ready… hold the revs, ease the clutch");
                        else if (countdownTimer > 0f)
                            ui.Hud.SetCenter("GO!", "Throttle: W / touch slider");
                        if (countdownTimer <= 0f)
                        {
                            bike.CountdownHold = false;
                            State = GameState.Racing;
                            sessionTime = 0f;
                            ui.Hud.SetCenter("", "");
                        }
                        break;
                    }
                case GameState.Racing:
                case GameState.Crashed:
                    {
                        sessionTime += Time.deltaTime;

                        // telemetry @10Hz
                        telemTimer += Time.deltaTime;
                        if (telemTimer > 0.1f)
                        {
                            telemTimer = 0f;
                            telemetry.Add(bike.TelemetryRow(sessionTime));
                        }

                        UpdateLapLogic();
                        UpdateWrongWay();

                        if (bike.Crashed && State != GameState.Crashed)
                        {
                            State = GameState.Crashed;
                            ui.Hud.SetCenter("CRASHED — " + bike.CrashReason.ToString().ToUpper().Replace("LOWSIDE", "LOW-SIDE").Replace("FRONTTUCK", "FRONT TUCK").Replace("HIGHSIDE", "HIGH-SIDE").Replace("LOOPOUT", "LOOP OUT"),
                                "Press R / RESET to get back on track");
                        }
                        if (!bike.Crashed && State == GameState.Crashed) { State = GameState.Racing; ui.Hud.SetCenter("", ""); }
                        if (bike.Crashed && crashMsgTimer > 1.4f) { /* keep message */ }
                        break;
                    }
            }
            crashMsgTimer += Time.deltaTime;

            // audio mute states
            if (engineAudio != null) engineAudio.SetMuted(ui.Settings.Muted || State == GameState.Paused || State == GameState.Menu);
        }
        float crashMsgTimer;

        void UpdateWrongWay()
        {
            var q = bike.LastQuery;
            Vector3 tan = track.Samples[q.nearestIndex].tangent;
            Vector3 v = bike.VelocityVec3;
            if (v.magnitude > 6f && Vector3.Dot(new Vector3(v.x, 0, v.z), new Vector3(tan.x, 0, tan.z)) < -v.magnitude * 0.5f)
                wrongWayTimer += Time.deltaTime;
            else wrongWayTimer = Mathf.Max(0f, wrongWayTimer - Time.deltaTime);
            if (wrongWayTimer > 1.6f && !bike.Crashed && State == GameState.Racing)
                ui.Hud.SetCenter("WRONG WAY!", "Turn the bike around or press R to reset to track");
            else if (wrongWayTimer <= 1.6f && ui.Hud != null && State == GameState.Racing && !bike.Crashed)
            {
                // only clear if a wrong-way message is currently shown (cheap check via crash state)
                // center is otherwise managed by lap events; leave as-is unless crashed flow needs it.
            }
        }

        void UpdateLapLogic()
        {
            var q = bike.LastQuery;
            float rel = TrackSurface.CircularDistance(q.s, track.StartS, track.TrackLength);

            // forward crossing of the start line
            if (prevRelToStart < 0f && rel >= 0f && sessionTime > 2f)
            {
                if (!lapTimingStarted)
                {
                    lapTimingStarted = true;
                    lapStartTime = sessionTime;
                    sectorStartTime = sessionTime;
                }
                else if (sessionTime - lapStartTime > 20f)
                {
                    float t = sessionTime - lapStartTime;
                    lastLap = t;
                    if (bestLap < 0f || t < bestLap) bestLap = t;
                    lapStartTime = sessionTime;
                    sectorStartTime = sessionTime;
                    lapNumber++;
                    ui.Hud.SetCenter("LAP " + FmtTime(t) + (Mathf.Abs(t - bestLap) < 0.001f ? "  ★ BEST" : ""), "Keep pushing — Portimão rewards commitment");
                }
            }

            // sectors (1/3, 2/3 of lap from start line)
            if (lapTimingStarted)
            {
                float third = track.TrackLength / 3f;
                int sector = rel < third ? 1 : (rel < 2f * third ? 2 : 3);
                // store sector transitions:
                // (lightweight: recompute label; sectorStart reset on lap only, display current sector)
                lastSector = "SECTOR S" + sector;
            }
            prevRelToStart = rel;

            // out of bounds far away -> hint
            if (Mathf.Abs(q.lateral) > 140f && !bike.Crashed)
                ui.Hud.SetCenter("OFF COURSE", "Press R / RESET to return to the track");
        }

        void LateUpdate()
        {
            if (bike == null) return;

            // sun shadow frustum follows the bike
            if (sunLight != null)
            {
                Vector3 dir = sunBaseRot * Vector3.forward;
                sunLight.transform.position = bike.Pos - dir * 160f;
                sunLight.transform.LookAt(bike.Pos, Vector3.up);
            }

            if (State == GameState.Menu)
            {
                // slow showcase orbit around the parked prototype
                menuOrbit += Time.deltaTime * 0.22f;
                Vector3 centre = bike.Pos + Vector3.up * 0.8f;
                Vector3 p = centre + new Vector3(Mathf.Sin(menuOrbit) * 6.5f, 1.9f, Mathf.Cos(menuOrbit) * 6.5f);
                var cam = raceCam.GetComponent<Camera>();
                // temporarily park race camera behaviour: directly place it
                raceCam.enabled = false;
                if (cam != null)
                {
                    cam.transform.position = p;
                    cam.transform.LookAt(centre);
                    cam.fieldOfView = 55f;
                }
            }
            else
            {
                raceCam.enabled = true;
            }

            // HUD refresh (not while paused; pause panel covers it)
            if (ui != null && ui.Hud != null && (State == GameState.Racing || State == GameState.Countdown || State == GameState.Crashed))
            {
                float cur = lapTimingStarted ? sessionTime - lapStartTime : 0f;
                string lapStr = "LAP " + lapNumber + "   " + FmtTime(cur);
                if (!lapTimingStarted) lapStr = "LAP " + lapNumber + "   —";
                string sectorStr = lapTimingStarted ? lastSector : "OUT LAP";
                bool flash = bike.Rpm > 13500f;
                ui.Hud.UpdateHUD(bike, lapStr, sectorStr, "BEST " + FmtTime(bestLap), "LAST " + FmtTime(lastLap), flash);
            }
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
        }
    }

    /// <summary>
    /// If the player presses Play on an empty scene, bootstrap a full session
    /// so the game still runs (the Editor setup menu creates a saved scene instead).
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateIfMissing()
        {
            if (Object.FindObjectOfType<GameManager>() == null)
            {
                var go = new GameObject("GPBikesLite");
                go.AddComponent<GameManager>();
            }
        }
    }
}
