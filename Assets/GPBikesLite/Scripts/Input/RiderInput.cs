using UnityEngine;

namespace GPBikesLite
{
    /// <summary>
    /// Unified rider input: keyboard + gamepad + on-screen touch (Android).
    /// All channels are smoothed like a real hand/foot (GP Bikes style):
    /// throttle ramps up slower than it releases, brakes are fast, lean is
    /// a filtered torque input rather than a direct angle set.
    ///
    /// Desktop:  W/Up throttle - S/Down rear brake - Space front brake (S+bias also works)
    ///           A/D or Left/Right lean bike - Q/E rider hang left/right - Shift hang
    ///           E up / Q is hang... manual gears on [ ] ? Use PageUp/PageDown + also
    ///           keys 1..6 quick gear display only. Manual shift: "." up, "," down.
    ///           C camera - R reset to track - Esc/P pause
    /// Gamepad:  RT throttle, LT brake, left stick X lean, RB/LB hang, A camera...
    /// </summary>
    public class RiderInput : MonoBehaviour
    {
        // smoothed analog channels, -1..1 for lean/hang, 0..1 for throttle/brake
        public float Throttle;
        public float Brake;      // combined service brake (split by bias in physics)
        public float FrontBrakeOnly;
        public float RearBrakeOnly;
        public float LeanInput;  // -1 left .. +1 right (bike lean torque)
        public float HangInput;  // -1 left .. +1 right (rider COM shift)
        public bool HangHold;    // shift held / touch hang toggle

        // touch-provided raw channels (set by TouchControls, -1..1 / 0..1)
        public float TouchThrottle;
        public float TouchBrake;
        public float TouchRearBrake;
        public float TouchLean;
        public float TouchHang;
        public bool TouchHangHold;

        public bool ShiftUpPressed;
        public bool ShiftDownPressed;
        public bool CameraPressed;
        public bool ResetPressed;
        public bool PausePressed;

        public bool ManualGears;

        void Update()
        {
            ShiftUpPressed = false; ShiftDownPressed = false;
            CameraPressed = false; ResetPressed = false; PausePressed = false;

            float thrTarget = 0f, brakeTarget = 0f, frontTarget = 0f, rearTarget = 0f;
            float leanTarget = 0f, hangTarget = 0f;

            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) thrTarget = 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) brakeTarget = 1f;
            if (Input.GetKey(KeyCode.Space)) frontTarget = 1f;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) rearTarget = 1f;

            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) leanTarget -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) leanTarget += 1f;

            if (Input.GetKey(KeyCode.Q)) hangTarget -= 1f;
            if (Input.GetKey(KeyCode.E)) hangTarget += 1f;

            // gamepad left stick X steers/leans (default Unity "Horizontal" axis)
            float padLean = ReadAxisSafe("Horizontal");
            if (Mathf.Abs(padLean) > 0.08f) leanTarget = padLean;
            if (Input.GetKey(KeyCode.Joystick1Button5)) thrTarget = 1f;       // RB throttle-ish
            if (Input.GetKey(KeyCode.Joystick1Button4)) brakeTarget = 1f;     // LB brake
            if (Input.GetKey(KeyCode.Joystick1Button0)) CameraPressed = true; // A
            if (Input.GetKey(KeyCode.Joystick1Button1)) ResetPressed = true;  // B

            // touch channels merge
            thrTarget = Mathf.Max(thrTarget, TouchThrottle);
            brakeTarget = Mathf.Max(brakeTarget, TouchBrake);
            rearTarget = Mathf.Max(rearTarget, TouchRearBrake);
            if (TouchLean != 0f) leanTarget = TouchLean;
            if (TouchHang != 0f) hangTarget = TouchHang;
            HangHold = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || TouchHangHold;

            if (Input.GetKeyDown(KeyCode.Period)) ShiftUpPressed = true;
            if (Input.GetKeyDown(KeyCode.Comma)) ShiftDownPressed = true;
            if (Input.GetKeyDown(KeyCode.C)) CameraPressed = true;
            if (Input.GetKeyDown(KeyCode.R)) ResetPressed = true;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) PausePressed = true;

            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            Throttle = MoveToward(Throttle, thrTarget, (thrTarget > Throttle ? 3.2f : 6.5f) * dt);
            Brake = MoveToward(Brake, brakeTarget, 5.5f * dt);
            FrontBrakeOnly = MoveToward(FrontBrakeOnly, frontTarget, 6.5f * dt);
            RearBrakeOnly = MoveToward(RearBrakeOnly, rearTarget, 6.5f * dt);
            LeanInput = MoveToward(LeanInput, Mathf.Clamp(leanTarget, -1f, 1f), 9f * dt);
            HangInput = MoveToward(HangInput, Mathf.Clamp(hangTarget, -1f, 1f), 7f * dt);
        }

        float ReadAxisSafe(string axis)
        {
            try { return Input.GetAxisRaw(axis); }
            catch { return 0f; }
        }

        static float MoveToward(float v, float target, float maxDelta)
        {
            if (v < target) return Mathf.Min(target, v + maxDelta);
            return Mathf.Max(target, v - maxDelta);
        }
    }
}
