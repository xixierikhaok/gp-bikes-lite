class_name GameSettings
extends RefCounted
## Player-adjustable session settings (menu + live pause changes).

var livery_index := 0
var style_index := 0
var compound: int = RidingStyles.TireCompound.MEDIUM
var traction_control := 2
var engine_braking := 1
var brake_bias := 0.62
var manual_gears := false
var show_touch_controls := false
var muted := false
