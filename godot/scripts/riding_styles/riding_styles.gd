class_name RidingStyles

enum TireCompound { SOFT, MEDIUM, HARD }

static var all: Array[RidingStyleDefinition] = []

static var liveries: Array[LiveryDefinition] = []


static func _static_init() -> void:
	all = [
		_style(
			"Valencia Test",
			"Prototype test rider - balanced, systematic, aero test bike. Smooth inputs, medium TC.",
			1.0, 0.55, 0.6, 0.62, 1, 2, 1.0, 0.45, 1.0, 0.3, 0.5),
		_style(
			"Marc Marquez Style",
			"Elbow-out extreme: very late braking, maximum hang-off, backs it in on downshift, loves rear slide.",
			1.22, 0.95, 1.0, 0.68, 2, 1, 0.72, 1.0, 0.82, 0.75, 0.9),
		_style(
			"Valentino Rossi Style",
			"Flowing wide lines: early turn-in, holds mid-corner speed, gentle roll-on, leg-out flair on entry.",
			0.95, 0.75, 0.75, 0.60, 1, 2, 1.25, 0.55, 1.08, 0.45, 0.45),
		_style(
			"Jorge Lorenzo Style",
			"Precision corner-speed: maximum lean angle, almost no slide, silky throttle, perfect lines.",
			1.05, 0.85, 0.85, 0.64, 1, 3, 1.45, 0.18, 1.15, 0.2, 0.55),
		_style(
			"Quartararo Style",
			"Stop-and-turn: brutal front brake, bike stops straight then rotates sharply into apex.",
			1.15, 0.8, 0.9, 0.72, 2, 2, 0.9, 0.35, 0.9, 0.15, 1.0),
		_style(
			"Bagnaia Style",
			"Ducati stability: huge braking stability, holeshot squat, rear-anchored drive out of corners.",
			0.98, 0.7, 0.7, 0.66, 2, 3, 0.85, 0.65, 1.2, 0.5, 0.65),
	]

	liveries = [
		_livery("Valencia Test Prototype", "01", "TEST RIDER", true,
			Color(0.16, 0.16, 0.18), Color(0.30, 0.31, 0.34), Color(1.0, 0.55, 0.08),
			Color(0.07, 0.07, 0.08), Color(0.14, 0.14, 0.16), Color(0.85, 0.85, 0.87),
			168.0, 1.0, 1.0),
		_livery("Ducati Lenovo GP25", "63", "BAGNAIA", false,
			Color(0.78, 0.05, 0.08), Color(0.10, 0.10, 0.12), Color(1.0, 1.0, 1.0),
			Color(0.08, 0.08, 0.09), Color(0.78, 0.05, 0.08), Color(0.95, 0.80, 0.10),
			166.0, 1.03, 1.01),
		_livery("KTM Factory RC16", "33", "BINDER", false,
			Color(1.0, 0.42, 0.02), Color(0.12, 0.12, 0.14), Color(1.0, 1.0, 1.0),
			Color(0.08, 0.08, 0.09), Color(1.0, 0.42, 0.02), Color(0.10, 0.10, 0.12),
			169.0, 1.01, 0.99),
		_livery("Aprilia RS-GP25", "72", "BEZZECCHI", false,
			Color(0.32, 0.10, 0.55), Color(0.08, 0.08, 0.10), Color(0.65, 0.95, 0.35),
			Color(0.07, 0.07, 0.08), Color(0.32, 0.10, 0.55), Color(0.65, 0.95, 0.35),
			167.0, 1.015, 1.0),
		_livery("Monster Yamaha M1", "20", "QUARTARARO", false,
			Color(0.05, 0.18, 0.62), Color(0.05, 0.05, 0.07), Color(0.55, 0.95, 0.25),
			Color(0.08, 0.08, 0.09), Color(0.05, 0.18, 0.62), Color(0.55, 0.95, 0.25),
			165.0, 0.985, 1.02),
		_livery("Honda HRC RC213V", "36", "MIR", false,
			Color(0.85, 0.85, 0.87), Color(0.80, 0.06, 0.08), Color(0.08, 0.22, 0.65),
			Color(0.08, 0.08, 0.09), Color(0.85, 0.85, 0.87), Color(0.80, 0.06, 0.08),
			170.0, 0.99, 0.99),
	]


static func _style(n: String, desc: String, lean_gain: float, hang_max: float,
		auto_hang: float, bias: float, eb: int, tc: int, thr_map: float,
		slide: float, steer_damp: float, trail: float, fwd: float) -> RidingStyleDefinition:
	var s := RidingStyleDefinition.new()
	s.name = n
	s.description = desc
	s.lean_gain = lean_gain
	s.hang_max = hang_max
	s.auto_hang = auto_hang
	s.brake_bias_default = bias
	s.engine_braking_default = eb
	s.tc_default = tc
	s.throttle_map = thr_map
	s.slide_allowance = slide
	s.steer_damping = steer_damp
	s.trail_brake = trail
	s.rider_forward = fwd
	return s


static func _livery(n: String, num: String, rider: String, camo: bool,
		primary: Color, secondary: Color, accent: Color, carbon: Color,
		suit: Color, helmet: Color, mass: float, power: float, grip: float) -> LiveryDefinition:
	var l := LiveryDefinition.new()
	l.name = n
	l.number = num
	l.rider = rider
	l.camo = camo
	l.primary = primary
	l.secondary = secondary
	l.accent = accent
	l.carbon = carbon
	l.suit = suit
	l.helmet = helmet
	l.mass = mass
	l.power_factor = power
	l.grip_bias = grip
	return l
