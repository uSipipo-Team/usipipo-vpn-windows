"""Genera los activos de logo de uSipipo VPN desde la imagen original.

Uso (venv fuera del repo, con Pillow):
    python scripts/make_logo.py

Entrada : assets/logo/fuente/IMG_2977.png  (recorte original, con ruido y esquinas elípticas)
Salida  : assets/logo/usipipo-logo-1024.png   placa azul plana + glifo blanco, esquinas circulares
          assets/logo/usipipo-glifo-1024.png  solo el glifo blanco sobre transparente (monocromo)
          assets/logo/usipipo.ico             16..256 px

El glifo se recupera del original por "blancura" (canal mínimo) y se limita a su caja, para
no arrastrar el ruido ni las franjas semitransparentes de los bordes.
"""
from pathlib import Path
from statistics import median

from PIL import Image, ImageDraw

RAIZ = Path(__file__).resolve().parent.parent
FUENTE = RAIZ / "assets" / "logo" / "fuente" / "IMG_2977.png"
SALIDA = RAIZ / "assets" / "logo"

TAM = 1024
RADIO = 214          # ajuste por mínimos cuadrados contra la máscara alfa del original
SUPERMUESTREO = 4    # antialias de la máscara
CAJA_GLIFO = (170, 180, 750, 850)  # medido: el glifo ocupa (192,200)-(728,830)


def color_placa(img: Image.Image) -> tuple[int, int, int]:
    """Mediana de una franja interior sin glifo: elimina el ruido de compresión."""
    muestras = [img.getpixel((x, y)) for x in range(40, 160, 4) for y in range(300, 720, 8)]
    return tuple(int(median(p[i] for p in muestras)) for i in range(3))  # type: ignore[return-value]


def mascara_redondeada() -> Image.Image:
    g = TAM * SUPERMUESTREO
    m = Image.new("L", (g, g), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, g - 1, g - 1), radius=RADIO * SUPERMUESTREO, fill=255)
    return m.resize((TAM, TAM), Image.LANCZOS)


def alfa_glifo(img: Image.Image, base_min: int) -> Image.Image:
    """Alfa del glifo = cuánto se aleja del azul hacia el blanco, solo dentro de su caja."""
    recorte = img.crop(CAJA_GLIFO).convert("RGB")
    crudo = recorte.tobytes()  # r,g,b,r,g,b... (getdata está obsoleto en Pillow 14)
    datos = []
    for i in range(0, len(crudo), 3):
        a = round((min(crudo[i], crudo[i + 1], crudo[i + 2]) - base_min) * 255 / (255 - base_min))
        datos.append(0 if a < 6 else min(255, a))  # <6: ruido de la placa
    alfa = Image.new("L", recorte.size)
    alfa.putdata(datos)
    lienzo = Image.new("L", (TAM, TAM), 0)
    lienzo.paste(alfa, CAJA_GLIFO[:2])
    return lienzo


def main() -> None:
    orig = Image.open(FUENTE).convert("RGBA")
    assert orig.size == (TAM, TAM), f"se esperaba {TAM}x{TAM}, llegó {orig.size}"
    placa = color_placa(orig)
    glifo = alfa_glifo(orig, min(placa))

    fondo = Image.new("RGBA", (TAM, TAM), placa + (255,))
    blanco = Image.new("RGBA", (TAM, TAM), (255, 255, 255, 255))
    logo = Image.composite(blanco, fondo, glifo)
    logo.putalpha(mascara_redondeada())
    logo.save(SALIDA / "usipipo-logo-1024.png", optimize=True)

    mono = Image.new("RGBA", (TAM, TAM), (255, 255, 255, 0))
    mono.putalpha(glifo)
    mono.save(SALIDA / "usipipo-glifo-1024.png", optimize=True)

    logo.save(SALIDA / "usipipo.ico", sizes=[(s, s) for s in (16, 24, 32, 48, 64, 128, 256)])
    print(f"placa RGB={placa}  radio={RADIO}px  -> {SALIDA}")


if __name__ == "__main__":
    main()
