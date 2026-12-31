using UnityEngine;

namespace GPBikesLite
{
    /// <summary>
    /// Procedural engine + wind + skid audio (no audio assets).
    /// A looping harmonic saw-ish waveform is pitch-shifted by RPM; a filtered
    /// noise loop serves wind (speed) and tyre skid (slide) layers.
    /// </summary>
    public class EngineAudio : MonoBehaviour
    {
        AudioSource engineSrc, windSrc, skidSrc;
        MotorcyclePhysics phys;

        public void Rebind(MotorcyclePhysics bike) { phys = bike; }

        public void Init(MotorcyclePhysics bike)
        {
            phys = bike;
            engineSrc = gameObject.AddComponent<AudioSource>();
            engineSrc.clip = MakeToneLoop(22050);
            engineSrc.loop = true;
            engineSrc.playOnAwake = false;

            windSrc = gameObject.AddComponent<AudioSource>();
            windSrc.clip = MakeNoiseLoop(22050, 0.35f);
            windSrc.loop = true;
            windSrc.playOnAwake = false;

            skidSrc = gameObject.AddComponent<AudioSource>();
            skidSrc.clip = MakeNoiseLoop(22050, 0.9f);
            skidSrc.loop = true;
            skidSrc.playOnAwake = false;

            engineSrc.Play(); windSrc.Play(); skidSrc.Play();
        }

        static AudioClip MakeToneLoop(int sampleRate)
        {
            int len = sampleRate;
            return AudioClip.Create("EngineLoop", len, 1, sampleRate, (float[] data) =>
            {
                // one cycle-rich saw with sub thump; pitch via playback rate
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)sampleRate;
                    float f = 55f; // base cycle; src.pitch scales it
                    float ph = 2f * Mathf.PI * f * t;
                    float s = 0f;
                    s += Mathf.Sin(ph) * 0.55f;
                    s += Mathf.Sin(ph * 2f) * 0.28f;
                    s += Mathf.Sin(ph * 3f) * 0.16f;
                    s += Mathf.Sin(ph * 4f) * 0.08f;
                    // slight pulse per cycle for exhaust chop
                    s *= 0.82f + 0.18f * Mathf.Sin(ph);
                    data[i] = s * 0.85f;
                }
            });
        }

        static AudioClip MakeNoiseLoop(int sampleRate, float smooth)
        {
            int len = sampleRate;
            float state = 0f;
            float[] raw = new float[len];
            System.Random rng = new System.Random(99);
            for (int i = 0; i < len; i++) raw[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            return AudioClip.Create("NoiseLoop", len, 1, sampleRate, (float[] data) =>
            {
                for (int i = 0; i < data.Length; i++)
                {
                    state += (raw[i % len] - state) * smooth;
                    data[i] = state * 1.4f;
                }
                // loop click avoidance: fade ends into each other roughly
                int fade = sampleRate / 20;
                for (int i = 0; i < fade; i++)
                {
                    float k = i / (float)fade;
                    data[i] = data[i] * k + data[data.Length - 1 - i] * (1f - k) * 0f;
                }
            });
        }

        void Update()
        {
            if (phys == null || engineSrc == null) return;
            bool on = phys.EngineOn;
            float rpmFrac = Mathf.Clamp01(phys.Rpm / 14200f);
            engineSrc.pitch = on ? (0.55f + rpmFrac * 2.6f) : 0.55f;
            engineSrc.volume = on ? (0.22f + phys.Throttle01 * 0.34f + rpmFrac * 0.18f) : 0.08f;
            if (phys.Crashed) engineSrc.volume *= 0.25f;

            float kmh = phys.SpeedKmh;
            windSrc.volume = on ? Mathf.Clamp01((kmh - 60f) / 260f) * 0.30f : 0f;
            windSrc.pitch = 0.8f + kmh * 0.002f;

            float slideAmt = Mathf.Clamp01((Mathf.Abs(phys.SlideDeg) - 6f) / 22f);
            float spinAmt = Mathf.Clamp01(phys.WheelspinKmh / 45f);
            skidSrc.volume = on ? Mathf.Max(slideAmt, spinAmt * 0.8f) * 0.28f : 0f;
            skidSrc.pitch = 0.7f + slideAmt * 0.6f;
        }

        public void SetMuted(bool muted)
        {
            if (engineSrc != null) engineSrc.mute = muted;
            if (windSrc != null) windSrc.mute = muted;
            if (skidSrc != null) skidSrc.mute = muted;
        }
    }
}
