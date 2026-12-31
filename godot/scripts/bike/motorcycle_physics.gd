class_name MotorcyclePhysics
extends Node3D
## GP-Bikes-style motorcycle physics (custom, no arcade) - port of
## MotorcyclePhysics.cs.
## -----------------------------------------------------
## State: planar velocity vector, heading yaw, lean (roll) with pendulum
## dynamics, vertical ballistic motion over crests, wheel speeds, RPM/gears.
## Tyres: per-axle friction ellipse (combined longitudinal+lateral demand),
## load-sensitive grip (static + longitudinal transfer + aero downforce +
## crest load loss), temperature/marble/dirt/wear/rubber factors.
## Failure modes emerge from the model: front tuck under trail-braking,
## rear wheelspin & backing-it-in slides (downshift/engine-brake/rear brake),
## highside if a big slide snaps back, low-side past the tyre edge, wheelies.
## Rider: lean torque input, hang-off COM shift (manual + style auto-hang),
## fore/aft shift under braking.
##
## NOTE: the root node keeps an identity rotation; the visual yaw/pitch/lean
## is applied to the Chassis child (the original C# set yaw on both the root
## and the chassis, which double-applied the yaw).

enum CrashKind { NONE, LOW_SIDE, FRONT_TUCK, HIGH_SIDE, LOOP_OUT }

# setup (UI)
var brake_bias := 0.62
var traction_control := 2     # 0 off .. 3 max
var engine_braking := 1       # 0 low .. 2 high
var compound: int = RidingStyles.TireCompound.MEDIUM
var manual_gears := false
var engine_on := false
var countdown_hold := false   # revs allowed, drive force zero (start procedure)

# references
var track: TrackSurface
var input_ref: RiderInput
var model: BikeModel
var style: RidingStyleDefinition
var livery: LiveryDefinition

# telemetry out (HUD / CSV)
var speed_kmh := 0.0
var rpm := 0.0
var lean_deg := 0.0
var slide_deg := 0.0
var wheelspin_kmh := 0.0
var throttle_01 := 0.0
var brake_front_01 := 0.0
var brake_rear_01 := 0.0
var front_temp_c := 80.0
var rear_temp_c := 84.0
var grip_mu := 1.0
var pitch_deg := 0.0
var gear := 1
var crashed := false
var crash_reason: int = CrashKind.NONE
var airborne := false
var surface_label := "Asphalt"
var hang_01 := 0.0
var steer_vis_deg := 0.0

# internal state
var vel := Vector2.ZERO                # world XZ velocity (x,z) in Unity space
var pos := Vector3.ZERO                # Unity-space position (y = contact patch height)
var heading := 0.0                     # yaw rad, 0 = +Z, + = right turn
var lean := 0.0                        # roll rad (+right)
var lean_rate := 0.0                   # rad/s
var vy := 0.0
var bike_y := 0.0
var grounded := true
var last_index := -1
var last_query := TrackQuery.new()
var a_long_filt := 0.0
var pitch_vis := 0.0                   # wheelie(+)/stoppie(-) rad
var gear_timer := 0.0
var front_wheel_angle := 0.0
var rear_wheel_angle := 0.0
var rear_wheel_kmh := 0.0
var hang_vis := 0.0
var steer_vis := 0.0
var tuck_timer := 0.0
var big_slide_timer := 0.0
var loop_timer := 0.0
var slide_prev := 0.0
var crash_timer := 0.0
var crash_roll := 0.0
var crash_yaw_spin := 0.0
var crash_pitch := 0.0
var susp_bounce := 0.0
var dirt_pickup := 0.0
var marble_pickup := 0.0
var rubber_grip := 0.0
var tyre_wear := 0.0
var distance_driven := 0.0

const G := 9.81
const WHEELBASE := 1.44
const COM_H := 0.62
const COM_TO_FRONT := 0.66   # a
const COM_TO_REAR := 0.78    # b (a+b=wheelbase)
const REDLINE := 14200.0
const IDLE_RPM := 4200.0
const GEAR_TOP_KMH := [0.0, 150.0, 190.0, 230.0, 270.0, 310.0, 350.0]
const GEAR_FORCE_N := [0.0, 9800.0, 7600.0, 5900.0, 4600.0, 3600.0, 2900.0]


func _ready() -> void:
	if style == null:
		style = RidingStyles.all[0]
	if livery == null:
		livery = RidingStyles.liveries[0]


func mass() -> float:
	return livery.mass if livery != null else 168.0


func power_f() -> float:
	return livery.power_factor if livery != null else 1.0


func velocity_vec3() -> Vector3:
	return Vector3(vel.x, vy, vel.y)  # Unity-space


func heading_rad() -> float:
	return heading


func apply_style(s: RidingStyleDefinition) -> void:
	style = s
	brake_bias = s.brake_bias_default
	traction_control = s.tc_default
	engine_braking = s.engine_braking_default


func reset_to_track_point(s: float, lateral_offset: float) -> void:
	var f := track.position_at(s, lateral_offset)
	pos = f.pos
	bike_y = pos.y
	vy = 0.0
	grounded = true
	vel = Vector2.ZERO
	heading = track.yaw_of(f.tangent)
	lean = 0.0
	lean_rate = 0.0
	pitch_vis = 0.0
	a_long_filt = 0.0
	gear = 1
	gear_timer = 0.0
	rear_wheel_kmh = 0.0
	crashed = false
	crash_reason = CrashKind.NONE
	crash_timer = 0.0
	tuck_timer = 0.0
	big_slide_timer = 0.0
	loop_timer = 0.0
	hang_vis = 0.0
	steer_vis = 0.0
	position = Compat.u2g(pos)  # root keeps identity rotation; chassis carries yaw
	last_query = track.query(pos, -1)
	last_index = last_query.nearest_index
	_apply_visuals(0.0)


func _trigger_crash(kind: int) -> void:
	if crashed:
		return
	crashed = true
	crash_reason = kind
	crash_timer = 0.0
	crash_roll = lean
	crash_pitch = pitch_vis
	crash_yaw_spin = (-1.0 if randf() < 0.5 else 1.0) * (2.2 + randf() * 1.5)
	if kind == CrashKind.HIGH_SIDE:
		crash_yaw_spin *= 2.2


func _physics_process(_delta: float) -> void:
	# consume discrete shift inputs once per physics frame
	if input_ref != null and engine_on and not crashed:
		if manual_gears:
			if input_ref.shift_up_pressed and gear < 6:
				gear += 1
			if input_ref.shift_down_pressed and gear > 1:
				gear -= 1

	var dt := get_physics_process_delta_time()
	var sub := 4
	var sdt := dt / sub
	for i in sub:
		_step(sdt)
	_apply_visuals(dt)
	position = Compat.u2g(pos)


func _temp_factor(t: float) -> float:
	var d := (t - 98.0) / 40.0
	return 0.80 + 0.24 * exp(-d * d)


func _compound_mu() -> float:
	var b := 1.22 if compound == RidingStyles.TireCompound.SOFT \
			else (1.12 if compound == RidingStyles.TireCompound.MEDIUM else 1.03)
	return b * (livery.grip_bias if livery != null else 1.0)


static func _wrap_angle(a: float) -> float:
	while a > PI:
		a -= TAU
	while a < -PI:
		a += TAU
	return a


func _ellipse_avail(mu: float, fz: float, fy: float) -> float:
	var cap := mu * fz
	var rem := cap * cap - fy * fy
	return 0.0 if rem <= 0.0 else sqrt(rem)


func _update_idle_visuals_only(dt: float) -> void:
	# Engine off (menu / countdown): bike parked, wheels still, rpm idle-ish
	rpm = lerpf(rpm, IDLE_RPM, clampf(dt * 4.0, 0.0, 1.0))
	speed_kmh = 0.0
	if track != null:
		var q := track.query(pos, last_index)
		last_query = q
		bike_y = q.ground_y


func _step(dt: float) -> void:
	if track == null or input_ref == null:
		return
	if not engine_on:
		_update_idle_visuals_only(dt)
		return

	# ---- sense track ----
	var q := track.query(pos, last_index)
	last_index = q.nearest_index
	last_query = q
	var slope := q.slope_pitch_rad

	var fwd := Vector2(sin(heading), cos(heading))
	var right := Vector2(fwd.y, -fwd.x)  # yaw0: fwd(0,1) -> right(1,0)
	# note Vector2 here is (x,z)
	var u := vel.x * fwd.x + vel.y * fwd.y          # along heading
	var v_lat := vel.x * right.x + vel.y * right.y  # lateral slip velocity
	var speed := vel.length()
	var speed_kmh_local := speed * 3.6

	# ---- crash tumble ----
	if crashed:
		crash_timer += dt
		vel *= maxf(0.0, 1.0 - 2.2 * dt)
		pos.x += vel.x * dt
		pos.z += vel.y * dt
		crash_roll += ((1.0 if crash_roll >= 0.0 else -1.0)) * 5.5 * dt * exp(-crash_timer * 0.7)
		heading += crash_yaw_spin * dt * exp(-crash_timer * 0.55)
		var qc := track.query(pos, last_index)
		last_index = qc.nearest_index
		bike_y = qc.ground_y
		pos.y = bike_y
		return

	# ---- inputs (style throttle map) ----
	var thr_raw := input_ref.throttle if engine_on else 0.0
	var thr := 0.0 if countdown_hold else pow(clampf(thr_raw, 0.0, 1.0), style.throttle_map)
	var brake_combined := maxf(input_ref.brake, 0.0)
	var brake_front_only := input_ref.front_brake_only
	var brake_rear_only := input_ref.rear_brake_only
	throttle_01 = thr

	# ---- loads ----
	var load_factor := clampf(1.0 + q.vertical_curvature * u * u / G, 0.25, 1.55)
	var air := not grounded
	var aero_down := 0.0 if air else minf(1800.0, 0.5 * 1.225 * 0.30 * u * u)
	var total_fz := 0.0 if air else mass() * G * cos(slope) * load_factor + aero_down
	var rider_fwd_shift := brake_combined * style.rider_forward * 0.06  # COM forward under braking
	var a_dist := COM_TO_FRONT - rider_fwd_shift      # COM->front (shorter = more front load)
	var b_dist := COM_TO_REAR + rider_fwd_shift
	var transfer := mass() * a_long_filt * COM_H / WHEELBASE + mass() * G * sin(slope) * COM_H / WHEELBASE
	var fz_f := maxf(0.0, total_fz * (b_dist / WHEELBASE) - transfer)
	var fz_r := maxf(0.0, total_fz - fz_f)
	if air:
		fz_f = 0.0
		fz_r = 0.0

	# ---- grip (surface / marbles / dirt / temp / wear / rubber) ----
	var lat_abs := absf(q.lateral)
	var surface_f := 0.34
	if lat_abs <= q.half_width + 1.1:
		surface_f = 0.97
		surface_label = "Kerbs / edge"
	elif lat_abs <= q.half_width + 7.0:
		surface_f = 0.80
		surface_label = "Run-off"
	elif lat_abs <= q.half_width + 16.0:
		surface_f = 0.44
		surface_label = "Gravel"
	else:
		surface_f = 0.34
		surface_label = "Grass"
	if lat_abs <= q.half_width + 1.1:
		surface_label = "Asphalt"

	if speed > 4.0:
		if absf(q.offset_from_ideal) < 2.6 and lat_abs < q.half_width:
			rubber_grip = minf(0.07, rubber_grip + dt * 0.00045)
		if absf(q.offset_from_ideal) > 3.4 and lat_abs < q.half_width:
			marble_pickup = minf(1.0, marble_pickup + dt * 0.10)
		else:
			marble_pickup = maxf(0.0, marble_pickup - dt * 0.25)
		if lat_abs > q.half_width + 7.0:
			dirt_pickup = minf(1.0, dirt_pickup + dt * 0.5)
		else:
			dirt_pickup = maxf(0.0, dirt_pickup - dt * 0.05)
	var marble_f := 1.0 - marble_pickup * 0.16 * clampf((absf(q.offset_from_ideal) - 3.0) / 3.0 + marble_pickup * 0.4, 0.0, 1.0)
	var dirt_f := 1.0 - dirt_pickup * 0.28
	var wear_f := 1.0 - tyre_wear
	var base_mu := _compound_mu()
	var mu_f := clampf(base_mu * _temp_factor(front_temp_c) * surface_f * marble_f * dirt_f * (1.0 + rubber_grip) * wear_f, 0.05, 1.6)
	var mu_r := clampf(base_mu * _temp_factor(rear_temp_c) * surface_f * marble_f * dirt_f * (1.0 + rubber_grip) * wear_f, 0.05, 1.6)
	grip_mu = (mu_f + mu_r) * 0.5
	if air:
		mu_f = 0.0
		mu_r = 0.0

	# tyre temperatures
	var vel_yaw_for_heat := heading if speed <= 0.5 else atan2(vel.x, vel.y)
	var slide_heat := absf(v_lat) * 0.35 + absf(_wrap_angle(heading - vel_yaw_for_heat)) * speed * 0.15
	front_temp_c += dt * ((brake_combined * 26.0 + absf(lean) * 9.0 + slide_heat * 2.0) \
		- (front_temp_c - 55.0) * 0.10 - (0.25 if speed_kmh_local < 5.0 else 0.0))
	rear_temp_c += dt * ((thr * 20.0 + brake_rear_only * 12.0 + absf(lean) * 7.0 + slide_heat * 2.4 + wheelspin_kmh * 0.10) \
		- (rear_temp_c - 55.0) * 0.09)
	front_temp_c = clampf(front_temp_c, 18.0, 122.0)
	rear_temp_c = clampf(rear_temp_c, 18.0, 122.0)
	tyre_wear = minf(0.14, tyre_wear + dt * (0.0004 + absf(v_lat) * 0.00005 + wheelspin_kmh * 0.000004))

	# ---- rider hang (manual + auto by style) ----
	var hang_target := input_ref.hang_input
	var lean_sign := signf(input_ref.lean_input if lean == 0.0 else lean)
	var auto_hang := style.auto_hang * clampf(absf(lean) / 0.9, 0.0, 1.0) * lean_sign
	if input_ref.hang_hold:
		hang_target = clampf(hang_target + lean_sign * 0.8, -1.0, 1.0)
	hang_target = clampf(hang_target * 0.7 + auto_hang * 0.85, -1.0, 1.0)
	hang_vis = lerpf(hang_vis, hang_target, clampf(dt * 7.0, 0.0, 1.0))
	hang_01 = hang_vis
	var com_shift := hang_vis * style.hang_max * 0.22  # metres, whole-bike COM
	var eff_lean := lean + atan2(com_shift, COM_H)

	# ---- lean dynamics (pendulum + speed self-stability) ----
	var speed_factor := clampf(speed / 16.0, 0.0, 1.0)
	var lean_target := input_ref.lean_input * 1.02 * style.lean_gain
	# at parking speed a rider holds the bike up with feet/steering
	if speed < 2.2:
		lean_target = input_ref.lean_input * 0.55
	var k_p := 2.6 + speed_factor * 4.2
	var k_d := (1.1 + speed_factor * 2.6) * style.steer_damping
	var topple := 2.4 * sin(lean) * (1.0 - speed_factor * 0.72)  # gravity topple
	var lean_acc := (lean_target - lean) * k_p - lean_rate * k_d + topple
	if air:
		lean_acc = -lean_rate * 0.25 + input_ref.lean_input * 1.2
	lean_rate += lean_acc * dt
	lean += lean_rate * dt
	var lean_limit := 1.21 if style.hang_max > 0.9 else 1.17
	if lean > lean_limit:
		lean = lean_limit
		if lean_rate > 0:
			lean_rate *= 0.25
	if lean < -lean_limit:
		lean = -lean_limit
		if lean_rate < 0:
			lean_rate *= 0.25

	# ---- desired yaw from effective lean ----
	var steer_low := input_ref.lean_input * 0.42  # handlebar steering at crawl speeds
	var low_blend := clampf(1.0 - speed / 9.0, 0.0, 1.0)
	var yaw_rate_des := 0.0
	if speed > 0.4:
		var r_lean := u * tan(eff_lean) / WHEELBASE
		var r_steer := u * tan(steer_low) / WHEELBASE
		yaw_rate_des = lerpf(r_lean, r_steer, low_blend)

	var ay_des := u * yaw_rate_des  # demanded lateral accel (m/s^2)

	# lateral force shares (moment equilibrium by COM distances)
	var fy_f_des := mass() * ay_des * (b_dist / WHEELBASE)
	var fy_r_des := mass() * ay_des * (a_dist / WHEELBASE)

	# ---- engine / gearbox ----
	gear_timer -= dt
	if not manual_gears and gear_timer <= 0.0 and speed > 1.0:
		if rpm > REDLINE - 700.0 and gear < 6:
			gear += 1
			gear_timer = 0.38
		elif rpm < 5000.0 and gear > 1 and thr < 0.85:
			gear -= 1
			gear_timer = 0.38
	var rpm_road := IDLE_RPM
	if GEAR_TOP_KMH[gear] > 0.0:
		rpm_road = (speed_kmh_local / GEAR_TOP_KMH[gear]) * REDLINE
	var rpm_slip := rear_wheel_kmh / maxf(1.0, GEAR_TOP_KMH[gear]) * REDLINE
	var rpm_target := maxf(rpm_road, rpm_slip * 0.92)
	if gear == 1 and speed_kmh_local < 32.0:
		var rev_extra := thr
		if countdown_hold:
			rev_extra = thr_raw
		rpm_target = maxf(rpm_target, IDLE_RPM + maxf(rev_extra, 0.0) * 6800.0 * clampf(1.0 - speed_kmh_local / 34.0, 0.0, 1.0))
	rpm_target = clampf(rpm_target, IDLE_RPM, REDLINE + 600.0)
	rpm = lerpf(rpm, rpm_target, clampf(dt * (3.0 if air else 9.0), 0.0, 1.0))
	if rpm < IDLE_RPM:
		rpm = IDLE_RPM
	var rpm_frac := clampf(rpm / REDLINE, 0.0, 1.0)
	var torque01 := 0.60 + 0.62 * rpm_frac - 0.30 * rpm_frac * rpm_frac

	var fx_eng_req := thr * torque01 * GEAR_FORCE_N[gear] * power_f()
	# anti-wheelie: cut drive as nose rises
	if pitch_vis > 0.18:
		fx_eng_req *= maxf(0.25, 1.0 - (pitch_vis - 0.18) * 2.4)
	if speed_kmh_local < 0.8 and brake_combined > 0.25:
		fx_eng_req = 0.0
	# auto clutch bite at very low speed
	var clutch := clampf(speed_kmh_local / 14.0 * 0.75 + 0.25, 0.0, 1.0)
	if gear == 1 and speed_kmh_local < 14.0 and not air:
		fx_eng_req *= clutch

	# engine braking (rear) + downshift slide priming
	var eb_mag := 0.0
	if thr < 0.06 and not air:
		var eb_base := 320.0 + engine_braking * 420.0 + gear * 110.0
		eb_mag = eb_base * (0.35 + 0.65 * rpm_frac)
	var fx_eb := -eb_mag
	# backing-it-in: strong EB + rear brake while leaned deliberately steps rear out
	var back_in := 0.0
	if not air and speed > 18.0 and absf(eff_lean) > 0.28:
		var rear_long_demand := eb_mag + brake_rear_only * mass() * G * 0.5
		var rear_lat_cap := maxf(0.0, (mu_r * fz_r) * (mu_r * fz_r) - fy_r_des * fy_r_des)
		var rear_long_cap := sqrt(rear_lat_cap)
		if rear_long_demand > rear_long_cap and rear_long_cap > 1.0:
			back_in = clampf((rear_long_demand - rear_long_cap) / 900.0, 0.0, 1.0) * style.slide_allowance

	# ---- brake requests ----
	var brake_cap_total := mass() * G * 1.52
	var front_brake_req := maxf(brake_combined * brake_bias, brake_front_only * 0.92) * brake_cap_total
	var rear_brake_req := maxf(brake_combined * (1.0 - brake_bias), brake_rear_only * 0.42) * brake_cap_total
	if speed_kmh_local < 0.5 and thr < 0.05:
		front_brake_req = maxf(front_brake_req, mass() * G * 0.6)

	# ---- friction ellipse caps ----
	var avail_f := _ellipse_avail(mu_f, fz_f, fy_f_des)
	var avail_r := _ellipse_avail(mu_r, fz_r, fy_r_des)
	var fx_f := -minf(front_brake_req, avail_f)
	var fx_r_brake := -minf(rear_brake_req, avail_r * 0.98)
	# engine + EB share the rear ellipse with braking
	var rear_long_req := fx_eng_req + fx_eb + fx_r_brake
	var rear_long_actual := clampf(rear_long_req, -avail_r, avail_r)
	# traction control: cut engine before the tyre lets go (earlier at higher TC)
	if fx_eng_req > 0.0 and not air:
		var tc_threshold := 1.0
		match traction_control:
			0: tc_threshold = 1.0
			1: tc_threshold = 0.97
			2: tc_threshold = 0.90
			_: tc_threshold = 0.82
		var tc_cap := avail_r * tc_threshold
		var tc_limited := minf(fx_eng_req, tc_cap)
		rear_long_actual = clampf(tc_limited + fx_eb + fx_r_brake, -avail_r, avail_r)
	brake_front_01 = absf(front_brake_req) / brake_cap_total if brake_cap_total > 0.0 else 0.0
	brake_rear_01 = absf(rear_brake_req) / brake_cap_total if brake_cap_total > 0.0 else 0.0

	# utilizations (for tuck / slide / wheelspin states)
	var util_f := 0.0
	if fz_f > 1.0:
		util_f = sqrt(fx_f * fx_f + fy_f_des * fy_f_des) / maxf(1.0, mu_f * fz_f)
	var util_r := 0.0
	if fz_r > 1.0:
		util_r = sqrt(rear_long_req * rear_long_req + fy_r_des * fy_r_des) / maxf(1.0, mu_r * fz_r)

	# wheelspin state (rear wheel surface speed excess)
	var excess_force := maxf(0.0, fx_eng_req - avail_r)
	var spin_target_kmh := speed_kmh_local
	if excess_force > 50.0:
		spin_target_kmh += clampf(excess_force / mass() * 3.6 * 1.4, 0.0, 90.0)
	if thr < 0.05:
		spin_target_kmh = speed_kmh_local
	rear_wheel_kmh = lerpf(rear_wheel_kmh, spin_target_kmh, clampf(dt * 6.0, 0.0, 1.0))
	wheelspin_kmh = maxf(0.0, rear_wheel_kmh - speed_kmh_local)
	if air and thr > 0.1:
		rear_wheel_kmh = lerpf(rear_wheel_kmh, speed_kmh_local + thr * 130.0, clampf(dt * 3.0, 0.0, 1.0))

	# front tuck: front saturated while leaned & trail braking
	if not air and util_f > 1.10 and absf(lean) > 0.30 and speed > 8.0:
		tuck_timer += dt
	else:
		tuck_timer = maxf(0.0, tuck_timer - dt * 2.0)
	if tuck_timer > 0.30:
		_trigger_crash(CrashKind.FRONT_TUCK)
		return

	# ---- yaw actually achieved (capped by lateral capacity) ----
	var mu_avg := (mu_f * fz_f + mu_r * fz_r) / maxf(1.0, total_fz)
	var ay_cap := 0.0 if air else mu_avg * G * load_factor * 1.02
	var ay_actual := clampf(ay_des, -ay_cap, ay_cap)
	var yaw_rate := ay_actual / u if absf(u) > 0.4 else 0.0
	var excess_lat := absf(ay_des) - ay_cap
	# backing-it-in yaw kick: rear steps out, bike rotates into the corner
	var back_in_yaw := 0.0
	if back_in > 0.02 and speed > 10.0:
		back_in_yaw = signf(eff_lean) * back_in * 0.55
	heading = _wrap_angle(heading + (yaw_rate + back_in_yaw) * dt)

	# recompute frame after yaw change for force application
	fwd = Vector2(sin(heading), cos(heading))
	right = Vector2(fwd.y, -fwd.x)
	u = vel.x * fwd.x + vel.y * fwd.y
	v_lat = vel.x * right.x + vel.y * right.y

	# ---- longitudinal forces ----
	var fx_long := fx_f + rear_long_actual
	var tuck_factor := 1.0 - 0.10 * thr  # rider tucks at full throttle
	var drag_f := minf(0.5 * 1.225 * 0.42 * tuck_factor * speed * speed, 4200.0)
	var vel_dir := fwd if speed <= 0.05 else vel / speed
	var roll_f := 0.013 * mass() * G * cos(slope)

	var acc := Vector2.ZERO
	acc += fwd * (fx_long / mass())
	acc += fwd * (-G * sin(slope))  # gravity along slope
	acc -= vel_dir * (drag_f / mass())
	if speed > 0.05:
		acc -= vel_dir * (roll_f / mass())

	# lateral tyre force: centripetal demand + slip alignment (capped by remaining ellipse)
	var remaining_lat := sqrt(maxf(0.0, (mu_avg * total_fz) * (mu_avg * total_fz) - fx_long * fx_long))
	var fy_des := mass() * ay_actual - v_lat * mass() * 1.55
	if back_in > 0.0:
		# when backing in, alignment is deliberately weakened (rear stays out)
		fy_des = mass() * ay_actual - v_lat * mass() * (1.55 * (1.0 - back_in * 0.75))
	var fy_actual := 0.0 if air else clampf(fy_des, -remaining_lat, remaining_lat)
	acc += right * (fy_actual / mass())

	# slide scrub drag
	var slide_rad := 0.0
	if speed > 1.0:
		var vel_yaw := atan2(vel.x, vel.y)
		slide_rad = _wrap_angle(heading - vel_yaw)
	var scrub := 0.0
	if util_r > 1.0 or excess_lat > 0.5 or back_in > 0.05:
		scrub = clampf(absf(slide_rad) * 1.1, 0.0, 0.9)
	vel += acc * dt
	if scrub > 0.0:
		vel *= maxf(0.0, 1.0 - scrub * 0.55 * dt)
	# gravel / grass heavy drag
	if lat_abs > q.half_width + 7.0 and lat_abs <= q.half_width + 16.0:
		vel *= maxf(0.0, 1.0 - 0.85 * dt)
	elif lat_abs > q.half_width + 16.0:
		vel *= maxf(0.0, 1.0 - 1.25 * dt)
	# standstill hold
	if speed_kmh_local < 1.2 and thr < 0.04 and brake_combined < 0.15:
		vel *= maxf(0.0, 1.0 - 3.5 * dt)

	pos.x += vel.x * dt
	pos.z += vel.y * dt
	distance_driven += speed * dt

	# longitudinal accel filter (load transfer / pitch)
	var a_long_now := (fx_long / mass()) - G * sin(slope)
	a_long_filt = lerpf(a_long_filt, a_long_now, clampf(dt * 7.0, 0.0, 1.0))

	# ---- pitch: wheelie / stoppie ----
	var wheelie_t := 0.0
	var stoppie_t := 0.0
	if not air and u > 4.0 and absf(lean) < 0.95:
		wheelie_t = clampf((a_long_filt - 8.2) * 0.020, 0.0, 0.46) * (1.0 - absf(lean))
		stoppie_t = clampf((a_long_filt + 8.5) * 0.014, -0.30, 0.0)
	var pitch_target := maxf(wheelie_t, stoppie_t)
	pitch_vis = lerpf(pitch_vis, pitch_target, clampf(dt * 5.5, 0.0, 1.0))
	if pitch_vis > 0.52:
		loop_timer += dt
		if loop_timer > 1.1:
			_trigger_crash(CrashKind.LOOP_OUT)
			return
	else:
		loop_timer = 0.0

	# ---- vertical / airborne over crests ----
	var ground_y := q.ground_y
	var ground_vy := sin(slope) * u
	vy -= G * dt
	bike_y += vy * dt
	if bike_y <= ground_y:
		var impact := ground_vy - vy
		if not grounded and impact > 4.5:
			susp_bounce = minf(0.16, impact * 0.018)
			lean_rate += lean * impact * 0.012
			vel *= (1.0 - clampf(impact * 0.012, 0.0, 1.0))
		bike_y = ground_y
		vy = ground_vy
		grounded = true
	else:
		grounded = false
	airborne = not grounded
	pos.y = bike_y

	# ---- slide failure checks ----
	slide_rad = 0.0
	if speed > 3.0:
		slide_rad = _wrap_angle(heading - atan2(vel.x, vel.y))
	var slide_deg_now := slide_rad * rad_to_deg(1.0)
	var slide_rate := (slide_deg_now - slide_prev) / maxf(dt, 1e-4)
	slide_prev = slide_deg_now
	if absf(slide_deg_now) > 40.0 and speed > 12.0:
		big_slide_timer += dt
	else:
		big_slide_timer = maxf(0.0, big_slide_timer - dt * 1.5)
	if big_slide_timer > 0.55:
		_trigger_crash(CrashKind.HIGH_SIDE)
		return
	# snap-back highside: slide collapses very fast at lean
	if absf(slide_deg_now) > 17.0 and absf(slide_rate) > 260.0 and speed > 14.0 and absf(lean) > 0.35:
		_trigger_crash(CrashKind.HIGH_SIDE)
		return

	# edge of tyre low-side (also gravel at lean)
	var max_lean_phys := 1.19
	if absf(lean) >= max_lean_phys - 0.001 and speed > 3.0 and not air and lat_abs < q.half_width + 16.0:
		_trigger_crash(CrashKind.LOW_SIDE)
		return
	if lat_abs > q.half_width + 7.0 and lat_abs <= q.half_width + 16.0 and absf(lean) > 0.85 and speed > 10.0:
		_trigger_crash(CrashKind.LOW_SIDE)
		return

	# ---- telemetry publish ----
	speed_kmh = vel.length() * 3.6
	slide_deg = slide_deg_now
	lean_deg = lean * rad_to_deg(1.0)
	pitch_deg = (pitch_vis + slope) * rad_to_deg(1.0)


func _apply_visuals(dt: float) -> void:
	if model == null or model.chassis == null:
		return
	susp_bounce = maxf(0.0, susp_bounce - dt * 0.25)

	var yaw_deg := rad_to_deg(heading)
	var slope_deg := rad_to_deg(last_query.slope_pitch_rad)
	var pitch_x: float
	var roll_z: float
	var yaw_show := yaw_deg

	if crashed:
		pitch_x = -rad_to_deg(crash_pitch) + crash_timer * 90.0 * exp(-crash_timer)
		roll_z = -rad_to_deg(crash_roll)
	else:
		var susp_pitch := clampf(a_long_filt * 0.55, -5.0, 5.0)  # dive/squat visual (deg)
		pitch_x = -(slope_deg + rad_to_deg(pitch_vis) + susp_pitch * 0.4)
		roll_z = -rad_to_deg(lean) + rad_to_deg(last_query.banking) * 0.35

	var q_yaw := Compat.euler_y(yaw_show)
	var q_pitch := Compat.euler_x(pitch_x)
	var q_roll := Compat.euler_z(roll_z)
	model.chassis.basis = Compat.mirror_basis(q_yaw * q_pitch * q_roll)
	model.chassis.position = Compat.u2g(Vector3(0.0,
		-susp_bounce - clampf(absf(a_long_filt) * 0.0012, 0.0, 0.03), 0.0))

	# steering visual: counter-steer to initiate lean, steer at low speed, catch slides
	var speed_kmh_now := speed_kmh
	var low_f := clampf(1.0 - speed_kmh_now / 30.0, 0.0, 1.0)
	var steer_target := input_ref.lean_input * 0.42 * low_f if input_ref != null else 0.0
	steer_target += -lean_rate * 0.16 * (1.0 - low_f)
	steer_target += -slide_deg * PI / 180.0 * 0.35
	steer_target = clampf(steer_target, -0.55, 0.55)
	steer_vis = lerpf(steer_vis, steer_target, clampf(dt * 10.0 + (1.0 if dt == 0.0 else 0.0), 0.0, 1.0))
	if model.steer_group != null:
		model.steer_group.basis = Compat.mirror_basis(Compat.euler_y(rad_to_deg(steer_vis)))
	steer_vis_deg = rad_to_deg(steer_vis)

	# rider: hang-off lateral + forward under braking, head looks into corner
	if model.rider_pivot != null:
		var fwd_shift := (input_ref.brake if input_ref != null else 0.0) * style.rider_forward * 0.11
		var tuck := (input_ref.throttle if input_ref != null else 0.0) * 0.05
		model.rider_pivot.position = Compat.u2g(Vector3(
			hang_vis * style.hang_max, 1.0 - tuck * 0.4, -0.34 + fwd_shift - tuck * 0.4))
		model.rider_pivot.basis = Compat.mirror_basis(Compat.euler_z(-hang_vis * 7.0))
	if model.head_pivot != null:
		var look := clampf(lean * 0.55 + lean_rate * 0.18, -0.85, 0.85)
		model.head_pivot.basis = Compat.mirror_basis(
			Compat.euler_y(rad_to_deg(look) * 0.7) * Compat.euler_x(6.0) * Compat.euler_z(-rad_to_deg(lean) * 18.0))

	# wheel spin
	var r_f := 0.315
	var r_r := 0.31
	front_wheel_angle += (speed_kmh / 3.6) / r_f * dt
	var rear_surface_kmh := maxf(speed_kmh, rear_wheel_kmh)
	rear_wheel_angle += (rear_surface_kmh / 3.6) / r_r * dt
	if model.front_wheel_spin != null:
		model.front_wheel_spin.basis = Compat.mirror_basis(Compat.euler_x(rad_to_deg(front_wheel_angle)))
	if model.rear_wheel_spin != null:
		model.rear_wheel_spin.basis = Compat.mirror_basis(Compat.euler_x(rad_to_deg(rear_wheel_angle)))


## Snapshot line for telemetry CSV export (GP Bikes feature).
func telemetry_row(time_s: float) -> String:
	var q := last_query
	return "%.2f,%.1f,%.0f,%d,%.1f,%.1f,%.1f,%.2f,%.2f,%.2f,%.1f,%.1f,%.2f,%.1f" % [
		time_s, speed_kmh, rpm, gear, lean_deg, slide_deg, pitch_deg,
		throttle_01, brake_front_01, brake_rear_01, front_temp_c, rear_temp_c, grip_mu, q.s,
	]
