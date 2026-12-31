class_name RidingStyleDefinition
extends RefCounted
## A riding style changes how the PHYSICAL rider uses the bike:
## hang-off, brake bias preference, engine braking, traction-control
## allowance, throttle map aggression, rear slide ("backing it in")
## and steering feel. Numbers are tuned against MotorcyclePhysics.

var name := ""
var description := ""
var lean_gain := 1.0             # rider lean torque gain
var hang_max := 0.5              # max lateral COM shift (m, -1..1 scaled in physics)
var auto_hang := 0.0             # 0..1 auto hang-off in corners
var brake_bias_default := 0.62   # 0..1 front share
var engine_braking_default := 1  # 0..2
var tc_default := 2              # 0..3 (0 = off)
var throttle_map := 1.0          # exponent: <1 aggressive, >1 smooth
var slide_allowance := 0.45      # rear slide provoked (downshift / rear brake)
var steer_damping := 1.0         # extra lean damping feel
var trail_brake := 0.3           # how much brake held into corner turn-in
var rider_forward := 0.5         # rider slides forward under braking (load front)
