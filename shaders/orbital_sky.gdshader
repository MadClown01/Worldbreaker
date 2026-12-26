shader_type sky;
render_mode disable_fog;

uniform float atmosphere : hint_range(0.0, 1.0);

vec3 hash_cell(vec3 cell) {
	vec3 p = fract(cell * vec3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yxz + 33.33);
	return fract((p.xxy + p.yxx) * p.zyx);
}

float stars(vec3 direction) {
	// Place a point inside each 3D cell intersected by the viewing sphere.
	vec3 grid = direction * 38.0;
	vec3 random = hash_cell(floor(grid));
	vec3 offset = fract(grid) - mix(vec3(0.16), vec3(0.84), random);
	float brightness = fract(dot(random, vec3(9.7, 5.3, 7.1)));
	float radius = mix(0.043, 0.095, brightness * brightness);
	return (1.0 - smoothstep(0.0, radius, length(offset))) * (0.18 + brightness);
}

void sky() {
	vec3 space = vec3(0.0016, 0.003, 0.008);
	vec3 air = mix(vec3(0.065, 0.14, 0.245), vec3(0.15, 0.27, 0.39), SCREEN_UV.y);
	COLOR = mix(space, air, atmosphere * atmosphere);
	if (!AT_CUBEMAP_PASS && atmosphere < 0.65) {
		float visibility = 1.0 - smoothstep(0.0, 0.65, atmosphere);
		COLOR += vec3(0.81, 0.9, 1.0) * stars(EYEDIR) * visibility;
	}
}
