using UnityEngine;

namespace GPBikesLite
{
    public enum CrashKind { None, LowSide, FrontTuck, HighSide, LoopOut }

    /// <summary>
    /// GP-Bikes-style motorcycle physics (custom, no arcade)
    /// -----------------------------------------------------
    /// State: planar velocity vector, heading yaw, lean (roll) with pendulum
    /// dynamics, vertical ballistic motion over crests, wheel speeds, RPM/gears.
    /// Tyres: per-axle friction ellipse (combined longitudinal+lateral demand),
    /// load-sensitive grip (static + longitudinal transfer + aero downforce +
    /// crest load loss), temperature/marble/dirt/wear/rubber factors.
    /// Failure modes emerge from the model: front tuck under trail-braking,
    /// rear wheelspin & backing-it-in slides (downshift/engine-brake/rear brake),
    /// highside if a big slide snaps back, low-side past the tyre edge, wheelies.
    /// Rider: lean torque input, hang-off COM shift (manual + style auto-hang),
    /// fore/aft shift under braking.
    /// </summary>
    public class MotorcyclePhysics : MonoBehaviour
    {
        public TrackSurface Track;
        public RiderInput InputRef;
        public BikeModel Model;
        public RidingStyleDefinition Style;
        public LiveryDefinition Livery;

        // setup (UI)
        public float BrakeBias = 0.62f;
        public int TractionControl = 2;   // 0 off .. 3 max
        public int EngineBraking = 1;     // 0 low .. 2 high
        public TireCompound Compound = TireCompound.Medium;
        public bool ManualGears = false;
        public bool EngineOn = false;
        public bool CountdownHold = false; // revs allowed, drive force zero (start procedure)

        // telemetry out (HUD / CSV)
        public float SpeedKmh, Rpm, LeanDeg, SlideDeg, WheelspinKmh;
        public float Throttle01, BrakeFront01, BrakeRear01;
        public float FrontTempC = 80f, RearTempC = 84f;
        public float GripMu = 1f;
        public float PitchDeg;
        public int Gear = 1;
        public bool Crashed;
        public CrashKind CrashReason;
        public bool Airborne;
        public string SurfaceLabel = "Asphalt";
        public float Hang01;
        public float SteerVisDeg;

        // internal state
        Vector2 vel;                 // world XZ velocity (x,z)
        public Vector3 Pos;          // world position (y = contact patch height)
        float heading;               // yaw rad, 0 = +Z, + = right turn
        float lean, leanRate;        // roll rad (+right), rad/s
        float vy, bikeY;
        bool grounded = true;
        int lastIndex = -1;
        public TrackQuery LastQuery;
        float aLongFilt;
        float pitchVis;              // wheelie(+)/stoppie(-) rad
        float gearTimer;
        float frontWheelAngle, rearWheelAngle;
        float rearWheelKmh;
        float hangVis;
        float steerVis;
        float tuckTimer, bigSlideTimer, loopTimer;
        float slidePrev;
        float crashTimer, crashRoll, crashYawSpin, crashPitch;
        float suspBounce;
        float dirtPickup, marblePickup, rubberGrip, tyreWear;
        float distanceDriven;
        float engineForceActual, brakeForceFActual, brakeForceRActual;

        const float G = 9.81f;
        const float Wheelbase = 1.44f;
        const float ComH = 0.62f;
        const float ComToFront = 0.66f;   // a
        const float ComToRear = 0.78f;    // b (a+b=wheelbase)
        const float Redline = 14200f;
        const float IdleRpm = 4200f;
        static readonly float[] GearTopKmh = { 0, 150f, 190f, 230f, 270f, 310f, 350f };
        static readonly float[] GearForceN = { 0, 9800f, 7600f, 5900f, 4600f, 3600f, 2900f };

        float Mass => (Livery != null ? Livery.Mass : 168f);
        float PowerF => (Livery != null ? Livery.PowerFactor : 1f);

        public Vector3 VelocityVec3 => new Vector3(vel.x, vy, vel.y);
        public float HeadingRad => heading;

        void Awake()
        {
            if (Style == null) Style = RidingStyles.All[0];
            if (Livery == null) Livery = Liveries.All[0];
        }

        public void ApplyStyle(RidingStyleDefinition s)
        {
            Style = s;
            BrakeBias = s.BrakeBiasDefault;
            TractionControl = s.TCDefault;
            EngineBraking = s.EngineBrakingDefault;
        }

        public void ResetToTrackPoint(float s, float lateralOffset)
        {
            Vector3 tan, lat;
            Vector3 p = Track.PositionAt(s, lateralOffset, out tan, out lat);
            Pos = p; bikeY = p.y; vy = 0f; grounded = true;
            vel = Vector2.zero;
            heading = Track.YawOf(tan);
            lean = 0f; leanRate = 0f; pitchVis = 0f; aLongFilt = 0f;
            Gear = 1; gearTimer = 0f; rearWheelKmh = 0f;
            Crashed = false; CrashReason = CrashKind.None; crashTimer = 0f;
            tuckTimer = 0f; bigSlideTimer = 0f; loopTimer = 0f;
            hangVis = 0f; steerVis = 0f;
            transform.position = Pos;
            transform.rotation = Quaternion.Euler(0, heading * Mathf.Rad2Deg, 0);
            LastQuery = Track.Query(Pos, -1);
            lastIndex = LastQuery.nearestIndex;
            ApplyVisuals(0f);
        }

        void TriggerCrash(CrashKind kind)
        {
            if (Crashed) return;
            Crashed = true; CrashReason = kind; crashTimer = 0f;
            crashRoll = lean; crashPitch = pitchVis;
            crashYawSpin = (Random.value < 0.5f ? -1f : 1f) * (2.2f + Random.value * 1.5f);
            if (kind == CrashKind.HighSide) crashYawSpin *= 2.2f;
        }

        void FixedUpdate()
        {
            // consume discrete shift inputs once per physics frame
            if (InputRef != null && EngineOn && !Crashed)
            {
                if (ManualGears)
                {
                    if (InputRef.ShiftUpPressed && Gear < 6) Gear++;
                    if (InputRef.ShiftDownPressed && Gear > 1) Gear--;
                }
            }

            float dt = Time.fixedDeltaTime;
            int sub = 4;
            float sdt = dt / sub;
            for (int i = 0; i < sub; i++) Step(sdt);
            ApplyVisuals(dt);
        }

        float TempFactor(float t)
        {
            float d = (t - 98f) / 40f;
            return 0.80f + 0.24f * Mathf.Exp(-d * d);
        }
        float CompoundMu()
        {
            float b = Compound == TireCompound.Soft ? 1.22f : (Compound == TireCompound.Medium ? 1.12f : 1.03f);
            return b * (Livery != null ? Livery.GripBias : 1f);
        }
        static float WrapAngle(float a)
        {
            while (a > Mathf.PI) a -= Mathf.PI * 2f;
            while (a < -Mathf.PI) a += Mathf.PI * 2f;
            return a;
        }

        void Step(float dt)
        {
            if (Track == null || InputRef == null) return;
            if (!EngineOn) { UpdateIdleVisualsOnly(dt); return; }

            // ---- sense track ----
            TrackQuery q = Track.Query(Pos, lastIndex);
            lastIndex = q.nearestIndex; LastQuery = q;
            float slope = q.slopePitchRad;

            Vector2 fwd = new Vector2(Mathf.Sin(heading), Mathf.Cos(heading));
            Vector2 right = new Vector2(fwd.y, -fwd.x); // yaw0: fwd(0,1) -> right(1,0) good
            // note Vector2 here is (x,z)
            float u = vel.x * fwd.x + vel.y * fwd.y;        // along heading
            float vLat = vel.x * right.x + vel.y * right.y; // lateral slip velocity
            float speed = vel.magnitude;
            float speedKmh = speed * 3.6f;

            // ---- crash tumble ----
            if (Crashed)
            {
                crashTimer += dt;
                vel *= Mathf.Max(0f, 1f - 2.2f * dt);
                Pos.x += vel.x * dt; Pos.z += vel.y * dt;
                crashRoll += ((crashRoll >= 0f) ? 1f : -1f) * 5.5f * dt * Mathf.Exp(-crashTimer * 0.7f);
                heading += crashYawSpin * dt * Mathf.Exp(-crashTimer * 0.55f);
                TrackQuery qc = Track.Query(Pos, lastIndex); lastIndex = qc.nearestIndex;
                bikeY = qc.groundY; Pos.y = bikeY;
                transform.position = Pos;
                return;
            }

            // ---- inputs (style throttle map) ----
            float thrRaw = EngineOn ? InputRef.Throttle : 0f;
            float thr = CountdownHold ? 0f : Mathf.Pow(Mathf.Clamp01(thrRaw), Style.ThrottleMap);
            float brakeCombined = Mathf.Max(InputRef.Brake, 0f);
            float brakeFrontOnly = InputRef.FrontBrakeOnly;
            float brakeRearOnly = InputRef.RearBrakeOnly;
            Throttle01 = thr;

            // ---- loads ----
            float loadFactor = 1f + q.verticalCurvature * u * u / G;
            loadFactor = Mathf.Clamp(loadFactor, 0.25f, 1.55f);
            bool air = !grounded;
            float aeroDown = air ? 0f : Mathf.Min(1800f, 0.5f * 1.225f * 0.30f * u * u);
            float totalFz = air ? 0f : Mass * G * Mathf.Cos(slope) * loadFactor + aeroDown;
            float riderFwdShift = brakeCombined * Style.RiderForward * 0.06f; // COM forward under braking
            float aDist = ComToFront - riderFwdShift;      // COM->front (shorter = more front load)
            float bDist = ComToRear + riderFwdShift;
            float transfer = Mass * aLongFilt * ComH / Wheelbase + Mass * G * Mathf.Sin(slope) * ComH / Wheelbase;
            float FzF = Mathf.Max(0f, totalFz * (bDist / Wheelbase) - transfer);
            float FzR = Mathf.Max(0f, totalFz - FzF);
            if (air) { FzF = 0f; FzR = 0f; }

            // ---- grip (surface / marbles / dirt / temp / wear / rubber) ----
            float latAbs = Mathf.Abs(q.lateral);
            float surfaceF;
            if (latAbs <= q.halfWidth + 1.1f) { surfaceF = 0.97f; SurfaceLabel = "Kerbs / edge"; }
            else if (latAbs > q.halfWidth + 1.1f && latAbs <= q.halfWidth + 7f) { surfaceF = 0.80f; SurfaceLabel = "Run-off"; }
            else if (latAbs <= q.halfWidth + 16f) { surfaceF = 0.44f; SurfaceLabel = "Gravel"; }
            else { surfaceF = 0.34f; SurfaceLabel = "Grass"; }
            if (latAbs <= q.halfWidth + 1.1f) SurfaceLabel = "Asphalt";

            if (speed > 4f)
            {
                if (Mathf.Abs(q.offsetFromIdeal) < 2.6f && latAbs < q.halfWidth)
                    rubberGrip = Mathf.Min(0.07f, rubberGrip + dt * 0.00045f);
                if (Mathf.Abs(q.offsetFromIdeal) > 3.4f && latAbs < q.halfWidth)
                    marblePickup = Mathf.Min(1f, marblePickup + dt * 0.10f);
                else
                    marblePickup = Mathf.Max(0f, marblePickup - dt * 0.25f);
                if (latAbs > q.halfWidth + 7f) dirtPickup = Mathf.Min(1f, dirtPickup + dt * 0.5f);
                else dirtPickup = Mathf.Max(0f, dirtPickup - dt * 0.05f);
            }
            float marbleF = 1f - marblePickup * 0.16f * Mathf.Clamp01((Mathf.Abs(q.offsetFromIdeal) - 3f) / 3f + marblePickup * 0.4f);
            float dirtF = 1f - dirtPickup * 0.28f;
            float wearF = 1f - tyreWear;
            float baseMu = CompoundMu();
            float muF = baseMu * TempFactor(FrontTempC) * surfaceF * marbleF * dirtF * (1f + rubberGrip) * wearF;
            float muR = baseMu * TempFactor(RearTempC) * surfaceF * marbleF * dirtF * (1f + rubberGrip) * wearF;
            muF = Mathf.Clamp(muF, 0.05f, 1.6f); muR = Mathf.Clamp(muR, 0.05f, 1.6f);
            GripMu = (muF + muR) * 0.5f;
            if (air) { muF = 0f; muR = 0f; }

            // tyre temperatures
            float slideHeat = Mathf.Abs(vLat) * 0.35f + Mathf.Abs(WrapAngle(heading - (speed > 0.5f ? Mathf.Atan2(vel.x, vel.y) : heading))) * speed * 0.15f;
            FrontTempC += dt * ((brakeCombined * 26f + Mathf.Abs(lean) * 9f + slideHeat * 2f) - (FrontTempC - 55f) * 0.10f - (speedKmh < 5f ? 0.25f : 0f));
            RearTempC += dt * ((thr * 20f + brakeRearOnly * 12f + Mathf.Abs(lean) * 7f + slideHeat * 2.4f + WheelspinKmh * 0.10f) - (RearTempC - 55f) * 0.09f);
            FrontTempC = Mathf.Clamp(FrontTempC, 18f, 122f);
            RearTempC = Mathf.Clamp(RearTempC, 18f, 122f);
            tyreWear = Mathf.Min(0.14f, tyreWear + dt * (0.0004f + Mathf.Abs(vLat) * 0.00005f + WheelspinKmh * 0.000004f));

            // ---- rider hang (manual + auto by style) ----
            float hangTarget = InputRef.HangInput;
            float autoHang = Style.AutoHang * Mathf.Clamp01(Mathf.Abs(lean) / 0.9f) * Mathf.Sign(lean == 0f ? InputRef.LeanInput : lean);
            if (InputRef.HangHold) hangTarget = Mathf.Clamp(hangTarget + Mathf.Sign(lean == 0f ? InputRef.LeanInput : lean) * 0.8f, -1f, 1f);
            hangTarget = Mathf.Clamp(hangTarget * 0.7f + autoHang * 0.85f, -1f, 1f);
            hangVis = Mathf.Lerp(hangVis, hangTarget, Mathf.Clamp01(dt * 7f));
            Hang01 = hangVis;
            float comShift = hangVis * Style.HangMax * 0.22f; // metres, whole-bike COM
            float effLean = lean + Mathf.Atan2(comShift, ComH);

            // ---- lean dynamics (pendulum + speed self-stability + rider torque visualisation as target spring) ----
            float speedFactor = Mathf.Clamp01(speed / 16f);
            float leanTarget = InputRef.LeanInput * 1.02f * Style.LeanGain;
            // at parking speed a rider holds the bike up with feet/steering: target -> 0 unless input held
            if (speed < 2.2f) leanTarget = InputRef.LeanInput * 0.55f;
            float kP = 2.6f + speedFactor * 4.2f;
            float kD = (1.1f + speedFactor * 2.6f) * Style.SteerDamping;
            float topple = 2.4f * Mathf.Sin(lean) * (1f - speedFactor * 0.72f); // gravity topple, mostly cancelled by trail/gyro at speed
            float leanAcc = (leanTarget - lean) * kP - leanRate * kD + topple;
            if (air) leanAcc = -leanRate * 0.25f + InputRef.LeanInput * 1.2f;
            leanRate += leanAcc * dt;
            lean += leanRate * dt;
            float leanLimit = Style.HangMax > 0.9f ? 1.21f : 1.17f;
            if (lean > leanLimit) { lean = leanLimit; if (leanRate > 0) leanRate *= 0.25f; }
            if (lean < -leanLimit) { lean = -leanLimit; if (leanRate < 0) leanRate *= 0.25f; }

            // ---- desired yaw from effective lean ----
            float steerLow = InputRef.LeanInput * 0.42f; // handlebar steering at crawl speeds
            float lowBlend = Mathf.Clamp01(1f - speed / 9f);
            float yawRateDes;
            if (speed > 0.4f)
            {
                float rLean = u * Mathf.Tan(effLean) / Wheelbase;
                float rSteer = u * Mathf.Tan(steerLow) / Wheelbase;
                yawRateDes = Mathf.Lerp(rLean, rSteer, lowBlend);
            }
            else yawRateDes = 0f;

            float ayDes = u * yawRateDes; // demanded lateral accel (m/s^2)

            // lateral force shares (moment equilibrium by COM distances)
            float FyFdes = Mass * ayDes * (bDist / Wheelbase);
            float FyRdes = Mass * ayDes * (aDist / Wheelbase);

            // ---- engine / gearbox ----
            gearTimer -= dt;
            if (!ManualGears && gearTimer <= 0f && speed > 1f)
            {
                if (Rpm > Redline - 700f && Gear < 6) { Gear++; gearTimer = 0.38f; }
                else if (Rpm < 5000f && Gear > 1 && thr < 0.85f) { Gear--; gearTimer = 0.38f; }
            }
            float rpmRoad = (GearTopKmh[Gear] > 0f) ? (speedKmh / GearTopKmh[Gear]) * Redline : IdleRpm;
            float rpmSlip = rearWheelKmh / Mathf.Max(1f, GearTopKmh[Gear]) * Redline;
            float rpmTarget = Mathf.Max(rpmRoad, rpmSlip * 0.92f);
            if (Gear == 1 && speedKmh < 32f)
                rpmTarget = Mathf.Max(rpmTarget, IdleRpm + Mathf.Max(thr, CountdownHold ? thrRaw : 0f) * 6800f * Mathf.Clamp01(1f - speedKmh / 34f));
            rpmTarget = Mathf.Clamp(rpmTarget, IdleRpm, Redline + 600f);
            Rpm = Mathf.Lerp(Rpm, rpmTarget, Mathf.Clamp01(dt * (air ? 3f : 9f)));
            if (Rpm < IdleRpm) Rpm = IdleRpm;
            float rpmFrac = Mathf.Clamp01(Rpm / Redline);
            float torque01 = 0.60f + 0.62f * rpmFrac - 0.30f * rpmFrac * rpmFrac;

            float FxEngReq = thr * torque01 * GearForceN[Gear] * PowerF;
            // anti-wheelie: cut drive as nose rises
            if (pitchVis > 0.18f) FxEngReq *= Mathf.Max(0.25f, 1f - (pitchVis - 0.18f) * 2.4f);
            if (speedKmh < 0.8f && brakeCombined > 0.25f) FxEngReq = 0f;
            // auto clutch bite at very low speed
            float clutch = Mathf.Clamp01(speedKmh / 14f * 0.75f + 0.25f);
            if (Gear == 1 && speedKmh < 14f && !air) FxEngReq *= clutch;

            // engine braking (rear) + downshift slide priming
            float ebMag = 0f;
            if (thr < 0.06f && !air)
            {
                float ebBase = 320f + EngineBraking * 420f + Gear * 110f;
                ebMag = ebBase * (0.35f + 0.65f * rpmFrac);
            }
            float FxEB = -ebMag;
            // backing-it-in: strong EB + rear brake while leaned deliberately steps rear out (style-scaled)
            float backIn = 0f;
            if (!air && speed > 18f && Mathf.Abs(effLean) > 0.28f)
            {
                float rearLongDemand = (ebMag + brakeRearOnly * Mass * G * 0.5f);
                float rearLatCap = Mathf.Max(0f, (muR * FzR) * (muR * FzR) - FyRdes * FyRdes);
                float rearLongCap = Mathf.Sqrt(rearLatCap);
                if (rearLongDemand > rearLongCap && rearLongCap > 1f)
                    backIn = Mathf.Clamp01((rearLongDemand - rearLongCap) / 900f) * Style.SlideAllowance;
            }

            // ---- brake requests ----
            float brakeCapTotal = Mass * G * 1.52f;
            float frontBrakeReq = Mathf.Max(brakeCombined * BrakeBias, brakeFrontOnly * 0.92f) * brakeCapTotal;
            float rearBrakeReq = Mathf.Max(brakeCombined * (1f - BrakeBias), brakeRearOnly * 0.42f) * brakeCapTotal;
            if (speedKmh < 0.5f && thr < 0.05f) { frontBrakeReq = Mathf.Max(frontBrakeReq, Mass * G * 0.6f); }

            // ---- friction ellipse caps ----
            float EllipseAvail(float mu, float fz, float fy)
            {
                float cap = mu * fz;
                float rem = cap * cap - fy * fy;
                return rem <= 0f ? 0f : Mathf.Sqrt(rem);
            }
            float availF = EllipseAvail(muF, FzF, FyFdes);
            float availR = EllipseAvail(muR, FzR, FyRdes);
            float FxF = -Mathf.Min(frontBrakeReq, availF);
            float FxRbrake = -Mathf.Min(rearBrakeReq, availR * 0.98f);
            // engine + EB share the rear ellipse with braking
            float rearLongReq = FxEngReq + FxEB + FxRbrake;
            float rearLongActual = Mathf.Clamp(rearLongReq, -availR, availR);
            // traction control: cut engine before the tyre lets go (earlier at higher TC)
            if (FxEngReq > 0f && !air)
            {
                float tcThreshold = TractionControl == 0 ? 1.0f : (TractionControl == 1 ? 0.97f : (TractionControl == 2 ? 0.90f : 0.82f));
                float tcCap = availR * tcThreshold;
                float tcLimited = Mathf.Min(FxEngReq, tcCap);
                rearLongActual = Mathf.Clamp(tcLimited + FxEB + FxRbrake, -availR, availR);
                engineForceActual = tcLimited;
            }
            else engineForceActual = Mathf.Max(0f, rearLongActual);
            brakeForceFActual = FxF; brakeForceRActual = RearLongitudinalDisplay(rearLongActual);
            BrakeFront01 = brakeCapTotal > 0f ? Mathf.Abs(frontBrakeReq) / brakeCapTotal : 0f;
            BrakeRear01 = brakeCapTotal > 0f ? Mathf.Abs(rearBrakeReq) / brakeCapTotal : 0f;

            // utilizations (for tuck / slide / wheelspin states)
            float utilF = (FzF > 1f) ? Mathf.Sqrt(FxF * FxF + FyFdes * FyFdes) / Mathf.Max(1f, muF * FzF) : 0f;
            float utilR = (FzR > 1f) ? Mathf.Sqrt(Mathf.Pow(rearLongReq, 2) + FyRdes * FyRdes) / Mathf.Max(1f, muR * FzR) : 0f;

            // wheelspin state (rear wheel surface speed excess)
            float excessForce = Mathf.Max(0f, FxEngReq - availR);
            float spinTargetKmh = speedKmh + (excessForce > 50f ? Mathf.Clamp(excessForce / Mass * 3.6f * 1.4f, 0f, 90f) : 0f);
            if (thr < 0.05f) spinTargetKmh = speedKmh;
            rearWheelKmh = Mathf.Lerp(rearWheelKmh, spinTargetKmh, Mathf.Clamp01(dt * 6f));
            WheelspinKmh = Mathf.Max(0f, rearWheelKmh - speedKmh);
            if (air && thr > 0.1f) rearWheelKmh = Mathf.Lerp(rearWheelKmh, speedKmh + thr * 130f, dt * 3f);

            // front tuck: front saturated while leaned & trail braking
            if (!air && utilF > 1.10f && Mathf.Abs(lean) > 0.30f && speed > 8f) tuckTimer += dt; else tuckTimer = Mathf.Max(0f, tuckTimer - dt * 2f);
            if (tuckTimer > 0.30f) { TriggerCrash(CrashKind.FrontTuck); return; }

            // ---- yaw actually achieved (capped by lateral capacity) ----
            float muAvg = (muF * FzF + muR * FzR) / Mathf.Max(1f, totalFz);
            float ayCap = air ? 0f : muAvg * G * loadFactor * 1.02f;
            float ayActual = Mathf.Clamp(ayDes, -ayCap, ayCap);
            float yawRate = (Mathf.Abs(u) > 0.4f) ? ayActual / u : 0f;
            float excessLat = Mathf.Abs(ayDes) - ayCap;
            // backing-it-in yaw kick: rear steps out, bike rotates into the corner
            float backInYaw = 0f;
            if (backIn > 0.02f && speed > 10f)
            {
                backInYaw = Mathf.Sign(effLean) * backIn * 0.55f;
            }
            heading = WrapAngle(heading + (yawRate + backInYaw) * dt);

            // recompute frame after yaw change for force application
            fwd = new Vector2(Mathf.Sin(heading), Mathf.Cos(heading));
            right = new Vector2(fwd.y, -fwd.x);
            u = vel.x * fwd.x + vel.y * fwd.y;
            vLat = vel.x * right.x + vel.y * right.y;

            // ---- longitudinal forces ----
            float FxLong = FxF + rearLongActual;
            float tuckFactor = (1f - 0.10f * thr); // rider tucks at full throttle
            float dragF = 0.5f * 1.225f * 0.42f * tuckFactor * speed * speed;
            dragF = Mathf.Min(dragF, 4200f);
            Vector2 velDir = speed > 0.05f ? vel / speed : fwd;
            float rollF = 0.013f * Mass * G * Mathf.Cos(slope);

            Vector2 acc = Vector2.zero;
            acc += fwd * (FxLong / Mass);
            acc += fwd * (-G * Mathf.Sin(slope)); // gravity along slope
            acc -= velDir * (dragF / Mass);
            if (speed > 0.05f) acc -= velDir * (rollF / Mass);

            // lateral tyre force: centripetal demand + slip alignment (capped by remaining ellipse)
            float remainingLat = Mathf.Sqrt(Mathf.Max(0f, (muAvg * totalFz) * (muAvg * totalFz) - FxLong * FxLong));
            float FyDes = Mass * ayActual - vLat * Mass * 1.55f - (backIn > 0f ? vLat * Mass * backIn * 2.2f : 0f);
            // when backing in, alignment is deliberately weakened (rear stays out)
            if (backIn > 0f) FyDes = Mass * ayActual - vLat * Mass * (1.55f * (1f - backIn * 0.75f));
            float FyActual = air ? 0f : Mathf.Clamp(FyDes, -remainingLat, remainingLat);
            acc += right * (FyActual / Mass);

            // slide scrub drag
            float slideRad = 0f;
            if (speed > 1f)
            {
                float velYaw = Mathf.Atan2(vel.x, vel.y);
                slideRad = WrapAngle(heading - velYaw);
            }
            float scrub = (utilR > 1f || excessLat > 0.5f || backIn > 0.05f) ? Mathf.Clamp(Mathf.Abs(slideRad) * 1.1f, 0f, 0.9f) : 0f;
            vel += acc * dt;
            if (scrub > 0f) vel *= Mathf.Max(0f, 1f - scrub * 0.55f * dt);
            // gravel / grass heavy drag
            if (latAbs > q.halfWidth + 7f && latAbs <= q.halfWidth + 16f) vel *= Mathf.Max(0f, 1f - 0.85f * dt);
            else if (latAbs > q.halfWidth + 16f) vel *= Mathf.Max(0f, 1f - 1.25f * dt);
            // standstill hold
            if (speedKmh < 1.2f && thr < 0.04f && brakeCombined < 0.15f) vel *= Mathf.Max(0f, 1f - 3.5f * dt);

            Pos.x += vel.x * dt; Pos.z += vel.y * dt;
            distanceDriven += speed * dt;

            // longitudinal accel filter (load transfer / pitch)
            float aLongNow = (FxLong / Mass) - G * Mathf.Sin(slope);
            aLongFilt = Mathf.Lerp(aLongFilt, aLongNow, Mathf.Clamp01(dt * 7f));

            // ---- pitch: wheelie / stoppie ----
            float wheelieT = 0f, stoppieT = 0f;
            if (!air && u > 4f && Mathf.Abs(lean) < 0.95f)
            {
                wheelieT = Mathf.Clamp((aLongFilt - 8.2f) * 0.020f, 0f, 0.46f) * (1f - Mathf.Abs(lean));
                stoppieT = Mathf.Clamp((aLongFilt + 8.5f) * 0.014f, -0.30f, 0f);
            }
            float pitchTarget = Mathf.Max(wheelieT, stoppieT);
            pitchVis = Mathf.Lerp(pitchVis, pitchTarget, Mathf.Clamp01(dt * 5.5f));
            if (pitchVis > 0.52f) { loopTimer += dt; if (loopTimer > 1.1f) { TriggerCrash(CrashKind.LoopOut); return; } }
            else loopTimer = 0f;

            // ---- vertical / airborne over crests ----
            float groundY = q.groundY;
            float groundVy = Mathf.Sin(slope) * u;
            vy -= G * dt;
            bikeY += vy * dt;
            if (bikeY <= groundY)
            {
                float impact = groundVy - vy;
                if (!grounded && impact > 4.5f)
                {
                    suspBounce = Mathf.Min(0.16f, impact * 0.018f);
                    leanRate += lean * impact * 0.012f;
                    vel *= (1f - Mathf.Clamp01(impact * 0.012f));
                }
                bikeY = groundY; vy = groundVy; grounded = true;
            }
            else grounded = false;
            Airborne = !grounded;
            Pos.y = bikeY;

            // ---- slide failure checks ----
            slideRad = 0f;
            if (speed > 3f) slideRad = WrapAngle(heading - Mathf.Atan2(vel.x, vel.y));
            float slideDegNow = slideRad * Mathf.Rad2Deg;
            float slideRate = (slideDegNow - slidePrev) / Mathf.Max(dt, 1e-4f);
            slidePrev = slideDegNow;
            if (Mathf.Abs(slideDegNow) > 40f && speed > 12f) bigSlideTimer += dt; else bigSlideTimer = Mathf.Max(0f, bigSlideTimer - dt * 1.5f);
            if (bigSlideTimer > 0.55f) { TriggerCrash(CrashKind.HighSide); return; }
            // snap-back highside: slide collapses very fast at lean
            if (Mathf.Abs(slideDegNow) > 17f && Mathf.Abs(slideRate) > 260f && speed > 14f && Mathf.Abs(lean) > 0.35f)
            { TriggerCrash(CrashKind.HighSide); return; }

            // edge of tyre low-side (also gravel at lean)
            float maxLeanPhys = 1.19f;
            if (Mathf.Abs(lean) >= maxLeanPhys - 0.001f && speed > 3f && !air && latAbs < q.halfWidth + 16f)
            { TriggerCrash(CrashKind.LowSide); return; }
            if (latAbs > q.halfWidth + 7f && latAbs <= q.halfWidth + 16f && Mathf.Abs(lean) > 0.85f && speed > 10f)
            { TriggerCrash(CrashKind.LowSide); return; }

            // ---- telemetry publish ----
            SpeedKmh = vel.magnitude * 3.6f;
            SlideDeg = slideDegNow;
            LeanDeg = lean * Mathf.Rad2Deg;
            PitchDeg = (pitchVis + slope) * Mathf.Rad2Deg;
            transform.position = Pos;
        }

        float RearLongitudinalDisplay(float rearLongActual)
        {
            // rear brake portion display helper (engine braking counts negative too)
            return rearLongActual;
        }

        void UpdateIdleVisualsOnly(float dt)
        {
            // Engine off (menu / countdown): bike parked, wheels still, rpm idle-ish for dash life
            Rpm = Mathf.Lerp(Rpm, IdleRpm, dt * 4f);
            SpeedKmh = 0f;
            if (Track != null)
            {
                TrackQuery q = Track.Query(transform.position, lastIndex);
                LastQuery = q; Pos = transform.position; bikeY = q.groundY;
            }
        }

        void ApplyVisuals(float dt)
        {
            if (Model == null || Model.Chassis == null) return;
            suspBounce = Mathf.Max(0f, suspBounce - dt * 0.25f);

            float yawDeg = heading * Mathf.Rad2Deg;
            float slopeDeg = LastQuery.slopePitchRad * Mathf.Rad2Deg;
            float pitchX, rollZ, yawShow = yawDeg;

            if (Crashed)
            {
                pitchX = -crashPitch * Mathf.Rad2Deg + crashTimer * 90f * Mathf.Exp(-crashTimer);
                rollZ = -crashRoll * Mathf.Rad2Deg;
                yawShow = yawDeg;
            }
            else
            {
                float suspPitch = Mathf.Clamp(aLongFilt * 0.55f, -5f, 5f); // dive/squat visual (deg)
                pitchX = -(slopeDeg + pitchVis * Mathf.Rad2Deg + suspPitch * 0.4f);
                rollZ = -(lean * Mathf.Rad2Deg) + (LastQuery.banking * Mathf.Rad2Deg * 0.35f);
            }
            Quaternion qYaw = Quaternion.Euler(0, yawShow, 0);
            Quaternion qPitch = Quaternion.Euler(pitchX, 0, 0);
            Quaternion qRoll = Quaternion.Euler(0, 0, rollZ);
            Model.Chassis.localRotation = qYaw * qPitch * qRoll;
            Model.Chassis.localPosition = new Vector3(0, -suspBounce - Mathf.Clamp(Mathf.Abs(aLongFilt) * 0.0012f, 0f, 0.03f), 0);

            // steering visual: counter-steer to initiate lean, steer at low speed, catch slides
            float speedKmhNow = SpeedKmh;
            float lowF = Mathf.Clamp01(1f - speedKmhNow / 30f);
            float steerTarget = InputRef != null ? InputRef.LeanInput * 0.42f * lowF : 0f;
            steerTarget += -leanRate * 0.16f * (1f - lowF);
            steerTarget += -SlideDeg * Mathf.Deg2Rad * 0.35f;
            steerTarget = Mathf.Clamp(steerTarget, -0.55f, 0.55f);
            steerVis = Mathf.Lerp(steerVis, steerTarget, Mathf.Clamp01(dt * 10f + (dt == 0f ? 1f : 0f)));
            if (Model.SteerGroup != null) Model.SteerGroup.localRotation = Quaternion.Euler(0, steerVis * Mathf.Rad2Deg, 0);
            SteerVisDeg = steerVis * Mathf.Rad2Deg;

            // rider: hang-off lateral + forward under braking, head looks into corner
            if (Model.RiderPivot != null)
            {
                float fwdShift = (InputRef != null ? InputRef.Brake : 0f) * Style.RiderForward * 0.11f;
                float tuck = (InputRef != null ? InputRef.Throttle : 0f) * 0.05f;
                Model.RiderPivot.localPosition = new Vector3(hangVis * Style.HangMax, 1.0f - tuck * 0.4f, -0.34f + fwdShift - tuck * 0.4f);
                Model.RiderPivot.localRotation = Quaternion.Euler(0, 0, -hangVis * 7f);
            }
            if (Model.HeadPivot != null)
            {
                float look = Mathf.Clamp(lean * 0.55f + leanRate * 0.18f, -0.85f, 0.85f);
                Model.HeadPivot.localRotation = Quaternion.Euler(6f, look * Mathf.Rad2Deg * 0.7f, -lean * 18f);
            }

            // wheel spin
            float rF = 0.315f, rR = 0.31f;
            frontWheelAngle += (SpeedKmh / 3.6f) / rF * dt;
            float rearSurfaceKmh = Mathf.Max(SpeedKmh, rearWheelKmh);
            rearWheelAngle += (rearSurfaceKmh / 3.6f) / rR * dt;
            if (Model.FrontWheelSpin != null)
                Model.FrontWheelSpin.localRotation = Quaternion.Euler(frontWheelAngle * Mathf.Rad2Deg, 0, 0);
            if (Model.RearWheelSpin != null)
                Model.RearWheelSpin.localRotation = Quaternion.Euler(rearWheelAngle * Mathf.Rad2Deg, 0, 0);
        }

        /// <summary>Snapshot line for telemetry CSV export (GP Bikes feature).</summary>
        public string TelemetryRow(float time)
        {
            var q = LastQuery;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0:F2},{1:F1},{2:F0},{3},{4:F1},{5:F1},{6:F1},{7:F2},{8:F2},{9:F2},{10:F1},{11:F1},{12:F2},{13:F1}",
                time, SpeedKmh, Rpm, Gear, LeanDeg, SlideDeg, PitchDeg,
                Throttle01, BrakeFront01, BrakeRear01, FrontTempC, RearTempC, GripMu, q.s);
        }
    }
}
