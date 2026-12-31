class_name TrackSample
extends RefCounted
## One centreline sample of the circuit (port of TrackSample struct).
## Positions/tangents live in the Unity-style space used by the simulation.

var position := Vector3.ZERO
var tangent := Vector3.ZERO      # forward, normalised (includes elevation slope)
var lateral := Vector3.ZERO      # right direction on road plane
var distance := 0.0              # arc length s (m)
var signed_curvature := 0.0      # >0 = right hand corner (scaled 1/m)
var width := 15.0                # full asphalt width (m)
var ideal_offset := 0.0          # ideal-line lateral offset (m, +right)
var banking := 0.0               # road cross-slope: dy per metre towards +lateral
