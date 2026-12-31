class_name RaceCamera
extends Camera3D
## Chase / onboard cockpit / broadcast TV cameras - port of RaceCamera.cs.
## Camera math is computed in the original Unity-style space and converted
## with Compat at the render boundary.

enum CamMode { CHASE, COCKPIT, TV }

var bike: MotorcyclePhysics
var mode: int = CamMode.CHASE
var fov_base := 62.0
var enabled_cam := true

var chase_pos_u := Vector3.ZERO   # Unity-space spring position
var chase_init := false
var tv_anchor_s := -1.0
var pos_u := Vector3.ZERO         # current Unity-space position


func cycle() -> void:
	mode = (mode + 1) % 3
	chase_init = false
	_apply_helmet_visibility()


func set_mode(m: int) -> void:
	mode = m
	chase_init = false
	_apply_helmet_visibility()


func _apply_helmet_visibility() -> void:
	if bike != null and bike.model != null and bike.model.helmet != null:
		bike.model.helmet.visible = mode != CamMode.COCKPIT


func _process(delta: float) -> void:
	if not enabled_cam or bike == null or bike.track == null:
		return
	var kmh := bike.speed_kmh
	_apply_helmet_visibility()

	if mode == CamMode.COCKPIT:
		# attached at rider head, looks along bike heading with partial lean roll
		if bike.model != null:
			var head: Node3D = bike.model.head_pivot
			if head != null:
				var head_u := Compat.u2g(head.global_position) + Vector3(0, 0.10, 0)
				pos_u = head_u
				position = Compat.u2g(head_u)
				var yaw_b := Compat.euler_y(rad_to_deg(bike.heading_rad()))
				var pitch_b := Compat.euler_x(-4.0 - bike.pitch_deg * 0.35)
				var roll_b := Compat.euler_z(-bike.lean_deg * 0.45)
				basis = Compat.mirror_basis(yaw_b * pitch_b * roll_b)
				fov = lerpf(fov, 78.0 + clampf(kmh / 320.0, 0.0, 1.0) * 8.0, 0.12)
		return

	if mode == CamMode.TV:
		# broadcast camera parked beside the track ahead of the bike, pans to follow
		var q := bike.last_query
		var dist := pos_u.distance_to(bike.pos)
		if tv_anchor_s < 0.0 or dist > 260.0 or dist < 18.0:
			tv_anchor_s = q.s + 65.0
			var side := -1.0 if fmod(floorf(q.s / 500.0), 2.0) == 0.0 else 1.0
			var f := bike.track.position_at(tv_anchor_s, side * 26.0)
			var p_u: Vector3 = f.pos
			p_u.y += 7.0
			pos_u = p_u
			position = Compat.u2g(p_u)
		basis = Compat.mirror_basis(Compat.unity_look(bike.pos + Vector3(0, 0.9, 0) - pos_u, Vector3.UP))
		fov = lerpf(fov, 46.0, 0.08)
		return

	# Chase: spring behind the *velocity* direction blended with heading
	# (stable in slides)
	var speed := bike.velocity_vec3().length()
	var vel_dir := Vector3.ZERO
	if speed > 2.0:
		vel_dir = bike.velocity_vec3().normalized()
	var head_dir := Compat.euler_y(rad_to_deg(bike.heading_rad())) * Vector3(0, 0, 1)
	var behind_dir := (vel_dir * 0.55 + head_dir * 0.45).normalized()
	var back_dist := lerpf(6.8, 8.6, clampf(kmh / 320.0, 0.0, 1.0))
	var height := lerpf(2.5, 2.1, clampf(kmh / 320.0, 0.0, 1.0))
	var desired := bike.pos + Vector3(0, 1.0, 0) - behind_dir * back_dist + Vector3(0, height, 0)
	# keep camera above ground
	var gq := bike.track.query(desired, bike.last_query.nearest_index)
	if desired.y < gq.ground_y + 0.7:
		desired.y = gq.ground_y + 0.7
	if not chase_init:
		chase_pos_u = desired
		chase_init = true
	var k := 1.0 - exp(-delta * 7.0)
	chase_pos_u = chase_pos_u.lerp(desired, k)
	pos_u = chase_pos_u
	position = Compat.u2g(chase_pos_u)
	var look_target := bike.pos + Vector3(0, 1.05, 0) + behind_dir * (2.2 + kmh * 0.012)
	basis = Compat.mirror_basis(Compat.unity_look(look_target - chase_pos_u, Vector3.UP))
	fov = lerpf(fov, fov_base + clampf(kmh / 340.0, 0.0, 1.0) * 12.0, 0.06)
