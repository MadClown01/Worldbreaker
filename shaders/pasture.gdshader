shader_type spatial;

uniform vec4 tint : source_color;
uniform bool highlighted;
// Grass stores XYZ centres. Pines store planar XY centres and projected length in Z.
// Both store inverse squared radius in W.
uniform vec4 shadows[84];
uniform int shadow_count = 0;
uniform vec3 shadow_axis = vec3(0.0);
uniform vec3 shadow_across = vec3(0.0);
varying vec3 position;
varying vec3 field;

void vertex() {
	position = VERTEX;
	if (shadow_axis != vec3(0.0)) {
		position.xy = vec2(dot(VERTEX, shadow_axis), dot(VERTEX, shadow_across));
	}
	// All ground meshes use planet coordinates, independent of face orientation.
	field = vec3(VERTEX.x + VERTEX.z * 0.35, VERTEX.z - VERTEX.x * 0.35, VERTEX.y);
}

float hash(vec2 p) {
	vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float noise2d(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = smoothstep(vec2(0.0), vec2(1.0), fract(p));
	return mix(mix(hash(cell), hash(cell + vec2(1, 0)), f.x),
		mix(hash(cell + vec2(0, 1)), hash(cell + vec2(1, 1)), f.x), f.y);
}

float ground_noise(vec3 p) {
	vec2 step_offset = vec2(37.0, 17.0);
	vec2 slice = p.xy + floor(p.z) * step_offset;
	return mix(noise2d(slice), noise2d(slice + step_offset), smoothstep(0.0, 1.0, fract(p.z)));
}

float forest_shade(vec2 point) {
	float canopy = 0.0;
	float cast = 0.0;
	for (int i = 0; i < shadow_count; i++) {
		vec4 tree = shadows[i];
		vec2 delta = point - tree.xy;
		float cover = max(0.0, 1.0 - dot(delta, delta) * tree.w * 0.32);
		canopy += cover * cover;
		// Taper from the broad lower branches towards the projected treetop.
		float along = clamp(delta.x / max(tree.z, 0.001), 0.0, 1.0);
		delta.x -= along * tree.z;
		float width = 0.95 - 0.82 * along;
		cast = max(cast, 1.0 - smoothstep(0.15, 1.0, dot(delta, delta) * tree.w / (width * width)));
	}
	return (1.0 - 0.72 * cast) / (1.0 + 1.45 * canopy);
}

void fragment() {
	float meadow = ground_noise(field * vec3(1.6, 3.2, 2.4));
	vec3 brush = field + vec3(0.0, meadow * 0.075, 0.0);
	float streaks = ground_noise(brush * vec3(7.0, 36.0, 18.0));
	float grain = ground_noise(brush * vec3(21.0, 118.0, 59.0));
	float detail = (grain - 0.5) * (1.0 - smoothstep(0.5, 1.6, fwidth(brush.y) * 118.0));
	float straw = smoothstep(0.48, 0.98, meadow * 0.75 + streaks * 0.25 + detail * 0.25);
	vec3 grass = tint.rgb;
	if (!highlighted) {
		// UV interpolates snow and dune coverage from the centre to shared corners.
		float drift = (meadow - 0.5) * 0.65 + (streaks - 0.5) * 0.28 + detail * 0.15;
		float sand = smoothstep(0.08, 0.92, UV.y + drift * UV.y * (1.0 - UV.y) * 3.0);
		float snow = smoothstep(0.34, 0.56, UV.x + drift * min(1.0, UV.x * 5.0));
		grass = mix(COLOR.rgb, vec3(0.40, 0.31, 0.13), straw * 0.35 * (1.0 - sand));
		grass = mix(grass, vec3(0.32, 0.39, 0.44), snow);
		// Offset the sunlit slope from the narrow lee shadow of each dune.
		float phase = brush.y * 17.0 + field.z * 8.0 + 1.8 * sin(field.x * 2.8) + meadow * 3.0;
		float dunes = sin(phase) - 0.45 * sin(phase * 2.0);
		grass *= 1.0 + dunes * 0.14 * sand;
	}
	float light;
	if (shadow_axis != vec3(0.0)) {
		light = forest_shade(position.xy);
	} else {
		float shade = 0.0;
		for (int i = 0; i < shadow_count; i++) {
			vec3 delta = position - shadows[i].xyz;
			shade = max(shade, 1.0 - dot(delta, delta) * shadows[i].w);
		}
		light = 1.0 - 0.6 * shade * shade;
	}
	ALBEDO = grass * (0.75 + meadow * 0.30 + streaks * 0.20 + detail * 0.48) * light;
	ROUGHNESS = 0.95;
}
