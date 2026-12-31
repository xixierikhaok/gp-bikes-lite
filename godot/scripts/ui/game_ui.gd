class_name GameUI
extends Control
## UI root: main menu + pause menu + HUD wiring - port of GameUI.cs.
## Unity centre-based 1920x1080 UI coordinates are converted (y flipped).

signal start_pressed
signal resume_pressed
signal restart_pressed
signal reset_pressed
signal camera_pressed
signal export_pressed
signal quit_to_menu_pressed
signal style_changed(idx: int)
signal settings_live_changed

var settings := GameSettings.new()
var hud: HUDView

var _menu_root: Control
var _pause_root: Control
var _pause_touch_btn: Button
var _pause_mute_btn: Button
var _bike_buttons: Array[Button] = []
var _style_buttons: Array[Button] = []
var _compound_buttons: Array[Button] = []
var _style_desc_text: Label
var _bike_desc_text: Label
var _tc_slider: HSlider
var _eb_slider: HSlider
var _bias_slider: HSlider
var _tc_val: Label
var _eb_val: Label
var _bias_val: Label

var _sel_col := Color(0.85, 0.45, 0.06, 0.95)
var _unsel_col := Color(0.13, 0.15, 0.19, 0.92)


func _init() -> void:
	name = "GameUI"
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func build() -> void:
	hud = HUDView.new()
	add_child(hud)
	hud.build()
	_build_menu()
	_build_pause()


# ---------- UI helpers ----------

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


func _full_panel(parent: Control, panel_name: String, col: Color) -> ColorRect:
	var cr := ColorRect.new()
	cr.name = panel_name
	cr.color = col
	cr.set_anchors_preset(Control.PRESET_FULL_RECT)
	parent.add_child(cr)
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


func _button(parent: Control, text: String, pos_u: Vector2, size_u: Vector2,
		bg: Color, text_col: Color, font_size: int, on_click: Callable) -> Button:
	var b := Button.new()
	b.text = text
	b.focus_mode = Control.FOCUS_NONE
	b.mouse_filter = Control.MOUSE_FILTER_STOP
	b.add_theme_font_size_override("font_size", font_size)
	b.add_theme_color_override("font_color", text_col)
	b.add_theme_color_override("font_hover_color", text_col)
	b.add_theme_color_override("font_pressed_color", text_col)
	b.add_theme_stylebox_override("normal", _flat_bg(bg))
	b.add_theme_stylebox_override("hover", _flat_bg(Color(bg.r * 1.15, bg.g * 1.15, bg.b * 1.15, bg.a)))
	b.add_theme_stylebox_override("pressed", _flat_bg(Color(bg.r * 0.8, bg.g * 0.8, bg.b * 0.8, bg.a)))
	parent.add_child(b)
	_place(b, pos_u, size_u)
	if on_click.is_valid():
		b.pressed.connect(on_click)
	return b


static func _flat_bg(c: Color) -> StyleBoxFlat:
	var sb := StyleBoxFlat.new()
	sb.bg_color = c
	sb.set_corner_radius_all(4)
	return sb


func _toggle_button(parent: Control, label_text: String, pos_u: Vector2,
		size_u: Vector2, initial: bool, on_change: Callable) -> Button:
	var state := initial
	var b := _button(parent, "", pos_u, size_u, _unsel_col, Color.WHITE, 24, Callable())
	var set_text := func(on: bool) -> void:
		b.text = label_text + ": " + ("ON" if on else "OFF")
	b.pressed.connect(func() -> void:
		state = not state
		on_change.call(state)
		set_text.call(state))
	set_text.call(state)
	return b


func _slider_row(parent: Control, label_text: String, pos_u: Vector2, width: float,
		min_v: float, max_v: float, value: float, whole: bool,
		on_change: Callable) -> Dictionary:
	_label(parent, label_text, 26, Color.WHITE,
		pos_u + Vector2(-width * 0.5 - 120.0, 0), Vector2(230, 40), HORIZONTAL_ALIGNMENT_RIGHT)
	_panel(parent, pos_u, Vector2(width, 34), Color(0.16, 0.17, 0.20, 0.9))
	var slider := HSlider.new()
	slider.min_value = min_v
	slider.max_value = max_v
	slider.value = value
	slider.step = 1.0 if whole else 0.01
	slider.focus_mode = Control.FOCUS_NONE
	slider.add_theme_stylebox_override("slider", _flat_bg(Color(0.16, 0.17, 0.20, 0.9)))
	slider.add_theme_stylebox_override("grabber_area", _flat_bg(Color(0.95, 0.55, 0.08, 0.95)))
	slider.add_theme_stylebox_override("grabber_area_highlight", _flat_bg(Color(0.95, 0.55, 0.08, 0.95)))
	parent.add_child(slider)
	_place(slider, pos_u, Vector2(width, 34))
	var value_label := _label(parent, "", 26, Color(1.0, 0.8, 0.3),
		pos_u + Vector2(width * 0.5 + 62.0, 0), Vector2(110, 40), HORIZONTAL_ALIGNMENT_LEFT)
	slider.value_changed.connect(func(v: float) -> void: on_change.call(v))
	return {"slider": slider, "label": value_label}


func _highlight(buttons: Array[Button], idx: int) -> void:
	for i in buttons.size():
		buttons[i].add_theme_stylebox_override("normal",
			_flat_bg(_sel_col if i == idx else _unsel_col))


# ---------- main menu ----------

func _build_menu() -> void:
	_menu_root = _full_panel(self, "MainMenu", Color(0.02, 0.03, 0.05, 0.88))
	var r: Control = _menu_root
	_label(r, "GP BIKES LITE", 92, Color.WHITE, Vector2(-480, 430), Vector2(800, 110))
	_label(r, "PORTIMÃO • Algarve Rollercoaster • 4.592 km • 15 corners (6L / 9R) • elevation to 12%",
		30, Color(1.0, 0.72, 0.25), Vector2(-480, 352), Vector2(860, 44))
	_label(r, "Valencia-test MotoGP prototype • scratch-built tyre/lean physics • no AI, just you vs the clock",
		26, Color(0.75, 0.82, 0.95), Vector2(-480, 310), Vector2(860, 36))

	# bikes (left)
	_label(r, "BIKE / LIVERY", 30, Color(1.0, 0.8, 0.35), Vector2(-760, 252), Vector2(380, 38), HORIZONTAL_ALIGNMENT_LEFT)
	_bike_buttons.clear()
	for i in RidingStyles.liveries.size():
		var idx := i
		var b := _button(r, "#" + RidingStyles.liveries[i].number + "  " + RidingStyles.liveries[i].name,
			Vector2(-760, 205 - i * 52), Vector2(380, 44), _unsel_col, Color.WHITE, 25,
			func() -> void:
				settings.livery_index = idx
				_highlight(_bike_buttons, idx)
				_update_bike_desc())
		_bike_buttons.append(b)
	_bike_desc_text = _label(r, "", 24, Color(0.85, 0.88, 0.95), Vector2(-760, -140), Vector2(390, 90), HORIZONTAL_ALIGNMENT_LEFT, VERTICAL_ALIGNMENT_TOP)

	# riding styles (middle)
	_label(r, "RIDING STYLE", 30, Color(1.0, 0.8, 0.35), Vector2(-250, 252), Vector2(380, 38), HORIZONTAL_ALIGNMENT_LEFT)
	_style_buttons.clear()
	for i in RidingStyles.all.size():
		var idx := i
		var b := _button(r, RidingStyles.all[i].name.replace(" Style", ""),
			Vector2(-250, 205 - i * 52), Vector2(380, 44), _unsel_col, Color.WHITE, 25,
			func() -> void: select_style(idx, true))
		_style_buttons.append(b)
	_style_desc_text = _label(r, "", 24, Color(0.85, 0.88, 0.95), Vector2(-250, -140), Vector2(390, 110), HORIZONTAL_ALIGNMENT_LEFT, VERTICAL_ALIGNMENT_TOP)

	# setup (right)
	_label(r, "SETUP", 30, Color(1.0, 0.8, 0.35), Vector2(560, 252), Vector2(520, 38))
	_label(r, "TYRE", 24, Color.WHITE, Vector2(330, 205), Vector2(120, 36), HORIZONTAL_ALIGNMENT_RIGHT)
	_compound_buttons.clear()
	var comp_names := ["SOFT", "MEDIUM", "HARD"]
	for i in 3:
		var idx := i
		var b := _button(r, comp_names[i], Vector2(500 + i * 140, 205), Vector2(125, 44),
			_unsel_col, Color.WHITE, 24,
			func() -> void:
				settings.compound = idx
				_highlight(_compound_buttons, idx))
		_compound_buttons.append(b)

	var tc_row := _slider_row(r, "TRACTION", Vector2(600, 130), 380.0, 0, 3, settings.traction_control, true,
		func(v: float) -> void:
			settings.traction_control = roundi(v)
			_tc_val.text = str(settings.traction_control))
	_tc_slider = tc_row.slider
	_tc_val = tc_row.label
	var eb_row := _slider_row(r, "ENG BRAKE", Vector2(600, 62), 380.0, 0, 2, settings.engine_braking, true,
		func(v: float) -> void:
			settings.engine_braking = roundi(v)
			_eb_val.text = str(settings.engine_braking))
	_eb_slider = eb_row.slider
	_eb_val = eb_row.label
	var bias_row := _slider_row(r, "BRK BIAS F", Vector2(600, -6), 380.0, 0.35, 0.85, settings.brake_bias, false,
		func(v: float) -> void:
			settings.brake_bias = v
			_bias_val.text = str(roundi(v * 100.0)) + "%")
	_bias_slider = bias_row.slider
	_bias_val = bias_row.label
	_tc_val.text = str(settings.traction_control)
	_eb_val.text = str(settings.engine_braking)
	_bias_val.text = str(roundi(settings.brake_bias * 100.0)) + "%"

	_toggle_button(r, "MANUAL GEARS", Vector2(410, -90), Vector2(240, 46), settings.manual_gears,
		func(v: bool) -> void: settings.manual_gears = v)
	_toggle_button(r, "TOUCH UI", Vector2(660, -90), Vector2(240, 46), settings.show_touch_controls,
		func(v: bool) -> void: settings.show_touch_controls = v)
	_toggle_button(r, "MUTE", Vector2(410, -150), Vector2(240, 46), settings.muted,
		func(v: bool) -> void: settings.muted = v)

	_label(r,
		"W throttle • S brake • SPACE front brake • A/D lean bike • Q/E hang off • , . shift (manual) • C camera • R reset • ESC pause\n" +
		"Android: on-screen THROTTLE / BRAKE / LEAN / HANG controls appear in landscape.",
		24, Color(0.78, 0.84, 0.95), Vector2(330, -320), Vector2(1180, 80), HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_TOP)

	var start := _button(r, "START ENGINE  ▶", Vector2(0, -440), Vector2(560, 92),
		Color(0.78, 0.10, 0.08, 0.98), Color.WHITE, 44, func() -> void: start_pressed.emit())
	start.add_theme_stylebox_override("normal", _flat_bg(Color(0.78, 0.10, 0.08, 0.98)))

	_highlight(_bike_buttons, settings.livery_index)
	_highlight(_compound_buttons, settings.compound)
	select_style(settings.style_index, false)
	_update_bike_desc()
	_menu_root.visible = false


func select_style(idx: int, from_user: bool) -> void:
	settings.style_index = idx
	_highlight(_style_buttons, idx)
	var s := RidingStyles.all[idx]
	if _style_desc_text != null:
		_style_desc_text.text = s.description \
			+ "\n\nHang-off " + str(roundi(s.hang_max * 100.0)) + "%" \
			+ " • Bias " + str(roundi(s.brake_bias_default * 100.0)) + "%F" \
			+ " • TC " + str(s.tc_default) + " • EB " + str(s.engine_braking_default)
	# style defaults flow into setup sliders
	settings.traction_control = s.tc_default
	settings.engine_braking = s.engine_braking_default
	settings.brake_bias = s.brake_bias_default
	if _tc_slider != null:
		_tc_slider.set_value_no_signal(s.tc_default)
	if _eb_slider != null:
		_eb_slider.set_value_no_signal(s.engine_braking_default)
	if _bias_slider != null:
		_bias_slider.set_value_no_signal(s.brake_bias_default)
	if _tc_val != null:
		_tc_val.text = str(settings.traction_control)
	if _eb_val != null:
		_eb_val.text = str(settings.engine_braking)
	if _bias_val != null:
		_bias_val.text = str(roundi(settings.brake_bias * 100.0)) + "%"
	if from_user:
		style_changed.emit(idx)


func _update_bike_desc() -> void:
	if _bike_desc_text == null:
		return
	var l := RidingStyles.liveries[settings.livery_index]
	_bike_desc_text.text = "#" + l.number + " " + l.rider + "\n" \
		+ ("Black camo Valencia test prototype, exposed aero package." if l.camo else "Factory GP machine.") \
		+ "\nPower x" + "%.2f" % l.power_factor + " • " + str(roundi(l.mass)) + " kg"


# ---------- pause menu ----------

func _build_pause() -> void:
	_pause_root = _full_panel(self, "PauseMenu", Color(0.02, 0.03, 0.05, 0.82))
	var r: Control = _pause_root
	_label(r, "PAUSED", 64, Color.WHITE, Vector2(0, 380), Vector2(600, 90))
	var y := 280.0
	_button(r, "RESUME", Vector2(-300, y), Vector2(440, 64), _sel_col, Color.WHITE, 32,
		func() -> void: resume_pressed.emit())
	y -= 84
	_button(r, "RESTART SESSION", Vector2(-300, y), Vector2(440, 64), _unsel_col, Color.WHITE, 32,
		func() -> void: restart_pressed.emit())
	y -= 84
	_button(r, "RESET TO TRACK", Vector2(-300, y), Vector2(440, 64), _unsel_col, Color.WHITE, 32,
		func() -> void: reset_pressed.emit())
	y -= 84
	_button(r, "CAMERA", Vector2(-300, y), Vector2(440, 64), _unsel_col, Color.WHITE, 32,
		func() -> void: camera_pressed.emit())
	y -= 84
	_button(r, "EXPORT TELEMETRY CSV", Vector2(-300, y), Vector2(440, 64), _unsel_col, Color.WHITE, 30,
		func() -> void: export_pressed.emit())
	y -= 84
	_button(r, "QUIT TO MENU", Vector2(-300, y), Vector2(440, 64), Color(0.45, 0.08, 0.08, 0.95), Color.WHITE, 32,
		func() -> void: quit_to_menu_pressed.emit())

	_label(r, "RIDING STYLE (live)", 28, Color(1.0, 0.8, 0.35), Vector2(320, 280), Vector2(520, 40))
	for i in RidingStyles.all.size():
		var idx := i
		_button(r, RidingStyles.all[i].name.replace(" Style", ""), Vector2(320, 225 - i * 56),
			Vector2(480, 46), _unsel_col, Color.WHITE, 24,
			func() -> void:
				select_style(idx, true)
				settings_live_changed.emit())
	_pause_touch_btn = _toggle_button(r, "TOUCH UI", Vector2(320, -140), Vector2(300, 52), settings.show_touch_controls,
		func(v: bool) -> void:
			settings.show_touch_controls = v
			settings_live_changed.emit())
	_pause_mute_btn = _toggle_button(r, "MUTE", Vector2(320, -210), Vector2(300, 52), settings.muted,
		func(v: bool) -> void:
			settings.muted = v
			settings_live_changed.emit())
	_pause_root.visible = false


# ---------- visibility ----------

func show_menu(v: bool) -> void:
	if _menu_root != null:
		_menu_root.visible = v
		# refresh highlights from settings (in case changed from pause)
		_highlight(_bike_buttons, settings.livery_index)
		_highlight(_style_buttons, settings.style_index)
		_highlight(_compound_buttons, settings.compound)
		_update_bike_desc()


func show_hud(v: bool) -> void:
	if hud != null:
		hud.set_visible_hud(v)


func show_pause(v: bool) -> void:
	if v:
		if _pause_touch_btn != null:
			_pause_touch_btn.text = "TOUCH UI: " + ("ON" if settings.show_touch_controls else "OFF")
		if _pause_mute_btn != null:
			_pause_mute_btn.text = "MUTE: " + ("ON" if settings.muted else "OFF")
	if _pause_root != null:
		_pause_root.visible = v


func menu_visible() -> bool:
	return _menu_root != null and _menu_root.visible
