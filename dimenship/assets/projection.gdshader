shader_type canvas_item;

// Line art, a bot's frame and the mission scenes alike, drawn as a laser projection on dark glass.
//
// The artwork is white line work; this shader replaces its colour with `tint` and adds a soft halo
// sampled from the alpha around each pixel. The colour arrives as a uniform from
// ShellPalette.Projection, so the palette stays the single source of truth for colour. The glow
// belongs to the drawing only — no text is drawn through this material, so text stays sharp.
// A SubViewport with engine glow was rejected: its bloom would reach the text and the boxes too.
//
// A drawing comes up off the projector by a scan (Dimenship.Shell's ScanReveal): nothing above
// `scan_row` is drawn, and a line under it is hotter the nearer it is, cold `scan_tail` below. The heat
// falls evenly along the tail: squared, it was gone a third of the way down and only the row read as hot. Both are
// canvas pixels and not shares of the texture, so a turned glyph on a stage is cut and lit by the same
// row as the artwork it stands on. At rest the row is far above everything and the heat is nothing.

uniform vec4 tint : source_color = vec4(1.0);
uniform float halo_px : hint_range(0.0, 8.0) = 3.0;
uniform float halo_strength : hint_range(0.0, 1.0) = 0.35;
uniform float scan_row = -1000000.0;
uniform float scan_tail = 1.0;
uniform float scan_heat : hint_range(0.0, 1.0) = 0.0;
uniform vec4 hot : source_color = vec4(1.0);

varying float down;

void vertex() {
	down = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).y;
}

void fragment() {
	float line = texture(TEXTURE, UV).a;
	float halo = 0.0;

	// Twelve directions at two radii: enough for a halo with no visible spokes around 1-2px
	// strokes, and 24 fetches on a texture that is mostly transparent.
	for (int i = 0; i < 12; i++) {
		float angle = float(i) * 0.5235988;
		vec2 offset = vec2(cos(angle), sin(angle)) * halo_px * TEXTURE_PIXEL_SIZE;
		halo += texture(TEXTURE, UV + offset).a;
		halo += texture(TEXTURE, UV + offset * 0.5).a;
	}

	halo /= 24.0;
	float lit = max(line, halo * halo_strength);
	vec3 colour = tint.rgb;

	float age = clamp((down - scan_row) / max(scan_tail, 1.0), 0.0, 1.0);
	float heat = scan_heat * (1.0 - age);

	if (heat > 0.001) {
		// Hot, a line throws light farther than the halo it keeps.
		float bloom = 0.0;

		for (int i = 0; i < 12; i++) {
			float angle = (float(i) + 0.5) * 0.5235988;
			vec2 offset = vec2(cos(angle), sin(angle)) * halo_px * 2.5 * TEXTURE_PIXEL_SIZE;
			bloom += texture(TEXTURE, UV + offset).a;
			bloom += texture(TEXTURE, UV + offset * 0.6).a;
		}

		lit = min(1.0, lit + bloom / 24.0 * heat);
		colour = mix(colour, hot.rgb, min(1.0, heat * 2.0));
	}

	COLOR = vec4(colour, lit * tint.a * step(scan_row, down));
}
