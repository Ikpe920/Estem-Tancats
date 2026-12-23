# -*- coding: utf-8 -*-
# =====================================================================
#  LA ICONA DEL JOC (Assets/Icona/ i docs/botiga/icona-512.png)
# =====================================================================
# El xef (Resources/Chefs/Chef_Down.png) sobre raigs vermells, sempre ampliat amb píxels sencers.
#   Fons.png i Davant.png  432x432  icona adaptativa de l'Android (el telèfon la retalla amb la forma que vol)
#   Quadrada.png           192x192  Androids i llançadors antics
#   Rodona.png             192x192  Androids i llançadors antics amb icones rodones
#   PC.png                 256x256  Windows
#   icona-512.png          512x512  la fitxa de Google Play (sense cantonades: les arrodoneix Google)
# Ús: python3 Tools/SpriteGen/icona.py [mostra.png]   (necessita Pillow)
import math
import os
import sys

from PIL import Image

AQUI = os.path.dirname(os.path.abspath(__file__))
ARREL = os.path.join(AQUI, "..", "..")
XEF = os.path.join(ARREL, "Assets", "Resources", "Chefs", "Chef_Down.png")
SORTIDA = os.path.join(ARREL, "Assets", "Icona")
BOTIGA = os.path.join(ARREL, "docs", "botiga")

CLAR, FOSC = (214, 58, 52, 255), (178, 38, 42, 255)
OR, OR_FOSC, TINTA = (242, 192, 72, 255), (190, 130, 40, 255), (28, 18, 20, 255)
RAIGS = 12


def fons(n):
    im = Image.new("RGBA", (n, n))
    c = (n - 1) / 2
    for y in range(n):
        for x in range(n):
            a = math.atan2(y - c, x - c) / (2 * math.pi) * RAIGS * 2 + 0.5
            im.putpixel((x, y), CLAR if math.floor(a) % 2 else FOSC)
    return im


def davant(n, dalt):
    # el xef centrat, amb la punta de la gorra a la fila "dalt"; el cos surt per sota
    xef = Image.open(XEF).convert("RGBA")
    im = Image.new("RGBA", (n, n))
    im.alpha_composite(xef.crop((0, 0, 64, min(64, n - dalt))), ((n - 64) // 2, dalt))
    return im


def junta(n, dalt):
    im = fons(n)
    im.alpha_composite(davant(n, dalt))
    return im


def marc_rodo(im):
    n = im.size[0]
    c = (n - 1) / 2
    for y in range(n):
        for x in range(n):
            d = n / 2 - math.hypot(x - c, y - c)
            if d < 0:
                im.putpixel((x, y), (0, 0, 0, 0))
            elif d < 1:
                im.putpixel((x, y), TINTA)
            elif d < 3:
                im.putpixel((x, y), OR)
            elif d < 4:
                im.putpixel((x, y), OR_FOSC)
    return im


def marc_quadrat(im, r=8):
    n = im.size[0]
    for y in range(n):
        for x in range(n):
            # distància a la vora d'un quadrat amb les cantonades rodones
            qx, qy = max(r - x - 0.5, x + 0.5 - (n - r), 0), max(r - y - 0.5, y + 0.5 - (n - r), 0)
            d = r - math.hypot(qx, qy) if qx and qy else min(x, y, n - 1 - x, n - 1 - y) + 0.5
            if d < 0:
                im.putpixel((x, y), (0, 0, 0, 0))
            elif d < 1:
                im.putpixel((x, y), TINTA)
            elif d < 3:
                im.putpixel((x, y), OR)
            elif d < 4:
                im.putpixel((x, y), OR_FOSC)
    return im


def amplia(im, k):
    return im.resize((im.size[0] * k, im.size[1] * k), Image.NEAREST)


def fes():
    # icona adaptativa: 72x72 píxels de dibuix. Se'n veuen com a molt els 48 del mig, i segurs només un cercle de 44
    return {
        "Fons": amplia(fons(72), 6),
        "Davant": amplia(davant(72, 17), 6),
        "Quadrada": amplia(marc_quadrat(junta(48, 6)), 4),
        "Rodona": amplia(marc_rodo(junta(48, 6)), 4),
        "PC": amplia(marc_quadrat(junta(64, 9), 10), 4),
        "icona-512": amplia(junta(64, 9), 8),
    }


def mostra(ims, cami):
    # com es veu en un telèfon: cercle, quadrat rodó i gota, a mides de 192 a 36 píxels
    ad = ims["Fons"].copy()
    ad.alpha_composite(ims["Davant"])
    ad = ad.crop((72, 72, 360, 360))  # el que ensenya el telèfon (72 de 108 dp)
    formes = []
    for r in (144, 90, 40):
        m = Image.new("L", (288, 288))
        for y in range(288):
            for x in range(288):
                qx = max(r - x - 0.5, x + 0.5 - (288 - r), 0)
                qy = max(r - y - 0.5, y + 0.5 - (288 - r), 0)
                m.putpixel((x, y), 255 if math.hypot(qx, qy) <= r else 0)
        f = Image.new("RGBA", (288, 288))
        f.paste(ad, (0, 0), m)
        formes.append(f)
    tot = formes + [ims["Quadrada"], ims["Rodona"], ims["PC"], ims["icona-512"]]
    full = Image.new("RGBA", (820, 60 + 210 * len(tot)), (238, 238, 242, 255))
    for x in range(410, 820):
        for y in range(full.size[1]):
            full.putpixel((x, y), (24, 26, 34, 255))
    for i, im in enumerate(tot):
        for costat in (0, 410):
            x = 10 + costat
            for s in (192, 96, 48, 36):
                full.alpha_composite(im.resize((s, s), Image.BOX if im.size[0] % s == 0 else Image.LANCZOS), (x, 20 + 210 * i))
                x += s + 8
    full.save(cami)


if __name__ == "__main__":
    ims = fes()
    os.makedirs(SORTIDA, exist_ok=True)
    os.makedirs(BOTIGA, exist_ok=True)
    for nom, im in ims.items():
        im.save(os.path.join(BOTIGA if nom == "icona-512" else SORTIDA, nom + ".png"), optimize=True)
    # res important fora del cercle segur (el cos sí que pot sortir per sota)
    d = ims["Davant"].load()
    fora = [(x, y) for y in range(0, 53 * 6) for x in range(432)
            if d[x, y][3] and math.hypot(x + 0.5 - 216, y + 0.5 - 216) > 132]
    print("píxels del cap fora de la zona segura:", len(fora) // 36)
    if len(sys.argv) > 1:
        mostra(ims, sys.argv[1])
