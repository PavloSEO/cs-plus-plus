# Launcher icon

The Castle Story++ launcher icon: a gold castle on a floating island with a "++" badge, on the launcher's slate
background. Original artwork for this repo, GPL-3.0 like the rest of the code.

| File | Frames |
|---|---|
| `icon-16.svg` | 16 px, drawn on a 16-pixel grid |
| `icon-small.svg` | 24 and 32 px, drawn on a 32-pixel grid |
| `icon-large.svg` | 48, 64, 128 and 256 px |

`python3 art/launcher-icon/build.py` renders the frames with headless Google Chrome and Pillow into `png/`, packs
`CastleStoryPlusPlus.Launcher/app.ico` and writes `preview.png` (all frames on dark and light, small ones at 4x).
