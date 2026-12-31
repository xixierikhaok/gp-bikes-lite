using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GPBikesLite
{
    public class GameSettings
    {
        public int LiveryIndex = 0;
        public int StyleIndex = 0;
        public TireCompound Compound = TireCompound.Medium;
        public int TractionControl = 2;
        public int EngineBraking = 1;
        public float BrakeBias = 0.62f;
        public bool ManualGears = false;
        public bool ShowTouchControls = false;
        public bool Muted = false;
    }

    public static class UIFactory
    {
        static Font Arial => Resources.GetBuiltinResource<Font>("Arial.ttf");

        public static GameObject Panel(Transform parent, string name, Vector2 pos, Vector2 size, Color col, Vector2 anchor = default)
        {
            // All UI layout coordinates in this project are centre-based (0,0 = screen centre).
            if (anchor == Vector2.zero) anchor = new Vector2(0.5f, 0.5f);
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = col;
            return go;
        }

        public static GameObject FullPanel(Transform parent, string name, Color col)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = col;
            return go;
        }

        public static Text Label(Transform parent, string text, float size, Color col, Vector2 pos, Vector2 sizeDelta, TextAnchor align = TextAnchor.MiddleCenter, Vector2 anchor = default)
        {
            if (anchor == Vector2.zero) anchor = new Vector2(0.5f, 0.5f); // centre-based layout (see Panel)
            GameObject go = new GameObject("Lbl");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor; rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = sizeDelta;
            var t = go.AddComponent<Text>();
            t.text = text; t.fontSize = Mathf.RoundToInt(size); t.font = Arial;
            t.color = col; t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string text, Vector2 pos, Vector2 size, Color bg, Color textCol, float fontSize, Action onClick, Vector2 anchor = default)
        {
            GameObject go = Panel(parent, "Btn_" + text, pos, size, bg, anchor);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            Label(go.transform, text, fontSize, textCol, Vector2.zero, size * 0.98f);
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        public static Slider SliderRow(Transform parent, string label, Vector2 pos, float width, float min, float max, float value, bool wholeNumbers, Action<float> onChange, out Text valueLabel)
        {
            Label(parent, label, 26, Color.white, pos + new Vector2(-width * 0.5f - 120f, 0), new Vector2(230, 40), TextAnchor.MiddleRight);
            GameObject go = Panel(parent, "Slider_" + label, pos, new Vector2(width, 34), new Color(0.16f, 0.17f, 0.20f, 0.9f));
            var slider = go.AddComponent<Slider>();
            slider.minValue = min; slider.maxValue = max; slider.value = value;
            slider.wholeNumbers = wholeNumbers;
            slider.direction = Slider.Direction.LeftToRight;

            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(go.transform, false);
            var faRt = fillArea.AddComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0, 0.25f); faRt.anchorMax = new Vector2(1, 0.75f);
            faRt.offsetMin = new Vector2(6, 0); faRt.offsetMax = new Vector2(-6, 0);

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fillRt = fill.AddComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0, 0); fillRt.anchorMax = new Vector2(1, 1);
            fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
            fillRt.pivot = new Vector2(0, 0.5f);
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0.95f, 0.55f, 0.08f, 0.95f);
            slider.fillRect = fillRt;

            GameObject handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(go.transform, false);
            var haRt = handleArea.AddComponent<RectTransform>();
            haRt.anchorMin = new Vector2(0, 0); haRt.anchorMax = new Vector2(1, 1);
            haRt.offsetMin = new Vector2(10, 0); haRt.offsetMax = new Vector2(-10, 0);

            GameObject handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            var hRt = handle.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0, 0.5f); hRt.anchorMax = new Vector2(0, 0.5f);
            hRt.pivot = new Vector2(0.5f, 0.5f);
            hRt.sizeDelta = new Vector2(26, 30);
            var hImg = handle.AddComponent<Image>();
            hImg.color = Color.white;
            slider.handleRect = hRt;

            valueLabel = Label(parent, "", 26, new Color(1f, 0.8f, 0.3f), pos + new Vector2(width * 0.5f + 62f, 0), new Vector2(110, 40), TextAnchor.MiddleLeft);
            if (onChange != null) slider.onValueChanged.AddListener(v => onChange(v));
            return slider;
        }
    }

    // ================= HUD =================
    public class HUDView : MonoBehaviour
    {
        GameObject root;
        Text speedText, gearText, leanText, tempText, surfText, lapText, bestText, lastText, sectorText, infoText;
        Text centerText, subText;
        Image[] rpmLights;
        RectTransform leanMarker;
        Image thrFill, brkBarFill;
        RawImage minimap;
        Texture2D mapTex;
        Color[] mapBase;
        TrackSurface trackForMap;
        float minX, maxX, minZ, maxZ;
        float mapTimer;

        public void Build(Transform canvas)
        {
            root = new GameObject("HUD");
            root.transform.SetParent(canvas, false);
            var rt = root.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            // top-centre lap panel
            UIFactory.Panel(root.transform, "LapPanel", new Vector2(0, 488), new Vector2(560, 86), new Color(0.04f, 0.05f, 0.07f, 0.78f));
            lapText = UIFactory.Label(root.transform, "LAP 1   0:00.000", 34, Color.white, new Vector2(-120, 508), new Vector2(340, 42));
            sectorText = UIFactory.Label(root.transform, "S1", 30, new Color(1f, 0.75f, 0.2f), new Vector2(180, 508), new Vector2(220, 42));
            bestText = UIFactory.Label(root.transform, "BEST —", 24, new Color(0.55f, 0.95f, 0.55f), new Vector2(-120, 470), new Vector2(340, 34));
            lastText = UIFactory.Label(root.transform, "LAST —", 24, new Color(0.8f, 0.85f, 0.95f), new Vector2(180, 470), new Vector2(220, 34));

            // top-left info
            infoText = UIFactory.Label(root.transform, "", 24, Color.white, new Vector2(-760, 500), new Vector2(380, 70), TextAnchor.UpperLeft);

            // minimap top-right
            UIFactory.Panel(root.transform, "MapPanel", new Vector2(800, 410), new Vector2(230, 230), new Color(0.04f, 0.05f, 0.07f, 0.72f));
            GameObject mapGO = new GameObject("Minimap");
            mapGO.transform.SetParent(root.transform, false);
            var mrt = mapGO.AddComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.5f, 0.5f); mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.anchoredPosition = new Vector2(800, 410); mrt.sizeDelta = new Vector2(210, 210);
            minimap = mapGO.AddComponent<RawImage>();
            minimap.color = new Color(1, 1, 1, 0.92f);

            // dash bottom-right
            UIFactory.Panel(root.transform, "Dash", new Vector2(690, -400), new Vector2(520, 240), new Color(0.03f, 0.04f, 0.06f, 0.82f));
            speedText = UIFactory.Label(root.transform, "0", 96, Color.white, new Vector2(600, -378), new Vector2(200, 110));
            UIFactory.Label(root.transform, "km/h", 26, new Color(0.7f, 0.75f, 0.85f), new Vector2(600, -442), new Vector2(200, 34));
            gearText = UIFactory.Label(root.transform, "N", 84, new Color(1f, 0.72f, 0.15f), new Vector2(770, -378), new Vector2(110, 110));

            rpmLights = new Image[14];
            for (int i = 0; i < rpmLights.Length; i++)
            {
                var p = UIFactory.Panel(root.transform, "RpmLight" + i, new Vector2(500 + i * 34, -318), new Vector2(26, 26), new Color(0.15f, 0.15f, 0.16f));
                rpmLights[i] = p.GetComponent<Image>();
            }
            leanText = UIFactory.Label(root.transform, "LEAN 0°", 28, Color.white, new Vector2(620, -478), new Vector2(240, 38));
            // lean bar
            UIFactory.Panel(root.transform, "LeanBarBg", new Vector2(620, -512), new Vector2(300, 16), new Color(0.15f, 0.16f, 0.19f, 0.95f));
            var marker = UIFactory.Panel(root.transform, "LeanMarker", new Vector2(620, -512), new Vector2(10, 30), new Color(0.3f, 0.85f, 1f, 1f));
            leanMarker = marker.GetComponent<RectTransform>();

            // throttle / brake mini bars
            thrFill = VerticalBar(root.transform, new Vector2(512, -430), new Color(0.2f, 0.8f, 0.25f), "THR");
            brkBarFill = VerticalBar(root.transform, new Vector2(548, -430), new Color(0.9f, 0.15f, 0.12f), "BRK");
            tempText = UIFactory.Label(root.transform, "F --°C  R --°C", 25, Color.white, new Vector2(820, -478), new Vector2(240, 36));
            surfText = UIFactory.Label(root.transform, "Asphalt", 25, new Color(0.65f, 0.9f, 0.75f), new Vector2(820, -512), new Vector2(240, 36));

            // centre messages
            centerText = UIFactory.Label(root.transform, "", 110, Color.white, new Vector2(0, 150), new Vector2(1400, 160));
            subText = UIFactory.Label(root.transform, "", 40, new Color(1f, 0.8f, 0.4f), new Vector2(0, 40), new Vector2(1400, 70));
            centerText.raycastTarget = false; subText.raycastTarget = false;
        }

        Image VerticalBar(Transform parent, Vector2 pos, Color col, string label)
        {
            UIFactory.Panel(parent, label + "Bg", pos, new Vector2(26, 110), new Color(0.13f, 0.14f, 0.17f, 0.95f));
            GameObject go = new GameObject(label + "Fill");
            go.transform.SetParent(parent, false);
            var rt2 = go.AddComponent<RectTransform>();
            rt2.anchorMin = new Vector2(0.5f, 0.5f); rt2.anchorMax = new Vector2(0.5f, 0.5f);
            rt2.pivot = new Vector2(0.5f, 0f);
            rt2.anchoredPosition = pos + new Vector2(0, -55);
            rt2.sizeDelta = new Vector2(22, 106);
            var img = go.AddComponent<Image>();
            img.color = col;
            img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Vertical; img.fillOrigin = 0; img.fillAmount = 0f;
            UIFactory.Label(parent, label, 20, Color.white, pos + new Vector2(0, -72), new Vector2(60, 28));
            return img;
        }

        public void InitMinimap(TrackSurface track)
        {
            trackForMap = track;
            minX = float.MaxValue; maxX = float.MinValue; minZ = float.MaxValue; maxZ = float.MinValue;
            foreach (var s in track.Samples)
            {
                minX = Mathf.Min(minX, s.position.x); maxX = Mathf.Max(maxX, s.position.x);
                minZ = Mathf.Min(minZ, s.position.z); maxZ = Mathf.Max(maxZ, s.position.z);
            }
            mapTex = new Texture2D(256, 256, TextureFormat.RGBA32, false);
            mapBase = new Color[256 * 256];
            for (int i = 0; i < mapBase.Length; i++) mapBase[i] = new Color(0, 0, 0, 0);
            for (int i = 0; i < track.Count; i++)
            {
                var s = track.Samples[i];
                Vector2 pt = WorldToMap(s.position);
                Color c = Mathf.Abs(track.Samples[i].distance - track.StartS) < 8f ? new Color(1f, 0.25f, 0.2f) : new Color(0.92f, 0.92f, 0.94f, 0.95f);
                Stamp(pt, 2, c);
            }
            mapTex.SetPixels(mapBase); mapTex.Apply();
            if (minimap != null) minimap.texture = mapTex;
        }

        Vector2 WorldToMap(Vector3 w)
        {
            float u = Mathf.InverseLerp(minX, maxX, w.x);
            float v = Mathf.InverseLerp(minZ, maxZ, w.z);
            return new Vector2(18f + u * 220f, 18f + v * 220f);
        }
        void Stamp(Vector2 p, int r, Color c)
        {
            int cx = Mathf.RoundToInt(p.x), cy = Mathf.RoundToInt(p.y);
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    int xx = cx + x, yy = cy + y;
                    if (xx >= 0 && xx < 256 && yy >= 0 && yy < 256) mapBase[yy * 256 + xx] = c;
                }
        }

        public void SetVisible(bool v) { if (root != null) root.SetActive(v); }
        public void SetCenter(string main, string sub)
        {
            if (centerText != null) centerText.text = main ?? "";
            if (subText != null) subText.text = sub ?? "";
        }
        public void SetInfo(string s) { if (infoText != null) infoText.text = s; }

        public void UpdateHUD(MotorcyclePhysics bike, string lapStr, string sectorStr, string bestStr, string lastStr, bool flashRedline)
        {
            if (bike == null || root == null || !root.activeSelf) return;
            speedText.text = Mathf.RoundToInt(bike.SpeedKmh).ToString();
            gearText.text = bike.EngineOn ? bike.Gear.ToString() : "N";
            lapText.text = lapStr; sectorText.text = sectorStr; bestText.text = bestStr; lastText.text = lastStr;

            float frac = Mathf.Clamp01(bike.Rpm / 14200f);
            for (int i = 0; i < rpmLights.Length; i++)
            {
                bool on = frac * rpmLights.Length > i;
                Color c;
                if (!on) c = new Color(0.13f, 0.13f, 0.14f);
                else if (i < 5) c = new Color(0.15f, 0.85f, 0.25f);
                else if (i < 9) c = new Color(0.98f, 0.80f, 0.12f);
                else c = (flashRedline && Time.time % 0.5f < 0.25f) ? new Color(1f, 0.1f, 0.1f) : new Color(0.9f, 0.08f, 0.08f);
                rpmLights[i].color = c;
            }
            leanText.text = string.Format("LEAN {0:F0}°  SLIDE {1:F0}°", bike.LeanDeg, bike.SlideDeg);
            if (leanMarker != null)
            {
                float lx = 620f + Mathf.Clamp(bike.LeanDeg / 68f, -1f, 1f) * 145f;
                leanMarker.anchoredPosition = new Vector2(lx, -512f);
            }
            if (thrFill != null) thrFill.fillAmount = bike.Throttle01;
            if (brkBarFill != null) brkBarFill.fillAmount = Mathf.Max(bike.BrakeFront01, bike.BrakeRear01);
            tempText.text = string.Format("F {0:F0}°C  R {1:F0}°C", bike.FrontTempC, bike.RearTempC);
            string extra = "";
            if (bike.WheelspinKmh > 8f) extra = "  •  WHEELSPIN";
            else if (Mathf.Abs(bike.SlideDeg) > 9f) extra = "  •  SLIDING";
            if (bike.Airborne) extra = "  •  AIRBORNE!";
            surfText.text = bike.SurfaceLabel + "  μ" + bike.GripMu.ToString("F2") + extra;

            mapTimer += Time.unscaledDeltaTime;
            if (mapTex != null && mapTimer > 0.08f)
            {
                mapTimer = 0f;
                Color[] px = (Color[])mapBase.Clone();
                Vector2 pt = WorldToMap(bike.Pos);
                Color dot = bike.Crashed ? new Color(1f, 0.15f, 0.1f) : new Color(0.3f, 0.85f, 1f);
                int cx = Mathf.RoundToInt(pt.x), cy = Mathf.RoundToInt(pt.y);
                for (int y = -3; y <= 3; y++)
                    for (int x = -3; x <= 3; x++)
                    {
                        if (x * x + y * y > 9) continue;
                        int xx = cx + x, yy = cy + y;
                        if (xx >= 0 && xx < 256 && yy >= 0 && yy < 256) px[yy * 256 + xx] = dot;
                    }
                mapTex.SetPixels(px); mapTex.Apply();
            }
        }
    }

    // ================= UI root (menu + pause + hud) =================
    public class GameUI : MonoBehaviour
    {
        public GameSettings Settings = new GameSettings();
        public HUDView Hud;

        public Action OnStartPressed;
        public Action OnResumePressed;
        public Action<int> OnStyleChanged;
        public Action OnSettingsLiveChanged; // bias/TC/EB/compound/touch/mute mid-session
        public Action OnRestartPressed;
        public Action OnResetPressed;
        public Action OnCameraPressed;
        public Action OnExportPressed;
        public Action OnQuitToMenuPressed;

        GameObject menuRoot, pauseRoot;
        List<Image> bikeBtnImgs = new List<Image>();
        List<Image> styleBtnImgs = new List<Image>();
        List<Image> compoundBtnImgs = new List<Image>();
        Text styleDescText, bikeDescText;
        Text tcVal, ebVal, biasVal;
        Slider tcSlider, ebSlider, biasSlider;
        Text touchToggleLbl, muteToggleLbl, manualToggleLbl;
        Text pauseTouchLbl, pauseMuteLbl;

        Color selCol = new Color(0.85f, 0.45f, 0.06f, 0.95f);
        Color unselCol = new Color(0.13f, 0.15f, 0.19f, 0.92f);

        public void Build(Transform canvas)
        {
            Hud = gameObject.AddComponent<HUDView>();
            Hud.Build(canvas);
            BuildMenu(canvas);
            BuildPause(canvas);
        }

        void Highlight(List<Image> imgs, int idx)
        {
            for (int i = 0; i < imgs.Count; i++) imgs[i].color = (i == idx ? selCol : unselCol);
        }

        void BuildMenu(Transform canvas)
        {
            menuRoot = UIFactory.FullPanel(canvas, "MainMenu", new Color(0.02f, 0.03f, 0.05f, 0.88f));
            Transform r = menuRoot.transform;
            UIFactory.Label(r, "GP BIKES LITE", 92, Color.white, new Vector2(-480, 430), new Vector2(800, 110));
            UIFactory.Label(r, "PORTIMÃO • Algarve Rollercoaster • 4.592 km • 15 corners (6L / 9R) • elevation to 12%", 30, new Color(1f, 0.72f, 0.25f), new Vector2(-480, 352), new Vector2(860, 44));
            UIFactory.Label(r, "Valencia-test MotoGP prototype • scratch-built tyre/lean physics • no AI, just you vs the clock", 26, new Color(0.75f, 0.82f, 0.95f), new Vector2(-480, 310), new Vector2(860, 36));

            // bikes (left)
            UIFactory.Label(r, "BIKE / LIVERY", 30, new Color(1f, 0.8f, 0.35f), new Vector2(-760, 252), new Vector2(380, 38), TextAnchor.MiddleLeft);
            bikeBtnImgs.Clear();
            for (int i = 0; i < Liveries.All.Length; i++)
            {
                int idx = i;
                var b = UIFactory.Button(r, "#" + Liveries.All[i].Number + "  " + Liveries.All[i].Name, new Vector2(-760, 205 - i * 52), new Vector2(380, 44),
                    unselCol, Color.white, 25, () => { Settings.LiveryIndex = idx; Highlight(bikeBtnImgs, idx); UpdateBikeDesc(); });
                bikeBtnImgs.Add(b.targetGraphic as Image);
            }
            bikeDescText = UIFactory.Label(r, "", 24, new Color(0.85f, 0.88f, 0.95f), new Vector2(-760, -140), new Vector2(390, 90), TextAnchor.UpperLeft);

            // riding styles (middle)
            UIFactory.Label(r, "RIDING STYLE", 30, new Color(1f, 0.8f, 0.35f), new Vector2(-250, 252), new Vector2(380, 38), TextAnchor.MiddleLeft);
            styleBtnImgs.Clear();
            for (int i = 0; i < RidingStyles.All.Length; i++)
            {
                int idx = i;
                var b = UIFactory.Button(r, RidingStyles.All[i].Name.Replace(" Style", ""), new Vector2(-250, 205 - i * 52), new Vector2(380, 44),
                    unselCol, Color.white, 25, () => SelectStyle(idx, true));
                styleBtnImgs.Add(b.targetGraphic as Image);
            }
            styleDescText = UIFactory.Label(r, "", 24, new Color(0.85f, 0.88f, 0.95f), new Vector2(-250, -140), new Vector2(390, 110), TextAnchor.UpperLeft);

            // setup (right)
            UIFactory.Label(r, "SETUP", 30, new Color(1f, 0.8f, 0.35f), new Vector2(560, 252), new Vector2(520, 38), TextAnchor.MiddleCenter);
            UIFactory.Label(r, "TYRE", 24, Color.white, new Vector2(330, 205), new Vector2(120, 36), TextAnchor.MiddleRight);
            compoundBtnImgs.Clear();
            string[] compNames = { "SOFT", "MEDIUM", "HARD" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var b = UIFactory.Button(r, compNames[i], new Vector2(500 + i * 140, 205), new Vector2(125, 44), unselCol, Color.white, 24,
                    () => { Settings.Compound = (TireCompound)idx; Highlight(compoundBtnImgs, idx); });
                compoundBtnImgs.Add(b.targetGraphic as Image);
            }

            tcSlider = UIFactory.SliderRow(r, "TRACTION", new Vector2(600, 130), 380, 0, 3, Settings.TractionControl, true,
                v => { Settings.TractionControl = Mathf.RoundToInt(v); if (tcVal != null) tcVal.text = Settings.TractionControl.ToString(); }, out tcVal);
            ebSlider = UIFactory.SliderRow(r, "ENG BRAKE", new Vector2(600, 62), 380, 0, 2, Settings.EngineBraking, true,
                v => { Settings.EngineBraking = Mathf.RoundToInt(v); if (ebVal != null) ebVal.text = Settings.EngineBraking.ToString(); }, out ebVal);
            biasSlider = UIFactory.SliderRow(r, "BRK BIAS F", new Vector2(600, -6), 380, 0.35f, 0.85f, Settings.BrakeBias, false,
                v => { Settings.BrakeBias = v; if (biasVal != null) biasVal.text = Mathf.RoundToInt(v * 100f) + "%"; }, out biasVal);
            tcVal.text = Settings.TractionControl.ToString();
            ebVal.text = Settings.EngineBraking.ToString();
            biasVal.text = Mathf.RoundToInt(Settings.BrakeBias * 100f) + "%";

            manualToggleLbl = ToggleButton(r, "MANUAL GEARS", new Vector2(410, -90), new Vector2(240, 46), Settings.ManualGears, v => Settings.ManualGears = v);
            touchToggleLbl = ToggleButton(r, "TOUCH UI", new Vector2(660, -90), new Vector2(240, 46), Settings.ShowTouchControls, v => Settings.ShowTouchControls = v);
            muteToggleLbl = ToggleButton(r, "MUTE", new Vector2(410, -150), new Vector2(240, 46), Settings.Muted, v => Settings.Muted = v);

            UIFactory.Label(r,
                "W throttle • S brake • SPACE front brake • A/D lean bike • Q/E hang off • , . shift (manual) • C camera • R reset • ESC pause\n" +
                "Android: on-screen THROTTLE / BRAKE / LEAN / HANG controls appear in landscape.",
                24, new Color(0.78f, 0.84f, 0.95f), new Vector2(330, -320), new Vector2(1180, 80));

            var start = UIFactory.Button(r, "START ENGINE  ▶", new Vector2(0, -440), new Vector2(560, 92), new Color(0.78f, 0.10f, 0.08f, 0.98f), Color.white, 44,
                () => OnStartPressed?.Invoke());
            start.targetGraphic.color = new Color(0.78f, 0.10f, 0.08f, 0.98f);

            Highlight(bikeBtnImgs, Settings.LiveryIndex);
            Highlight(compoundBtnImgs, (int)Settings.Compound);
            SelectStyle(Settings.StyleIndex, false);
            UpdateBikeDesc();
            menuRoot.SetActive(false);
        }

        Text ToggleButton(Transform parent, string label, Vector2 pos, Vector2 size, bool initial, Action<bool> onChange)
        {
            bool state = initial;
            Text lbl = null;
            var b = UIFactory.Button(parent, "", pos, size, unselCol, Color.white, 24, () =>
            {
                state = !state;
                onChange(state);
                if (lbl != null) lbl.text = label + ": " + (state ? "ON" : "OFF");
            });
            lbl = b.GetComponentInChildren<Text>();
            lbl.text = label + ": " + (state ? "ON" : "OFF");
            return lbl;
        }

        public void SelectStyle(int idx, bool fromUser)
        {
            Settings.StyleIndex = idx;
            Highlight(styleBtnImgs, idx);
            var s = RidingStyles.All[idx];
            if (styleDescText != null) styleDescText.text = s.Description + "\n\nHang-off " + Mathf.RoundToInt(s.HangMax * 100f) + "% • Bias " + Mathf.RoundToInt(s.BrakeBiasDefault * 100f) + "%F • TC " + s.TCDefault + " • EB " + s.EngineBrakingDefault;
            // style defaults flow into setup sliders
            Settings.TractionControl = s.TCDefault;
            Settings.EngineBraking = s.EngineBrakingDefault;
            Settings.BrakeBias = s.BrakeBiasDefault;
            if (tcSlider != null) { tcSlider.value = s.TCDefault; tcVal.text = s.TCDefault.ToString(); }
            if (ebSlider != null) { ebSlider.value = s.EngineBrakingDefault; ebVal.text = s.EngineBrakingDefault.ToString(); }
            if (biasSlider != null) { biasSlider.value = s.BrakeBiasDefault; biasVal.text = Mathf.RoundToInt(s.BrakeBiasDefault * 100f) + "%"; }
            if (fromUser) OnStyleChanged?.Invoke(idx);
        }

        void UpdateBikeDesc()
        {
            if (bikeDescText == null) return;
            var l = Liveries.All[Settings.LiveryIndex];
            bikeDescText.text = "#" + l.Number + " " + l.Rider + "\n" + (l.Camo ? "Black camo Valencia test prototype, exposed aero package." : "Factory GP machine.") + "\nPower x" + l.PowerFactor.ToString("F2") + " • " + l.Mass.ToString("F0") + " kg";
        }

        void BuildPause(Transform canvas)
        {
            pauseRoot = UIFactory.FullPanel(canvas, "PauseMenu", new Color(0.02f, 0.03f, 0.05f, 0.82f));
            Transform r = pauseRoot.transform;
            UIFactory.Label(r, "PAUSED", 64, Color.white, new Vector2(0, 380), new Vector2(600, 90));
            var y = 280;
            UIFactory.Button(r, "RESUME", new Vector2(-300, y), new Vector2(440, 64), selCol, Color.white, 32, () => OnResumePressed?.Invoke()); y -= 84;
            UIFactory.Button(r, "RESTART SESSION", new Vector2(-300, y), new Vector2(440, 64), unselCol, Color.white, 32, () => OnRestartPressed?.Invoke()); y -= 84;
            UIFactory.Button(r, "RESET TO TRACK", new Vector2(-300, y), new Vector2(440, 64), unselCol, Color.white, 32, () => OnResetPressed?.Invoke()); y -= 84;
            UIFactory.Button(r, "CAMERA", new Vector2(-300, y), new Vector2(440, 64), unselCol, Color.white, 32, () => OnCameraPressed?.Invoke()); y -= 84;
            UIFactory.Button(r, "EXPORT TELEMETRY CSV", new Vector2(-300, y), new Vector2(440, 64), unselCol, Color.white, 30, () => OnExportPressed?.Invoke()); y -= 84;
            UIFactory.Button(r, "QUIT TO MENU", new Vector2(-300, y), new Vector2(440, 64), new Color(0.45f, 0.08f, 0.08f, 0.95f), Color.white, 32, () => OnQuitToMenuPressed?.Invoke());

            UIFactory.Label(r, "RIDING STYLE (live)", 28, new Color(1f, 0.8f, 0.35f), new Vector2(320, 280), new Vector2(520, 40));
            for (int i = 0; i < RidingStyles.All.Length; i++)
            {
                int idx = i;
                UIFactory.Button(r, RidingStyles.All[i].Name.Replace(" Style", ""), new Vector2(320, 225 - i * 56), new Vector2(480, 46), unselCol, Color.white, 24, () =>
                {
                    SelectStyle(idx, true);
                    OnSettingsLiveChanged?.Invoke();
                });
            }
            pauseTouchLbl = ToggleButton(r, "TOUCH UI", new Vector2(320, -140), new Vector2(300, 52), Settings.ShowTouchControls, v => { Settings.ShowTouchControls = v; OnSettingsLiveChanged?.Invoke(); });
            pauseMuteLbl = ToggleButton(r, "MUTE", new Vector2(320, -210), new Vector2(300, 52), Settings.Muted, v => { Settings.Muted = v; OnSettingsLiveChanged?.Invoke(); });
            pauseRoot.SetActive(false);
        }

        public void ShowMenu(bool v)
        {
            if (menuRoot != null) menuRoot.SetActive(v);
            // refresh highlights from Settings (in case changed from pause)
            Highlight(bikeBtnImgs, Settings.LiveryIndex);
            Highlight(styleBtnImgs, Settings.StyleIndex);
            Highlight(compoundBtnImgs, (int)Settings.Compound);
            UpdateBikeDesc();
        }
        public void ShowHud(bool v) { if (Hud != null) Hud.SetVisible(v); }
        public void ShowPause(bool v)
        {
            if (v)
            {
                if (pauseTouchLbl != null) pauseTouchLbl.text = "TOUCH UI: " + (Settings.ShowTouchControls ? "ON" : "OFF");
                if (pauseMuteLbl != null) pauseMuteLbl.text = "MUTE: " + (Settings.Muted ? "ON" : "OFF");
            }
            if (pauseRoot != null) pauseRoot.SetActive(v);
        }
        public bool MenuVisible => menuRoot != null && menuRoot.activeSelf;
    }
}
