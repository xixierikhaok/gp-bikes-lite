class_name HUDView
extends Control
## In-race HUD: lap panel, minimap, dash, rpm lights, lean bar, bars and
## centre messages - port of HUDView.cs. Unity UI coordinates (1920x1080,
## centre-based, +y up) are converted to Godot (y down) by the helpers.

var _lap_text: Label
var _sector_text: Label
var _best_text: Label
var _last_text: Label
var _speed_text: Label
var _gear_text: Label
var _lean_text: Label
var _temp_text: Label
var _surf_text: Label
var _center_text: Label
var _sub_text: Label
var _info_text: Label
var _rpm_lights: Array[ColorRect] = []
var _lean_marker: ColorRect
var _thr_fill: ColorRect
var _brk_fill: ColorRect
var _minimap: TextureRect
var _map_img: Image
var _map_tex: ImageTexture
var _map_base := PackedColorArray()
var _min_x := 0.0
var _max_x := 0.0
var _min_z := 0.0
var _max_z := 0.0
var _map_timer := 0.0
var _last_dot := Vector2(-1, -1)


func _init() -> void:
	name = "HUD"
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func build() -> void:
	# top-centre lap panel
	_panel(self, Vector2(0, 488), Vector2(560, 86), Color(0.04, 0.05, 0.07, 0.78))
	_lap_text = _label(self, "LAP 1   0:00.000", 34, Color.WHITE, Vector2(-120, 508), Vector2(340, 42))
	_sector_text = _label(self, "S1", 30, Color(1.0, 0.75, 0.2), Vector2(180, 508), Vector2(220, 42))
	_best_text = _label(self, "BEST —", 24, Color(0.55, 0.95, 0.55), Vector2(-120, 470), Vector2(340, 34))
	_last_text = _label(self, "LAST —", 24, Color(0.8, 0.85, 0.95), Vector2(180, 470), Vector2(220, 34))

	# top-left info
	_info_text = _label(self, "", 24, Color.WHITE, Vector2(-760, 500), Vector2(380, 70), HORIZONTAL_ALIGNMENT_LEFT, VERTICAL_ALIGNMENT_TOP)

	# minimap top-right
	_panel(self, Vector2(800, 410), Vector2(230, 230), Color(0.04, 0.05, 0.07, 0.72))
	_minimap = TextureRect.new()
	_minimap.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_minimap.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	_place(_minimap, Vector2(800, 410), Vector2(210, 210))
	add_child(_minimap)

	# dash bottom-right
	_panel(self, Vector2(690, -400), Vector2(520, 240), Color(0.03, 0.04, 0.06, 0.82))
	_speed_text = _label(self, "0", 96, Color.WHITE, Vector2(600, -378), Vector2(200, 110))
	_label(self, "km/h", 26, Color(0.7, 0.75, 0.85), Vector2(600, -442), Vector2(200, 34))
	_gear_text = _label(self, "N", 84, Color(1.0, 0.72, 0.15), Vector2(770, -378), Vector2(110, 110))

	for i in 14:
		var light := _panel(self, Vector2(500 + i * 34, -318), Vector2(26, 26), Color(0.15, 0.15, 0.16))
		_rpm_lights.append(light)

	_lean_text = _label(self, "LEAN 0°", 28, Color.WHITE, Vector2(620, -478), Vector2(240, 38))
	# lean bar
	_panel(self, Vector2(620, -512), Vector2(300, 16), Color(0.15, 0.16, 0.19, 0.95))
	_lean_marker = _panel(self, Vector2(620, -512), Vector2(10, 30), Color(0.3, 0.85, 1.0, 1.0))

	# throttle / brake mini bars
	_thr_fill = _vertical_bar(Vector2(512, -430), Color(0.2, 0.8, 0.25), "THR")
	_brk_fill = _vertical_bar(Vector2(548, -430), Color(0.9, 0.15, 0.12), "BRK")
	_temp_text = _label(self, "F --°C  R --°C", 25, Color.WHITE, Vector2(820, -478), Vector2(240, 36))
	_surf_text = _label(self, "Asphalt", 25, Color(0.65, 0.9, 0.75), Vector2(820, -512), Vector2(240, 36))

	# centre messages
	_center_text = _label(self, "", 110, Color.WHITE, Vector2(0, 150), Vector2(1400, 160))
	_sub_text = _label(self, "", 40, Color(1.0, 0.8, 0.4), Vector2(0, 40), Vector2(1400, 70))


# ---------- UI helpers (Unity centre-based layout, y flipped) ----------

func _place(c: Control, pos_u: Vector2, size_u: Vector2) -> void:
	c.anchor_left = 0.5
	c.anchor_right = 0.5
	c.anchor_top = 0.5
	c.anchor_bottom = 0.5
	c.offset_left = pos_u.x - size_u.x * 0.5
	c.offset_right = pos_u.x + size_u.x * 0.5
	c.offset_top = -pos_u.y - size_u.y * 0.5
	c.offset_bottom = -pos_u.y + size_u.y * 0.5


func _panel(parent: Control, pos_u: Vector2, size_u: Vector2, col: Color) -> ColorRect:
	var cr := ColorRect.new()
	cr.color = col
	cr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(cr)
	_place(cr, pos_u, size_u)
	return cr


func _label(parent: Control, text: String, font_size: int, col: Color,
		pos_u: Vector2, size_u: Vector2,
		halign := HORIZONTAL_ALIGNMENT_CENTER, valign := VERTICAL_ALIGNMENT_CENTER) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_size_override("font_size", font_size)
	l.add_theme_color_override("font_color", col)
	l.horizontal_alignment = halign
	l.vertical_alignment = valign
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	_place(l, pos_u, size_u)
	return l


func _vertical_bar(pos_u: Vector2, col: Color, bar_label: String) -> ColorRect:
	_panel(self, pos_u, Vector2(26, 110), Color(0.13, 0.14, 0.17, 0.95))
	_label(self, bar_label, 20, Color.WHITE, pos_u + Vector2(0, -72), Vector2(60, 28))
	var fill := ColorRect.new()
	fill.color = col
	fill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	fill.anchor_left = 0.5
	fill.anchor_right = 0.5
	fill.anchor_top = 0.5
	fill.anchor_bottom = 0.5
	fill.offset_left = pos_u.x - 11
	fill.offset_right = pos_u.x + 11
	fill.offset_top = -pos_u.y + 55  # bottom-anchored, empty until updated per frame
	fill.offset_bottom = -pos_u.y + 55
	add_child(fill)
	return fill


# ---------- minimap ----------

func init_minimap(track: TrackSurface) -> void:
	_min_x = 1.0e20
	_max_x = -1.0e20
	_min_z = 1.0e20
	_max_z = -1.0e20
	for s in track.samples:
		_min_x = minf(_min_x, s.position.x)
		_max_x = maxf(_max_x, s.position.x)
		_min_z = minf(_min_z, s.position.z)
		_max_z = maxf(_max_z, s.position.z)
	_map_img = Image.create_empty(256, 256, false, Image.FORMAT_RGBA8)
	_map_base.resize(256 * 256)
	_map_base.fill(Color(0, 0, 0, 0))
	for i in track.samples.size():
		var s := track.samples[i]
		var pt := _world_to_map(s.position)
		var c := Color(1.0, 0.25, 0.2) if absf(s.distance - track.start_s) < 8.0 \
				else Color(0.92, 0.92, 0.94, 0.95)
		_stamp(pt, 2, c)
	for y in 256:
		for x in 256:
			_map_img.set_pixel(x, y, _map_base[y * 256 + x])
	_map_tex = ImageTexture.create_from_image(_map_img)
	if _minimap != null:
		_minimap.texture = _map_tex


func _world_to_map(w: Vector3) -> Vector2:
	var u := inverse_lerp(_min_x, _max_x, w.x)
	var v := inverse_lerp(_min_z, _max_z, w.z)
	return Vector2(18.0 + u * 220.0, 18.0 + v * 220.0)


func _stamp(p: Vector2, r: int, c: Color) -> void:
	var cx := roundi(p.x)
	var cy := roundi(p.y)
	for y in range(-r, r + 1):
		for x in range(-r, r + 1):
			var xx := cx + x
			var yy := cy + y
			if xx >= 0 and xx < 256 and yy >= 0 and yy < 256:
				_map_base[yy * 256 + xx] = c


# ---------- updates ----------

func set_visible_hud(v: bool) -> void:
	visible = v


func set_center(main: String, sub: String) -> void:
	_center_text.text = main
	_sub_text.text = sub


func set_info(s: String) -> void:
	_info_text.text = s


func update_hud(bike: MotorcyclePhysics, lap_str: String, sector_str: String,
		best_str: String, last_str: String, flash_redline: bool, delta: float) -> void:
	if bike == null or not visible:
		return
	_speed_text.text = str(roundi(bike.speed_kmh))
	_gear_text.text = str(bike.gear) if bike.engine_on else "N"
	_lap_text.text = lap_str
	_sector_text.text = sector_str
	_best_text.text = best_str
	_last_text.text = last_str

	var frac := clampf(bike.rpm / 14200.0, 0.0, 1.0)
	var t := Time.get_ticks_msec() / 1000.0
	for i in _rpm_lights.size():
		var on := frac * _rpm_lights.size() > i
		var c := Color(0.13, 0.13, 0.14)
		if on:
			if i < 5:
				c = Color(0.15, 0.85, 0.25)
			elif i < 9:
				c = Color(0.98, 0.80, 0.12)
			else:
				c = Color(1.0, 0.1, 0.1) if (flash_redline and fmod(t, 0.5) < 0.25) \
						else Color(0.9, 0.08, 0.08)
		_rpm_lights[i].color = c

	_lean_text.text = "LEAN %d°  SLIDE %d°" % [roundi(bike.lean_deg), roundi(bike.slide_deg)]
	if _lean_marker != null:
		var lx := 620.0 + clampf(bike.lean_deg / 68.0, -1.0, 1.0) * 145.0
		# move marker around its base position (offset relative to anchors)
		_lean_marker.offset_left = lx - 5.0
		_lean_marker.offset_right = lx + 5.0
	if _thr_fill != null:
		_thr_fill.offset_top = -(-430.0) + 55.0 - 106.0 * bike.throttle_01
	if _brk_fill != null:
		_brk_fill.offset_top = -(-430.0) + 55.0 - 106.0 * maxf(bike.brake_front_01, bike.brake_rear_01)
	_temp_text.text = "F %d°C  R %d°C" % [roundi(bike.front_temp_c), roundi(bike.rear_temp_c)]
	var extra := ""
	if bike.wheelspin_kmh > 8.0:
		extra = "  •  WHEELSPIN"
	elif absf(bike.slide_deg) > 9.0:
		extra = "  •  SLIDING"
	if bike.airborne:
		extra = "  •  AIRBORNE!"
	_surf_text.text = bike.surface_label + "  μ" + "%.2f" % bike.grip_mu + extra

	_map_timer += delta
	if _map_tex != null and _map_timer > 0.08:
		_map_timer = 0.0
		var pt := _world_to_map(bike.pos)
		var dot := Color(1.0, 0.15, 0.1) if bike.crashed else Color(0.3, 0.85, 1.0)
		# erase the previous dot, then draw the new one (cheap partial update)
		if _last_dot.x >= 0.0:
			var oc := roundi(_last_dot.x)
			var orow := roundi(_last_dot.y)
			for y in range(-4, 5):
				for x in range(-4, 5):
					var xx := oc + x
					var yy := orow + y
					if xx >= 0 and xx < 256 and yy >= 0 and yy < 256:
						_map_img.set_pixel(xx, yy, _map_base[yy * 256 + xx])
		var cx := roundi(pt.x)
		var cy := roundi(pt.y)
		for y in range(-3, 4):
			for x in range(-3, 4):
				if x * x + y * y > 9:
					continue
				var xx := cx + x
				var yy := cy + y
				if xx >= 0 and xx < 256 and yy >= 0 and yy < 256:
					_map_img.set_pixel(xx, yy, dot)
		_last_dot = pt
		_map_tex.update(_map_img)
