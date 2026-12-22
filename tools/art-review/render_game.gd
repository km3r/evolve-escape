extends SceneTree
# Draws models with the game engine for the art review app (run by render_large.py):
#   <godot> --path game/client --script <this file> -- <jobs.json>
# jobs.json: {"size": px, "light": [x,y,z], "shots": [{"model": "res://...glb", "out": "...png"}]}. Transparent
# background, the game camera's 60 degrees, orthographic. Prints "SHOT <pixels per world unit> <out>" for each.

func _initialize() -> void:
	_run()

func _bounds(node: Node, parent: Transform3D, found: Array) -> void:
	var here := parent
	if node is Node3D:
		if not node.visible:
			return
		here = parent * node.transform
	if node is MeshInstance3D and node.mesh:
		found.append(here * node.mesh.get_aabb())
	for child in node.get_children():
		_bounds(child, here, found)

func _run() -> void:
	var jobs = JSON.parse_string(FileAccess.get_file_as_string(OS.get_cmdline_user_args()[0]))
	var view := SubViewport.new()
	view.size = Vector2i(jobs.size, jobs.size)
	view.own_world_3d = true
	view.transparent_bg = true
	view.msaa_3d = Viewport.MSAA_8X
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	var world := WorldEnvironment.new()
	world.environment = Environment.new()
	world.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	world.environment.ambient_light_color = Color.WHITE
	world.environment.ambient_light_energy = 0.55
	view.add_child(world)
	var sun := DirectionalLight3D.new()
	view.add_child(sun)
	sun.light_energy = 0.8
	sun.look_at_from_position(Vector3(jobs.light[0], jobs.light[1], jobs.light[2]), Vector3.ZERO)
	var camera := Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	view.add_child(camera)
	camera.current = true
	for shot in jobs.shots:
		var scene = load(shot.model)
		if scene == null:
			printerr("no imported model: ", shot.model)
			continue
		var model = scene.instantiate()
		view.add_child(model)
		var found := []
		_bounds(model, Transform3D.IDENTITY, found)
		var box: AABB = found[0]
		for b in found:
			box = box.merge(b)
		var centre := box.get_center()
		var away := Vector3(0, sin(PI / 3), cos(PI / 3)) * (box.size.length() + 5.0)
		camera.look_at_from_position(centre + away, centre)
		# Fit the box's corners as seen by the camera, so the model fills the picture.
		var half := 0.01
		for i in 8:
			var p := camera.global_transform.affine_inverse() * box.get_endpoint(i)
			half = maxf(half, maxf(absf(p.x), absf(p.y)))
		camera.size = half * 2.04
		for i in 4:
			await process_frame
		view.get_texture().get_image().save_png(shot.out)
		print("SHOT ", jobs.size / camera.size, " ", shot.out)
		model.queue_free()
	quit()
