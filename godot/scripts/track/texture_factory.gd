class_name TextureFactory
## Runtime texture factory (noise, checker, stripes...) - no assets needed.
## Port of TextureFactory.cs.

static func std_mat(color: Color, roughness := 0.85, metallic := 0.0,
		map: Texture2D = null, vertex_colors := false) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	if map != null:
		m.albedo_texture = map
	m.roughness = roughness
	m.metallic = metallic
	if vertex_colors:
		m.vertex_color_use_as_albedo = true
	return m


static func unlit_mat(color: Color, map: Texture2D = null) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = color
	if map != null:
		m.albedo_texture = map
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	return m


static func _noise_image(size: int, base_col: Color, speckles: Array,
		speckle_count: int, seed_v: int) -> Image:
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_v
	var img := Image.create_empty(size, size, false, Image.FORMAT_RGBA8)
	img.fill(base_col)
	for _i in speckle_count:
		var cx := rng.randi_range(0, size - 1)
		var cy := rng.randi_range(0, size - 1)
		var r := rng.randi_range(1, 3)
		var c: Color = speckles[rng.randi_range(0, speckles.size() - 1)]
		for y in range(-r, r + 1):
			for x in range(-r, r + 1):
				var xx := (cx + x + size) % size
				var yy := (cy + y + size) % size
				img.set_pixel(xx, yy, base_col.lerp(c, 0.5))
	return img


static func noise_texture(size: int, base_col: Color, speckles: Array,
		speckle_count: int, seed_v := 1) -> ImageTexture:
	return ImageTexture.create_from_image(_noise_image(size, base_col, speckles, speckle_count, seed_v))


static func asphalt_texture() -> ImageTexture:
	var s := 256
	var img := _noise_image(s, Color(0.16, 0.16, 0.17),
		[Color(0.24, 0.24, 0.25), Color(0.10, 0.10, 0.11), Color(0.20, 0.19, 0.17)], 2600, 7)
	# white edge lines + darker rubbered centre groove, drawn across U
	# (0..1 = across track)
	for y in s:
		for x in s:
			var u := x / float(s)
			var c := img.get_pixel(x, y)
			if u < 0.035 or u > 0.965:
				c = Color(0.92, 0.92, 0.90)
			elif u > 0.30 and u < 0.70:
				c = c.lerp(Color(0.07, 0.07, 0.08), 0.55)
			img.set_pixel(x, y, c)
	return ImageTexture.create_from_image(img)


static func checker_texture(squares := 8) -> ImageTexture:
	var s := 128
	var img := Image.create_empty(s, s, false, Image.FORMAT_RGBA8)
	var cell := s / squares
	for y in s:
		for x in s:
			var black := ((x / cell) + (y / cell)) % 2 == 0
			img.set_pixel(x, y, Color.BLACK if black else Color.WHITE)
	return ImageTexture.create_from_image(img)


static func crowd_texture(seed_v := 3) -> ImageTexture:
	var w := 256
	var h := 128
	var rng := RandomNumberGenerator.new()
	rng.seed = seed_v
	var palette: Array[Color] = [
		Color(0.9, 0.9, 0.9), Color(0.8, 0.2, 0.2), Color(0.2, 0.3, 0.8),
		Color(0.95, 0.75, 0.2), Color(0.3, 0.7, 0.3), Color(0.9, 0.6, 0.3),
	]
	var img := Image.create_empty(w, h, false, Image.FORMAT_RGBA8)
	for y in h:
		for x in w:
			img.set_pixel(x, y, palette[rng.randi_range(0, palette.size() - 1)])
	return ImageTexture.create_from_image(img)


static func camo_texture() -> ImageTexture:
	var s := 256
	var img := Image.create_empty(s, s, false, Image.FORMAT_RGBA8)
	var grays: Array[Color] = [
		Color(0.13, 0.13, 0.14), Color(0.22, 0.22, 0.24),
		Color(0.30, 0.31, 0.33), Color(0.08, 0.08, 0.09),
	]
	img.fill(grays[0])
	var rng := RandomNumberGenerator.new()
	rng.seed = 42
	for _b in 90:
		var cx := rng.randi_range(0, s - 1)
		var cy := rng.randi_range(0, s - 1)
		var r := rng.randi_range(8, 34)
		var c: Color = grays[rng.randi_range(0, grays.size() - 1)]
		for y in range(-r, r + 1):
			for x in range(-r, r + 1):
				var d := (x * x + y * y) / float(r * r)
				if d < 1.0 and rng.randf() > d * 0.55:
					var xx := (cx + x + s) % s
					var yy := (cy + y + s) % s
					img.set_pixel(xx, yy, c)
	return ImageTexture.create_from_image(img)
