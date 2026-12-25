// Rubber left on the ground, on a flat strip: UV.x goes across it, UV.y along it.
shader_type spatial;
render_mode depth_draw_never, specular_disabled;

uniform vec3 color : source_color = vec3(0.07);
uniform float strength : hint_range(0.0, 1.0) = 0.9;	// how dark it is at most
uniform float strip_length = 1.0;	// meters
uniform float fade : hint_range(0.0, 1.0) = 0.0;	// 1 = gone

float random(vec2 cell) {
	return fract(sin(dot(cell, vec2(12.9898, 78.233))) * 43758.5453);
}

float noise(vec2 p) {
	vec2 cell = floor(p), part = smoothstep(0.0, 1.0, fract(p));
	return mix(
		mix(random(cell), random(cell + vec2(1.0, 0.0)), part.x),
		mix(random(cell + vec2(0.0, 1.0)), random(cell + vec2(1.0, 1.0)), part.x), part.y);
}

void fragment() {
	float along = UV.y * strip_length;
	// Long thin streaks, with a ragged edge
	float streaks = noise(vec2(UV.x * 9.0, along * 5.0));
	float from_edge = 0.5 - abs(UV.x - 0.5);
	float edge = smoothstep(0.0, 0.15, from_edge - 0.10 * noise(vec2(step(0.5, UV.x) * 7.0, along * 25.0)));
	// The tire takes a few centimeters to heat up
	float start = smoothstep(0.0, 0.20, along);

	ALBEDO = color;
	ROUGHNESS = 1.0;
	ALPHA = strength * mix(0.6, 1.0, streaks) * edge * start * (1.0 - fade);
}
