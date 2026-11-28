"""Genera src/UsipipoVpn/Assets/TrayConnected.ico: el logo con un punto verde (indicador "conectado").
Uso (Pillow en un venv FUERA del repo): python scripts/make-tray-icon.py
"""
from pathlib import Path
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parent.parent
logo = Image.open(root / "assets/logo/usipipo-logo-1024.png").convert("RGBA")

d = ImageDraw.Draw(logo)
r, c = 230, (1024 - 250, 1024 - 250)  # punto grande abajo a la derecha: legible a 16 px
d.ellipse([c[0] - r - 40, c[1] - r - 40, c[0] + r + 40, c[1] + r + 40], fill=(16, 20, 28, 255))  # aro oscuro
d.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], fill=(34, 197, 94, 255))

out = root / "src/UsipipoVpn/Assets/TrayConnected.ico"
logo.save(out, sizes=[(16, 16), (20, 20), (24, 24), (32, 32), (48, 48), (64, 64), (256, 256)])
print(out, out.stat().st_size)
