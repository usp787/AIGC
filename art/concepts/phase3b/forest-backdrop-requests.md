# Phase 3B/3C painted forest backdrop requests

Standalone prompts for the manual copy-paste Gemini image generation workflow, targeting the painted-depth look recommended in [rendering-study.md](../../../docs/rendering-study.md) (bottom panel: stylized 3D characters on a 3D road/ledge with hand-painted layered distance backdrops behind the mist in `ForestEncounter.unity`).

## Where to save outputs

Save generated images in the local Git-ignored folder `scratch/art-demo/forest-backdrop/`:

- `f1-far-ridges.png` — Far moonlit sky, layered mountain ridges and distant mist horizon (opaque, placed at Z ≈ 65–85 behind the 3D mid-pines).
- `f2-mid-pines.png` — Mid-distance painterly pine trees and wispy foliage silhouette strip on a flat pure-white background (alpha extracted locally, placed at Z ≈ 24–32 between `MistMid` and `MistFar` for parallax).
- `f3-road-dirt.png` — Optional seamless top-down painted forest dirt road swatch for the walkable road surface.

Keep the original resolution (do not upscale). Note the Gemini model version and date when saving so we can record provenance in [docs/asset-manifest.md](../../../docs/asset-manifest.md) before importing selected takes into `game/Assets/_Project/Forest/`.

## F1 — Far sky & misty mountain ridges (start here)

```text
Hand-painted 2.5D side-scrolling game background layer: distant moonlit evergreen mountain valley shrouded in cool mist. Strictly side-on orthographic horizon view with zero perspective distortion and no road or ground plane in the foreground.

Composition: wide 16:9 panoramic landscape at the highest available resolution (at least 2560x1440). Horizontal layers only, calm and balanced from left edge to right edge so it pans smoothly behind a side-scrolling game camera. Top third: deep overcast moonlit slate-indigo night sky (#263345) with very soft painterly clouds and subtle cool diagonal moonlight shafts filtering down from upper left. Middle band: three softly receding mountain ridges and distant pine tree-line silhouettes fading progressively into atmospheric blue-grey fog. Lower third (where foreground game characters will fight): a calm, luminous pale cool-grey mist band (#7E94A2 to #92A8B4) with low visual contrast and gentle distant pine bases, keeping a clean bright-mid opening so dark characters and white arrows read clearly in front of it.

Style: hand-painted gouache and matte mineral-tempera illustration, visible soft brushwork, stylized simplified pine clusters and mountain shapes, subtle atmospheric depth, quiet moody northern forest palette (slate navy, pine teal, cool mist grey, faint silver moonlight). Inspired by stylized 2.5D fantasy side-scrollers.

Avoid: any characters, creatures, roads, paths, platforms, foreground tree trunks, rocks in the foreground, lanterns, buildings, bright high-contrast details in the lower half, sharp photorealistic textures, pixel art, lens flare, borders, frames, text, watermarks, or logos.
```

## F2 — Mid-distance misty pine silhouettes (for parallax layer)

```text
2D game parallax layer asset: a wide horizontal row of stylized hand-painted northern pine trees and wispy evergreen branches for a misty forest side-scroller, isolated cleanly on a completely flat, solid pure white (#FFFFFF) background for easy cutout.

Composition: wide 16:9 landscape at the highest available resolution. A varied horizontal treeline spanning all the way from the left edge to the right edge, leaving clean breathing space between groups of tall slender trunks and soft layered evergreen canopies. Trunk bases extend cleanly down to the bottom edge of the image; upper branches vary in height with soft open gaps showing the pure white background through the needles. Strictly side-on view, no perspective tilt, no ground line, no bushes cluttering the bottom edge, no shadows cast onto the white backdrop.

Style: hand-painted gouache brushwork, soft stylized evergreen foliage clusters, muted deep pine-teal and slate-charcoal values (#1E2E2B to #334849) with gentle cool moonlight rim touches on the upper-left edges of branches. Clean crisp outer silhouettes against the pure white background, no glowing aura, no hazy fog gradient bleeding onto the white background.

Avoid: any sky gradient, fog or mist behind the trees, ground, grass, rocks, characters, lanterns, foreground close-up trunks, drop shadows on the background, grey or off-white background, borders, frames, text, watermarks, or logos.
```

## F3 — Seamless painted forest road dirt (optional ground swatch)

```text
Seamless tileable 2D game texture swatch: hand-painted packed forest dirt road surface viewed strictly straight down from above (orthographic top-down, zero perspective).

Composition: square 1:1 format at the highest available resolution, completely seamless on all four edges (left matches right, top matches bottom) with uniform scale and no obvious repeating focal landmarks. Compacted dark warm-earth soil (#5A4634 to #3E3024) with subtle painterly brushstrokes, scattered tiny muted pebbles, faint fallen pine needles and occasional soft patches of dark forest moss.

Style: hand-painted stylized gouache and matte tempera game texture, low-to-medium contrast so characters and ground shadows read clearly on top of it, even diffuse ambient lighting with no directional cast shadows and no specular highlights.

Avoid: large rocks, puddles, bright leaves, footprints, wheel ruts, heavy dark cracks, strong directional shadows, photorealistic noise, vignette, borders, text, or watermarks.
```
