class_name EngineAudio
extends Node
## Procedural engine + wind + skid audio (no audio assets) - port of
## EngineAudio.cs. A looping harmonic saw-ish waveform is pitch-shifted by
## RPM; a filtered noise loop serves wind (speed) and tyre skid (slide).

var _engine_src: AudioStreamPlayer
var _wind_src: AudioStreamPlayer
var _skid_src: AudioStreamPlayer
var _phys: MotorcyclePhysics
var initialized := false

const SAMPLE_RATE := 22050


func rebind(bike: MotorcyclePhysics) -> void:
	_phys = bike


func init(bike: MotorcyclePhysics) -> void:
	_phys = bike
	initialized = true
	_engine_src = AudioStreamPlayer.new()
	_engine_src.stream = _make_tone_loop()
	_engine_src.volume_db = -6.0
	add_child(_engine_src)

	_wind_src = AudioStreamPlayer.new()
	_wind_src.stream = _make_noise_loop(0.35)
	add_child(_wind_src)

	_skid_src = AudioStreamPlayer.new()
	_skid_src.stream = _make_noise_loop(0.9)
	add_child(_skid_src)

	_engine_src.play()
	_wind_src.play()
	_skid_src.play()


static func _make_tone_loop() -> AudioStreamWAV:
	# one cycle-rich saw with sub thump; pitch via player pitch_scale
	var len_s := SAMPLE_RATE
	var data := PackedByteArray()
	data.resize(len_s * 2)
	for i in len_s:
		var t := i / float(SAMPLE_RATE)
		var f := 55.0  # base cycle; pitch_scale scales it
		var ph := TAU * f * t
		var s := 0.0
		s += sin(ph) * 0.55
		s += sin(ph * 2.0) * 0.28
		s += sin(ph * 3.0) * 0.16
		s += sin(ph * 4.0) * 0.08
		# slight pulse per cycle for exhaust chop
		s *= 0.82 + 0.18 * sin(ph)
		s = clampf(s * 0.85, -1.0, 1.0)
		var v := int(s * 32767.0)
		data.encode_s16(i * 2, v)
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = SAMPLE_RATE
	wav.stereo = false
	wav.data = data
	wav.loop_mode = AudioStreamWAV.LOOP_FORWARD
	wav.loop_begin = 0
	wav.loop_end = len_s
	return wav


static func _make_noise_loop(smooth: float) -> AudioStreamWAV:
	var len_s := SAMPLE_RATE
	var state := 0.0
	var raw := PackedFloat32Array()
	raw.resize(len_s)
	var rng := RandomNumberGenerator.new()
	rng.seed = 99
	for i in len_s:
		raw[i] = rng.randf_range(-1.0, 1.0)
	var data := PackedByteArray()
	data.resize(len_s * 2)
	for i in len_s:
		state += (raw[i] - state) * smooth
		var s := clampf(state * 1.4, -1.0, 1.0)
		data.encode_s16(i * 2, int(s * 32767.0))
	# loop click avoidance: fade the tail out and the head in (noise dip is
	# imperceptible, a raw seam click is not)
	var fade := SAMPLE_RATE / 20
	for i in fade:
		var kin := i / float(fade)
		var head := data.decode_s16(i * 2) / 32767.0
		data.encode_s16(i * 2, int(clampf(head * kin, -1.0, 1.0) * 32767.0))
		var kout := i / float(fade)
		var idx := len_s - 1 - i
		var tail := data.decode_s16(idx * 2) / 32767.0
		data.encode_s16(idx * 2, int(clampf(tail * kout, -1.0, 1.0) * 32767.0))
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = SAMPLE_RATE
	wav.stereo = false
	wav.data = data
	wav.loop_mode = AudioStreamWAV.LOOP_FORWARD
	wav.loop_begin = 0
	wav.loop_end = len_s
	return wav


func _process(_delta: float) -> void:
	if _phys == null or _engine_src == null:
		return
	var on := _phys.engine_on
	var rpm_frac := clampf(_phys.rpm / 14200.0, 0.0, 1.0)
	_engine_src.pitch_scale = (0.55 + rpm_frac * 2.6) if on else 0.55
	var engine_vol := (0.22 + _phys.throttle_01 * 0.34 + rpm_frac * 0.18) if on else 0.08
	if _phys.crashed:
		engine_vol *= 0.25
	_set_volume(_engine_src, engine_vol)

	var kmh := _phys.speed_kmh
	_set_volume(_wind_src, clampf((kmh - 60.0) / 260.0, 0.0, 1.0) * 0.30 if on else 0.0)
	_wind_src.pitch_scale = 0.8 + kmh * 0.002

	var slide_amt := clampf((absf(_phys.slide_deg) - 6.0) / 22.0, 0.0, 1.0)
	var spin_amt := clampf(_phys.wheelspin_kmh / 45.0, 0.0, 1.0)
	_set_volume(_skid_src, maxf(slide_amt, spin_amt * 0.8) * 0.28 if on else 0.0)
	_skid_src.pitch_scale = 0.7 + slide_amt * 0.6


static func _set_volume(p: AudioStreamPlayer, linear: float) -> void:
	p.volume_db = linear_to_db(maxf(linear, 0.0001)) if linear > 0.0001 else -80.0


func set_muted(muted: bool) -> void:
	if _engine_src != null:
		_engine_src.stream_paused = muted
		_wind_src.stream_paused = muted
		_skid_src.stream_paused = muted
