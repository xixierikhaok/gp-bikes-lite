class_name PortimaoTrackBuilder
extends Node3D
## Builds the full Portimao environment at runtime from TrackSurface samples:
## asphalt ribbon (18m main straight / 15m elsewhere), run-off, red-white kerbs
## on corners, gravel traps, start line + grid, rolling Algarve terrain that is
## cut/flattened near the track, pit building, grandstand, start gantry,
## floodlights, tyre stacks, advertising boards, trees and sky/lights.
## No external assets - everything is generated geometry.
## Port of PortimaoTrackBuilder.cs.

var track: TrackSurface

var sun_light: DirectionalLight3D
var sun_base_dir_u := Vector3.ZERO  # Unity-space sun direction


func build(track_surface: TrackSurface) -> void:
	track = track_surface
	_build_ribbons()
	_build_start_line()
	_build_terrain()
	_build_scenery()
	_build_sky_and_lights()


# ---------- helpers ----------

func _add_mesh(mb: MeshBuilder, mesh_name: String, mat: Material) -> void:
	var mi := MeshInstance3D.new()
	mi.name = mesh_name
	mi.mesh = mb.build_mesh(mesh_name)
	mi.set_surface_override_material(0, mat)
	add_child(mi)


## Unity-style primitive placement: position/rotation in Unity space.
func _place_mesh(mesh: Mesh, mat: Material, pos_u: Vector3, rot_u: Basis,
		scale_u := Vector3.ONE, node_name := "") -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	if node_name != "":
		mi.name = node_name
	mi.mesh = mesh
	mi.set_surface_override_material(0, mat)
	mi.position = Compat.u2g(pos_u)
	mi.basis = Compat.mirror_basis(rot_u) * Basis.from_scale(scale_u)
	add_child(mi)
	return mi


func _box_mesh() -> BoxMesh:
	var m := BoxMesh.new()
	m.size = Vector3.ONE
	return m


func _sphere_mesh() -> SphereMesh:
	var m := SphereMesh.new()
	m.radius = 0.5
	m.height = 1.0
	return m


func _cyl_mesh(cone := false) -> CylinderMesh:
	var m := CylinderMesh.new()
	m.height = 2.0
	m.bottom_radius = 0.5
	m.top_radius = 0.0 if cone else 0.5
	return m


func _plane_mesh() -> PlaneMesh:
	var m := PlaneMesh.new()
	m.size = Vector2(10, 10)
	return m


## World-space text label (Unity TextMesh -> Godot Label3D).
func _text_label(text: String, pos_u: Vector3, rot_u: Basis, size: float,
		color: Color) -> Label3D:
	var l := Label3D.new()
	l.name = "Label_" + text.substr(0, 12)
	l.text = text
	l.font_size = 96
	l.pixel_size = size / 96.0
	l.modulate = color
	l.outline_size = 0
	l.position = Compat.u2g(pos_u)
	l.basis = Compat.front_basis(rot_u)
	add_child(l)
	return l


# ---------- ribbons ----------

func _ribbon(mesh_name: String, half_width_extra: float, y_off: float,
		width_scale: float, mat: Material, use_distance_uv := false,
		gravel_boost := 0.0) -> void:
	var mb := MeshBuilder.new()
	var n := track.samples.size()
	var step := 2  # every ~7.6 m
	for idx in range(0, n, step):
		var i0 := idx
		var i1 := (idx + step) % n
		var a := track.samples[i0]
		var b := track.samples[i1]
		var w_a := a.width * 0.5 * width_scale + half_width_extra
		var w_b := b.width * 0.5 * width_scale + half_width_extra
		if gravel_boost > 0.0:
			w_a += clampf(absf(a.signed_curvature) * 900.0, 0.0, gravel_boost)
			w_b += clampf(absf(b.signed_curvature) * 900.0, 0.0, gravel_boost)
		var a_l := a.position - a.lateral * w_a
		a_l.y += a.banking * (-w_a) + y_off
		var a_r := a.position + a.lateral * w_a
		a_r.y += a.banking * w_a + y_off
		var b_l := b.position - b.lateral * w_b
		b_l.y += b.banking * (-w_b) + y_off
		var b_r := b.position + b.lateral * w_b
		b_r.y += b.banking * w_b + y_off

		if use_distance_uv:
			mb.add_quad_uv(a_l, a_r, b_r, b_l, Color.WHITE,
				Vector2(0, a.distance / 8.0), Vector2(1, a.distance / 8.0),
				Vector2(1, b.distance / 8.0), Vector2(0, b.distance / 8.0))
		else:
			mb.add_quad(a_l, a_r, b_r, b_l, Color.WHITE)
	_add_mesh(mb, mesh_name, mat)


func _kerb_ribbon(mesh_name: String, side_sign: float, mat: Material) -> void:
	var mb := MeshBuilder.new()
	var n := track.samples.size()
	var step := 2
	var red := Color(0.85, 0.08, 0.08, 1.0)
	var white := Color(0.95, 0.95, 0.93, 1.0)
	for idx in range(0, n, step):
		var i1 := (idx + step) % n
		var a := track.samples[idx]
		var b := track.samples[i1]
		var curv_amt := absf(a.signed_curvature) + absf(b.signed_curvature)
		if curv_amt < 0.004:
			continue  # kerbs mainly in corners
		var w_a := a.width * 0.5
		var w_b := b.width * 0.5
		var kw := 1.1
		var a0 := a.position + a.lateral * (side_sign * w_a)
		a0.y += a.banking * (side_sign * w_a) + 0.03
		var a1 := a.position + a.lateral * (side_sign * (w_a + kw))
		a1.y += a.banking * (side_sign * (w_a + kw)) + 0.035
		var b0 := b.position + b.lateral * (side_sign * w_b)
		b0.y += b.banking * (side_sign * w_b) + 0.03
		var b1 := b.position + b.lateral * (side_sign * (w_b + kw))
		b1.y += b.banking * (side_sign * (w_b + kw)) + 0.035
		var is_red := (idx / step) % 2 == 0
		var c := red if is_red else white
		if side_sign > 0:
			mb.add_quad(a0, a1, b1, b0, c)
		else:
			mb.add_quad(a1, a0, b0, b1, c)
	_add_mesh(mb, mesh_name, mat)


func _build_ribbons() -> void:
	# run-off (light concrete/tan) underneath, wider
	var runoff_mat := TextureFactory.std_mat(Color(0.62, 0.60, 0.55), 0.95, 0.0,
		TextureFactory.noise_texture(128, Color(0.62, 0.60, 0.55),
			[Color(0.55, 0.53, 0.48), Color(0.70, 0.68, 0.62)], 900, 5))
	_ribbon("Runoff", 7.0, -0.06, 1.0, runoff_mat)

	# gravel traps: outside of heavy corners
	var gravel_mat := TextureFactory.std_mat(Color(0.72, 0.63, 0.45), 1.0, 0.0,
		TextureFactory.noise_texture(128, Color(0.72, 0.63, 0.45),
			[Color(0.60, 0.51, 0.36), Color(0.82, 0.73, 0.54)], 1600, 9))
	_build_gravel_traps(gravel_mat)

	# asphalt
	var asphalt_mat := TextureFactory.std_mat(Color.WHITE, 0.92, 0.0, TextureFactory.asphalt_texture())
	_ribbon("Asphalt", 0.0, 0.02, 1.0, asphalt_mat, true)

	var kerb_mat := TextureFactory.std_mat(Color.WHITE, 0.7, 0.0, null, true)
	_kerb_ribbon("KerbLeft", -1.0, kerb_mat)
	_kerb_ribbon("KerbRight", 1.0, kerb_mat)


func _build_gravel_traps(gravel_mat: Material) -> void:
	# Where |curvature| is high, lay a tan strip just outside the edge on the
	# outside of the corner.
	var mb := MeshBuilder.new()
	var n := track.samples.size()
	for idx in range(0, n, 2):
		var i1 := (idx + 2) % n
		var a := track.samples[idx]
		var b := track.samples[i1]
		var curv := a.signed_curvature
		if absf(curv) < 0.012:
			continue
		var outside_sign := -1.0 if curv > 0 else 1.0  # right turn -> gravel on left/outside
		var w_a := a.width * 0.5 + 1.2
		var w_b := b.width * 0.5 + 1.2
		var gw_a := w_a + 5.0
		var gw_b := w_b + 5.0
		var a0 := a.position + a.lateral * (outside_sign * w_a)
		a0.y += a.banking * (outside_sign * w_a) + 0.015
		var a1 := a.position + a.lateral * (outside_sign * gw_a)
		a1.y += a.banking * (outside_sign * gw_a) + 0.01
		var b0 := b.position + b.lateral * (outside_sign * w_b)
		b0.y += b.banking * (outside_sign * w_b) + 0.015
		var b1 := b.position + b.lateral * (outside_sign * gw_b)
		b1.y += b.banking * (outside_sign * gw_b) + 0.01
		if outside_sign > 0:
			mb.add_quad(a0, a1, b1, b0, Color.WHITE)
		else:
			mb.add_quad(a1, a0, b0, b1, Color.WHITE)
	_add_mesh(mb, "GravelTraps", gravel_mat)


func _build_start_line() -> void:
	var s := track.start_s
	var f0: Dictionary = track.position_at(s, 0.0)
	var pos: Vector3 = f0.pos
	var tangent: Vector3 = f0.tangent
	var rot := Compat.unity_look(tangent, Vector3.UP)

	var line_mat := TextureFactory.std_mat(Color.WHITE, 0.8, 0.0, TextureFactory.checker_texture(10))
	_place_mesh(_plane_mesh(), line_mat, pos + Vector3(0, 0.05, 0), rot,
		Vector3(1.8, 1.0, 0.22), "StartLine")

	# grid slots behind the line
	var white_mat := TextureFactory.std_mat(Color.WHITE, 0.85)
	for i in 10:
		var f: Dictionary = track.position_at(s - 8.0 - i * 7.0, -3.2 if i % 2 == 0 else 3.2)
		var gp: Vector3 = f.pos
		var slot := _place_mesh(_plane_mesh(), white_mat, gp + Vector3(0, 0.045, 0),
			Compat.unity_look(f.tangent, Vector3.UP), Vector3(0.13, 1.0, 0.24), "GridSlot")
		slot.name = "GridSlot" + str(i)


# ---------- terrain ----------

func _terrain_height(xz: Vector3) -> float:
	var x := xz.x
	var z := xz.z
	var h := 0.0
	h += sin(x * 0.004 + z * 0.0021) * 14.0
	h += sin(z * 0.0061 - x * 0.0017) * 9.0
	h += sin((x + z) * 0.011) * 3.2
	h += sin(x * 0.021) * cos(z * 0.017) * 1.6
	var dist_centre := sqrt(x * x + z * z)
	# rise towards distant ring + dip south to sea
	h += clampf((dist_centre - 1500.0) * 0.02, 0.0, 55.0)
	if z > 900.0:
		h -= (z - 900.0) * 0.03  # towards ocean (south)
	return h


## Coarse search every 8th sample then refine. Returns [dist, track_y].
func _nearest_track_dist_and_y(p: Vector3) -> Array:
	var n := track.samples.size()
	var best := 1.0e20
	var best_i := 0
	for i in range(0, n, 8):
		var d := track.samples[i].position.distance_squared_to(p)
		if d < best:
			best = d
			best_i = i
	for k in range(-8, 9):
		var i := (best_i + k) % n
		if i < 0:
			i += n
		var d := track.samples[i].position.distance_squared_to(p)
		if d < best:
			best = d
			best_i = i
	return [sqrt(best), track.samples[best_i].position.y]


func _build_terrain() -> void:
	# bounds from samples
	var min_x := 1.0e20
	var max_x := -1.0e20
	var min_z := 1.0e20
	var max_z := -1.0e20
	for smp in track.samples:
		min_x = minf(min_x, smp.position.x)
		max_x = maxf(max_x, smp.position.x)
		min_z = minf(min_z, smp.position.z)
		max_z = maxf(max_z, smp.position.z)
	var pad := 750.0
	min_x -= pad
	max_x += pad
	min_z -= pad
	max_z += pad

	var res := 90
	var mb := MeshBuilder.new()
	var grid := PackedVector3Array()
	grid.resize((res + 1) * (res + 1))
	var dry_grass := Color(0.55, 0.52, 0.26)
	var green := Color(0.32, 0.48, 0.22)
	var dirt := Color(0.62, 0.52, 0.34)
	var rng := RandomNumberGenerator.new()
	rng.seed = 11
	for iz in res + 1:
		for ix in res + 1:
			var fx := lerpf(min_x, max_x, ix / float(res))
			var fz := lerpf(min_z, max_z, iz / float(res))
			var near := _nearest_track_dist_and_y(Vector3(fx, 0, fz))
			var d_track: float = near[0]
			var ty: float = near[1]
			var h := _terrain_height(Vector3(fx, 0, fz)) + 6.0
			var blend := clampf((d_track - 16.0) / 55.0, 0.0, 1.0)
			var smooth_blend := blend * blend * (3.0 - 2.0 * blend)
			var final_y := lerpf(ty - 0.45, h, smooth_blend)
			grid[ix + iz * (res + 1)] = Vector3(fx, final_y, fz)
	for iz in res:
		for ix in res:
			var a := grid[ix + iz * (res + 1)]
			var b := grid[(ix + 1) + iz * (res + 1)]
			var c := grid[(ix + 1) + (iz + 1) * (res + 1)]
			var d := grid[ix + (iz + 1) * (res + 1)]
			var nse := (sin(a.x * 0.05) + cos(a.z * 0.043)) * 0.5 + 0.5
			var col := dry_grass.lerp(green, nse)
			if rng.randf() < 0.12:
				col = col.lerp(dirt, 0.6)
			mb.add_quad(a, b, c, d, col)
	var mat := TextureFactory.std_mat(Color.WHITE, 1.0, 0.0, null, true)
	_add_mesh(mb, "Terrain", mat)

	# ocean glint plane to the south
	var sea_mat := TextureFactory.std_mat(Color(0.10, 0.32, 0.55), 0.25, 0.0)
	_place_mesh(_plane_mesh(), sea_mat, Vector3(0.0, -6.0, max_z + 900.0),
		Basis(), Vector3(600.0, 1.0, 220.0), "Sea")


# ---------- scenery ----------

func _build_scenery() -> void:
	var scenery := MeshBuilder.new()

	# --- tyre stacks at heavy corners (outside) ---
	var tyre_black := Color(0.08, 0.08, 0.09)
	var tyre_red := Color(0.75, 0.12, 0.12)
	var tyre_white := Color(0.88, 0.88, 0.86)
	var n := track.samples.size()
	var tray_index := 0
	for i in range(0, n, 14):
		var smp := track.samples[i]
		if absf(smp.signed_curvature) < 0.010:
			continue
		var outside := -1.0 if smp.signed_curvature > 0 else 1.0
		var base_pos := smp.position + smp.lateral * (outside * (smp.width * 0.5 + 8.5))
		base_pos.y += smp.banking * (outside * (smp.width * 0.5 + 8.5))
		# stack of 3 tyres
		for t in 3:
			var m := Compat.trs(base_pos + Vector3(0, 0.28 + t * 0.42, 0), Basis())
			var cc := (tyre_red if t == 1 else tyre_black) if tray_index % 3 == 0 \
					else (tyre_white if t == 1 else tyre_black)
			scenery.add_cylinder(m, 0.36, 0.36, 0.34, 10, cc)
		tray_index += 1

	# --- advertising boards along main straight + corners ---
	var board_cols: Array[Color] = [
		Color(0.85, 0.10, 0.12), Color(0.08, 0.25, 0.75), Color(0.05, 0.05, 0.06),
		Color(0.95, 0.75, 0.10), Color(0.10, 0.55, 0.25), Color(0.92, 0.92, 0.92),
	]
	var board_texts := ["PORTIMAO", "ALGARVE", "GP BIKES LITE", "VALENCIA TEST", "PORTUGAL", "MOTOGP"]
	for i in range(0, n, 36):
		var smp := track.samples[i]
		var on_straight := absf(smp.signed_curvature) < 0.004
		var side := -1.0 if (i / 36) % 2 == 0 else 1.0
		var dist := smp.width * 0.5 + 10.0
		var pos := smp.position + smp.lateral * (side * dist)
		pos.y += smp.banking * (side * dist) + 0.4
		var rot := Compat.unity_look(-smp.lateral * side, Vector3.UP)
		scenery.add_box_at(pos + Vector3(0, 0.55, 0), Vector3(9.0, 1.1, 0.18), rot,
			board_cols[(i / 36) % board_cols.size()])
		# posts
		scenery.add_box_at(pos + Vector3(0, 0.2, 0), Vector3(0.18, 1.2, 0.18), rot,
			Color(0.3, 0.3, 0.3))
		if on_straight:
			var label_pos := pos - smp.lateral * side * 0.16 + Vector3(0, 1.0, 0)
			_text_label(board_texts[(i / 36) % board_texts.size()], label_pos, rot,
				0.55, Color.WHITE)

	# --- floodlight poles ---
	var pole_col := Color(0.55, 0.57, 0.60)
	for i in range(12, n, 110):
		var smp := track.samples[i]
		var side := -1.0 if i % 220 == 12 else 1.0
		var pos := smp.position + smp.lateral * (side * (smp.width * 0.5 + 16.0))
		pos.y += smp.banking * (side * (smp.width * 0.5 + 16.0))
		var m := Compat.trs(pos + Vector3(0, 7.0, 0), Basis())
		scenery.add_cylinder(m, 0.22, 0.16, 14.0, 8, pole_col)
		# head bar
		var rot := Compat.unity_look(-smp.lateral * side, Vector3.UP)
		scenery.add_box_at(pos + Vector3(0, 14.2, 0), Vector3(2.6, 0.7, 0.25), rot,
			Color(0.18, 0.18, 0.2))

	# --- trees (merged: trunk + 2 spheres of dry Algarve green) ---
	var rng := RandomNumberGenerator.new()
	rng.seed = 23
	var trees := 0
	var attempt := 0
	while attempt < 900 and trees < 170:
		attempt += 1
		var ang := rng.randf() * PI * 2.0
		var rad := 350.0 + rng.randf() * 900.0
		var p := Vector3(cos(ang) * rad * 1.25, 0, sin(ang) * rad * 0.8)
		var near := _nearest_track_dist_and_y(p)
		var d_track: float = near[0]
		var ty: float = near[1]
		if d_track < 28.0:
			continue
		var h := _terrain_height(p) + 6.0
		var final_y := lerpf(ty - 0.45, h, clampf((d_track - 16.0) / 55.0, 0.0, 1.0))
		p.y = final_y
		var trunk_h := 2.2 + rng.randf() * 1.6
		scenery.add_cylinder(Compat.trs(p + Vector3(0, trunk_h * 0.5, 0), Basis()),
			0.16, 0.11, trunk_h, 6, Color(0.38, 0.28, 0.18))
		var leaf := Color(0.28, 0.42, 0.18).lerp(Color(0.45, 0.50, 0.22), rng.randf())
		var cr := 1.8 + rng.randf() * 1.7
		scenery.add_sphere(Compat.trs(p + Vector3(0, trunk_h + cr * 0.75, 0), Basis()),
			cr, 7, 5, leaf)
		scenery.add_sphere(Compat.trs(p + Vector3(cr * 0.7, trunk_h + cr * 0.45, cr * 0.3), Basis()),
			cr * 0.62, 6, 4, leaf)
		trees += 1

	_add_mesh(scenery, "SceneryMerged", TextureFactory.std_mat(Color.WHITE, 0.9, 0.0, null, true))
	_build_buildings()


func _build_buildings() -> void:
	var s := track.start_s

	# PIT BUILDING (north side, lateral -34)
	var fp: Dictionary = track.position_at(s + 30.0, 0.0)
	var pit_pos: Vector3 = track.position_at(s + 30.0, -34.0).pos
	pit_pos.y = fp.pos.y
	var rot := Compat.unity_look(fp.tangent, Vector3.UP)
	var pit_mat := TextureFactory.std_mat(Color(0.92, 0.92, 0.94), 0.5)
	_place_mesh(_box_mesh(), pit_mat, pit_pos + Vector3(0, 7.0, 0), rot,
		Vector3(10.0, 14.0, 150.0), "PitBuilding")

	var glass_mat := TextureFactory.std_mat(Color(0.12, 0.28, 0.42), 0.15, 0.6)
	var glass_pos: Vector3 = track.position_at(s + 30.0, -26.8).pos
	_place_mesh(_box_mesh(), glass_mat, glass_pos + Vector3(0, 8.5, 0), rot,
		Vector3(0.6, 3.2, 130.0), "PitGlass")

	var label_rot := Compat.unity_look(fp.lateral, Vector3.UP)
	_text_label("AUTODROMO INTERNACIONAL DO ALGARVE",
		pit_pos + Vector3(0, 12.6, 0) + fp.lateral * 5.3, label_rot, 1.1, Color(0.1, 0.1, 0.12))

	# GRANDSTAND opposite (south side) stepped with crowd texture
	for step_i in 6:
		var g: Dictionary = track.position_at(s - 60.0, 30.0 + step_i * 2.2)
		var gb: Dictionary = track.position_at(s - 60.0, 0.0)
		var base_y: float = gb.pos.y
		var gp: Vector3 = g.pos
		var crowd := TextureFactory.std_mat(Color.WHITE, 0.9, 0.0, TextureFactory.crowd_texture(step_i + 1))
		var block := _place_mesh(_box_mesh(), crowd,
			Vector3(gp.x, base_y + 1.2 + step_i * 1.05, gp.z), rot,
			Vector3(9.0, 2.4, 150.0), "Grandstand")
		block.name = "GrandstandStep" + str(step_i)

	# grandstand roof
	var fr: Dictionary = track.position_at(s - 60.0, 36.0)
	var roof_base_y: float = track.position_at(s - 60.0, 0.0).pos.y
	var roof_pos: Vector3 = fr.pos
	var roof_mat := TextureFactory.std_mat(Color(0.85, 0.86, 0.88), 0.4, 0.3)
	_place_mesh(_box_mesh(), roof_mat,
		Vector3(roof_pos.x, roof_base_y + 11.0, roof_pos.z), rot,
		Vector3(12.0, 0.4, 155.0), "GrandstandRoof")

	# START GANTRY over start line
	var gantry_mat := TextureFactory.std_mat(Color(0.16, 0.16, 0.18), 0.4, 0.6)
	var fc: Dictionary = track.position_at(s, 0.0)
	var centre: Vector3 = fc.pos
	for side in [-1.0, 1.0]:
		var pp: Dictionary = track.position_at(s, side * 11.5)
		var pillar := _place_mesh(_cyl_mesh(), gantry_mat,
			pp.pos + Vector3(0, 3.4, 0), Compat.unity_look(fp.tangent, Vector3.UP),
			Vector3(0.8, 7.0, 0.8), "GantryPillar")
		pillar.name = "GantryPillar" + str(side)

	var beam_mat := TextureFactory.std_mat(Color(0.82, 0.08, 0.10), 0.45)
	_place_mesh(_box_mesh(), beam_mat, centre + Vector3(0, 7.0, 0),
		Compat.unity_look(fp.tangent, Vector3.UP), Vector3(23.0, 1.5, 0.7), "GantryBeam")
	_text_label("PORTIMAO", centre + Vector3(0, 7.0, 0) - fp.tangent * 0.45,
		Compat.unity_look(-fp.tangent, Vector3.UP), 0.85, Color.WHITE)

	# Corner number boards at heavy corners
	var mb := MeshBuilder.new()
	var n := track.samples.size()
	var corner_no := 0
	var in_corner := false
	for i in range(0, n, 2):
		var smp := track.samples[i]
		var heavy := absf(smp.signed_curvature) > 0.016
		if heavy and not in_corner:
			in_corner = true
			corner_no += 1
			var outside := -1.0 if smp.signed_curvature > 0 else 1.0
			var pos := smp.position + smp.lateral * (outside * (smp.width * 0.5 + 4.0))
			pos.y += 1.0
			var r2 := Compat.unity_look(-smp.lateral * outside, Vector3.UP)
			mb.add_box_at(pos, Vector3(1.6, 2.0, 0.15), r2,
				Color(0.9, 0.75, 0.1) if corner_no % 2 == 0 else Color(0.15, 0.15, 0.16))
			_text_label("T" + str(corner_no),
				pos + Vector3(0, 0.2, 0) - smp.lateral * outside * 0.12, r2, 0.65, Color.WHITE)
		elif not heavy:
			in_corner = false
	_add_mesh(mb, "CornerBoards", TextureFactory.std_mat(Color.WHITE, 0.8, 0.0, null, true))


func _build_sky_and_lights() -> void:
	# sky + environment (Unity gradient dome + fog -> Godot procedural sky)
	var env := Environment.new()
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color(0.22, 0.45, 0.78)
	sky_mat.sky_horizon_color = Color(0.98, 0.87, 0.70)
	sky_mat.ground_bottom_color = Color(0.35, 0.30, 0.24)
	sky_mat.ground_horizon_color = Color(0.98, 0.87, 0.70)
	var sky := Sky.new()
	sky.sky_material = sky_mat
	env.background_mode = Environment.BG_SKY
	env.sky = sky
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.55, 0.58, 0.62)
	env.ambient_light_energy = 1.0
	env.fog_enabled = true
	env.fog_light_color = Color(0.88, 0.84, 0.76)
	env.fog_density = 0.0003
	env.fog_sky_affect = 0.0
	var we := WorldEnvironment.new()
	we.name = "WorldEnv"
	we.environment = env
	add_child(we)

	# sun (late afternoon Algarve): Unity Euler(38, -125, 0)
	var sun_rot_u := Compat.euler_y(-125.0) * Compat.euler_x(38.0)
	sun_base_dir_u = sun_rot_u * Vector3(0, 0, 1)
	sun_light = DirectionalLight3D.new()
	sun_light.name = "Sun"
	sun_light.light_color = Color(1.0, 0.92, 0.80)
	sun_light.light_energy = 1.25
	sun_light.shadow_enabled = true
	sun_light.directional_shadow_max_distance = 300.0
	sun_light.basis = Compat.mirror_basis(sun_rot_u)
	add_child(sun_light)

	# fill ambient (Unity hemisphere-ish directional)
	var amb := DirectionalLight3D.new()
	amb.name = "Ambient"
	amb.light_color = Color(0.65, 0.75, 0.95)
	amb.light_energy = 0.28
	amb.shadow_enabled = false
	amb.basis = Compat.mirror_basis(Compat.euler_y(30.0) * Compat.euler_x(80.0))
	add_child(amb)
