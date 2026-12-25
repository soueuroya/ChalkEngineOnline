from PIL import Image, ImageDraw
import numpy as np
from chalk import BOARD

def sheet(images, path, columns=6, scale=1.0, labels=None, background=BOARD):
    tiles = [Image.fromarray(i) for i in images]
    w, h = max(t.width for t in tiles), max(t.height for t in tiles)
    rows = -(-len(tiles) // columns)
    page = Image.new("RGB", (w * columns, h * rows), tuple(int(c * 255) for c in background))
    draw = ImageDraw.Draw(page)
    for i, t in enumerate(tiles):
        x, y = i % columns * w, i // columns * h
        page.paste(t, (x + (w - t.width) // 2, y + h - t.height), t)
        if labels: draw.text((x + 4, y + 4), labels[i], fill=(120, 220, 160))
    page.resize((int(page.width * scale), int(page.height * scale)), Image.LANCZOS).save(path)
