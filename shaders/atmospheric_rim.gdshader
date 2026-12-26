shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, fog_disabled, shadows_disabled;

uniform float strength : hint_range(0.0, 1.0) = 1.0;

void fragment() {
	// The orthographic camera looks along a constant axis in view space.
	float facing = clamp(NORMAL.z, 0.0, 1.0);
	float rim = pow(smoothstep(0.0, 0.32, facing), 3.0) * (1.0 - smoothstep(0.32, 0.5, facing));
	ALBEDO = vec3(0.09, 0.42, 0.94);
	ALPHA = strength * rim * 0.42;
}
