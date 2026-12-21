# AI art prompts for the 28 game (assets not made as SVG)

Each prompt is complete. Copy one block, paste it, generate. The style is neutral and global: no regional or cultural motifs.

## Settings that help
- **ChatGPT (main tool):** paste the prompt as is. It follows colors and "no text" well and can edit an image you upload.
- **Gemini (second opinion):** good at keeping a style or character consistent across edits. Try the avatar set here if faces drift in ChatGPT.
- **Neither tool has flags or a negative box.** Say the aspect ratio in words ("portrait 2:3") and add one closing sentence: "Do not include text, letters, numbers, shadows, flags or religious symbols." The negative list below is for that sentence.
- **Consistency:** generate one image first. For the rest of that group, attach it and write "Same style, same palette, same border width. Now make it [variant]."
- **Size:** generate large, then downscale. Crop card backs to 2:3 afterward.
- If the tool has no real transparency, the prompts ask for a flat `#FF00FF` background. Remove it afterward in Photopea or Photoshop.

## Negative prompt (use where supported)
```text
photo, realistic, 3D render, drop shadow, glow, bevel, gradient mesh, watermark, text, letters, numbers, signature, extra objects, perspective, hand drawn sketch, blurry, low contrast, religious symbols, flags, national emblems
```

---

## 1. Woven felt texture (tileable overlay)
Use over `table/felt.svg` at about 20 percent opacity.
```text
Seamless tileable fine woven wool felt texture for a card table, deep green #0C3429, very subtle fibre grain, even lighting, no stains, no vignette, no objects, top-down, low contrast so it can be overlaid at 20 percent. Square 1024x1024.
```

## 2. Card back, art deco (cosmetic)
```text
A premium playing card back, portrait 2:3, flat vector, deep wine #7A1F2A background, cream #F8F0DD border with a thin gold #A87A22 line inside it, symmetrical art-deco geometric pattern in metallic gold #E2B24B with fine line work, a centered diamond emblem, perfectly symmetric, crisp edges, no text, no suits, no letters, flat #FF00FF background outside the card. 1024x1504.
```

## 3. Card back, minimal modern (cosmetic)
```text
A playing card back, portrait 2:3, flat vector, solid deep green #0C3429 background, cream #F8F0DD border, a single thin gold #E2B24B line grid of small squares at low contrast, a small centered gold circle, very clean and minimal, perfectly symmetric, crisp edges, no text, no suits, flat #FF00FF background outside the card. 1024x1504.
```

## 4. Card back, classic scrollwork (cosmetic)
```text
A classic playing card back, portrait 2:3, flat vector, ink #17211D background, cream #F8F0DD border, symmetrical ornamental scrollwork and leaf flourishes in gold #E2B24B arranged around a central circle, fine line work, perfectly symmetric, crisp edges, no text, no suits, flat #FF00FF background outside the card. 1024x1504.
```

## 5. Card back, night sky (cosmetic)
```text
A playing card back, portrait 2:3, flat vector, deep indigo #1B2A4A background fading to #0C1424, cream #F8F0DD border with a thin gold line, a symmetrical arrangement of small gold stars and thin constellation lines around a central crescent, minimal and elegant, crisp edges, no text, no suits, flat #FF00FF background outside the card. 1024x1504.
```

## 6. Illustrated avatars (a set of 8)
Run the base prompt once per line in the variants list. Keep the same tool settings and reuse the first result as a style reference.
```text
A friendly flat-vector character avatar, head and shoulders, simple geometric shapes, warm modern mobile card-game style, consistent line weight, soft flat colors from the palette deep green #14503F, cream #F8F0DD, gold #E2B24B, coral #E8694C, set inside a solid pastel circle background, centered, no text, no letters. Character: [VARIANT]. Square 512x512.
```
Variants (swap into `[VARIANT]`). Each differs by age, hair and a simple accessory. Skin tones are left to the generator, so check the full set looks varied, and re-run if not.
1. young adult with a short bob haircut, smiling
2. older person with a gray beard and a flat cap, kind eyes
3. teenager with curly hair and round glasses
4. adult with a beanie and headphones around the neck, relaxed
5. person with long straight hair and small earrings, cheerful
6. adult with a neat mustache and a collared shirt, calm
7. person with a high ponytail and sporty headband, energetic
8. person with a shaved head and a playful grin

## Cleanup checklist
1. Remove the magenta background and export PNG with alpha.
2. Check card backs side by side for the same border width and gold tone.
3. Crop card backs to a consistent 2:3 and round the corners to match `cards/card-frame.svg`.
4. Compress before importing into Unity, then group everything into a Sprite Atlas.
