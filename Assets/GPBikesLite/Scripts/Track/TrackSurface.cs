using UnityEngine;

namespace GPBikesLite
{
    public struct TrackSample
    {
        public Vector3 position;
        public Vector3 tangent;     // forward, normalised (includes elevation slope)
        public Vector3 lateral;     // right direction on road plane
        public float distance;      // arc length s (m)
        public float signedCurvature; // >0 = right hand corner (1/m)
        public float width;         // full asphalt width (m)
        public float idealOffset;   // ideal-line lateral offset (m, +right)
        public float banking;       // road cross-slope: dy per metre towards +lateral
    }

    public struct TrackQuery
    {
        public int nearestIndex;
        public float s;               // arc length, wraps [0,TrackLength)
        public float lateral;         // signed offset from centreline (+right)
        public float idealLateral;    // offset of ideal line at this s
        public float offsetFromIdeal; // lateral - idealLateral
        public float groundY;
        public float slopePitchRad;   // road pitch along tangent (+uphill)
        public float curvature;       // signed copy
        public float halfWidth;
        public float verticalCurvature; // d2y/ds2 approx (for crest load)
    }

    /// <summary>
    /// Portimao centreline representation.
    /// Built from ~49 hand-placed control points (following the real 4.592 km
    /// Algarve layout: main straight, blind downhill T1, Lagos T3 hairpin,
    /// T5 hairpin, climb to T10/T11, T13 blind crest, Galp T15) and resampled
    /// to uniform arc-length spacing. Also answers "where is the bike relative
    /// to the track" for physics (grip, marbles, off-track), laps and resets.
    /// </summary>
    public class TrackSurface : MonoBehaviour
    {
        public TrackSample[] Samples;
        public float TrackLength { get; private set; }
        public float StartS { get; private set; } // s of the start/finish line
        public const float TargetLength = 4592f;  // Portimao bike layout (m)

        public int Count => Samples != null ? Samples.Length : 0;

        // Real layout points are stored explicitly as (x, z, elev) for readability.
        struct CP { public float x, z, y; public CP(float x, float z, float y){ this.x=x; this.z=z; this.y=y; } }

        static readonly CP[] Points =
        {
            new CP(-700,-340,  0), new CP(-350,-350,  2), new CP(   0,-350,  4),
            new CP( 350,-350,  6), new CP( 680,-345,  7), new CP( 860,-330,  3),
            new CP( 945,-235, -5), new CP( 960, -90,-13), new CP( 915,  55,-17), // T1 downhill, T2, T3 entry
            new CP( 855, 135,-13), new CP( 795, 120,-10), new CP( 785,  10, -5), // T3 Lagos hairpin
            new CP( 825,-145,  0), new CP( 640,-185,  3),                       // T4
            new CP( 300,-190,  5), new CP( -50,-185,  6), new CP(-300,-175,  5), // middle straight west
            new CP(-385,-150,  4), new CP(-355, -85,  3), new CP(-140, -55,  2), // T5 hairpin
            new CP(  90, -30, -1), new CP( 310, -65,  0), new CP( 530, -85,  2), // T6, T7
            new CP( 650,  -5,  3), new CP( 685, 115,  0), new CP( 615, 175, -2), // T8 Samsung
            new CP( 410, 135, -3), new CP( 150,  85, -2), new CP( -85, 150, -4), // back west, T9
            new CP(-265, 250, -1), new CP(-325, 335,  5), new CP(-240, 365,  8), // T10 downhill entry
            new CP(-240, 275, 13), new CP(-255, 165, 17),                       // T11 Portimao climb, T12
            new CP(-345,  85, 21), new CP(-455,  15, 24),                       // climb NW
            new CP(-535, -45, 25), new CP(-565,-105, 23), new CP(-490, -35, 21), // T13 blind crest hairpin
            new CP(-425,  75, 17), new CP(-475, 175, 13), new CP(-555, 255,  9), // down to T14
            new CP(-545, 315,  8), new CP(-470, 295,  9), new CP(-475, 205, 12), // T14 Sagres hairpin
            new CP(-555, 105, 16), new CP(-675, -35, 19), new CP(-750,-195, 14), // west edge up to T15
            new CP(-705,-305,  6),                                              // T15 Galp, final descent to straight
        };

        Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        public void BuildSamples()
        {
            int n = Points.Length;
            Vector3[] ctrl = new Vector3[n];
            for (int i = 0; i < n; i++) ctrl[i] = new Vector3(Points[i].x, Points[i].y, Points[i].z);

            // Dense sample of the closed spline, measure length, uniform-scale XZ to 4592 m.
            const int densePerSeg = 40;
            int denseCount = n * densePerSeg;
            Vector3[] dense = new Vector3[denseCount];
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = ctrl[(i - 1 + n) % n], p1 = ctrl[i], p2 = ctrl[(i + 1) % n], p3 = ctrl[(i + 2) % n];
                for (int j = 0; j < densePerSeg; j++)
                    dense[i * densePerSeg + j] = CatmullRom(p0, p1, p2, p3, j / (float)densePerSeg);
            }
            float len = 0f;
            for (int i = 0; i < denseCount; i++)
                len += Vector3.Distance(dense[i], dense[(i + 1) % denseCount]);
            float scaleXZ = TargetLength / len;
            // Uniform similarity scale (including Y) so corner radii AND gradients
            // stay proportional to the real 4.592 km layout (max ~12% at Portimao).
            for (int i = 0; i < denseCount; i++)
                dense[i] = dense[i] * scaleXZ;

            // Resample uniformly by arc length.
            TrackLength = TargetLength;
            int count = 1200;
            Samples = new TrackSample[count];
            float step = TrackLength / count;
            // cumulative lengths of dense (scaled)
            float[] cum = new float[denseCount + 1];
            for (int i = 0; i < denseCount; i++)
                cum[i + 1] = cum[i] + Vector3.Distance(dense[i], dense[(i + 1) % denseCount]);
            float total = cum[denseCount];
            float scaleFix = TrackLength / total; // ~1, absorbs numeric drift
            int seg = 0;
            for (int i = 0; i < count; i++)
            {
                float d = i * step / scaleFix;
                while (seg < denseCount && cum[seg + 1] < d) seg++;
                int i0 = seg % denseCount, i1 = (seg + 1) % denseCount;
                float segLen = Mathf.Max(1e-4f, cum[seg + 1] - cum[seg]);
                float t = Mathf.Clamp01((d - cum[seg]) / segLen);
                Vector3 pos = Vector3.Lerp(dense[i0], dense[i1], t);
                Samples[i].position = pos;
                Samples[i].distance = i * step;
            }

            // Slope limiter: no grade steeper than 14% anywhere (Portimao peaks ~12% downhill).
            // Removes spline overshoot spikes at hairpin tips without flattening the big climbs.
            float maxDy = 0.14f * step;
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 1; i < count; i++)
                {
                    float prevY = Samples[i - 1].position.y;
                    Samples[i].position.y = Mathf.Clamp(Samples[i].position.y, prevY - maxDy, prevY + maxDy);
                }
                for (int i = count - 2; i >= 0; i--)
                {
                    float nextY = Samples[i + 1].position.y;
                    Samples[i].position.y = Mathf.Clamp(Samples[i].position.y, nextY - maxDy, nextY + maxDy);
                }
            }

            // Tangents / laterals / curvature
            for (int i = 0; i < count; i++)
            {
                var prev = Samples[(i - 1 + count) % count].position;
                var next = Samples[(i + 1) % count].position;
                Vector3 tan = (next - prev);
                tan.Normalize();
                Samples[i].tangent = tan;
                Vector3 lat = Vector3.Cross(Vector3.up, tan);
                if (lat.sqrMagnitude < 1e-6f) lat = Vector3.right; else lat.Normalize();
                // ensure flat-ish lateral (road plane) then re-orthogonalise tangent
                Samples[i].lateral = lat;
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 t0 = Samples[(i - 3 + count) % count].tangent;
                Vector3 t1 = Samples[(i + 3) % count].tangent;
                float signed = Vector3.Cross(t0, t1).y; // >0 right turn (Unity left-handed, verified for +Z -> +X)
                float ds = Mathf.Max(1f, Samples[(i + 3) % count].distance - Samples[(i - 3 + count) % count].distance + step * 0f);
                // ds across wrap is wrong; use nominal spacing *6 instead:
                ds = step * 6f;
                Samples[i].signedCurvature = signed / ds * 6f; // scaled angle/length
                Samples[i].signedCurvature = Mathf.Clamp(Samples[i].signedCurvature, -0.05f, 0.05f);

                // width: 18 m on main straight (around start line), 15 m elsewhere
                float s = Samples[i].distance;
                float distToStartZone = Mathf.Min(Mathf.Abs(WrapDist(s, 0f)), 9999f);
                Samples[i].width = 15f;
                // decided after StartS known below; temporary
                _ = distToStartZone;
            }

            // Start line: nearest sample to control point 3 (0,-350) scaled
            Vector3 startPos = new Vector3(0f, 4f * scaleXZ, -350f * scaleXZ);
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                float d = (Samples[i].position - startPos).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            StartS = Samples[best].distance;

            // Widths + ideal line + banking (smoothed passes)
            float[] ideal = new float[count];
            float[] bank = new float[count];
            for (int i = 0; i < count; i++)
            {
                float dStart = CircularDistance(Samples[i].distance, StartS, TrackLength);
                bool onMainStraight = (dStart > -480f && dStart < 380f);
                Samples[i].width = onMainStraight ? 18f : 15f;
                float curv = Samples[i].signedCurvature;
                ideal[i] = Mathf.Clamp(curv * 260f, -5.5f, 5.5f); // apex is inside: right turn (curv>0) -> offset right (+)
                bank[i] = Mathf.Clamp(-curv * 1.6f, -0.045f, 0.045f); // outside edge higher in a corner
            }
            SmoothCircular(ideal, 26);
            SmoothCircular(bank, 18);
            for (int i = 0; i < count; i++)
            {
                Samples[i].idealOffset = ideal[i];
                Samples[i].banking = bank[i];
            }
        }

        void SmoothCircular(float[] a, int passes)
        {
            int n = a.Length;
            float[] b = new float[n];
            for (int p = 0; p < passes; p++)
            {
                for (int i = 0; i < n; i++)
                    b[i] = (a[(i - 1 + n) % n] + a[i] * 2f + a[(i + 1) % n]) * 0.25f;
                System.Array.Copy(b, a, n);
            }
        }

        public static float CircularDistance(float s, float reference, float total)
        {
            float d = s - reference;
            if (d > total * 0.5f) d -= total;
            if (d < -total * 0.5f) d += total;
            return d;
        }

        static float WrapDist(float a, float b) { return a - b; }

        public TrackSample SampleAt(float s)
        {
            s = Mathf.Repeat(s, TrackLength);
            float f = s / TrackLength * Count;
            int i = Mathf.FloorToInt(f) % Count;
            return Samples[i];
        }

        public TrackQuery Query(Vector3 worldPos, int hintIndex)
        {
            TrackQuery q = new TrackQuery();
            int count = Count;
            int best = 0;
            if (hintIndex >= 0 && hintIndex < count)
            {
                best = hintIndex;
                float bd = (Samples[best].position - worldPos).sqrMagnitude;
                for (int k = -70; k <= 70; k++)
                {
                    int i = (hintIndex + k) % count; if (i < 0) i += count;
                    float d = (Samples[i].position - worldPos).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
            }
            else
            {
                float bd = float.MaxValue;
                for (int i = 0; i < count; i += 4)
                {
                    float d = (Samples[i].position - worldPos).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
                for (int k = -6; k <= 6; k++)
                {
                    int i = (best + k) % count; if (i < 0) i += count;
                    float d = (Samples[i].position - worldPos).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
            }

            var smp = Samples[best];
            Vector3 rel = worldPos - smp.position;
            float lat = Vector3.Dot(rel, smp.lateral);
            float along = Vector3.Dot(rel, smp.tangent);
            float step = TrackLength / count;
            float frac = Mathf.Clamp(along / step, -1f, 1f);
            int next = (best + 1) % count;
            float sFrac = smp.distance + frac * step;
            // interpolate ideal/banking between samples
            float t = Mathf.Clamp01(frac * 0.5f + 0.5f);
            float ideal = Mathf.Lerp(Samples[(best - 1 + count) % count].idealOffset, Samples[next].idealOffset, t);
            float banking = Mathf.Lerp(Samples[(best - 1 + count) % count].banking, smp.banking, t);
            Vector3 posAtLat = smp.position + smp.lateral * lat;
            float pitch = Mathf.Atan2(smp.tangent.y, new Vector2(smp.tangent.x, smp.tangent.z).magnitude);

            // vertical curvature from neighbours (crest detection)
            float yPrev = Samples[(best - 4 + count) % count].position.y;
            float yNext = Samples[(best + 4) % count].position.y;
            float span = step * 8f;
            float curvY = (yPrev - 2f * smp.position.y + yNext) / (span * span);

            q.nearestIndex = best;
            q.s = Mathf.Repeat(sFrac, TrackLength);
            q.lateral = lat;
            q.idealLateral = ideal;
            q.offsetFromIdeal = lat - ideal;
            q.groundY = posAtLat.y + banking * lat;
            q.slopePitchRad = pitch;
            q.curvature = smp.signedCurvature;
            q.halfWidth = smp.width * 0.5f;
            q.verticalCurvature = curvY;
            return q;
        }

        public Vector3 PositionAt(float s, float lateralOffset, out Vector3 tangent, out Vector3 lateralDir)
        {
            s = Mathf.Repeat(s, TrackLength);
            float f = s / TrackLength * Count;
            int i = Mathf.FloorToInt(f) % Count;
            int j = (i + 1) % Count;
            float t = f - Mathf.Floor(f);
            Vector3 pos = Vector3.Lerp(Samples[i].position, Samples[j].position, t);
            tangent = Vector3.Lerp(Samples[i].tangent, Samples[j].tangent, t).normalized;
            lateralDir = Vector3.Lerp(Samples[i].lateral, Samples[j].lateral, t).normalized;
            float banking = Mathf.Lerp(Samples[i].banking, Samples[j].banking, t);
            pos += lateralDir * lateralOffset;
            pos.y += banking * lateralOffset;
            return pos;
        }

        public float YawOf(Vector3 tangent)
        {
            return Mathf.Atan2(tangent.x, tangent.z); // Unity yaw: forward +Z at 0
        }
    }
}
