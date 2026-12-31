class_name TrackQuery
extends RefCounted
## Result of a track-space query (port of TrackQuery struct).

var nearest_index := 0
var s := 0.0                     # arc length, wraps [0, TrackLength)
var lateral := 0.0               # signed offset from centreline (+right)
var ideal_lateral := 0.0         # offset of ideal line at this s
var offset_from_ideal := 0.0     # lateral - ideal_lateral
var ground_y := 0.0
var slope_pitch_rad := 0.0       # road pitch along tangent (+uphill)
var curvature := 0.0             # signed copy
var half_width := 7.5
var vertical_curvature := 0.0    # d2y/ds2 approx (for crest load)
var banking := 0.0               # road cross-slope at this point (dy per m)
