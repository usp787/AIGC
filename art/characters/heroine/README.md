# Phase 3D · Playable heroine (Princess on the road)

Editable 3D character source, UV texture pipeline and provenance record for the playable female protagonist introduced in Phase 3D, based on the right-hand woman in [Plate C](../../concepts/royal-incognito/c-first-rustle.png).

## Files

| Path | Role |
| --- | --- |
| `art/characters/heroine/heroine.blend` | Editable Blender 5.3.1 source with articulated joints, non-overlapping UVs and five material slots |
| [phase3d_heroine.py](../../blender/phase3d_heroine.py) | Reproducible Blender generator exporting `heroine.blend` and `game/Assets/_Project/Forest/Heroine/Models/Heroine.fbx` |
| [build_heroine_textures.py](../../../tools/pipeline/build_heroine_textures.py) | Offline Blender/NumPy texture pipeline processing T01–T03 and painting five 1024×1024 sRGB Albedo + Linear Normal map pairs |
| `game/Assets/_Project/Forest/Heroine/` | Unity runtime assets (`Models/Heroine.fbx`, `Textures/`, `Materials/`, `HeroineSurface.shader`, `Heroine.prefab`) |
| [ai-sculpt/](ai-sculpt/README.md) | AI-sculpted, skinned look generated from H01 (Hunyuan3D-2mv and Hunyuan3D-2, 2026-12-21), the default in-game look. The runtime copy is in `Forest/Heroine/Sculpt/`. |
| `game/Assets/_Project/Scenes/ForestHeroine.unity` | Editable heroine playtest scene seeded once from `ForestAstra.unity` |

## Design and rig summary

- **Visual target**: Right-hand lunging woman from [c-first-rustle.png](../../concepts/royal-incognito/c-first-rustle.png) — boyish tailored warm smoke-ivory diamond-quilted sleeveless fencing jacket with low open stand collar, diagonal offset five-toggle front placket and short flaring split hip panels (oatmeal linen underside); dark charcoal-umber fitted long sleeves and traveling trousers; tall worn charcoal-brown flat cuffed boots; brown leather waist belt with compact antique brass rectangular buckle and right-hip envelope pouch; **right-hand worn brown leather fencing glove and bare left hand**; weathered dark russet-red wool shoulder mantle with **muted cream/slate-blue/terracotta vertical woven striped inner lining**; bare head (no hat, helmet or mask) with sculpted female profile, grey-green eyes, decisive dark auburn brows, loose copper-auburn forelocks and a high tousled ponytail tied with a dark leather cord; light gently curved fullered steel saber with compact antique brass D-guard knuckle bow.
- **Skeleton compatibility**: Shares core joint names, heights, +X facing, -Z camera side, identity rest rotations and `Y = 0` foot plane with `phase3b_opus_common.py` (`Hips` at 0.92 m, `Thigh/Shin/Boot.L/R`, `CoatTail.Front/Back`, `Spine`, `Neck`, `Head`, `Headwear` as the crown hair cap, `UpperArm/Forearm/Hand.L/R`, `Saber`, `Saber.Tip`), fitting inside the 0.8 × 1.64 gameplay capsule.
- **Heroine-specific joints**: `Mantle.Back` → `Mantle.Tail` (dual-face cloth slabs: outer UV-mapped to T02 wool, inner UV-mapped to T03 striped lining) and `Ponytail` → `Ponytail.Tip` (multi-lock high wavy ponytail).
- **Triangle budget**: ~8,782 triangles (comparable to Knight 8,186 and Duelist 7,636).

## Generation and texture provenance

- **Generation date**: 2026-12-20
- **Workflow**: Manual Gemini Web image generation by the user from copy-ready prompts drafted by Antigravity. No automated image tool, API or external upload was executed by the agent.
- **Reported model**: Gemini Web image generator (exact build string not exposed in downloaded JPEG metadata; recorded honestly as unknown).
- **Raw takes** (preserved untouched in Git-ignored `scratch/art-demo/phase3d-heroine/incoming/`):
  - `H01` — `Gemini_Generated_Image_d54c3a82586a6bb2.jpeg` (16:9 turnaround: front, right profile, back + separate saber; input reference: `c-first-rustle.png`, right-hand woman only; viewed for proportions and details only, never imported into Unity).
  - `H02` — `Gemini_Generated_Image_a08ccff6b27df1b4.jpeg` (16:9 2×2 callout: front portrait, right profile & ponytail tie, front torso toggles/pouch, back mantle reverse; input reference: `c-first-rustle.png`, right-hand woman only; viewed for reference only, never imported into Unity).
  - `T01` — `Gemini_Generated_Image_5f2f091392c1ba9b.jpeg` (2048×2048 1:1 seamless ivory diamond-quilt fabric; text-only, no image input; processed offline into `HeroineQuilt_{Albedo,Normal}.png` with painted offset placket, toggles, stitching and oatmeal lining).
  - `T02` — `Gemini_Generated_Image_5888605f5e47ae76.jpeg` (2048×2048 1:1 seamless weathered russet wool; text-only, no image input; processed offline into the outer UV half of `HeroineMantle_{Albedo,Normal}.png`).
  - `T03` — `Gemini_Generated_Image_864c8df78e111986.jpeg` (2048×2048 1:1 seamless muted vertical striped lining; text-only, no image input; processed offline into the inner UV half of `HeroineMantle_{Albedo,Normal}.png`).
- **Locally authored UV textures** (no AI image pixels): `HeroineHeadHair_{Albedo,Normal}.png` (painted face, eyes, brows, lips, freckles, neck, bare hand, auburn-copper hair strands and leather tie), `HeroineClothLeather_{Albedo,Normal}.png` (charcoal twill sleeves/trousers, worn boots/cuffs, belt, V-flap pouch and sword glove) and `HeroineMetal_{Albedo,Normal}.png` (fullered steel blade, antique brass and ribbed leather grip).
- **Exact final prompts**: Preserved in Git-ignored `scratch/art-demo/phase3d-heroine/prompts/01-H01-heroine-turnaround.txt` through `05-T03-striped-lining.txt` and reproduced below.
- **Rights and reuse limits**: `HeroineQuilt` and `HeroineMantle` derive from Gemini-generated seamless fabric swatches and are visible in the player. Review service terms and storefront AI disclosure requirements before any public distribution.

## Exact final prompts

### H01 (16:9, reference: `art/concepts/royal-incognito/c-first-rustle.png` right-hand woman)

```text
Production 3D character modeling orthographic turnaround sheet for ONE female protagonist only — based STRICTLY on the young woman lunging on the RIGHT side of the attached reference painting (completely ignore and omit the man on the left). Landscape 16:9 widescreen format.

Layout: Show THREE full-body orthographic views of the exact same woman standing side by side at identical scale on a single shared flat horizontal ground baseline: (1) straight-on Front view on the left, (2) exact Right-facing 90-degree side profile view in the center, and (3) straight-on Back view on the right; plus (4) a separate isolated straight side-elevation view of her saber placed cleanly on the far right edge with generous margin. All three figure views must have identical total height (filling about 85% of frame height) with strictly aligned crown of head, eyes, chin, shoulders, waist belt, hip hem, knees, boot cuffs, and boot soles on the shared baseline. Clean symmetrical relaxed A-pose: arms extended downward at about 35 degrees away from the torso, fingers relaxed and empty (not holding the sword), feet shoulder-width apart and flat on the ground, head level looking straight ahead.

Character & Face: Distinctly individual young woman around 22 years old, lean athletic fencer build, boyish noble bearing without glamour or doll-like features. Clear fine-boned face and expressive profile, decisive dark auburn eyebrows, refined straight nose, grey-green eyes, calm determined expression. Completely bare head — no hat, no helmet, no mask, no crown, no jewelry. Unruly rich dark auburn-chestnut hair with sunlit copper-auburn loose forelock strands framing the cheek and temple, gathered into a high tousled ponytail tied with a plain dark leather cord at the upper-back crown, flowing into a few large separated wavy locks resting neatly behind her head and upper back so the collar and shoulders remain readable.

Costume (exact match to the right-hand woman in the reference):
- Fitted warm smoke-ivory diamond-quilted sleeveless fencing jacket (gambeson vest) with a low open standing band collar, a subtle diagonal offset front fastening seam with tiny plain dark toggles/buttons, a narrow tailored waist, and short flaring split hip panels (center-front split, side splits, back vent) edged with clean dark stitching and showing plain warm oatmeal-tan lining underneath.
- Dark charcoal-umber fitted long undersleeves emerging from the sleeveless quilted armholes.
- Asymmetric hands: a plain worn dark brown leather fencing glove with a short forearm cuff on her RIGHT sword hand ONLY, and a BARE skin LEFT hand with no glove.
- Weathered dark russet-red wool shoulder mantle draped over her shoulders and upper back, fastened simply at the collar, falling diagonally as a mid-length asymmetrical mantle behind her shoulders — in the turnaround pose keep the mantle resting naturally and compactly behind the back/shoulders so the fitted waist, hip panels, and right-side belt pouch stay clearly visible, with a small corner edge showing the muted vertical woven striped inner lining (warm oatmeal-cream, dusty slate-blue/grey, and faded rust stripes).
- One plain worn dark brown leather waist belt with a compact antique brass rectangular buckle at the front, and one small plain brown leather rectangular envelope pouch hanging on the right hip.
- Dark charcoal-brown fitted traveling trousers tucked into tall worn dark brown-charcoal flat leather boots reaching just below the knee with subtle folded top cuffs, practical low flat heels, and light road wear.
- Separate saber on the far right: slender gently curved single-edged steel blade, compact antique brass D-guard knuckle bow with small oval guard disc, dark leather-wrapped grip. No scabbard clutter, no heraldry, no filigree, no gold trim, no heavy armor, no high heels.

Style & Lighting: Hand-painted semi-realistic early modern European fantasy RPG concept art, delicate watercolor and opaque gouache brushwork with crisp economical dark ink outlines, clear readable fabric weights and color shapes. Completely flat, solid neutral light warm-grey studio background (#D8D6D0), even soft diffuse orthographic studio lighting with zero cast shadows on the background or floor, zero dramatic rim lights, zero perspective distortion. No second character, no man, no scenery, no text, no labels, no measurement grids, no arrows, no borders, no frames, no watermarks.
```

### H02 (16:9, reference: `art/concepts/royal-incognito/c-first-rustle.png` right-hand woman)

```text
Close-up 3D character modeling detail reference sheet for ONE female protagonist only — based STRICTLY on the young woman on the RIGHT side of the attached reference painting (completely ignore and omit the man on the left). Landscape 16:9 widescreen format.

Layout: Four cleanly separated, uncropped close-up detail studies arranged in a balanced 2x2 layout with generous open margin on a flat solid neutral light warm-grey studio background (#D8D6D0), no dividing grid lines or frames:
- Top-left: Front-facing head and upper-shoulders portrait of the young woman (~22), calm determined expression, fine-boned distinctly individual female face, decisive dark auburn eyebrows, grey-green eyes, refined nose, loose sunlit copper-auburn forelock strands framing her temples, bare head (no hat or jewelry), low open warm ivory quilted band collar, simple russet wool mantle draped cleanly over the shoulders.
- Top-right: Exact right-facing 90-degree side profile of her head, neck, ear, and high ponytail attachment, clearly showing the side facial silhouette, hairline, loose copper temple lock, plain dark leather cord tying the high ponytail at the upper-back crown, and large separated wavy dark auburn locks with warm copper tips.
- Bottom-left: Front torso and waist close-up of the fitted warm smoke-ivory diamond-quilted sleeveless fencing jacket, clearly showing the diagonal offset front fastening seam with tiny plain dark buttons/toggles, clean stitched edges, dark charcoal-umber fitted undersleeves at the armholes, plain worn dark brown leather waist belt with compact antique brass rectangular buckle, small rectangular brown leather envelope pouch on the right hip, and the center-front split of the short flaring quilted hip panels with oatmeal-tan underside.
- Bottom-right: Upper-back and shoulders close-up showing the weathered dark russet-red wool shoulder mantle fastening cleanly at the back collar and lifted/swept slightly back on one side to clearly reveal the muted vertical woven striped inner lining (alternating warm oatmeal-cream, dusty slate-blue/grey, and thin faded terracotta-rust stripes) and subtle road-worn frayed hem edge.

Style & Lighting: Hand-painted semi-realistic early modern European fantasy RPG art book illustration, translucent watercolor and opaque gouache brushwork with crisp subtle ink contours. Even soft diffuse studio lighting so all true base colors and seams read clearly, zero harsh sunlight or dramatic cast shadows, zero glossy AI sheen. Strictly avoid any text, captions, labels, callout arrows, borders, frames, second character, hats, helmets, jewelry, heraldry, or watermarks.
```

### T01 (1:1, text-only)

```text
Seamless tileable 2D PBR base-color (albedo) fabric texture swatch: hand-painted warm smoke-ivory diamond-quilted linen fencing gambeson cloth, viewed strictly straight on (orthographic flat top-down view, zero perspective).

Composition: Square 1:1 format at the highest available resolution, completely seamless and continuous on all four edges (top matches bottom, left matches right) with uniform scale and no focal landmark. A neat, regular diagonal diamond-quilted grid across the entire frame (about 7 to 8 diamonds wide across the square), with subtle recessed running-stitch seam lines forming gently padded linen diamonds in warm aged smoke-ivory and pale cream tones (#DCD3BE midtone, #C8BDA6 subtle recessed stitch shade, #E7DFCC soft linen weave highlight). Fine natural woven linen grain and delicate hand-painted gouache brushwork, with very gentle, restrained road-travel warmth variation so it feels lived-in without stains or heavy dirt.

Lighting & Style: Stylized hand-painted early modern European fantasy RPG game texture (matte watercolor and opaque gouache surface), completely flat even diffuse ambient lighting across the entire square, zero directional cast shadows, zero specular glare, zero cloth folds, zero wrinkles, zero draping, zero buttons or garment edges. Strictly no perspective tilt, no vignette, no borders, no frames, no text, no labels, no watermarks.
```

### T02 (1:1, text-only)

```text
Seamless tileable 2D PBR base-color (albedo) fabric texture swatch: hand-painted weathered dark russet-red woven wool cloak cloth, viewed strictly straight on (orthographic flat top-down view, zero perspective).

Composition: Square 1:1 format at the highest available resolution, completely seamless and continuous on all four edges (top matches bottom, left matches right) with uniform scale and no repeating landmark. Dense, coarse hand-loomed traveler's wool twill weave in muted dark russet-red and earthy rust-terracotta tones (#7E3425 midtone, #5E241A deeper weave recesses, #964836 subtle sun-weathered fiber grain). Restrained painterly gouache brushstrokes and subtle organic mottled wool texture that reads warmly against cool moonlit forest mist without glowing neon red.

Lighting & Style: Stylized hand-painted early modern European fantasy RPG game texture (matte mineral-tempera and opaque gouache surface), completely flat even diffuse ambient lighting across the entire square, zero directional shadows, zero specular shine, zero cloth folds, zero creases, zero hems, zero frayed edges, zero rips or holes, zero garment silhouette. Strictly no perspective tilt, no vignette, no borders, no frames, no text, no labels, no watermarks.
```

### T03 (1:1, text-only)

```text
Seamless tileable 2D PBR base-color (albedo) fabric texture swatch: hand-painted muted vintage vertical-striped woven linen cloak lining cloth, viewed strictly straight on (orthographic flat top-down view, zero perspective).

Composition: Square 1:1 format at the highest available resolution, completely seamless and continuous on all four edges (top matches bottom, left matches right) with stripes running strictly straight vertically from top edge to bottom edge and repeating cleanly horizontally. Repeating pattern of muted woven traveler's stripes: alternating medium-width warm oatmeal-cream stripes (#D2C6AB), medium-width muted dusty slate-blue/grey stripes (#6C7D84), and narrower soft faded terracotta-rust accent stripes (#91523E) separated by fine muted brown-grey woven thread lines. Visible fine hand-loomed linen thread slub and soft painterly gouache brushwork, restrained low-to-medium contrast so it harmonizes with a dark russet wool cloak outer.

Lighting & Style: Stylized hand-painted early modern European fantasy RPG game texture (matte watercolor and opaque gouache surface), completely flat even diffuse ambient lighting across the entire square, zero directional shadows, zero specular highlights, zero cloth folds, zero waves or wrinkles, zero hems or garment edges. Strictly no perspective tilt, no diagonal slant, no vignette, no borders, no frames, no text, no labels, no watermarks.
```
