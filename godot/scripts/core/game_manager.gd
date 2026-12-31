class_name GameManager
extends Node3D
## Session orchestration: builds track + bike, menu/countdown/race states,
## lap & sector timing at Portimao, crash/reset flow, telemetry recording.
## Port of GameManager.cs.

enum GameState { MENU, COUNTDOWN, RACING, PAUSED, CRASHED }

var state: int = GameState.MENU

var track: TrackSurface
var bike: MotorcyclePhysics
var input_node: RiderInput
var race_cam: RaceCamera
var engine_audio: EngineAudio
var ui: GameUI
var touch: TouchControls
var track_builder: PortimaoTrackBuilder

var built_livery_index := -1
var countdown_timer := 0.0
var session_time := 0.0
# laps
var lap_number := 1
var lap_start_time := -1.0
var last_lap := -1.0
var best_lap := -1.0
var last_sector := ""
var prev_rel_to_start := 0.0
var lap_timing_started := false
var was_countdown_before_pause := false
var telem_timer := 0.0
var telemetry := PackedStringArray()
var wrong_way_timer := 0.0
var menu_orbit := 0.0

const GRID_BEHIND_START := 130.0


func _ready() -> void:
	Engine.max_fps = 60
	process_mode = Node.PROCESS_MODE_ALWAYS

	# ---- track ----
	track = TrackSurface.new()
	track.build_samples()
	track_builder = PortimaoTrackBuilder.new()
	track_builder.name = "Portimao"
	track_builder.process_mode = Node.PROCESS_MODE_PAUSABLE
	add_child(track_builder)
	track_builder.build(track)

	# ---- input ----
	input_node = RiderInput.new()
	input_node.name = "RiderInput"
	input_node.process_mode = Node.PROCESS_MODE_ALWAYS
	add_child(input_node)

	# ---- camera ----
	race_cam = RaceCamera.new()
	race_cam.name = "MainCamera"
	race_cam.far = 8000.0
	race_cam.near = 0.08
	race_cam.process_mode = Node.PROCESS_MODE_PAUSABLE
	add_child(race_cam)

	# ---- UI ----
	var ui_layer := CanvasLayer.new()
	ui_layer.name = "UI Canvas"
	ui_layer.layer = 10
	ui_layer.process_mode = Node.PROCESS_MODE_ALWAYS
	add_child(ui_layer)

	ui = GameUI.new()
	# touch default detection before menu build so toggles reflect reality
	touch = TouchControls.new()
	touch.name = "TouchControls"
	ui.settings.show_touch_controls = touch.should_show_default()
	ui_layer.add_child(ui)
	ui.build()
	ui.hud.init_minimap(track)
	ui.hud.set_visible_hud(false)

	touch.build(ui, input_node)
	touch.cam_pressed.connect(func() -> void: race_cam.cycle())
	touch.reset_pressed.connect(func() -> void: _reset_to_track())
	touch.pause_pressed.connect(func() -> void: _toggle_pause(true))
	touch.visible = false

	# ---- audio ----
	engine_audio = EngineAudio.new()
	engine_audio.name = "EngineAudio"
	engine_audio.process_mode = Node.PROCESS_MODE_PAUSABLE
	add_child(engine_audio)

	_wire_ui()
	_build_bike_if_needed(ui.settings.livery_index, true)
	_place_bike_on_grid(true)
	_enter_menu()

	print("[GP Bikes Lite] Portimao ready. Track length=" + "%.0f" % track.track_length
			+ "m StartS=" + "%.0f" % track.start_s)


func _wire_ui() -> void:
	ui.start_pressed.connect(_start_race)
	ui.resume_pressed.connect(func() -> void: _toggle_pause(false))
	ui.restart_pressed.connect(func() -> void:
		ui.show_pause(false)
		get_tree().paused = false
		_start_race())
	ui.reset_pressed.connect(func() -> void:
		ui.show_pause(false)
		get_tree().paused = false
		if state == GameState.PAUSED:
			state = GameState.RACING
		_reset_to_track())
	ui.camera_pressed.connect(func() -> void: race_cam.cycle())
	ui.export_pressed.connect(_export_telemetry)
	ui.quit_to_menu_pressed.connect(func() -> void:
		ui.show_pause(false)
		get_tree().paused = false
		_enter_menu())
	ui.style_changed.connect(func(_idx: int) -> void: _apply_settings_to_bike())
	ui.settings_live_changed.connect(func() -> void:
		_apply_settings_to_bike()
		_apply_touch_visibility())


func _build_bike_if_needed(livery_index: int, force := false) -> void:
	if not force and livery_index == built_livery_index and bike != null:
		return
	if bike != null:
		bike.queue_free()

	var liv := RidingStyles.liveries[livery_index]
	bike = MotorcyclePhysics.new()
	bike.name = "Bike"
	bike.process_mode = Node.PROCESS_MODE_PAUSABLE
	add_child(bike)
	var model := BikeBuilder.build(liv, bike)
	bike.model = model
	bike.track = track
	bike.input_ref = input_node
	bike.livery = liv
	bike.style = RidingStyles.all[ui.settings.style_index]
	built_livery_index = livery_index

	race_cam.bike = bike
	race_cam.enabled_cam = true
	if engine_audio.initialized:
		engine_audio.rebind(bike)
	else:
		engine_audio.init(bike)


func _apply_settings_to_bike() -> void:
	if bike == null:
		return
	var s := ui.settings
	bike.apply_style(RidingStyles.all[s.style_index])
	bike.brake_bias = s.brake_bias
	bike.traction_control = s.traction_control
	bike.engine_braking = s.engine_braking
	bike.compound = s.compound
	bike.manual_gears = s.manual_gears
	input_node.manual_gears = s.manual_gears


func _apply_touch_visibility() -> void:
	var show: bool = ui.settings.show_touch_controls \
			and (state == GameState.RACING or state == GameState.COUNTDOWN or state == GameState.CRASHED)
	touch.visible = show


func _grid_s() -> float:
	return wrapf(track.start_s - GRID_BEHIND_START, 0.0, track.track_length)


func _place_bike_on_grid(parked: bool) -> void:
	if bike == null:
		return
	bike.reset_to_track_point(_grid_s(), 3.2)
	bike.engine_on = not parked
	bike.countdown_hold = false
	prev_rel_to_start = TrackSurface.circular_distance(bike.last_query.s, track.start_s, track.track_length)


func _enter_menu() -> void:
	state = GameState.MENU
	get_tree().paused = false
	if bike != null:
		bike.engine_on = false
		bike.countdown_hold = false
	_place_bike_on_grid(true)
	ui.show_menu(true)
	ui.show_hud(false)
	ui.show_pause(false)
	touch.visible = false
	race_cam.set_mode(RaceCamera.CamMode.CHASE)
	race_cam.enabled_cam = false  # menu showcase orbit drives the camera


func _start_race() -> void:
	_build_bike_if_needed(ui.settings.livery_index)
	_apply_settings_to_bike()
	_place_bike_on_grid(false)
	bike.engine_on = true
	bike.countdown_hold = true
	race_cam.enabled_cam = true

	lap_number = 1
	lap_timing_started = false
	lap_start_time = -1.0
	last_lap = -1.0
	best_lap = -1.0
	last_sector = ""
	telemetry.clear()
	telemetry.append("time,speed_kmh,rpm,gear,lean_deg,slide_deg,pitch_deg,throttle,brake_f,brake_r,temp_f,temp_r,mu,track_s")
	session_time = 0.0
	telem_timer = 0.0

	state = GameState.COUNTDOWN
	countdown_timer = 3.6
	ui.show_menu(false)
	ui.show_pause(false)
	ui.show_hud(true)
	_apply_touch_visibility()
	_update_info_text()


func _reset_to_track() -> void:
	if bike == null or track == null:
		return
	if state == GameState.MENU:
		return
	var q := bike.last_query
	var lat := clampf(q.lateral, -(q.half_width - 2.5), q.half_width - 2.5)
	bike.reset_to_track_point(q.s, lat)
	bike.engine_on = true
	bike.countdown_hold = false
	if state == GameState.CRASHED:
		state = GameState.RACING
	prev_rel_to_start = TrackSurface.circular_distance(bike.last_query.s, track.start_s, track.track_length)
	ui.hud.set_center("", "")


func _toggle_pause(pause: bool) -> void:
	if pause and (state == GameState.RACING or state == GameState.COUNTDOWN or state == GameState.CRASHED):
		was_countdown_before_pause = state == GameState.COUNTDOWN
		state = GameState.PAUSED
		get_tree().paused = true
		ui.show_pause(true)
		touch.visible = false
	elif not pause and state == GameState.PAUSED:
		if was_countdown_before_pause:
			state = GameState.COUNTDOWN
		else:
			state = GameState.CRASHED if (bike != null and bike.crashed) else GameState.RACING
		get_tree().paused = false
		ui.show_pause(false)
		_apply_touch_visibility()


func _export_telemetry() -> void:
	var path := "user://gp-bikes-lite-telemetry.csv"
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f != null:
		f.store_string("\n".join(telemetry))
		f.close()
		ui.hud.set_center("TELEMETRY SAVED", ProjectSettings.globalize_path(path))
	else:
		ui.hud.set_center("EXPORT FAILED", "could not write " + path)


static func _fmt_time(t: float) -> String:
	if t < 0.0:
		return "—"
	var m := floori(t / 60.0)
	var s := t - m * 60.0
	return str(m) + ":" + "%06.3f" % s


func _update_info_text() -> void:
	var s := ui.settings
	ui.hud.set_info("#" + RidingStyles.liveries[s.livery_index].number + " " + RidingStyles.liveries[s.livery_index].name
		+ "\n" + RidingStyles.all[s.style_index].name + " • " + ["SOFT", "MEDIUM", "HARD"][s.compound] + " tyre"
		+ "\nPortimão 4.592 km")


func _process(delta: float) -> void:
	if bike == null or input_node == null:
		return

	# while the tree is paused only the pause toggle is handled (the pause
	# panel covers everything else, like Unity's Time.timeScale = 0)
	if get_tree().paused:
		if input_node.pause_pressed:
			_toggle_pause(false)
		return

	# --- global keys ---
	if input_node.pause_pressed:
		if state == GameState.PAUSED:
			_toggle_pause(false)
		else:
			_toggle_pause(true)
	if input_node.camera_pressed and state != GameState.MENU and state != GameState.PAUSED:
		race_cam.cycle()
	if input_node.reset_pressed and (state == GameState.RACING or state == GameState.CRASHED or state == GameState.COUNTDOWN):
		_reset_to_track()

	match state:
		GameState.MENU:
			pass
		GameState.COUNTDOWN:
			countdown_timer -= delta
			if countdown_timer > 0.6:
				var n := ceili(countdown_timer - 0.6)
				ui.hud.set_center(str(maxi(1, n)), "Get ready… hold the revs, ease the clutch")
			elif countdown_timer > 0.0:
				ui.hud.set_center("GO!", "Throttle: W / touch slider")
			if countdown_timer <= 0.0:
				bike.countdown_hold = false
				state = GameState.RACING
				session_time = 0.0
				ui.hud.set_center("", "")
		GameState.RACING, GameState.CRASHED:
			session_time += delta

			# telemetry @10Hz
			telem_timer += delta
			if telem_timer > 0.1:
				telem_timer = 0.0
				telemetry.append(bike.telemetry_row(session_time))

			_update_lap_logic()
			_update_wrong_way(delta)

			if bike.crashed and state != GameState.CRASHED:
				state = GameState.CRASHED
				var reason: String = ["LOW-SIDE", "LOW-SIDE", "FRONT TUCK", "HIGH-SIDE", "LOOP OUT"][bike.crash_reason]
				ui.hud.set_center("CRASHED — " + reason,
					"Press R / RESET to get back on track")
			if not bike.crashed and state == GameState.CRASHED:
				state = GameState.RACING
				ui.hud.set_center("", "")

	# audio mute states
	if engine_audio != null:
		engine_audio.set_muted(ui.settings.muted or state == GameState.PAUSED or state == GameState.MENU)

	# sun shadow frustum follows the bike
	if track_builder != null and track_builder.sun_light != null:
		var dir := track_builder.sun_base_dir_u
		var target_u := bike.pos
		track_builder.sun_light.position = Compat.u2g(target_u - dir * 160.0)
		track_builder.sun_light.basis = Compat.mirror_basis(Compat.unity_look(target_u - (target_u - dir * 160.0), Vector3.UP))

	if state == GameState.MENU:
		# slow showcase orbit around the parked prototype
		menu_orbit += delta * 0.22
		var centre := bike.pos + Vector3(0, 0.8, 0)
		var p_u := centre + Vector3(sin(menu_orbit) * 6.5, 1.9, cos(menu_orbit) * 6.5)
		race_cam.position = Compat.u2g(p_u)
		race_cam.basis = Compat.mirror_basis(Compat.unity_look(centre - p_u, Vector3.UP))
		race_cam.fov = 55.0

	# HUD refresh (not while paused; pause panel covers it)
	if state == GameState.RACING or state == GameState.COUNTDOWN or state == GameState.CRASHED:
		var cur := session_time - lap_start_time if lap_timing_started else 0.0
		var lap_str := "LAP " + str(lap_number) + "   " + _fmt_time(cur)
		if not lap_timing_started:
			lap_str = "LAP " + str(lap_number) + "   —"
		var sector_str: String = last_sector if lap_timing_started else "OUT LAP"
		var flash := bike.rpm > 13500.0
		ui.hud.update_hud(bike, lap_str, sector_str, "BEST " + _fmt_time(best_lap),
			"LAST " + _fmt_time(last_lap), flash, delta)


func _update_wrong_way(delta: float) -> void:
	var q := bike.last_query
	var tan := track.samples[q.nearest_index].tangent
	var v := bike.velocity_vec3()
	if v.length() > 6.0 and Vector2(v.x, v.z).dot(Vector2(tan.x, tan.z)) < -v.length() * 0.5:
		wrong_way_timer += delta
	else:
		wrong_way_timer = maxf(0.0, wrong_way_timer - delta)
	if wrong_way_timer > 1.6 and not bike.crashed and state == GameState.RACING:
		ui.hud.set_center("WRONG WAY!", "Turn the bike around or press R to reset to track")


func _update_lap_logic() -> void:
	var q := bike.last_query
	var rel := TrackSurface.circular_distance(q.s, track.start_s, track.track_length)

	# forward crossing of the start line
	if prev_rel_to_start < 0.0 and rel >= 0.0 and session_time > 2.0:
		if not lap_timing_started:
			lap_timing_started = true
			lap_start_time = session_time
		elif session_time - lap_start_time > 20.0:
			var t := session_time - lap_start_time
			last_lap = t
			if best_lap < 0.0 or t < best_lap:
				best_lap = t
			lap_start_time = session_time
			lap_number += 1
			var is_best: bool = absf(t - best_lap) < 0.001
			ui.hud.set_center("LAP " + _fmt_time(t) + ("  ★ BEST" if is_best else ""),
				"Keep pushing — Portimão rewards commitment")

	# sectors (1/3, 2/3 of lap from start line)
	if lap_timing_started:
		var third := track.track_length / 3.0
		var sector := 1
		if rel >= third:
			sector = 2
		if rel >= 2.0 * third:
			sector = 3
		last_sector = "SECTOR S" + str(sector)
	prev_rel_to_start = rel

	# out of bounds far away -> hint
	if absf(q.lateral) > 140.0 and not bike.crashed:
		ui.hud.set_center("OFF COURSE", "Press R / RESET to return to the track")
