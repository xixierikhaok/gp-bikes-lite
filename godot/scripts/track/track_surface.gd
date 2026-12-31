class_name TrackSurface
extends RefCounted
## Portimao centreline representation (port of TrackSurface.cs).
## Built from ~49 hand-placed control points (following the real 4.592 km
## Algarve layout: main straight, blind downhill T1, Lagos T3 hairpin,
## T5 hairpin, climb to T10/T11, T13 blind crest, Galp T15) and resampled
## to uniform arc-length spacing. Also answers "where is the bike relative
## to the track" for physics (grip, marbles, off-track), laps and resets.
## All math runs in the original Unity-style space (+Z forward).

const TARGET_LENGTH := 4592.0   # Portimao bike layout (m)
const SAMPLE_COUNT := 1200

var samples: Array[TrackSample] = []
var track_length := 0.0
var start_s := 0.0              # s of the start/finish line

# Real layout points stored explicitly as (x, z, elev) for readability.
const POINTS: Array = [
	[-700, -340, 0], [-350, -350, 2], [0, -350, 4],
	[350, -350, 6], [680, -345, 7], [860, -330, 3],
	[945, -235, -5], [960, -90, -13], [915, 55, -17],      # T1 downhill, T2, T3 entry
	[855, 135, -13], [795, 120, -10], [785, 10, -5],       # T3 Lagos hairpin
	[825, -145, 0], [640, -185, 3],                        # T4
	[300, -190, 5], [-50, -185, 6], [-300, -175, 5],       # middle straight west
	[-385, -150, 4], [-355, -85, 3], [-140, -55, 2],       # T5 hairpin
	[90, -30, -1], [310, -65, 0], [530, -85, 2],           # T6, T7
	[650, -5, 3], [685, 115, 0], [615, 175, -2],           # T8 Samsung
	[410, 135, -3], [150, 85, -2], [-85, 150, -4],         # back west, T9
	[-265, 250, -1], [-325, 335, 5], [-240, 365, 8],       # T10 downhill entry
	[-240, 275, 13], [-255, 165, 17],                      # T11 Portimao climb, T12
	[-345, 85, 21], [-455, 15, 24],                        # climb NW
	[-535, -45, 25], [-565, -105, 23], [-490, -35, 21],    # T13 blind crest hairpin
	[-425, 75, 17], [-475, 175, 13], [-555, 255, 9],       # down to T14
	[-545, 315, 8], [-470, 295, 9], [-475, 205, 12],       # T14 Sagres hairpin
	[-555, 105, 16], [-675, -35, 19], [-750, -195, 14],    # west edge up to T15
	[-705, -305, 6],                                       # T15 Galp, final descent to straight
]


static func _catmull_rom(p0: Vector3, p1: Vector3, p2: Vector3, p3: Vector3, t: float) -> Vector3:
	var t2 := t * t
	var t3 := t2 * t
	return 0.5 * ((2.0 * p1) + (-p0 + p2) * t + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2 + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3)


func build_samples() -> void:
	var n := POINTS.size()
	var ctrl := PackedVector3Array()
	ctrl.resize(n)
	for i in n:
		var p: Array = POINTS[i]
		ctrl[i] = Vector3(p[0], p[2], p[1])  # (x, y=elev, z)

	# Dense sample of the closed spline, measure length, uniform-scale to 4592 m.
	var dense_per_seg := 40
	var dense_count := n * dense_per_seg
	var dense := PackedVector3Array()
	dense.resize(dense_count)
	for i in n:
		var p0 := ctrl[(i - 1 + n) % n]
		var p1 := ctrl[i]
		var p2 := ctrl[(i + 1) % n]
		var p3 := ctrl[(i + 2) % n]
		for j in dense_per_seg:
			dense[i * dense_per_seg + j] = _catmull_rom(p0, p1, p2, p3, float(j) / float(dense_per_seg))
	var len_total := 0.0
	for i in dense_count:
		len_total += dense[i].distance_to(dense[(i + 1) % dense_count])
	var scale_xz := TARGET_LENGTH / len_total
	# Uniform similarity scale (including Y) so corner radii AND gradients
	# stay proportional to the real 4.592 km layout (max ~12% at Portimao).
	for i in dense_count:
		dense[i] = dense[i] * scale_xz

	# Resample uniformly by arc length.
	track_length = TARGET_LENGTH
	samples.clear()
	for i in SAMPLE_COUNT:
		samples.append(TrackSample.new())
	var step := track_length / float(SAMPLE_COUNT)
	var cum := PackedFloat32Array()
	cum.resize(dense_count + 1)
	for i in dense_count:
		cum[i + 1] = cum[i] + dense[i].distance_to(dense[(i + 1) % dense_count])
	var total := cum[dense_count]
	var scale_fix := track_length / total  # ~1, absorbs numeric drift
	var seg := 0
	for i in SAMPLE_COUNT:
		var d := i * step / scale_fix
		while seg < dense_count and cum[seg + 1] < d:
			seg += 1
		var i0 := seg % dense_count
		var i1 := (seg + 1) % dense_count
		var seg_len := maxf(1e-4, cum[seg + 1] - cum[seg])
		var t := clampf((d - cum[seg]) / seg_len, 0.0, 1.0)
		samples[i].position = dense[i0].lerp(dense[i1], t)
		samples[i].distance = i * step

	# Slope limiter: no grade steeper than 14% anywhere (Portimao peaks ~12% downhill).
	# Removes spline overshoot spikes at hairpin tips without flattening the big climbs.
	var max_dy := 0.14 * step
	for _pass_i in 3:
		for i in range(1, SAMPLE_COUNT):
			var prev_y := samples[i - 1].position.y
			samples[i].position.y = clampf(samples[i].position.y, prev_y - max_dy, prev_y + max_dy)
		for i in range(SAMPLE_COUNT - 2, -1, -1):
			var next_y := samples[i + 1].position.y
			samples[i].position.y = clampf(samples[i].position.y, next_y - max_dy, next_y + max_dy)

	# Tangents / laterals
	for i in SAMPLE_COUNT:
		var prev := samples[(i - 1 + SAMPLE_COUNT) % SAMPLE_COUNT].position
		var next := samples[(i + 1) % SAMPLE_COUNT].position
		var tan := (next - prev)
		tan = tan.normalized()
		samples[i].tangent = tan
		var lat := Vector3.UP.cross(tan)
		lat = Vector3.RIGHT if lat.length_squared() < 1e-6 else lat.normalized()
		samples[i].lateral = lat

	# Signed curvature (Unity convention kept: >0 = right hand corner)
	for i in SAMPLE_COUNT:
		var t0 := samples[(i - 3 + SAMPLE_COUNT) % SAMPLE_COUNT].tangent
		var t1 := samples[(i + 3) % SAMPLE_COUNT].tangent
		var signed := t0.cross(t1).y
		var ds := step * 6.0
		samples[i].signed_curvature = clampf(signed / ds * 6.0, -0.05, 0.05)

	# Start line: nearest sample to the middle of the main straight
	var start_pos := Vector3(0.0, 4.0 * scale_xz, -350.0 * scale_xz)
	var best := 0
	var bd := 1.0e20
	for i in SAMPLE_COUNT:
		var d := samples[i].position.distance_squared_to(start_pos)
		if d < bd:
			bd = d
			best = i
	start_s = samples[best].distance

	# Widths + ideal line + banking (smoothed passes)
	var ideal := PackedFloat32Array()
	var bank := PackedFloat32Array()
	ideal.resize(SAMPLE_COUNT)
	bank.resize(SAMPLE_COUNT)
	for i in SAMPLE_COUNT:
		var d_start := circular_distance(samples[i].distance, start_s, track_length)
		var on_main_straight := d_start > -480.0 and d_start < 380.0
		samples[i].width = 18.0 if on_main_straight else 15.0
		var curv := samples[i].signed_curvature
		ideal[i] = clampf(curv * 260.0, -5.5, 5.5)  # apex is inside: right turn -> offset right (+)
		bank[i] = clampf(-curv * 1.6, -0.045, 0.045)  # outside edge higher in a corner
	ideal = _smooth_circular(ideal, 26)
	bank = _smooth_circular(bank, 18)
	for i in SAMPLE_COUNT:
		samples[i].ideal_offset = ideal[i]
		samples[i].banking = bank[i]


## Packed arrays pass by value in GDScript, so return the smoothed array
## and let callers reassign.
func _smooth_circular(a: PackedFloat32Array, passes: int) -> PackedFloat32Array:
	var n := a.size()
	var b := PackedFloat32Array()
	b.resize(n)
	for _p in passes:
		for i in n:
			b[i] = (a[(i - 1 + n) % n] + a[i] * 2.0 + a[(i + 1) % n]) * 0.25
		for i in n:
			a[i] = b[i]
	return a


static func circular_distance(s: float, reference: float, total: float) -> float:
	var d := s - reference
	if d > total * 0.5:
		d -= total
	if d < -total * 0.5:
		d += total
	return d


func count() -> int:
	return samples.size()


func sample_at(s: float) -> TrackSample:
	s = wrapf(s, 0.0, track_length)
	var f := s / track_length * float(samples.size())
	var i := floori(f) % samples.size()
	return samples[i]


func query(world_pos: Vector3, hint_index: int) -> TrackQuery:
	var q := TrackQuery.new()
	var n := samples.size()
	var best := 0
	if hint_index >= 0 and hint_index < n:
		best = hint_index
		var bd := samples[best].position.distance_squared_to(world_pos)
		for k in range(-70, 71):
			var i := (hint_index + k) % n
			if i < 0:
				i += n
			var d := samples[i].position.distance_squared_to(world_pos)
			if d < bd:
				bd = d
				best = i
	else:
		var bd0 := 1.0e20
		for i in range(0, n, 4):
			var d := samples[i].position.distance_squared_to(world_pos)
			if d < bd0:
				bd0 = d
				best = i
		for k in range(-6, 7):
			var i := (best + k) % n
			if i < 0:
				i += n
			var d := samples[i].position.distance_squared_to(world_pos)
			if d < bd0:
				bd0 = d
				best = i

	var smp := samples[best]
	var rel := world_pos - smp.position
	var lat := rel.dot(smp.lateral)
	var along := rel.dot(smp.tangent)
	var step := track_length / float(n)
	var frac := clampf(along / step, -1.0, 1.0)
	var next_i := (best + 1) % n
	var s_frac := smp.distance + frac * step
	# interpolate ideal/banking between samples
	var t := clampf(frac * 0.5 + 0.5, 0.0, 1.0)
	var ideal := lerpf(samples[(best - 1 + n) % n].ideal_offset, samples[next_i].ideal_offset, t)
	var banking := lerpf(samples[(best - 1 + n) % n].banking, smp.banking, t)
	var pos_at_lat := smp.position + smp.lateral * lat
	var pitch := atan2(smp.tangent.y, Vector2(smp.tangent.x, smp.tangent.z).length())

	# vertical curvature from neighbours (crest detection)
	var y_prev := samples[(best - 4 + n) % n].position.y
	var y_next := samples[(best + 4) % n].position.y
	var span := step * 8.0
	var curv_y := (y_prev - 2.0 * smp.position.y + y_next) / (span * span)

	q.nearest_index = best
	q.s = wrapf(s_frac, 0.0, track_length)
	q.lateral = lat
	q.ideal_lateral = ideal
	q.offset_from_ideal = lat - ideal
	q.ground_y = pos_at_lat.y + banking * lat
	q.slope_pitch_rad = pitch
	q.curvature = smp.signed_curvature
	q.half_width = smp.width * 0.5
	q.vertical_curvature = curv_y
	q.banking = banking
	return q


## Returns {pos, tangent, lateral, banking} at arc length s and lateral offset.
func position_at(s: float, lateral_offset: float) -> Dictionary:
	s = wrapf(s, 0.0, track_length)
	var f := s / track_length * float(samples.size())
	var i := floori(f) % samples.size()
	var j := (i + 1) % samples.size()
	var t := f - floorf(f)
	var pos := samples[i].position.lerp(samples[j].position, t)
	var tangent := samples[i].tangent.lerp(samples[j].tangent, t).normalized()
	var lateral_dir := samples[i].lateral.lerp(samples[j].lateral, t).normalized()
	var banking := lerpf(samples[i].banking, samples[j].banking, t)
	pos += lateral_dir * lateral_offset
	pos.y += banking * lateral_offset
	return {"pos": pos, "tangent": tangent, "lateral": lateral_dir, "banking": banking}


func yaw_of(tangent: Vector3) -> float:
	return atan2(tangent.x, tangent.z)  # yaw: forward +Z at 0
