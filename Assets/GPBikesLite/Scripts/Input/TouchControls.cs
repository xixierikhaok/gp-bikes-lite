using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GPBikesLite
{
    /// <summary>Vertical touch throttle: value = finger height in the zone.</summary>
    public class TouchThrottleZone : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RiderInput InputRef;
        public Image Fill;
        RectTransform rect;

        void Awake() { rect = GetComponent<RectTransform>(); }

        void Apply(PointerEventData e)
        {
            Vector2 local;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out local))
            {
                float h = rect.rect.height;
                float v = Mathf.Clamp01((local.y + h * 0.5f) / h);
                if (InputRef != null) InputRef.TouchThrottle = v;
                if (Fill != null)
                {
                    Fill.fillAmount = v;
                }
            }
        }
        public void OnPointerDown(PointerEventData e) { Apply(e); }
        public void OnDrag(PointerEventData e) { Apply(e); }
        public void OnPointerUp(PointerEventData e) { if (InputRef != null) InputRef.TouchThrottle = 0f; if (Fill != null) Fill.fillAmount = 0f; }
    }

    public class TouchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public System.Action<bool> OnHold;
        public void OnPointerDown(PointerEventData e) { OnHold?.Invoke(true); }
        public void OnPointerUp(PointerEventData e) { OnHold?.Invoke(false); }
        public void OnPointerExit(PointerEventData e) { OnHold?.Invoke(false); }
    }

    /// <summary>
    /// Android on-screen controls, built in code (no prefabs):
    /// left: lean ◀ ▶ + hang toggle; right: analog throttle slider zone,
    /// BRAKE, rear brake, CAM / RESET / PAUSE column.
    /// Shown automatically on handheld/touch devices; can be forced on PC for testing.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        public RiderInput InputRef;
        public GameObject Root;
        public bool HangToggleState;
        public System.Action OnCamera;
        public System.Action OnReset;
        public System.Action OnPause;
        Image hangBtnImg;

        public bool ShouldShowDefault()
        {
#if UNITY_ANDROID || UNITY_IOS
            return true;
#else
            return SystemInfo.deviceType == DeviceType.Handheld || Input.touchSupported;
#endif
        }

        static Text MakeLabel(Transform parent, string text, float size, Color col, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = new GameObject("Lbl");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = sizeDelta;
            var t = go.AddComponent<Text>();
            t.text = text; t.fontSize = Mathf.RoundToInt(size);
            t.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            t.color = col; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        static GameObject MakeButton(Transform parent, string text, Vector2 pos, Vector2 size, Color bg, float fontSize = 30f)
        {
            GameObject go = new GameObject("Btn_" + text);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = new Color(bg.r, bg.g, bg.b, 0.72f);
            MakeLabel(go.transform, text, fontSize, Color.white, Vector2.zero, size * 0.96f);
            return go;
        }

        public void Build(Transform canvasParent, RiderInput input)
        {
            InputRef = input;
            Root = new GameObject("TouchControls");
            Root.transform.SetParent(canvasParent, false);
            var full = Root.AddComponent<RectTransform>();
            full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one;
            full.offsetMin = Vector2.zero; full.offsetMax = Vector2.zero;

            // Reference-resolution based offsets (CanvasScaler handles scaling).
            // LEFT cluster: lean buttons
            var btnL = MakeButton(Root.transform, "◀ LEAN", new Vector2(-720, -235), new Vector2(210, 110), new Color(0.12f, 0.14f, 0.18f), 34);
            var hbL = btnL.AddComponent<TouchHoldButton>();
            hbL.OnHold = down => { if (InputRef != null) InputRef.TouchLean = down ? -1f : (InputRef.TouchLean < 0f ? 0f : InputRef.TouchLean); };
            var btnR = MakeButton(Root.transform, "LEAN ▶", new Vector2(-470, -235), new Vector2(210, 110), new Color(0.12f, 0.14f, 0.18f), 34);
            var hbR = btnR.AddComponent<TouchHoldButton>();
            hbR.OnHold = down => { if (InputRef != null) InputRef.TouchLean = down ? 1f : (InputRef.TouchLean > 0f ? 0f : InputRef.TouchLean); };

            var btnHang = MakeButton(Root.transform, "HANG OFF", new Vector2(-595, -360), new Vector2(280, 82), new Color(0.45f, 0.30f, 0.05f), 30);
            hangBtnImg = btnHang.GetComponent<Image>();
            btnHang.AddComponent<TouchHoldButton>().OnHold = down =>
            {
                if (!down) return; // toggle on press, stays until pressed again
                HangToggleState = !HangToggleState;
                if (InputRef != null) InputRef.TouchHangHold = HangToggleState;
                if (hangBtnImg != null) hangBtnImg.color = HangToggleState ? new Color(0.85f, 0.55f, 0.08f, 0.85f) : new Color(0.45f, 0.30f, 0.05f, 0.72f);
            };

            // RIGHT cluster: throttle zone (vertical)
            GameObject thrZone = new GameObject("ThrottleZone");
            thrZone.transform.SetParent(Root.transform, false);
            var thrRt = thrZone.AddComponent<RectTransform>();
            thrRt.anchorMin = new Vector2(0.5f, 0.5f); thrRt.anchorMax = new Vector2(0.5f, 0.5f);
            thrRt.anchoredPosition = new Vector2(800, -200); thrRt.sizeDelta = new Vector2(120, 340);
            var thrImg = thrZone.AddComponent<Image>();
            thrImg.color = new Color(0.10f, 0.35f, 0.12f, 0.55f);
            // fill child (bottom anchored)
            GameObject fillGO = new GameObject("Fill");
            fillGO.transform.SetParent(thrZone.transform, false);
            var fillRt = fillGO.AddComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0, 0); fillRt.anchorMax = new Vector2(1, 0);
            fillRt.pivot = new Vector2(0.5f, 0);
            fillRt.sizeDelta = new Vector2(0, 340);
            fillRt.anchoredPosition = Vector2.zero;
            var fillImg = fillGO.AddComponent<Image>();
            fillImg.color = new Color(0.25f, 0.85f, 0.30f, 0.75f);
            fillImg.type = Image.Type.Filled; fillImg.fillMethod = Image.FillMethod.Vertical; fillImg.fillOrigin = 0; fillImg.fillAmount = 0f;
            var zone = thrZone.AddComponent<TouchThrottleZone>();
            zone.InputRef = InputRef; zone.Fill = fillImg;
            MakeLabel(thrZone.transform, "THROTTLE ↕", 26, Color.white, new Vector2(0, 185), new Vector2(200, 40));

            var btnBrake = MakeButton(Root.transform, "BRAKE", new Vector2(620, -330), new Vector2(190, 120), new Color(0.55f, 0.08f, 0.08f), 34);
            btnBrake.AddComponent<TouchHoldButton>().OnHold = down => { if (InputRef != null) InputRef.TouchBrake = down ? 1f : 0f; };
            var btnRear = MakeButton(Root.transform, "REAR", new Vector2(800, -420), new Vector2(150, 70), new Color(0.40f, 0.10f, 0.10f), 26);
            btnRear.AddComponent<TouchHoldButton>().OnHold = down => { if (InputRef != null) InputRef.TouchRearBrake = down ? 1f : 0f; };

            // top-right utility column (inside touch root but positioned center-based)
            var btnCam = MakeButton(Root.transform, "CAM", new Vector2(880, 430), new Vector2(120, 64), new Color(0.15f, 0.18f, 0.24f), 28);
            btnCam.AddComponent<Button>().onClick.AddListener(() => OnCamera?.Invoke());
            var btnReset = MakeButton(Root.transform, "RESET", new Vector2(880, 355), new Vector2(120, 64), new Color(0.15f, 0.18f, 0.24f), 24);
            btnReset.AddComponent<Button>().onClick.AddListener(() => OnReset?.Invoke());
            var btnPause = MakeButton(Root.transform, "❚❚", new Vector2(880, 280), new Vector2(120, 64), new Color(0.15f, 0.18f, 0.24f), 28);
            btnPause.AddComponent<Button>().onClick.AddListener(() => OnPause?.Invoke());

            Root.SetActive(false);
        }

        public void SetVisible(bool v) { if (Root != null) Root.SetActive(v); }
        public bool Visible => Root != null && Root.activeSelf;
    }
}
