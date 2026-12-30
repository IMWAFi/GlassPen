# Builds assets/app.ico (BMP entries, readable by System.Drawing.Icon) from assets/app-256.png
from pathlib import Path
from PIL import Image

assets = Path(__file__).resolve().parent.parent / "assets"
img = Image.open(assets / "app-256.png").convert("RGBA")
img.save(assets / "app.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (256, 256)], bitmap_format="bmp")
print("app.ico written")
