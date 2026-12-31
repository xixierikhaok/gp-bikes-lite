class_name RiderInput
extends Node
## Unified rider input: keyboard + gamepad + on-screen touch (Android).
## All channels are smoothed like a real hand/foot (GP Bikes style):
## throttle ramps up slower than it releases, brakes are fast, lean is
## a filtered torque input rather than a direct angle set.
##
## Desktop:  W/Up throttle - S/Down rear brake - Space front brake
##           A/D or Left/Right lean bike - Q/E rider hang left/right
##           Shift hang, manual shift: "." up, "," down
##           C camera - R reset to track - Esc/P pause
## Gamepad:  RT/RB throttle, LT/LB brake, left stick X lean,
##           A camera, B reset.
## Port of RiderInput.cs.

# smoothed analog channels, -1..1 for lean/hang, 0..1 for throttle/brake
var throttle := 0.0
var brake := 0.0            # combined service brake (split by bias in physics)
var front_brake_only := 0.0
var rear_brake_only := 0.0
var lean_input := 0.0       # -1 left .. +1 right (bike lean torque)
var hang_input := 0.0       # -1 left .. +1 right (rider COM shift)
var hang_hold := false      # shift held / touch hang toggle

# touch-provided raw channels (set by TouchControls, -1..1 / 0..1)
var touch_throttle := 0.0
var touch_brake := 0.0
var touch_rear_brake := 0.0
var touch_lean := 0.0
var touch_hang := 0.0
var touch_hang_hold := false

var shift_up_pressed := false
var shift_down_pressed := false
var camera_pressed := false
var reset_pressed := false
var pause_pressed := false

var manual_gears := false

var _prev_keys := {}
var _prev_pad := {}


func _process(delta: float) -> void:
	shift_up_pressed = false
	shift_down_pressed = false
	camera_pressed = false
	reset_pressed = false
	pause_pressed = false

	var thr_target := 0.0
	var brake_target := 0.0
	var front_target := 0.0
	var rear_target := 0.0
	var lean_target := 0.0
	var hang_target := 0.0

	if Input.is_physical_key_pressed(KEY_W) or Input.is_physical_key_pressed(KEY_UP):
		thr_target = 1.0
	if Input.is_physical_key_pressed(KEY_S) or Input.is_physical_key_pressed(KEY_DOWN):
		brake_target = 1.0
	if Input.is_physical_key_pressed(KEY_SPACE):
		front_target = 1.0
	if Input.is_physical_key_pressed(KEY_CTRL):
		rear_target = 1.0

	if Input.is_physical_key_pressed(KEY_A) or Input.is_physical_key_pressed(KEY_LEFT):
		lean_target -= 1.0
	if Input.is_physical_key_pressed(KEY_D) or Input.is_physical_key_pressed(KEY_RIGHT):
		lean_target += 1.0

	if Input.is_physical_key_pressed(KEY_Q):
		hang_target -= 1.0
	if Input.is_physical_key_pressed(KEY_E):
		hang_target += 1.0

	# gamepad left stick X steers/leans
	var pad_lean := Input.get_joy_axis(0, JOY_AXIS_LEFT_X)
	if absf(pad_lean) > 0.08:
		lean_target = pad_lean
	if Input.is_joy_button_pressed(0, JOY_BUTTON_RIGHT_SHOULDER):
		thr_target = 1.0   # RB throttle-ish
	if Input.is_joy_button_pressed(0, JOY_BUTTON_LEFT_SHOULDER):
		brake_target = 1.0  # LB brake
	if Input.is_joy_button_pressed(0, JOY_BUTTON_A):
		camera_pressed = _pad_just_pressed(JOY_BUTTON_A)   # A
	if Input.is_joy_button_pressed(0, JOY_BUTTON_B):
		reset_pressed = _pad_just_pressed(JOY_BUTTON_B)    # B

	# touch channels merge
	thr_target = maxf(thr_target, touch_throttle)
	brake_target = maxf(brake_target, touch_brake)
	rear_target = maxf(rear_target, touch_rear_brake)
	if touch_lean != 0.0:
		lean_target = touch_lean
	if touch_hang != 0.0:
		hang_target = touch_hang
	hang_hold = Input.is_physical_key_pressed(KEY_SHIFT) or touch_hang_hold

	if _key_just_pressed(KEY_PERIOD):
		shift_up_pressed = true
	if _key_just_pressed(KEY_COMMA):
		shift_down_pressed = true
	if _key_just_pressed(KEY_C):
		camera_pressed = true
	if _key_just_pressed(KEY_R):
		reset_pressed = true
	if _key_just_pressed(KEY_ESCAPE) or _key_just_pressed(KEY_P):
		pause_pressed = true

	var dt := maxf(get_process_delta_time(), 1e-4)
	throttle = move_toward(throttle, thr_target, (3.2 if thr_target > throttle else 6.5) * dt)
	brake = move_toward(brake, brake_target, 5.5 * dt)
	front_brake_only = move_toward(front_brake_only, front_target, 6.5 * dt)
	rear_brake_only = move_toward(rear_brake_only, rear_target, 6.5 * dt)
	lean_input = move_toward(lean_input, clampf(lean_target, -1.0, 1.0), 9.0 * dt)
	hang_input = move_toward(hang_input, clampf(hang_target, -1.0, 1.0), 7.0 * dt)


func _key_just_pressed(key: Key) -> bool:
	var now := Input.is_physical_key_pressed(key)
	var was: bool = _prev_keys.get(key, false)
	_prev_keys[key] = now
	return now and not was


func _pad_just_pressed(btn: int) -> bool:
	var now := Input.is_joy_button_pressed(0, btn)
	var was: bool = _prev_pad.get(btn, false)
	_prev_pad[btn] = now
	return now and not was
