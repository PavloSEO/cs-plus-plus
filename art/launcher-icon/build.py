#!/usr/bin/env python3
"""Render icon-16.svg (16 px), icon-small.svg (24-32 px) and icon-large.svg (48-256 px) with headless Chrome, pack app.ico.
Usage: python3 art/launcher-icon/build.py  ->  png/<size>.png, preview.png, ../../CastleStoryPlusPlus.Launcher/app.ico"""
import os, subprocess, tempfile
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
SIZES = {16: "icon-16.svg", 24: "icon-small.svg", 32: "icon-small.svg",
         48: "icon-large.svg", 64: "icon-large.svg", 128: "icon-large.svg", 256: "icon-large.svg"}


def render(svg, n):
    with tempfile.TemporaryDirectory() as tmp:
        html, out = os.path.join(tmp, "i.html"), os.path.join(tmp, "i.png")
        with open(html, "w") as f:
            f.write(f'<html><body style="margin:0;background:transparent">'
                    f'<img src="file://{os.path.join(HERE, svg)}" style="width:{n}px;height:{n}px;display:block"></body></html>')
        subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                        "--allow-file-access-from-files", "--default-background-color=00000000",
                        f"--window-size={max(n, 64)},{max(n, 64)}", f"--screenshot={out}", "file://" + html],
                       capture_output=True, check=True)
        return Image.open(out).convert("RGBA").crop((0, 0, n, n))


os.makedirs(os.path.join(HERE, "png"), exist_ok=True)
frames = []
for n, svg in SIZES.items():
    im = render(svg, n)
    im.save(os.path.join(HERE, "png", f"{n}.png"))
    frames.append(im)

ico = os.path.join(HERE, "..", "..", "CastleStoryPlusPlus.Launcher", "app.ico")
frames[-1].save(ico, format="ICO", sizes=[(n, n) for n in SIZES], append_images=frames[:-1])

# preview: every frame at 1:1 and x4 (pixel view), on dark and light backgrounds
pad, w = 12, sum(SIZES) + 12 * (len(SIZES) + 1)
sheet = Image.new("RGBA", (w, 2 * (256 + 2 * pad)), "#20262e")
light = Image.new("RGBA", (w, 256 + 2 * pad), "#f3f3f3")
sheet.paste(light, (0, 256 + 2 * pad))
x = pad
for n, im in zip(SIZES, frames):
    for row in (0, 1):
        sheet.alpha_composite(im, (x, row * (256 + 2 * pad) + pad + 256 - n))
    x += n + pad
zoom = Image.new("RGBA", (3 * 32 * 4 + 4 * pad, 32 * 4 + 2 * pad), "#20262e")
for i, im in enumerate(frames[:3]):
    zoom.alpha_composite(im.resize((im.width * 4, im.height * 4), Image.NEAREST), (pad + i * (32 * 4 + pad), pad))
full = Image.new("RGBA", (max(w, zoom.width), sheet.height + zoom.height), "#20262e")
full.alpha_composite(sheet, (0, 0)); full.alpha_composite(zoom, (0, sheet.height))
full.save(os.path.join(HERE, "preview.png"))
print("ok", ico)
