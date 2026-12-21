# 28 sprite set (SVG)

47 vector files. Open `gallery.html` to see them all.
Regenerate any time with `node tools/build-svgs.js` (edit colors or paths in that file).

| Folder | Files | Notes |
|---|---|---|
| `suits/` | 4 | White. Tint black suits ink or white, red suits `#C4362A` (on dark UI `#FF8A74`). |
| `icons/` | 24 | White, 24 grid, 2px stroke. Tint per state. |
| `cards/` | 3 | `card-frame`, `point-badge`, `card-back`. Rank text and suit sprite are added by the card prefab. |
| `panels/` | 8 | White rounded rectangles (r16, r24, r32), outline versions, `soft-shadow`, `sheet-top-edge`. |
| `table/` | 4 | `felt` gradient, `table-ring`, `trim-strip-tile`, `watermark-28`. |
| `avatar/` | 2 | `avatar-disc` and `avatar-ring`, colored separately by team. |
| `rings/` | 2 | `ring-thick` (timer), `ring-thin` (speaking). |

## Palette used
Felt `#14503F` `#0C3429` `#071F18` · Card `#F8F0DD` edge `#D9C9A0` · Ink `#17211D` · Gold `#E2B24B` `#A87A22` · Card back `#7A1F2A`

## Import into Unity
1. SVG import: this project's `Packages/manifest.json` already lists the built-in `com.unity.modules.vectorgraphics` module. If SVGs do not import as sprites, add the Vector Graphics package from the Package Manager.
2. Drag the folders into `Assets/Art/`. Each SVG imports as a sprite.
3. Importer settings: Generated Asset Type **UI Toolkit Compatible Sprite** or **Textured Sprite**. Use **Textured Sprite** for anything you 9-slice or fill, with Pixels Per Unit around 100 and Sampling "Multiple" (or Sprite Mode single with 4x sample count) so edges stay sharp.
4. **Panels:** open the Sprite Editor and set the border on all sides equal to the corner radius (16, 24 or 32 at 128 px). Set Image Type to Sliced.
5. **Rings:** Image Type Filled, Fill Method Radial 360, Fill Origin Top.
6. **Trim strip:** Image Type Tiled, or Wrap Mode Repeat on a Textured Sprite.
7. **Tinting:** white assets take their color from `Image.color`. Alpha for `watermark-28` is about 0.05, for `table-ring` about 0.2.
8. Put everything in a **Sprite Atlas** to keep draw calls low on budget phones.

## Known limits
- Unity's SVG importer ignores filters and patterns, so none are used. The shadow is stacked translucent shapes.
- The felt is a gradient only. A woven cloth texture needs a bitmap (see the AI prompts).
- `watermark-28` is built from strokes, so it is a simple geometric "28". Replace it with a font-based version in TextMeshPro if you prefer.
- Drawn by path and checked for valid XML only. Do a quick look in the gallery or Unity before locking them.
