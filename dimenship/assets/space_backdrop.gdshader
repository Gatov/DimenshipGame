shader_type canvas_item;

// The start screen's backdrop: the shell's nebula drifting very slowly, three depths of stars over
// it, and now and then a dimensional-shift ripple that bends both as it passes
// (docs/superpowers/specs/2026-12-14-start-screen-design.md, Decision 3).
//
// Nothing here keeps time. `elapsed` and the pan and ripple uniforms are set every frame by
// SpaceBackdrop from Dimenship.Shell's BackdropMotion over the frame clock, so a still frame is
// elapsed held at zero (reduce motion) and a --write-movie run draws what a live one does. TIME is
// not read, for the same reason the reveals do not read the wall clock.
//
// Colours arrive as uniforms from ShellPalette; the defaults below are only what the editor shows.

uniform sampler2D nebula : filter_linear_mipmap, source_color;
uniform float nebula_shown = 1.0;
// The nebula's pan, 0..1 of its overhang on each axis; 0.5 is centred.
uniform vec2 drift = vec2(0.5);
// How much larger than "covered" the nebula is drawn, which is the overhang the pan travels.
uniform float overscan = 1.12;
// The part of the image the sky is cut from, as (left, top, right, bottom) in 0..1. The shipped
// image carries a mark in its bottom-right corner that is not part of the sky; the window leaves it
// out rather than the image being edited.
uniform vec4 window = vec4(0.0, 0.0, 1.0, 1.0);
uniform vec4 floor_colour : source_color = vec4(0.04, 0.05, 0.06, 1.0);
uniform vec4 scrim : source_color = vec4(0.04, 0.05, 0.06, 0.65);
uniform vec4 star_colour : source_color = vec4(0.84, 0.89, 0.93, 1.0);
uniform vec4 star_tint : source_color = vec4(0.61, 0.90, 0.95, 1.0);
uniform vec4 ripple_colour : source_color = vec4(0.61, 0.90, 0.95, 1.0);
// Seconds of frame time, for the twinkle.
uniform float elapsed = 0.0;
// 0..1 through the ripple under way, or below 0 when there is none.
uniform float ripple_progress = -1.0;
// The ripple's origin, 0..1 of the window.
uniform vec2 ripple_origin = vec2(0.2, 0.25);

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

// One star per cell at most, `density` of the cells lit. Returns the star's light and, in `.y`, how
// far it leans toward the tint.
vec2 star_layer(vec2 px, float cell, float density, float size, float brightness, float seed) {
	vec2 id = floor(px / cell);
	if (hash(id + seed) > density) {
		return vec2(0.0);
	}

	vec2 at = (vec2(hash(id + seed + 1.7), hash(id + seed + 7.3)) * 0.8 + 0.1) * cell;
	float d = length(px - id * cell - at);
	float core = smoothstep(size, 0.0, d);
	float halo = smoothstep(size * 4.0, 0.0, d) * 0.12;

	// Most stars breathe slowly and gently; one in twelve flickers, sharp and quick.
	float rate = 0.4 + 1.6 * hash(id + seed + 3.1);
	float phase = 6.2832 * hash(id + seed + 9.4);
	float wave = sin(elapsed * rate + phase);
	float twinkle = hash(id + seed + 5.9) > 0.92
		? 0.35 + 0.65 * pow(abs(sin(elapsed * rate * 2.6 + phase)), 6.0)
		: 0.78 + 0.22 * wave;

	float level = brightness * (0.35 + 0.65 * hash(id + seed + 2.2)) * twinkle;
	return vec2((core + halo) * level, hash(id + seed + 4.4));
}

void fragment() {
	vec2 view = 1.0 / SCREEN_PIXEL_SIZE;
	vec2 px = UV * view;

	// The ripple: a ring from its origin out past the far corner, bending everything at its front
	// toward and away from the origin, as light through a lens. It weakens as it spreads.
	float glint = 0.0;
	vec2 bent = px;
	if (ripple_progress >= 0.0) {
		vec2 origin = ripple_origin * view;
		vec2 far = max(origin, view - origin);
		float radius = ripple_progress * length(far) * 1.05;
		float width = 40.0 + 60.0 * ripple_progress;
		float strength = pow(1.0 - ripple_progress, 1.2) * smoothstep(0.0, 0.06, ripple_progress);
		vec2 out_dir = px - origin;
		float d = length(out_dir);
		// x is 0 at the front, negative behind it (toward the origin), positive ahead of it.
		float x = (d - radius) / width;
		vec2 dir = d > 0.001 ? out_dir / d : vec2(0.0);

		// The refraction band trails the front: the sky behind it is pulled toward the origin and
		// let go, one swell of the lens. Ahead of the front nothing has arrived yet.
		float band = x < 0.0 ? exp(-x * x * 0.8) : exp(-x * x * 12.0);
		bent = px - dir * sin(clamp(-x, 0.0, 3.1416)) * band * strength * 28.0;

		// The front itself: a thin line of projection light.
		glint = exp(-x * x * 18.0) * strength;
	}

	// The nebula, covering the window with an overhang the pan travels across, under the shell's
	// scrim so the menu reads against it as the base graph does.
	vec2 source = vec2(textureSize(nebula, 0)) * (window.zw - window.xy);
	float cover = max(view.x / source.x, view.y / source.y) * overscan;
	vec2 drawn = source * cover;
	vec2 overhang = drawn - view;
	vec2 uv = window.xy + (bent + overhang * drift) / drawn * (window.zw - window.xy);
	vec3 colour = mix(texture(nebula, uv).rgb, scrim.rgb, scrim.a);
	colour = mix(floor_colour.rgb, colour, nebula_shown);

	// Three depths of stars, the near ones moving more with the pan: a slight parallax, no more.
	vec2 sway = (drift - 0.5) * overhang;
	vec2 far_layer = star_layer(bent + sway * 0.15, 46.0, 0.40, 0.9, 0.55, 11.0);
	vec2 mid_layer = star_layer(bent + sway * 0.35, 97.0, 0.35, 1.3, 0.80, 23.0);
	vec2 near_layer = star_layer(bent + sway * 0.60, 211.0, 0.30, 1.9, 1.00, 37.0);

	colour += mix(star_colour.rgb, star_tint.rgb, step(0.75, far_layer.y)) * far_layer.x;
	colour += mix(star_colour.rgb, star_tint.rgb, step(0.75, mid_layer.y)) * mid_layer.x;
	colour += mix(star_colour.rgb, star_tint.rgb, step(0.70, near_layer.y)) * near_layer.x;

	// The ripple's front catches a little of the projection light.
	colour += ripple_colour.rgb * glint * 0.22;

	COLOR = vec4(colour, 1.0);
}
