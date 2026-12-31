class_name BikeBuilder
## Procedural MotoGP prototype (Valencia-test aero bike by default):
## long nose, ground-effect-ish side fairings, stacked front winglets,
## tail winglets, upswept tail, under-tail exhaust, gold inverted forks,
## lathe-profile tyres, brake discs, and an articulated-look rider.
## Built entirely from generated meshes/materials.
## Bike local axes in Unity space: +Z forward, +Y up, +X right; ground
## contact at y=0. Geometry is mirrored to Godot space by the helpers.
## Port of BikeBuilder.cs.

const FRONT_R := 0.315
const REAR_R := 0.31
const REAR_Z := -0.72


## Unity-style primitive: position/rotation in Unity space, scale applied
## to a unit primitive (Unity cylinder: height 2, diameter 1; sphere: d=1;
## cube: 1^3; plane: 10x10).
static func _prim(parent: Node3D, kind: String, pos_u: Vector3, scale_u: Vector3,
		rot_u: Basis, mat: Material, prim_name: String) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.name = prim_name
	match kind:
		"cube":
			var m := BoxMesh.new()
			m.size = Vector3.ONE
			mi.mesh = m
		"sphere":
			var m := SphereMesh.new()
			m.radius = 0.5
			m.height = 1.0
			mi.mesh = m
		"cylinder":
			var m := CylinderMesh.new()
			m.height = 2.0
			m.bottom_radius = 0.5
			m.top_radius = 0.5
			mi.mesh = m
		"cone":
			var m := CylinderMesh.new()
			m.height = 2.0
			m.bottom_radius = 0.5
			m.top_radius = 0.0
			mi.mesh = m
		"plane":
			var m := PlaneMesh.new()
			m.size = Vector2(10, 10)
			mi.mesh = m
	mi.set_surface_override_material(0, mat)
	mi.position = Compat.u2g(pos_u)
	mi.basis = Compat.mirror_basis(rot_u) * Basis.from_scale(scale_u)
	parent.add_child(mi)
	return mi


## Limb: cylinder stretched between two Unity-space points.
static func _limb(parent: Node3D, from_p: Vector3, to_p: Vector3, radius: float,
		mat: Material, limb_name: String) -> MeshInstance3D:
	var mid := (from_p + to_p) * 0.5
	var dir := to_p - from_p
	var len_v := dir.length()
	var rot := Compat.basis_from_to(Vector3.UP, dir.normalized())
	return _prim(parent, "cylinder", mid, Vector3(radius * 2.0, len_v, radius * 2.0), rot, mat, limb_name)


static func _ball(parent: Node3D, pos_u: Vector3, scale_u: Vector3, mat: Material, ball_name: String) -> MeshInstance3D:
	return _prim(parent, "sphere", pos_u, scale_u, Basis(), mat, ball_name)


static func _box(parent: Node3D, pos_u: Vector3, scale_u: Vector3, rot_u: Basis,
		mat: Material, box_name: String) -> MeshInstance3D:
	return _prim(parent, "cube", pos_u, scale_u, rot_u, mat, box_name)


## Lathe tyre profile revolved around X (axle) axis.
static func _tyre(parent: Node3D, radius: float, width: float, mat: Material) -> void:
	var mb := MeshBuilder.new()
	var prof_r := [0.60, 0.78, 0.93, 0.99, 1.0, 0.99, 0.93, 0.78, 0.60]
	var prof_x := [-0.50, -0.52, -0.42, -0.18, 0.0, 0.18, 0.42, 0.52, 0.50]
	var seg := 28
	var c := Color.WHITE
	for i in prof_r.size() - 1:
		for s in seg:
			var a0 := s * TAU / seg
			var a1 := (s + 1) * TAU / seg
			mb.add_quad(
				_p(a0, i, prof_r, prof_x, radius, width),
				_p(a1, i, prof_r, prof_x, radius, width),
				_p(a1, i + 1, prof_r, prof_x, radius, width),
				_p(a0, i + 1, prof_r, prof_x, radius, width), c)
	var mi := MeshInstance3D.new()
	mi.name = "Tyre"
	mi.mesh = mb.build_mesh("Tyre")
	mi.set_surface_override_material(0, mat)
	mi.position = Vector3.ZERO
	parent.add_child(mi)


static func _p(ang: float, pi_i: int, prof_r: Array, prof_x: Array, radius: float, width: float) -> Vector3:
	return Vector3(prof_x[pi_i] * width, cos(ang) * prof_r[pi_i] * radius, sin(ang) * prof_r[pi_i] * radius)


static func _make_wheel(parent: Node3D, radius: float, width: float, rear: bool,
		tire_mat: Material, rim_mat: Material, disc_mat: Material,
		accent_mat: Material, wheel_name: String) -> Node3D:
	var spin := Node3D.new()
	spin.name = wheel_name + "Spin"
	parent.add_child(spin)
	_tyre(spin, radius, width, tire_mat)
	# rim barrel
	_prim(spin, "cylinder", Vector3.ZERO, Vector3(radius * 1.18, width * 0.72, radius * 1.18),
		Compat.euler_z(90.0), rim_mat, "Rim")
	# hub
	_prim(spin, "cylinder", Vector3.ZERO, Vector3(radius * 0.34, width * 1.05, radius * 0.34),
		Compat.euler_z(90.0), rim_mat, "Hub")
	# 5 spokes
	for i in 5:
		var a := i * TAU / 5.0
		var mid := Vector3(0, cos(a) * radius * 0.36, sin(a) * radius * 0.36)
		_box(spin, mid, Vector3(width * 0.42, radius * 0.62, radius * 0.10),
			Compat.euler_x(rad_to_deg(a)), rim_mat, "Spoke")
	# brake discs
	var disc_r := radius * 0.92
	if not rear:
		for sx in [-1.0, 1.0]:
			_prim(spin, "cylinder", Vector3(sx * width * 0.52, 0, 0),
				Vector3(disc_r, 0.018, disc_r), Compat.euler_z(90.0), disc_mat, "BrakeDisc")
	else:
		_prim(spin, "cylinder", Vector3(-width * 0.52, 0, 0),
			Vector3(disc_r, 0.016, disc_r), Compat.euler_z(90.0), disc_mat, "BrakeDisc")
		# rear sprocket accent
		_prim(spin, "cylinder", Vector3(width * 0.40, 0, 0),
			Vector3(radius * 0.42, 0.02, radius * 0.42), Compat.euler_z(90.0), accent_mat, "Sprocket")
	return spin


static func _number_plate(parent: Node3D, pos_u: Vector3, rot_u: Basis,
		number: String, plate_col: Color, text_col: Color) -> void:
	_box(parent, pos_u, Vector3(0.34, 0.30, 0.015), rot_u,
		TextureFactory.std_mat(plate_col, 0.4), "NumberPlate")
	var tg := Label3D.new()
	tg.name = "NumberText"
	tg.text = number
	tg.font_size = 80
	tg.pixel_size = 0.20 / 80.0  # world-space glyph height (m)
	tg.modulate = text_col
	tg.outline_size = 0
	tg.position = Compat.u2g(pos_u + (rot_u * Vector3(0, 0, 0.012)))
	tg.basis = Compat.front_basis(rot_u)
	parent.add_child(tg)


static func build(liv: LiveryDefinition, parent: Node3D) -> BikeModel:
	var model := BikeModel.new()
	model.livery = liv
	var root := Node3D.new()
	root.name = "Bike_" + liv.name
	parent.add_child(root)
	model.root = root

	var chassis := Node3D.new()
	chassis.name = "Chassis"
	root.add_child(chassis)
	model.chassis = chassis
	var ch := chassis

	# ---------- materials ----------
	var camo_tex: Texture2D = TextureFactory.camo_texture() if liv.camo else null
	var mat_primary := TextureFactory.std_mat(liv.primary, 0.32, 0.08, camo_tex)
	var mat_secondary := TextureFactory.std_mat(liv.secondary, 0.45, 0.15)
	var mat_accent := TextureFactory.std_mat(liv.accent, 0.35, 0.1)
	var mat_carbon := TextureFactory.std_mat(liv.carbon, 0.42, 0.35)
	var mat_black := TextureFactory.std_mat(Color(0.09, 0.09, 0.10), 0.8)
	var mat_tyre := TextureFactory.std_mat(Color(0.07, 0.07, 0.075), 0.98)
	var mat_rim := TextureFactory.std_mat(Color(0.55, 0.56, 0.58), 0.3, 0.9)
	var mat_disc := TextureFactory.std_mat(Color(0.72, 0.73, 0.75), 0.28, 0.95)
	var mat_gold := TextureFactory.std_mat(Color(0.85, 0.62, 0.18), 0.25, 0.9)
	var mat_alu := TextureFactory.std_mat(Color(0.62, 0.64, 0.67), 0.35, 0.85)
	var mat_engine := TextureFactory.std_mat(Color(0.22, 0.22, 0.24), 0.45, 0.7)
	var mat_exhaust := TextureFactory.std_mat(Color(0.45, 0.38, 0.30), 0.3, 0.9)
	var mat_screen := TextureFactory.std_mat(Color(0.10, 0.22, 0.38, 0.42), 0.08, 0.2)
	mat_screen.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	var mat_suit := TextureFactory.std_mat(liv.suit, 0.62)
	var mat_helmet := TextureFactory.std_mat(liv.helmet, 0.22, 0.1)
	var mat_boot := TextureFactory.std_mat(Color(0.08, 0.08, 0.09), 0.5)
	var mat_glove := mat_boot
	var mat_visor := TextureFactory.std_mat(Color(0.05, 0.08, 0.14), 0.05, 0.4)
	var mat_red := TextureFactory.std_mat(Color(0.8, 0.08, 0.08), 0.4)

	var front_r := FRONT_R
	var rear_r := REAR_R
	var rear_z := REAR_Z

	# ---------- bodywork ----------
	# long nose cone (apex forward, slightly down)
	_prim(ch, "cone", Vector3(0, 0.74, 0.58), Vector3(0.34, 1.02, 0.46), Compat.euler_x(97.0), mat_primary, "NoseCone")
	# upper fairing bubble
	_ball(ch, Vector3(0, 0.80, 0.34), Vector3(0.44, 0.46, 0.92), mat_primary, "UpperFairing")
	# side fairing pods (ground-effect style bulges)
	for sx in [-1.0, 1.0]:
		_ball(ch, Vector3(sx * 0.10, 0.62, 0.16), Vector3(0.30, 0.46, 0.95), mat_primary, "SideFairing")
		# radiator shroud intake (dark slash)
		_box(ch, Vector3(sx * 0.215, 0.66, 0.30), Vector3(0.03, 0.18, 0.42),
			Compat.euler_y(sx * -18.0), mat_carbon, "Intake")
		# belly / lower side accent stripe
		_ball(ch, Vector3(sx * 0.13, 0.40, -0.05), Vector3(0.26, 0.30, 0.85), mat_secondary, "LowerFairing")
	# belly pan
	_ball(ch, Vector3(0, 0.34, 0.02), Vector3(0.46, 0.28, 1.00), mat_carbon, "BellyPan")
	# fuel tank + pad
	_ball(ch, Vector3(0, 0.92, -0.10), Vector3(0.44, 0.34, 0.78), mat_primary, "Tank")
	_box(ch, Vector3(0, 1.06, -0.16), Vector3(0.26, 0.06, 0.42), Compat.euler_x(-6.0), mat_black, "TankPad")
	# seat + upswept tail
	_box(ch, Vector3(0, 1.00, -0.52), Vector3(0.30, 0.07, 0.46), Compat.euler_x(-4.0), mat_black, "Seat")
	_ball(ch, Vector3(0, 0.97, -0.74), Vector3(0.34, 0.30, 0.88), mat_primary, "Tail")
	_prim(ch, "cone", Vector3(0, 1.05, -0.98), Vector3(0.26, 0.62, 0.34), Compat.euler_x(-96.0), mat_primary, "TailTip")
	# tail light
	_box(ch, Vector3(0, 1.10, -1.10), Vector3(0.16, 0.05, 0.03), Compat.euler_x(-20.0), mat_red, "TailLight")
	# windscreen (tinted bubble screen)
	_box(ch, Vector3(0, 1.08, 0.46), Vector3(0.30, 0.44, 0.025), Compat.euler_x(38.0), mat_screen, "Screen")

	# stacked front winglets + endplates (Valencia aero test signature)
	# (Unity Euler(x,y,z) applies Z, then X, then Y -> Ry*Rx*Rz)
	for sx in [-1.0, 1.0]:
		_box(ch, Vector3(sx * 0.30, 0.82, 0.60), Vector3(0.34, 0.022, 0.20),
			Compat.euler_y(sx * 14.0) * Compat.euler_x(-8.0) * Compat.euler_z(sx * -6.0), mat_carbon, "WingletUpper")
		_box(ch, Vector3(sx * 0.28, 0.68, 0.62), Vector3(0.30, 0.020, 0.17),
			Compat.euler_y(sx * 16.0) * Compat.euler_x(-10.0) * Compat.euler_z(sx * -6.0), mat_carbon, "WingletLower")
		_box(ch, Vector3(sx * 0.45, 0.76, 0.58), Vector3(0.018, 0.17, 0.20),
			Compat.euler_y(sx * 14.0), mat_accent, "WingEndplate")
		# rear tail winglets
		_box(ch, Vector3(sx * 0.24, 1.03, -0.92), Vector3(0.20, 0.018, 0.16),
			Compat.euler_y(sx * -10.0) * Compat.euler_x(-14.0) * Compat.euler_z(sx * 8.0), mat_carbon, "TailWinglet")

	# engine / frame / exhaust
	_box(ch, Vector3(0, 0.44, -0.04), Vector3(0.38, 0.36, 0.58), Basis(), mat_engine, "Engine")
	for sx in [-1.0, 1.0]:
		_box(ch, Vector3(sx * 0.13, 0.78, 0.10), Vector3(0.06, 0.10, 0.78), Compat.euler_x(-16.0), mat_alu, "FrameSpar")
		# swingarm
		_box(ch, Vector3(sx * 0.11, 0.36, -0.48), Vector3(0.055, 0.11, 0.62), Compat.euler_x(4.0), mat_carbon, "Swingarm")
		# headers
		_limb(ch, Vector3(sx * 0.14, 0.52, 0.18), Vector3(sx * 0.17, 0.34, -0.18), 0.032, mat_exhaust, "Header")
	# under-tail muffler + carbon tip
	_prim(ch, "cylinder", Vector3(0.07, 0.74, -0.88), Vector3(0.15, 0.52, 0.15), Compat.euler_x(84.0), mat_exhaust, "Muffler")
	_prim(ch, "cylinder", Vector3(0.07, 0.80, -1.12), Vector3(0.12, 0.10, 0.12), Compat.euler_x(84.0), mat_carbon, "MufflerTip")
	# radiator
	_box(ch, Vector3(0, 0.58, 0.30), Vector3(0.36, 0.30, 0.06), Compat.euler_x(18.0), mat_black, "Radiator")
	# dash
	_box(ch, Vector3(0, 1.03, 0.34), Vector3(0.16, 0.03, 0.11), Compat.euler_x(32.0), mat_black, "Dash")

	# number plates (tail sides + front)
	_number_plate(ch, Vector3(-0.185, 0.97, -0.74), Compat.euler_y(-90.0), liv.number, liv.secondary, liv.accent)
	_number_plate(ch, Vector3(0.185, 0.97, -0.74), Compat.euler_y(90.0), liv.number, liv.secondary, liv.accent)
	_number_plate(ch, Vector3(0, 0.88, 0.66), Compat.euler_x(-24.0), liv.number, liv.accent, liv.primary)

	# ---------- front steering assembly ----------
	var rake := Node3D.new()
	rake.name = "Rake"
	ch.add_child(rake)
	rake.position = Compat.u2g(Vector3(0, 0.98, 0.50))
	rake.basis = Compat.mirror_basis(Compat.euler_x(-24.0))  # fork rake

	var steer := Node3D.new()
	steer.name = "Steer"
	rake.add_child(steer)
	model.steer_group = steer

	for sx in [-1.0, 1.0]:
		# gold fork leg from triple down to axle (local -Y is down-fork)
		_prim(steer, "cylinder", Vector3(sx * 0.085, -0.34, 0), Vector3(0.055, 0.72, 0.055), Basis(), mat_gold, "ForkLeg")
		_prim(steer, "cylinder", Vector3(sx * 0.085, -0.58, 0), Vector3(0.045, 0.22, 0.045), Basis(), mat_alu, "ForkLower")
		# caliper
		_box(steer, Vector3(sx * 0.11, -0.55, -0.06), Vector3(0.05, 0.16, 0.10), Basis(), mat_gold, "Caliper")
	# triple clamps
	_box(steer, Vector3(0, 0.02, 0), Vector3(0.26, 0.05, 0.10), Basis(), mat_alu, "TripleTop")
	_box(steer, Vector3(0, -0.22, 0), Vector3(0.24, 0.05, 0.09), Basis(), mat_alu, "TripleBottom")
	# handlebar + grips
	_prim(steer, "cylinder", Vector3(0, 0.10, -0.03), Vector3(0.035, 0.52, 0.035), Compat.euler_z(90.0), mat_carbon, "Handlebar")
	for sx in [-1.0, 1.0]:
		_prim(steer, "cylinder", Vector3(sx * 0.27, 0.10, -0.03), Vector3(0.05, 0.12, 0.05), Compat.euler_z(90.0), mat_black, "Grip")
	# front fender over wheel (steers with fork)
	_box(steer, Vector3(0, -0.33, 0.10), Vector3(0.17, 0.025, 0.52), Compat.euler_x(10.0), mat_primary, "FrontFender")

	var front_spin := _make_wheel(steer, front_r, 0.125, false, mat_tyre, mat_rim, mat_disc, mat_accent, "FrontWheel")
	front_spin.position = Compat.u2g(Vector3(0, -0.66, 0))
	model.front_wheel_spin = front_spin

	# ---------- rear wheel ----------
	var rear_spin := _make_wheel(ch, rear_r, 0.185, true, mat_tyre, mat_rim, mat_disc, mat_accent, "RearWheel")
	rear_spin.position = Compat.u2g(Vector3(0, rear_r, rear_z))
	model.rear_wheel_spin = rear_spin
	# rear hugger
	_box(ch, Vector3(0, rear_r + 0.30, rear_z + 0.05), Vector3(0.20, 0.025, 0.55), Compat.euler_x(-14.0), mat_carbon, "RearHugger")
	# chain run (left)
	_box(ch, Vector3(-0.13, 0.40, rear_z + 0.28), Vector3(0.025, 0.045, 0.55), Compat.euler_x(3.0), mat_black, "Chain")

	# ---------- rider ----------
	var rider := Node3D.new()
	rider.name = "Rider"
	ch.add_child(rider)
	rider.position = Compat.u2g(Vector3(0, 1.0, -0.34))  # hips pivot
	model.rider_pivot = rider
	var rp := rider

	# joint positions relative to hips
	var hips := Vector3.ZERO
	var chest := Vector3(0, 0.24, 0.36)
	var shoulder_l := Vector3(-0.17, 0.22, 0.34)
	var shoulder_r := Vector3(0.17, 0.22, 0.34)
	var elbow_l := Vector3(-0.33, 0.02, 0.52)
	var elbow_r := Vector3(0.33, 0.02, 0.52)
	var hand_l := Vector3(-0.26, 0.06, 0.78)
	var hand_r := Vector3(0.26, 0.06, 0.78)
	var knee_l := Vector3(-0.30, -0.30, 0.34)
	var knee_r := Vector3(0.30, -0.30, 0.34)
	var foot_l := Vector3(-0.19, -0.54, 0.06)
	var foot_r := Vector3(0.19, -0.54, 0.06)

	# torso (hips->chest) + chest plate + aero hump
	_limb(rp, hips, chest, 0.155, mat_suit, "Torso")
	_ball(rp, chest, Vector3(0.42, 0.34, 0.34), mat_suit, "Chest")
	_ball(rp, Vector3(0, 0.34, 0.18), Vector3(0.20, 0.16, 0.42), mat_accent, "AeroHump")
	# pelvis in seat
	_ball(rp, Vector3(0, -0.02, -0.04), Vector3(0.36, 0.26, 0.34), mat_suit, "Pelvis")

	# arms
	_limb(rp, shoulder_l, elbow_l, 0.058, mat_suit, "UpperArmL")
	_limb(rp, elbow_l, hand_l, 0.050, mat_suit, "ForearmL")
	_limb(rp, shoulder_r, elbow_r, 0.058, mat_suit, "UpperArmR")
	_limb(rp, elbow_r, hand_r, 0.050, mat_suit, "ForearmR")
	_ball(rp, hand_l, Vector3(0.11, 0.09, 0.13), mat_glove, "GloveL")
	_ball(rp, hand_r, Vector3(0.11, 0.09, 0.13), mat_glove, "GloveR")
	_ball(rp, elbow_l, Vector3(0.10, 0.08, 0.10), mat_accent, "ElbowSliderL")
	_ball(rp, elbow_r, Vector3(0.10, 0.08, 0.10), mat_accent, "ElbowSliderR")

	# legs
	_limb(rp, Vector3(-0.11, -0.02, 0), knee_l, 0.078, mat_suit, "ThighL")
	_limb(rp, knee_l, foot_l, 0.062, mat_suit, "ShinL")
	_limb(rp, Vector3(0.11, -0.02, 0), knee_r, 0.078, mat_suit, "ThighR")
	_limb(rp, knee_r, foot_r, 0.062, mat_suit, "ShinR")
	_ball(rp, knee_l, Vector3(0.13, 0.11, 0.13), mat_accent, "KneeSliderL")
	_ball(rp, knee_r, Vector3(0.13, 0.11, 0.13), mat_accent, "KneeSliderR")
	_box(rp, foot_l + Vector3(0, -0.02, 0.09), Vector3(0.10, 0.08, 0.30), Basis(), mat_boot, "BootL")
	_box(rp, foot_r + Vector3(0, -0.02, 0.09), Vector3(0.10, 0.08, 0.30), Basis(), mat_boot, "BootR")

	# head / helmet on its own pivot (look into corner)
	var head := Node3D.new()
	head.name = "Head"
	rp.add_child(head)
	head.position = Compat.u2g(Vector3(0, 0.30, 0.44))
	model.head_pivot = head
	var helmet := _ball(head, Vector3(0, 0.09, 0.03), Vector3(0.27, 0.30, 0.32), mat_helmet, "Helmet")
	model.helmet = helmet
	_box(head, Vector3(0, 0.10, 0.175), Vector3(0.21, 0.075, 0.045), Compat.euler_x(12.0), mat_visor, "Visor")
	_box(head, Vector3(0, 0.235, 0.02), Vector3(0.07, 0.03, 0.30), Compat.euler_x(-8.0), mat_accent, "HelmetStripe")
	_box(head, Vector3(0, 0.16, -0.15), Vector3(0.16, 0.10, 0.06), Compat.euler_x(24.0), mat_helmet, "HelmetSpoiler")

	return model
