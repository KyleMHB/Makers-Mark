"""Builds the Workshop preview and description panels in the style of Makers and Takers' panels: lit dark panels in
each faction's colour, icon medallions, RimWorld's title face and coloured values.

  python scripts/workshop_images.py            # the description panels
  python scripts/workshop_images.py preview    # About/Preview.png

Writes docs/images/workshop/*.png, or the Workshop preview. Needs Pillow and Windows' Segoe UI.

The world shown is one example: faction names are from the in-game captures in work/showcase, their specialities are
picked to show medieval gear, and every trait is one Defs/CraftBonusDefs.xml can roll for that category. The master
trait text is MakersMark_MasterCraftsman's description, and the learning and reforging lines follow
Languages/English/Keyed. Re-render when those change.
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "docs" / "images" / "workshop"
ITEM_TEX = ROOT / "Textures" / "Things" / "Item"
# Vanilla sprites and faction icons, extracted from the game (never committed). Names are case sensitive:
#   python E:/Coding/Templates/tools/rimworld-textures/extract.py Things/Item/Equipment/WeaponMelee/Longsword \
#     Things/Item/Equipment/WeaponMelee/Mace Things/Item/Equipment/WeaponRanged/BowRecurve \
#     Things/Pawn/Humanlike/Apparel/PlateArmor/PlateArmor World/WorldObjects/Expanding/Village \
#     World/WorldObjects/Expanding/Town World/WorldObjects/Expanding/TownRough World/WorldObjects/Expanding/Empire \
#     UI/Icons/PassionMajor UI/Icons/Prisoner UI/Commands/Trade Things/Building/Production/TableSmithingFueled_south \
#     --out work/art
ART = ROOT / "work" / "art"
TITLE_FONT = "E:/Coding/Rimworld/Configurable Quality/artifacts/steam-page-mockup/RimWordFont.ttf"
FONTS = "C:/Windows/Fonts/"

# Twice Steam's 636-pixel description column, so text stays sharp when scaled down.
W = 1272
TEXT = (240, 236, 228)
MUTED = (200, 196, 190)
GOOD = (150, 226, 132)
STEEL = (196, 200, 206)  # vanilla draws stuff-made gear white and tints it by material

# Each faction's colours, as in Makers and Takers: light corner, dark corner, accent for labels, frame.
TRIBE = ((96, 116, 58), (26, 32, 16), (196, 222, 140), (138, 158, 96))
SHOIN = ((64, 98, 140), (20, 28, 48), (150, 196, 236), (104, 132, 168))
TONA = ((140, 66, 50), (44, 20, 18), (240, 170, 130), (170, 110, 92))
EMPIRE = ((150, 116, 48), (44, 30, 12), (246, 210, 128), (186, 152, 86))
SEAL_RED = ((120, 40, 58), (34, 12, 20), (240, 150, 170), (168, 96, 116))

# The example world: name, faction icon, its tint on the world map, colours, speciality, gear sprite, trait.
FACTIONS = {
    "tribe": ("The Ashfern Clans", "Village", (150, 190, 90), TRIBE, "Bow", "BowRecurve", "+13% range"),
    "shoin": ("Southeastern Shoin", "Town", (120, 170, 230), SHOIN, "Armour", "PlateArmor", "+15% sharp armour"),
    "tona": ("The Tona Coalition", "TownRough", (230, 130, 100), TONA, "Blade", "Longsword", "+11% damage"),
    "empire": ("The Shattered Empire", "Empire", (240, 200, 90), EMPIRE, "Blade", "Longsword", "+12% attack speed"),
}
TINTED = {"Longsword", "Mace", "PlateArmor"}


def font(size, weight="regular"):
    files = {"regular": "segoeui.ttf", "semibold": "seguisb.ttf", "bold": "segoeuib.ttf"}
    return ImageFont.truetype(FONTS + files[weight], size)


def sprite(name, colour=None):
    """A sprite from work/art, or the mod's own texture by path, cropped to its content. Stuff-made gear and faction
    icons are white in the files, so they take a tint."""
    im = Image.open(name if isinstance(name, Path) else ART / f"{name}.png").convert("RGBA")
    im = im.crop(im.getbbox())
    colour = colour or (STEEL if name in TINTED else None)
    if colour:
        r, g, b, a = im.split()
        r, g, b = (ch.point(lambda v, c=c: v * c // 255) for ch, c in zip((r, g, b), colour))
        im = Image.merge("RGBA", (r, g, b, a))
    return im


def fit(im, box):
    scale = min(box / im.width, box / im.height)
    return im.resize((max(1, round(im.width * scale)), max(1, round(im.height * scale))), Image.LANCZOS)


def lit(w, h, lights):
    """A dark panel lit from behind each (x, y, colours) light; neighbouring lights blend into each other."""
    sw, sh = w // 8, h // 8
    small = Image.new("RGB", (sw, sh))
    for y in range(sh):
        for x in range(sw):
            px, py = x * 8, y * 8
            weights, cols = [], []
            for lx, ly, (light, dark, *_ ) in lights:
                dist = ((px - lx) ** 2 + ((py - ly) * 1.4) ** 2) ** 0.5
                t = min(1.0, dist / (w * 0.55 if len(lights) == 1 else w / len(lights) * 1.1)) ** 0.8
                cols.append([a + (b - a) * t for a, b in zip(light, dark)])
                weights.append(1 / (dist + 40) ** 3)
            total = sum(weights)
            small.putpixel((x, y), tuple(round(sum(c[i] * wt for c, wt in zip(cols, weights)) / total) for i in range(3)))
    return small.resize((w, h), Image.BICUBIC).filter(ImageFilter.GaussianBlur(6)).convert("RGBA")


def frame(im, colour, outer=4, gap=8):
    d = ImageDraw.Draw(im)
    w, h = im.size
    d.rectangle((0, 0, w - 1, h - 1), outline=(12, 12, 14), width=outer)
    d.rectangle((gap, gap, w - 1 - gap, h - 1 - gap), outline=colour, width=2)


def medallion(im, cx, cy, r, ring, art, badge=None, size=None):
    """A dark disc with a soft shadow and a thin ring, the art inside, and an optional small badge (faction icon and
    its tint) on the lower right."""
    w, h = im.size
    shadow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).ellipse((cx - r - 6, cy - r + 10, cx + r + 6, cy + r + 26), fill=(0, 0, 0, 120))
    im.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(max(6, r // 8))))
    disc = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(disc).ellipse((cx - r, cy - r, cx + r, cy + r), fill=(0, 0, 0, 90), outline=ring + (210,), width=3)
    im.alpha_composite(disc)
    if art.width > art.height * 2.5:
        # A long, thin sprite such as a sword reads larger across the disc's diagonal.
        art = art.rotate(40, expand=True, resample=Image.BICUBIC)
    art = fit(art, size or round(r * (1.55 if art.width > art.height * 0.8 and art.height > art.width * 0.8 else 1.3)))
    im.alpha_composite(art, (cx - art.width // 2, cy - art.height // 2))
    if badge:
        icon, tint = badge
        br = round(r * 0.36)
        bx, by = round(cx + r * 0.68), round(cy + r * 0.68)
        layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        ImageDraw.Draw(layer).ellipse((bx - br, by - br, bx + br, by + br), fill=(16, 16, 20, 235),
                                      outline=ring + (255,), width=3)
        im.alpha_composite(layer)
        mark = fit(sprite(icon, tint), round(br * 1.25))
        im.alpha_composite(mark, (bx - mark.width // 2, by - mark.height // 2))


def title(d, x, y, text, size, anchor="la"):
    # The face draws capital O as a star emblem; its lower case is the same letterforms with a plain O.
    text = text.replace("O", "o")
    f = ImageFont.truetype(TITLE_FONT, size)
    d.text((x + 3, y + 3), text, font=f, fill=(0, 0, 0, 150), anchor=anchor)
    d.text((x, y), text, font=f, fill=TEXT, anchor=anchor)


def label(d, accent, x, y, text, size=26, anchor="la"):
    d.text((x, y), text.upper(), font=font(size, "semibold"), fill=accent, anchor=anchor)
    return y + size + 10


def centred(d, cx, y, text, f, fill):
    d.text((cx, y), text, font=f, fill=fill, anchor="ma")


def faction_column(im, key, cx, cy, r, name_size=30, gap=1.0):
    """A faction's medallion, its name, speciality and trait, centred on cx."""
    name, icon, tint, colours, category, gear, trait = FACTIONS[key]
    accent, ring = colours[2], colours[3]
    medallion(im, cx, cy, r, ring, sprite(gear), badge=(icon, tint))
    d = ImageDraw.Draw(im)
    y = cy + r + round(26 * gap)
    centred(d, cx, y, name, font(name_size, "semibold"), TEXT)
    y += name_size + round(14 * gap)
    centred(d, cx, y, category.upper(), font(name_size - 4, "semibold"), accent)
    y += name_size + round(4 * gap)
    centred(d, cx, y, trait, font(name_size, "bold"), GOOD)


def save(im, name):
    OUT.mkdir(parents=True, exist_ok=True)
    im.convert("RGB").save(OUT / name, optimize=True)
    print(OUT / name)


def speciality():
    """The world: four factions, each known for one craft."""
    h = 600
    keys = ["tribe", "shoin", "tona", "empire"]
    xs = [W * (2 * i + 1) // 8 for i in range(4)]
    im = lit(W, h, [(x, 300, FACTIONS[k][3]) for x, k in zip(xs, keys)])
    frame(im, (150, 146, 140))
    d = ImageDraw.Draw(im)
    title(d, W // 2, 40, "A WORLD OF CRAFTS", 46, anchor="ma")
    for x, k in zip(xs, keys):
        faction_column(im, k, x, 250, 104, name_size=26)
    save(im, "speciality.png")


def traits():
    """A longsword from an Empire master, with a second Blade trait reforged on from the Tona Coalition."""
    h = 560
    im = lit(W, h, [(170, 280, EMPIRE)])
    frame(im, EMPIRE[3])
    accent = EMPIRE[2]
    medallion(im, 170, 280, 120, EMPIRE[3], sprite("Longsword"), badge=("Empire", FACTIONS["empire"][2]))
    d = ImageDraw.Draw(im)
    x, vx = 350, 640
    title(d, x, 40, "Steel longsword (legendary)", 40)
    y = label(d, accent, x + 2, 100, "Item")
    for k, v in [("Made by", "Antonina Estes"), ("Made in", "Asteros"), ("Maker's faction", "The Shattered Empire")]:
        d.text((x, y), k, font=font(30), fill=MUTED)
        d.text((vx, y), v, font=font(30, "semibold"), fill=TEXT)
        y += 42
    y = label(d, accent, x + 2, y + 22, "Traits")
    for source, trait in [("The Shattered Empire (Blade)", "+12% attack speed"),
                          ("The Tona Coalition (Blade)", "+11% damage")]:
        d.text((x, y), source, font=font(30), fill=TEXT)
        d.text((vx + 120, y), trait, font=font(30, "bold"), fill=GOOD)
        y += 42
    d.text((x, y + 24), "Trait slots used: 2 of 4. Better quality holds more traits.", font=font(26), fill=MUTED)
    save(im, "traits.png")


def masters():
    """A master craftsman: the trait as the game shows it, and where masters turn up."""
    h = 540
    im = lit(W, h, [(170, 270, EMPIRE)])
    frame(im, EMPIRE[3])
    accent = EMPIRE[2]
    medallion(im, 170, 250, 120, EMPIRE[3], sprite("PassionMajor"), size=112, badge=("Empire", FACTIONS["empire"][2]))
    d = ImageDraw.Draw(im)
    centred(d, 170, 400, "Antonina Estes", font(28, "semibold"), TEXT)
    centred(d, 170, 440, "THE SHATTERED EMPIRE", font(20, "semibold"), accent)
    x = 350
    title(d, x, 40, "Master craftsman", 44)
    y = label(d, accent, x + 2, 104, "Trait")
    for line in ["Antonina is a master of her people's craft. Gear", "from her faction's workshops carries her name."]:
        d.text((x, y), line, font=font(30), fill=TEXT)
        y += 42
    y = label(d, accent, x + 2, y + 22, "Where you meet them")
    for line in ["In their faction's raids and trade caravans",
                 "As a rare wanderer who asks to join your colony",
                 "Replaced about a year after one is lost"]:
        d.text((x, y), "•  " + line, font=font(30), fill=TEXT)
        y += 42
    save(im, "masters.png")


def license():
    """Three ways to learn a faction's speciality."""
    h = 600
    cols = [("Capture", sprite("Prisoner"), SEAL_RED, ["Set a captured master", "to learn speciality"]),
            ("Trade", sprite(ITEM_TEX / "MakersMark_License.png"), SHOIN, ["Buy a craft license, or", "win one in a quest"]),
            ("Hire", sprite("Trade"), TRIBE, ["Hire a master, or take in", "a wandering one"])]
    xs = [W // 6, W // 2, W * 5 // 6]
    im = lit(W, h, [(x, 300, c[2]) for x, c in zip(xs, cols)])
    frame(im, (150, 146, 140))
    d = ImageDraw.Draw(im)
    title(d, W // 2, 40, "LEARN THEIR CRAFT", 46, anchor="ma")
    for x, (name, art, colours, lines) in zip(xs, cols):
        medallion(im, x, 245, 100, colours[3], art)
        d = ImageDraw.Draw(im)
        centred(d, x, 370, name.upper(), ImageFont.truetype(TITLE_FONT, 40), TEXT)
        y = 432
        for line in lines:
            centred(d, x, y, line, font(26), TEXT)
            y += 36
    save(im, "license.png")


def reforge():
    """Reforging: a Tona Coalition seal adds their Blade trait to a longsword at the smithy."""
    h = 550
    im = lit(W, h, [(230, 260, EMPIRE), (W - 230, 260, TONA)])
    frame(im, (150, 146, 140))
    d = ImageDraw.Draw(im)
    title(d, W // 2, 36, "REFORGE", 46, anchor="ma")
    medallion(im, 230, 250, 110, EMPIRE[3], sprite("Longsword"), badge=("Empire", FACTIONS["empire"][2]))
    medallion(im, W // 2, 250, 84, TONA[3], sprite(ITEM_TEX / "MakersMark_Seal.png"), badge=("TownRough", FACTIONS["tona"][2]))
    medallion(im, W - 230, 250, 110, EMPIRE[3], sprite("Longsword"), badge=("Empire", FACTIONS["empire"][2]))
    d = ImageDraw.Draw(im)
    for x in (W // 2 - 150, W // 2 + 110):
        d.polygon([(x, 236), (x + 40, 250), (x, 264)], fill=MUTED)
    centred(d, 230, 384, "Steel longsword (good)", font(26, "semibold"), TEXT)
    centred(d, 230, 422, "+12% attack speed", font(26, "bold"), GOOD)
    centred(d, 230, 456, "1 of 2 trait slots", font(24), MUTED)
    centred(d, W // 2, 362, "Tona Coalition seal", font(26, "semibold"), TEXT)
    centred(d, W // 2, 398, "+ materials and work", font(24), MUTED)
    centred(d, W - 230, 384, "Steel longsword (good)", font(26, "semibold"), TEXT)
    centred(d, W - 230, 422, "+12% attack speed", font(26, "bold"), GOOD)
    centred(d, W - 230, 456, "+11% damage", font(26, "bold"), GOOD)
    centred(d, W - 230, 490, "2 of 2 trait slots", font(24), MUTED)
    save(im, "reforge.png")


def preview():
    """About/Preview.png: the title over three factions and their crafts, at RimWorld's 16:9 preview size."""
    pw, ph = 1280, 720
    keys = ["tribe", "shoin", "empire"]
    xs = [215, pw // 2, pw - 215]
    im = lit(pw, ph, [(x, 400, FACTIONS[k][3]) for x, k in zip(xs, keys)])
    frame(im, (150, 146, 140), outer=6, gap=12)
    d = ImageDraw.Draw(im)
    size = 124
    while d.textlength("MAKER'S MARK", font=ImageFont.truetype(TITLE_FONT, size)) > pw - 260:
        size -= 2
    title(d, pw // 2, 36, "MAKER'S MARK", size, anchor="ma")
    centred(d, pw // 2, 52 + size, "E V E R Y   F A C T I O N   H A S   I T S   C R A F T", font(28, "semibold"),
            (226, 220, 210))
    for x, k in zip(xs, keys):
        faction_column(im, k, x, 360, 118, name_size=32, gap=0.6)
    path = ROOT / "About" / "Preview.png"
    im.convert("RGB").save(path, optimize=True)
    print(path)


if __name__ == "__main__":
    if sys.argv[1:] == ["preview"]:
        preview()
    else:
        speciality(); traits(); masters(); license(); reforge()
