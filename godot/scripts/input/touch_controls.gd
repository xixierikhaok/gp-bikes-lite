class_name TouchControls
extends Control
## Android on-screen controls, built in code (no prefabs) - port of
## TouchControls.cs. Left: lean buttons + hang toggle. Right: analog
## throttle slider zone, BRAKE, rear brake, CAM / RESET / PAUSE column.
## Multitouch-safe: raw touch/mouse events are hit-tested against the
## control rects (no GUI routing), so throttle + lean work simultaneously.

signal cam_pressed
signal reset_pressed
signal pause_pressed

var input_ref: RiderInput
var hang_toggle_state := false

var _zones: Array[Dictionary] = []   # {id, node(ColorRect), col_on, col_off}
var _throttle_zone: ColorRect
var _throttle_fill: ColorRect
var _hang_btn: ColorRect
var _active := {}                    # pointer index -> {kind, zone}

const COL_BTN := Color(0.12, 0.14, 0.18)
const COL_UTILITY := Color(0.15, 0.18, 0.24)


static func should_show_default() -> bool:
	return OS.has_feature("android") or OS.has_feature("ios") \
			or DisplayServer.is_touchscreen_available()


func build(canvas: Control, input: RiderInput) -> void:
	input_ref = input
	name = "TouchControls"
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	canvas.add_child(self)

	# LEFT cluster: lean buttons
	_make_zone("lean_l", Vector2(-720, -235), Vector2(210, 110), "◀ LEAN", COL_BTN, 34)
	_make_zone("lean_r", Vector2(-470, -235), Vector2(210, 110), "LEAN ▶", COL_BTN, 34)

	_hang_btn = _make_zone("hang", Vector2(-595, -360), Vector2(280, 82), "HANG OFF",
		Color(0.45, 0.30, 0.05), 30).node

	# RIGHT cluster: throttle zone (vertical)
	_throttle_zone = _make_zone("throttle", Vector2(800, -200), Vector2(120, 340),
		"", Color(0.10, 0.35, 0.12), 26).node
	_throttle_fill = ColorRect.new()
	_throttle_fill.color = Color(0.25, 0.85, 0.30, 0.75)
	_throttle_fill.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_throttle_fill.set_anchors_preset(Control.PRESET_BOTTOM_WIDE)
	_throttle_fill.offset_top = 0
	_throttle_fill.offset_bottom = 0
	_throttle_zone.add_child(_throttle_fill)
	var thr_lbl := _make_label(_throttle_zone, "THROTTLE ↕", 26, Color.WHITE)
	thr_lbl.set_anchors_preset(Control.PRESET_CENTER_TOP)
	thr_lbl.offset_left = -100
	thr_lbl.offset_right = 100
	thr_lbl.offset_top = -46
	thr_lbl.offset_bottom = -6

	_make_zone("brake", Vector2(620, -330), Vector2(190, 120), "BRAKE", Color(0.55, 0.08, 0.08), 34)
	_make_zone("rear", Vector2(800, -420), Vector2(150, 70), "REAR", Color(0.40, 0.10, 0.10), 26)

	# top-right utility column
	_make_zone("cam", Vector2(880, 430), Vector2(120, 64), "CAM", COL_UTILITY, 28)
	_make_zone("reset", Vector2(880, 355), Vector2(120, 64), "RESET", COL_UTILITY, 24)
	_make_zone("pause", Vector2(880, 280), Vector2(120, 64), "❚❚", COL_UTILITY, 28)

	visible = false


func _make_label(parent: Control, text: String, font_size: int, col: Color) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_size_override("font_size", font_size)
	l.add_theme_color_override("font_color", col)
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	parent.add_child(l)
	return l


func _make_zone(id: String, pos_u: Vector2, size_u: Vector2, text: String,
		bg: Color, font_size: int) -> Dictionary:
	var cr := ColorRect.new()
	cr.name = "Zone_" + id
	cr.color = Color(bg.r, bg.g, bg.b, 0.72)
	cr.mouse_filter = Control.MOUSE_FILTER_IGNORE
	# centre-based layout like the Unity UI (y is flipped: Unity +y is up)
	cr.anchor_left = 0.5
	cr.anchor_right = 0.5
	cr.anchor_top = 0.5
	cr.anchor_bottom = 0.5
	cr.offset_left = pos_u.x - size_u.x * 0.5
	cr.offset_right = pos_u.x + size_u.x * 0.5
	cr.offset_top = -pos_u.y - size_u.y * 0.5
	cr.offset_bottom = -pos_u.y + size_u.y * 0.5
	add_child(cr)
	if text != "":
		var lbl := _make_label(cr, text, font_size, Color.WHITE)
		lbl.set_anchors_preset(Control.PRESET_FULL_RECT)
		lbl.offset_left = 4
		lbl.offset_right = -4
		lbl.offset_top = 2
		lbl.offset_bottom = -2
	var entry := {
		"id": id,
		"node": cr,
		"col_off": cr.color,
		"col_on": Color(clampf(bg.r * 1.6, 0, 1), clampf(bg.g * 1.6, 0, 1), clampf(bg.b * 1.6, 0, 1), 0.9),
	}
	if id != "throttle":
		_zones.append(entry)
	return entry


func _input(event: InputEvent) -> void:
	if not visible or input_ref == null:
		return
	# On touchscreen devices use touch events only (mouse events would be
	# duplicated emulations); on desktop testing use the mouse.
	var use_mouse := not DisplayServer.is_touchscreen_available()
	if event is InputEventScreenTouch:
		_handle_pointer(event.index, event.position, event.pressed)
	elif use_mouse and event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_handle_pointer(-1, event.position, event.pressed)
	elif use_mouse and event is InputEventMouseMotion:
		if _active.has(-1) and _active[-1].kind == "throttle":
			_apply_throttle(event.position)
	elif event is InputEventScreenDrag:
		if _active.has(event.index) and _active[event.index].kind == "throttle":
			_apply_throttle(event.position)


func _handle_pointer(idx: int, pos: Vector2, pressed: bool) -> void:
	if pressed:
		if _throttle_zone != null and _throttle_zone.get_global_rect().has_point(pos):
			_active[idx] = {"kind": "throttle"}
			_apply_throttle(pos)
			return
		for zi in _zones.size():
			var z := _zones[zi]
			if (z.node as ColorRect).get_global_rect().has_point(pos):
				_press_zone(zi, true)
				_active[idx] = {"kind": "zone", "zone": zi}
				return
	else:
		if _active.has(idx):
			var a: Dictionary = _active[idx]
			if a.kind == "throttle":
				input_ref.touch_throttle = 0.0
				_throttle_fill.offset_top = 0
			elif a.kind == "zone":
				_press_zone(a.zone, false)
			_active.erase(idx)


func _press_zone(zi: int, down: bool) -> void:
	var z := _zones[zi]
	var cr := z.node as ColorRect
	cr.color = z.col_on if down else z.col_off
	var id: String = z.id
	match id:
		"lean_l":
			if down:
				input_ref.touch_lean = -1.0
			elif input_ref.touch_lean < 0.0:
				input_ref.touch_lean = 0.0
		"lean_r":
			if down:
				input_ref.touch_lean = 1.0
			elif input_ref.touch_lean > 0.0:
				input_ref.touch_lean = 0.0
		"hang":
			if down:
				hang_toggle_state = not hang_toggle_state
				input_ref.touch_hang_hold = hang_toggle_state
				cr.color = Color(0.85, 0.55, 0.08, 0.85) if hang_toggle_state \
						else Color(0.45, 0.30, 0.05, 0.72)
				z.col_off = cr.color
		"brake":
			input_ref.touch_brake = 1.0 if down else 0.0
		"rear":
			input_ref.touch_rear_brake = 1.0 if down else 0.0
		"cam":
			if down:
				cam_pressed.emit()
		"reset":
			if down:
				reset_pressed.emit()
		"pause":
			if down:
				pause_pressed.emit()


func _apply_throttle(pos: Vector2) -> void:
	var r := _throttle_zone.get_global_rect()
	# value = finger height in the zone (bottom = 0, top = 1)
	var v := clampf(1.0 - (pos.y - r.position.y) / maxf(r.size.y, 1.0), 0.0, 1.0)
	input_ref.touch_throttle = v
	_throttle_fill.offset_top = -r.size.y * v
	_throttle_fill.offset_bottom = 0
