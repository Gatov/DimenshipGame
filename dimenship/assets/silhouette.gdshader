shader_type canvas_item;

// A projection panel's pictures: dark silhouettes against their own backlight, with luminous rims.
//
// The artwork is grayscale on purpose, so no colour lives in an SVG. Its luminance picks between
// `shade` (black) and `tint` (white), and its alpha is kept, so a figure's black mass reads as a
// dark shape and a white backlight or rim as projected light. Both colours arrive as uniforms from
// ShellPalette, which stays the single source of truth for colour. projection.gdshader could not
// do this: it keeps only the alpha, and a filled silhouette would become a solid block of light.
// Bright pixels also cast the same soft halo that shader draws, so the rims glow and the masses
// do not.

uniform vec4 tint : source_color = vec4(1.0);
uniform vec4 shade : source_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform float halo_px : hint_range(0.0, 8.0) = 3.0;
uniform float halo_strength : hint_range(0.0, 1.0) = 0.35;

void fragment() {
	vec4 art = texture(TEXTURE, UV);
	float halo = 0.0;

	for (int i = 0; i < 12; i++) {
		float angle = float(i) * 0.5235988;
		vec2 offset = vec2(cos(angle), sin(angle)) * halo_px * TEXTURE_PIXEL_SIZE;
		vec4 far = texture(TEXTURE, UV + offset);
		vec4 near = texture(TEXTURE, UV + offset * 0.5);
		halo += far.r * far.a + near.r * near.a;
	}

	halo = halo / 24.0 * halo_strength;
	vec3 body = mix(shade.rgb, tint.rgb, art.r);
	float alpha = art.a + halo * (1.0 - art.a);
	vec3 colour = alpha > 0.0 ? (body * art.a + tint.rgb * halo * (1.0 - art.a)) / alpha : body;
	COLOR = vec4(colour, alpha * tint.a);
}
