using UnityEngine;

namespace GPBikesLite
{
    public enum TireCompound { Soft, Medium, Hard }

    /// <summary>
    /// A riding style changes how the PHYSICAL rider uses the bike:
    /// how much he hangs off, brake bias preference, engine braking,
    /// traction-control allowance, throttle map aggression, how much rear
    /// slide is provoked/allowed ("backing it in") and steering feel.
    /// Numbers are tuned against MotorcyclePhysics.
    /// </summary>
    public class RidingStyleDefinition
    {
        public string Name;
        public string Description;
        public float LeanGain;         // rider lean torque gain
        public float HangMax;          // max lateral COM shift (m, -1..1 scaled in physics)
        public float AutoHang;         // 0..1 auto hang-off in corners
        public float BrakeBiasDefault; // 0..1 front share
        public int EngineBrakingDefault; // 0..2
        public int TCDefault;          // 0..3 (0 = off)
        public float ThrottleMap;      // exponent: <1 aggressive, >1 smooth
        public float SlideAllowance;   // rear slide provoked (downshift / rear brake)
        public float SteerDamping;     // extra lean damping feel
        public float TrailBrake;       // how much brake held into corner turn-in
        public float RiderForward;     // rider slides forward under braking (load front)
    }

    public static class RidingStyles
    {
        public static readonly RidingStyleDefinition[] All =
        {
            new RidingStyleDefinition{
                Name="Valencia Test", Description="Prototype test rider - balanced, systematic, aero test bike. Smooth inputs, medium TC.",
                LeanGain=1.0f, HangMax=0.55f, AutoHang=0.6f, BrakeBiasDefault=0.62f, EngineBrakingDefault=1, TCDefault=2,
                ThrottleMap=1.0f, SlideAllowance=0.45f, SteerDamping=1.0f, TrailBrake=0.3f, RiderForward=0.5f },
            new RidingStyleDefinition{
                Name="Marc Marquez Style", Description="Elbow-out extreme: very late braking, maximum hang-off, backs it in on downshift, loves rear slide.",
                LeanGain=1.22f, HangMax=0.95f, AutoHang=1.0f, BrakeBiasDefault=0.68f, EngineBrakingDefault=2, TCDefault=1,
                ThrottleMap=0.72f, SlideAllowance=1.0f, SteerDamping=0.82f, TrailBrake=0.75f, RiderForward=0.9f },
            new RidingStyleDefinition{
                Name="Valentino Rossi Style", Description="Flowing wide lines: early turn-in, holds mid-corner speed, gentle roll-on, leg-out flair on entry.",
                LeanGain=0.95f, HangMax=0.75f, AutoHang=0.75f, BrakeBiasDefault=0.60f, EngineBrakingDefault=1, TCDefault=2,
                ThrottleMap=1.25f, SlideAllowance=0.55f, SteerDamping=1.08f, TrailBrake=0.45f, RiderForward=0.45f },
            new RidingStyleDefinition{
                Name="Jorge Lorenzo Style", Description="Precision corner-speed: maximum lean angle, almost no slide, silky throttle, perfect lines.",
                LeanGain=1.05f, HangMax=0.85f, AutoHang=0.85f, BrakeBiasDefault=0.64f, EngineBrakingDefault=1, TCDefault=3,
                ThrottleMap=1.45f, SlideAllowance=0.18f, SteerDamping=1.15f, TrailBrake=0.2f, RiderForward=0.55f },
            new RidingStyleDefinition{
                Name="Quartararo Style", Description="Stop-and-turn: brutal front brake, bike stops straight then rotates sharply into apex.",
                LeanGain=1.15f, HangMax=0.8f, AutoHang=0.9f, BrakeBiasDefault=0.72f, EngineBrakingDefault=2, TCDefault=2,
                ThrottleMap=0.9f, SlideAllowance=0.35f, SteerDamping=0.9f, TrailBrake=0.15f, RiderForward=1.0f },
            new RidingStyleDefinition{
                Name="Bagnaia Style", Description="Ducati stability: huge braking stability, holeshot squat, rear-anchored drive out of corners.",
                LeanGain=0.98f, HangMax=0.7f, AutoHang=0.7f, BrakeBiasDefault=0.66f, EngineBrakingDefault=2, TCDefault=3,
                ThrottleMap=0.85f, SlideAllowance=0.65f, SteerDamping=1.2f, TrailBrake=0.5f, RiderForward=0.65f },
        };
    }

    public class LiveryDefinition
    {
        public string Name;
        public string Number;
        public string Rider;
        public Color Primary;
        public Color Secondary;
        public Color Accent;
        public Color Carbon;
        public Color Suit;
        public Color Helmet;
        public bool Camo;
        public float Mass;      // kg (bike+rider wet-ish variance)
        public float PowerFactor;
        public float GripBias;  // chassis/aero character
    }

    public static class Liveries
    {
        public static readonly LiveryDefinition[] All =
        {
            new LiveryDefinition{ Name="Valencia Test Prototype", Number="01", Rider="TEST RIDER", Camo=true,
                Primary=new Color(0.16f,0.16f,0.18f), Secondary=new Color(0.30f,0.31f,0.34f), Accent=new Color(1f,0.55f,0.08f),
                Carbon=new Color(0.07f,0.07f,0.08f), Suit=new Color(0.14f,0.14f,0.16f), Helmet=new Color(0.85f,0.85f,0.87f),
                Mass=168f, PowerFactor=1.0f, GripBias=1.0f },
            new LiveryDefinition{ Name="Ducati Lenovo GP25", Number="63", Rider="BAGNAIA", Camo=false,
                Primary=new Color(0.78f,0.05f,0.08f), Secondary=new Color(0.10f,0.10f,0.12f), Accent=new Color(1f,1f,1f),
                Carbon=new Color(0.08f,0.08f,0.09f), Suit=new Color(0.78f,0.05f,0.08f), Helmet=new Color(0.95f,0.80f,0.10f),
                Mass=166f, PowerFactor=1.03f, GripBias=1.01f },
            new LiveryDefinition{ Name="KTM Factory RC16", Number="33", Rider="BINDER", Camo=false,
                Primary=new Color(1f,0.42f,0.02f), Secondary=new Color(0.12f,0.12f,0.14f), Accent=new Color(1f,1f,1f),
                Carbon=new Color(0.08f,0.08f,0.09f), Suit=new Color(1f,0.42f,0.02f), Helmet=new Color(0.10f,0.10f,0.12f),
                Mass=169f, PowerFactor=1.01f, GripBias=0.99f },
            new LiveryDefinition{ Name="Aprilia RS-GP25", Number="72", Rider="BEZZECCHI", Camo=false,
                Primary=new Color(0.32f,0.10f,0.55f), Secondary=new Color(0.08f,0.08f,0.10f), Accent=new Color(0.65f,0.95f,0.35f),
                Carbon=new Color(0.07f,0.07f,0.08f), Suit=new Color(0.32f,0.10f,0.55f), Helmet=new Color(0.65f,0.95f,0.35f),
                Mass=167f, PowerFactor=1.015f, GripBias=1.0f },
            new LiveryDefinition{ Name="Monster Yamaha M1", Number="20", Rider="QUARTARARO", Camo=false,
                Primary=new Color(0.05f,0.18f,0.62f), Secondary=new Color(0.05f,0.05f,0.07f), Accent=new Color(0.55f,0.95f,0.25f),
                Carbon=new Color(0.08f,0.08f,0.09f), Suit=new Color(0.05f,0.18f,0.62f), Helmet=new Color(0.55f,0.95f,0.25f),
                Mass=165f, PowerFactor=0.985f, GripBias=1.02f },
            new LiveryDefinition{ Name="Honda HRC RC213V", Number="36", Rider="MIR", Camo=false,
                Primary=new Color(0.85f,0.85f,0.87f), Secondary=new Color(0.80f,0.06f,0.08f), Accent=new Color(0.08f,0.22f,0.65f),
                Carbon=new Color(0.08f,0.08f,0.09f), Suit=new Color(0.85f,0.85f,0.87f), Helmet=new Color(0.80f,0.06f,0.08f),
                Mass=170f, PowerFactor=0.99f, GripBias=0.99f },
        };
    }
}
