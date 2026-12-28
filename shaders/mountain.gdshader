shader_type spatial;

void fragment() {
	// Keep snow concentrated on the summits, with exposed rock on steep faces.
	float snow = smoothstep(0.56, 0.63, UV.y + 0.22 * (COLOR.a - 0.5));
	vec3 face = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	NORMAL = normalize(mix(NORMAL, face * sign(dot(face, NORMAL)), 0.65));
	vec3 ivory = mix(vec3(0.21, 0.2, 0.19), vec3(0.67, 0.61, 0.49), UV.x);
	ALBEDO = mix(COLOR.rgb, ivory, snow) * (0.8 + 0.35 * COLOR.a);
	ROUGHNESS = 0.95;
}
