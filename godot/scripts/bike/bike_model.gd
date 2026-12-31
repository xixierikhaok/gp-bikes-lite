class_name BikeModel
extends RefCounted
## References into the procedurally built bike node tree
## (port of the BikeModel class).

var root: Node3D                 # physics root (MotorcyclePhysics node)
var chassis: Node3D              # visual roll/pitch applied here
var front_wheel_spin: Node3D
var rear_wheel_spin: Node3D
var steer_group: Node3D          # forks + front wheel steering
var rider_pivot: Node3D          # hang-off translation
var head_pivot: Node3D
var helmet: MeshInstance3D
var livery: LiveryDefinition
