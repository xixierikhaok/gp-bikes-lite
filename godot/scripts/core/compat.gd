class_name Compat
extends RefCounted
## Unity (left-handed, +Z forward) -> Godot (right-handed, -Z forward)
## conversion helpers.
##
## All simulation math (track samples, bike physics, cameras) is ported 1:1
## from the original C# and stays in the "Unity-style" space
## (x right, y up, z forward). Conversions happen only at the render boundary:
##
##   world position/direction:  v_godot = (v.x, v.y, -v.z)      [u2g]
##   object/camera/light basis: B_g = M * B_u * M  (cols: Mc1, Mc2, -Mc3)
##                              [mirror_basis; Godot views along -Z]
##   +Z-facing text/sprites:    B_g = (M*c1, M*c2, M*c3)
##                              [front_basis; Label3D/Sprite3D face +Z]

static func u2g(v: Vector3) -> Vector3:
	return Vector3(v.x, v.y, -v.z)


static func mirror_basis(b: Basis) -> Basis:
	return Basis(
		Vector3(b.x.x, b.x.y, -b.x.z),
		Vector3(b.y.x, b.y.y, -b.y.z),
		Vector3(-b.z.x, -b.z.y, b.z.z))


static func front_basis(b: Basis) -> Basis:
	var m := mirror_basis(b)
	return Basis(m.x, m.y, -m.z)


## Equivalent of Unity's Matrix4x4.TRS with unit scale.
static func trs(pos_u: Vector3, rot_u: Basis) -> Transform3D:
	return Transform3D(rot_u, pos_u)


## Equivalent of Unity's Quaternion.LookRotation(forward, upward) as a Basis.
static func unity_look(forward_u: Vector3, up_hint_u: Vector3) -> Basis:
	var z := forward_u.normalized()
	var x := up_hint_u.cross(z)
	if x.length_squared() < 1e-8:
		x = Vector3.RIGHT
	else:
		x = x.normalized()
	var y := z.cross(x)
	return Basis(x, y, z)


## Equivalent of Unity's Quaternion.FromToRotation(Vector3.up, dir).
static func basis_from_to(from_dir: Vector3, to_dir: Vector3) -> Basis:
	var a := from_dir.normalized()
	var b := to_dir.normalized()
	var dotv := clampf(a.dot(b), -1.0, 1.0)
	var axis := a.cross(b)
	if axis.length_squared() < 1e-8:
		if dotv > 0.0:
			return Basis()
		axis = a.cross(Vector3.RIGHT)
		if axis.length_squared() < 1e-8:
			axis = a.cross(Vector3.UP)
		return Basis(axis.normalized(), PI)
	return Basis(axis.normalized(), acos(dotv))


## Single-axis Euler helpers (degrees, Unity semantics; identical numeric
## behaviour to Unity's Quaternion.Euler for single-axis rotations).
static func euler_x(deg: float) -> Basis:
	return Basis(Vector3.RIGHT, deg_to_rad(deg))


static func euler_y(deg: float) -> Basis:
	return Basis(Vector3.UP, deg_to_rad(deg))


static func euler_z(deg: float) -> Basis:
	return Basis(Vector3(0, 0, 1), deg_to_rad(deg))
