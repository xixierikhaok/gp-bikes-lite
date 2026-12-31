using UnityEngine;

namespace GPBikesLite
{
    public enum CamMode { Chase, Cockpit, TV }

    /// <summary>Chase / onboard cockpit / broadcast TV cameras.</summary>
    public class RaceCamera : MonoBehaviour
    {
        public MotorcyclePhysics Bike;
        public CamMode Mode = CamMode.Chase;
        public float FovBase = 62f;

        Camera cam;
        Vector3 chasePos;
        bool chaseInit;
        float tvAnchorS = -1f;

        void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = gameObject.AddComponent<Camera>();
            cam.fieldOfView = FovBase;
            chaseInit = false;
        }

        public void Cycle()
        {
            Mode = (CamMode)(((int)Mode + 1) % 3);
            chaseInit = false;
            ApplyHelmetVisibility();
        }

        public void SetMode(CamMode m)
        {
            Mode = m; chaseInit = false; ApplyHelmetVisibility();
        }

        void ApplyHelmetVisibility()
        {
            if (Bike != null && Bike.Model != null && Bike.Model.Helmet != null)
                Bike.Model.Helmet.SetActive(Mode != CamMode.Cockpit);
        }

        void LateUpdate()
        {
            if (Bike == null || Bike.Track == null) return;
            float kmh = Bike.SpeedKmh;

            if (Mode == CamMode.Cockpit)
            {
                ApplyHelmetVisibility(); // hide own helmet (also covers freshly rebuilt bikes)
                // attached at rider head, looks along bike heading with partial lean roll (GP Bikes FPV feel)
                Transform head = (Bike.Model != null ? Bike.Model.HeadPivot : null);
                if (head != null)
                {
                    Vector3 hp = head.position + Vector3.up * 0.10f;
                    transform.position = hp;
                    Quaternion yawQ = Quaternion.Euler(0, Bike.HeadingRad * Mathf.Rad2Deg, 0);
                    Quaternion pitchQ = Quaternion.Euler(-4f - Bike.PitchDeg * 0.35f, 0, 0);
                    Quaternion rollQ = Quaternion.Euler(0, 0, -Bike.LeanDeg * 0.45f);
                    transform.rotation = yawQ * pitchQ * rollQ;
                    cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 78f + Mathf.Clamp01(kmh / 320f) * 8f, 0.12f);
                }
                return;
            }

            ApplyHelmetVisibility();

            if (Mode == CamMode.TV)
            {
                // broadcast camera parked beside the track ahead of the bike, pans to follow
                var q = Bike.LastQuery;
                if (tvAnchorS < 0f || Vector3.Distance(transform.position, Bike.Pos) > 260f || Vector3.Distance(transform.position, Bike.Pos) < 18f)
                {
                    tvAnchorS = q.s + 65f;
                    Vector3 tan, lat;
                    float side = (Mathf.Floor(q.s / 500f) % 2f == 0f) ? -1f : 1f;
                    Vector3 p = Bike.Track.PositionAt(tvAnchorS, side * 26f, out tan, out lat);
                    p.y += 7f;
                    transform.position = p;
                }
                transform.LookAt(Bike.Pos + Vector3.up * 0.9f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 46f, 0.08f);
                return;
            }

            // Chase: spring behind the *velocity* direction blended with heading (stable in slides)
            float speed = Bike.VelocityVec3.magnitude;
            Vector3 velDir = speed > 2f ? Bike.VelocityVec3.normalized : Vector3.zero;
            Vector3 headDir = Quaternion.Euler(0, Bike.HeadingRad * Mathf.Rad2Deg, 0) * Vector3.forward;
            Vector3 behindDir = (velDir * 0.55f + headDir * 0.45f).normalized;
            float backDist = Mathf.Lerp(6.8f, 8.6f, Mathf.Clamp01(kmh / 320f));
            float height = Mathf.Lerp(2.5f, 2.1f, Mathf.Clamp01(kmh / 320f));
            Vector3 desired = Bike.Pos + Vector3.up * 1.0f - behindDir * backDist + Vector3.up * height;
            // keep camera above ground
            var gq = Bike.Track.Query(desired, Bike.LastQuery.nearestIndex);
            if (desired.y < gq.groundY + 0.7f) desired.y = gq.groundY + 0.7f;
            if (!chaseInit) { chasePos = desired; chaseInit = true; }
            float k = 1f - Mathf.Exp(-Time.deltaTime * 7f);
            chasePos = Vector3.Lerp(chasePos, desired, k);
            transform.position = chasePos;
            Vector3 lookTarget = Bike.Pos + Vector3.up * 1.05f + behindDir * (2.2f + kmh * 0.012f);
            transform.LookAt(lookTarget);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, FovBase + Mathf.Clamp01(kmh / 340f) * 12f, 0.06f);
        }
    }
}
