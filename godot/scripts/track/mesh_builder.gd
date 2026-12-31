class_name MeshBuilder
extends RefCounted
## Tiny mesh construction helper used to build the whole circuit scenery
## (merged static geometry = few draw calls, works on mobile) without
## any external models/textures. Port of MeshBuilder.cs.
##
## Geometry is added in the original Unity-style space; build_mesh() converts
## to Godot space (z mirrored) and reverses triangle winding (Unity front
## faces are clockwise, Godot counter-clockwise).

var vertices := PackedVector3Array()
var normals := PackedVector3Array()
var uvs := PackedVector2Array()
var colors := PackedColorArray()
var triangles := PackedInt32Array()

var use_color := true


func _add_two_tris(i0: int) -> void:
	triangles.push_back(i0)
	triangles.push_back(i0 + 1)
	triangles.push_back(i0 + 2)
	triangles.push_back(i0)
	triangles.push_back(i0 + 2)
	triangles.push_back(i0 + 3)


func _add_one_tri(i0: int) -> void:
	triangles.push_back(i0)
	triangles.push_back(i0 + 1)
	triangles.push_back(i0 + 2)


func _add_vert(p: Vector3, n: Vector3, uv: Vector2, c: Color) -> void:
	vertices.append(p)
	normals.append(n)
	uvs.append(uv)
	colors.append(c)


func add_quad(a: Vector3, b: Vector3, c: Vector3, d: Vector3, col: Color) -> void:
	# a-b-c-d ordered around the quad
	var i0 := vertices.size()
	var n := (b - a).cross(d - a)
	n = Vector3.UP if n.length_squared() < 1e-8 else n.normalized()
	_add_vert(a, n, Vector2(0, 0), col)
	_add_vert(b, n, Vector2(1, 0), col)
	_add_vert(c, n, Vector2(1, 1), col)
	_add_vert(d, n, Vector2(0, 1), col)
	_add_two_tris(i0)


func add_quad_uv(a: Vector3, b: Vector3, c: Vector3, d: Vector3, col: Color,
		uv_a: Vector2, uv_b: Vector2, uv_c: Vector2, uv_d: Vector2) -> void:
	var i0 := vertices.size()
	var n := (b - a).cross(d - a)
	n = Vector3.UP if n.length_squared() < 1e-8 else n.normalized()
	_add_vert(a, n, uv_a, col)
	_add_vert(b, n, uv_b, col)
	_add_vert(c, n, uv_c, col)
	_add_vert(d, n, uv_d, col)
	_add_two_tris(i0)


func _add_tri(a: Vector3, b: Vector3, c: Vector3, n: Vector3, col: Color) -> void:
	var i0 := vertices.size()
	_add_vert(a, n, Vector2(0.5, 0.5), col)
	_add_vert(b, n, Vector2(1, 1), col)
	_add_vert(c, n, Vector2(0, 1), col)
	_add_one_tri(i0)


## Axis aligned (in local space) box, transformed by the given transform.
func add_box(m: Transform3D, size: Vector3, col: Color) -> void:
	var h := size * 0.5
	var corners: Array[Vector3] = [
		Vector3(-h.x, -h.y, -h.z), Vector3(h.x, -h.y, -h.z), Vector3(h.x, h.y, -h.z), Vector3(-h.x, h.y, -h.z),
		Vector3(-h.x, -h.y, h.z), Vector3(h.x, -h.y, h.z), Vector3(h.x, h.y, h.z), Vector3(-h.x, h.y, h.z),
	]
	var faces: Array = [
		[0, 1, 2, 3], [5, 4, 7, 6], [4, 0, 3, 7],
		[1, 5, 6, 2], [3, 2, 6, 7], [4, 5, 1, 0],
	]
	for f in faces:
		var a := m * corners[f[0]]
		var b := m * corners[f[1]]
		var c := m * corners[f[2]]
		var d := m * corners[f[3]]
		add_quad(a, b, c, d, col)


## TRS-style helper (position + rotation basis, unit scale).
## (kept for parity; prefer Compat.trs)


func add_box_at(center: Vector3, size: Vector3, rot: Basis, col: Color) -> void:
	add_box(Compat.trs(center, rot), size, col)


## Cylinder along local Y, transformed by the transform. r_top may differ (cones).
func add_cylinder(m: Transform3D, r_bottom: float, r_top: float, height: float, seg: int, col: Color, caps := true) -> void:
	var hh := height * 0.5
	for i in seg:
		var a0 := i * TAU / seg
		var a1 := (i + 1) * TAU / seg
		var b0 := Vector3(cos(a0) * r_bottom, -hh, sin(a0) * r_bottom)
		var b1 := Vector3(cos(a1) * r_bottom, -hh, sin(a1) * r_bottom)
		var t0 := Vector3(cos(a0) * r_top, hh, sin(a0) * r_top)
		var t1 := Vector3(cos(a1) * r_top, hh, sin(a1) * r_top)
		add_quad(m * b0, m * b1, m * t1, m * t0, col)
		if caps:
			var cb := m * Vector3(0, -hh, 0)
			var ct := m * Vector3(0, hh, 0)
			var nb := (m.basis * Vector3.DOWN)
			_add_tri(cb, m * b1, m * b0, nb, col)
			var nt := (m.basis * Vector3.UP)
			_add_tri(ct, m * t0, m * t1, nt, col)


func add_sphere(m: Transform3D, radius: float, seg: int, rings: int, col: Color) -> void:
	for r in rings:
		var p0 := -PI * 0.5 + PI * r / rings
		var p1 := -PI * 0.5 + PI * (r + 1) / rings
		for i in seg:
			var a0 := i * TAU / seg
			var a1 := (i + 1) * TAU / seg
			var v00 := Vector3(cos(p0) * cos(a0), sin(p0), cos(p0) * sin(a0)) * radius
			var v10 := Vector3(cos(p0) * cos(a1), sin(p0), cos(p0) * sin(a1)) * radius
			var v11 := Vector3(cos(p1) * cos(a1), sin(p1), cos(p1) * sin(a1)) * radius
			var v01 := Vector3(cos(p1) * cos(a0), sin(p1), cos(p1) * sin(a0)) * radius
			add_quad(m * v00, m * v10, m * v11, m * v01, col)


## Converts everything to Godot space and returns the ArrayMesh.
func build_mesh(mesh_name: String) -> ArrayMesh:
	var count := vertices.size()
	var vs := PackedVector3Array()
	var ns := PackedVector3Array()
	vs.resize(count)
	ns.resize(count)
	for i in count:
		vs[i] = Compat.u2g(vertices[i])
		ns[i] = Compat.u2g(normals[i])
	var tris := PackedInt32Array()
	tris.resize(triangles.size())
	var ti := 0
	while ti < triangles.size():
		# reverse winding: Unity clockwise-front -> Godot counter-clockwise-front
		tris[ti] = triangles[ti]
		tris[ti + 1] = triangles[ti + 2]
		tris[ti + 2] = triangles[ti + 1]
		ti += 3

	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = vs
	arrays[Mesh.ARRAY_NORMAL] = ns
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	if use_color:
		arrays[Mesh.ARRAY_COLOR] = colors
	arrays[Mesh.ARRAY_INDEX] = tris

	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return mesh
