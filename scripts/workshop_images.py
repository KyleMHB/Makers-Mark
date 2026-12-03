"""Builds the Workshop description panels as parchment cards in the style of Maker Record's preview image.

  python scripts/workshop_images.py            # the description cards
  python scripts/workshop_images.py preview    # About/Preview.png

Writes docs/images/workshop/*.png, or the Workshop preview. The values on each card are copied from in-game captures in work/showcase, so retake
the capture and update the card when the mod's text changes. Colours are sampled from Maker Record's About/Preview.png.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "docs" / "images" / "workshop"
SEAL = ROOT / "Textures" / "Things" / "Item" / "MakersMark_Seal.png"
# Vanilla sprites for the cards, extracted from the game (never committed):
#   python E:/Coding/Templates/tools/rimworld-textures/extract.py Things/Item/Equipment/WeaponRanged/HeavySMG --out work/art
ART = ROOT / "work" / "art"

PAPER_LIGHT = (225, 207, 159)   # top-left of the sheet
PAPER_DARK = (176, 131, 75)     # bottom-right of the sheet
INK = (69, 45, 19)              # dark brown text and border

# Bahnschrift is a plain, readable face close to the preview's title lettering. RimWorld's own font draws % badly, and
# every trait is a percentage.
FONT = "C:/Windows/Fonts/bahnschrift.ttf"
# RimWorld's own face, for the mod name on the preview only. The title has no % for it to draw badly.
RIMWORLD_FONT = "E:/Coding/Rimworld/Configurable Quality/artifacts/steam-page-mockup/RimWordFont.ttf"

# Drawn at twice the ~636 px description column, so the text stays sharp when Steam scales it down.
SCALE = 2
WIDTH = 636 * SCALE
PAD = 26 * SCALE
BORDER = 4 * SCALE
SEAL_SIZE = 56 * SCALE


def font(size: int, weight: str = "Regular") -> ImageFont.FreeTypeFont:
    f = ImageFont.truetype(FONT, size * SCALE)
    f.set_variation_by_name(weight)
    return f


TITLE = font(30, "SemiBold")
LABEL = font(21)
VALUE = font(21, "SemiBold")
NOTE = font(19)


def paper(height: int) -> Image.Image:
    """A sheet shaded from light at the top left to dark at the bottom right, like the preview."""
    down = Image.linear_gradient("L").resize((WIDTH, height))
    across = Image.linear_gradient("L").transpose(Image.Transpose.ROTATE_90).resize((WIDTH, height))
    ramp = Image.blend(down, across, 0.5)
    light = Image.new("RGB", (WIDTH, height), PAPER_LIGHT)
    dark = Image.new("RGB", (WIDTH, height), PAPER_DARK)
    return Image.composite(dark, light, ramp)


def wrap(text: str, f: ImageFont.FreeTypeFont, width: int) -> list[str]:
    """Wraps at spaces. A comma-separated value wraps only between items, so "+13% accuracy" stays on one line."""
    units = [u + "," for u in text.split(", ")] if ", " in text else text.split()
    if ", " in text:
        units[-1] = units[-1][:-1]
    lines, line = [], ""
    for unit in units:
        trial = f"{line} {unit}".strip()
        if f.getlength(trial) <= width or not line:
            line = trial
        else:
            lines.append(line)
            line = unit
    return lines + [line]


def card(title: str, rows: list[tuple[str, str]], notes: list[str], name: str, art: str | Path | None = None) -> None:
    """An info card: a title beside the item's sprite, label and value rows, a rule, then notes. An empty note is a
    blank line. art is a PNG in work/art by name, or a path to the mod's own texture."""
    header_h = (72 if art else 44) * SCALE
    row_h, note_h = 30 * SCALE, 27 * SCALE
    value_x = WIDTH // 2 - 30 * SCALE
    wrapped = [(label, wrap(value, VALUE, WIDTH - PAD - value_x)) for label, value in rows]
    note_lines = [line for note in notes for line in (wrap(note, NOTE, WIDTH - 2 * PAD) if note else [""])]

    height = PAD + header_h + 14 * SCALE + sum(len(v) for _, v in wrapped) * row_h + (18 * SCALE if note_lines else 0) + len(note_lines) * note_h + PAD
    sheet = paper(height)
    draw = ImageDraw.Draw(sheet)
    y = PAD
    title_right = WIDTH - PAD - SEAL_SIZE - 24 * SCALE
    if art:
        sprite = Image.open(art if isinstance(art, Path) else ART / f"{art}.png").convert("RGBA")
        sprite = sprite.crop(sprite.getbbox())
        target_h = header_h - 8 * SCALE
        sprite = sprite.resize((round(sprite.width * target_h / sprite.height), target_h), Image.LANCZOS)
        title_right -= sprite.width + 16 * SCALE
        sheet.paste(sprite, (WIDTH - PAD - SEAL_SIZE - 24 * SCALE - sprite.width, y), sprite)
    # A long title steps down in size rather than running into the sprite.
    size = 30
    while font(size, "SemiBold").getlength(title) > title_right - PAD and size > 18:
        size -= 1
    draw.text((PAD, y + header_h // 2 - 4 * SCALE), title, font=font(size, "SemiBold"), fill=INK, anchor="lm")
    y += header_h
    draw.line([PAD, y, WIDTH - PAD, y], fill=INK, width=2 * SCALE)
    y += 14 * SCALE
    for label, values in wrapped:
        draw.text((PAD, y), label, font=LABEL, fill=INK)
        for value in values:
            draw.text((value_x, y), value, font=VALUE, fill=INK)
            y += row_h
    if note_lines:
        y += 6 * SCALE
        draw.line([PAD, y, WIDTH - PAD, y], fill=INK, width=SCALE)
        y += 12 * SCALE
    for line in note_lines:
        draw.text((PAD, y), line, font=NOTE, fill=INK)
        y += note_h
    draw.rectangle([0, 0, WIDTH - 1, height - 1], outline=INK, width=BORDER)

    seal = Image.open(SEAL).convert("RGBA").resize((SEAL_SIZE, SEAL_SIZE), Image.LANCZOS)
    sheet.paste(seal, (WIDTH - PAD - SEAL_SIZE + 8 * SCALE, PAD + (header_h - SEAL_SIZE) // 2 - 4 * SCALE), seal)

    OUT.mkdir(parents=True, exist_ok=True)
    sheet.save(OUT / f"{name}.png", optimize=True)
    print("wrote", OUT / f"{name}.png", sheet.size)


def preview() -> None:
    """The Workshop preview, About/Preview.png: Maker Record's preview layout with this mod's seal, a heavy SMG and its
    traits, in the same readable face as the cards."""
    w, h = 1280, 720
    global WIDTH
    saved, WIDTH = WIDTH, w
    sheet = paper(h)
    WIDTH = saved
    draw = ImageDraw.Draw(sheet)

    # The widest size that leaves the gun clear, as in Maker Record's preview.
    size = 132
    while ImageFont.truetype(RIMWORLD_FONT, size).getlength("MAKER'S") > 560:
        size -= 2
    title = ImageFont.truetype(RIMWORLD_FONT, size)
    draw.text((30, 138), "MAKER'S", font=title, fill=INK, anchor="ls")
    draw.text((30, 268), "MARK", font=title, fill=INK, anchor="ls")

    gun = Image.open(ART / "HeavySMG.png").convert("RGBA")
    gun = gun.crop(gun.getbbox())
    gun = gun.resize((gun.width * 3, gun.height * 3), Image.LANCZOS).rotate(-28, expand=True, resample=Image.BICUBIC)
    sheet.paste(gun, (790 - gun.width // 2, 165 - gun.height // 2), gun)

    seal = Image.open(SEAL).convert("RGBA").resize((250, 250), Image.LANCZOS)
    sheet.paste(seal, (w - 270, 30), seal)

    label = ImageFont.truetype(FONT, 58)
    value = ImageFont.truetype(FONT, 58)
    value.set_variation_by_name("SemiBold")
    rows = [("Item:", "Heavy SMG (masterwork)"), ("Made by:", "Daichi Frost"),
            ("Speciality:", "Southeastern Shoin Rifle"), ("Traits:", "+15% range, -12% aim time")]
    y = 340
    for k, v in rows:
        draw.text((34, y), k, font=label, fill=INK)
        draw.text((w - 34, y), v, font=value, fill=INK, anchor="ra")
        y += 92
    draw.rectangle([0, 0, w - 1, h - 1], outline=INK, width=8)

    out = ROOT / "About" / "Preview.png"
    sheet.save(out, optimize=True)
    print("wrote", out)


def main() -> None:
    # Traits on gear, from work/showcase/traits-info-card-crop.png: a masterwork heavy SMG with three rifle traits.
    card(
        "Heavy SMG (masterwork)",
        [
            ("Made by", "Daichi Frost"),
            ("Made in", "Wristworth"),
            ("Maker's faction", "Southeastern Shoin"),
            ("Traits", "+15% range, -12% aim time, +13% accuracy"),
        ],
        [
            "Southeastern Shoin (Rifle): +15% range",
            "The Tona Coalition (Rifle): -12% aim time",
            "The Shattered Empire (Rifle): +13% accuracy",
            "",
            "Trait slots used: 3 of 3. Better quality holds more traits.",
        ],
        "traits",
        art="HeavySMG",
    )

    # Faction specialities: the faction's info card lines, MakersMark_FactionSpecialty and MakersMark_FactionTrait.
    card("Southeastern Shoin", [("Speciality", "Rifle"), ("Trait", "+15% range")], [], "speciality", art="AssaultRifle")

    # Learning a speciality: the craft license's info card (License.cs) and inspect line (MakersMark_LicenseInspect).
    card(
        "Southeastern Shoin Rifle license",
        [("Speciality", "Rifle")],
        ["Teaches the Rifle speciality of Southeastern Shoin: +15% range"],
        "license",
        art=ROOT / "Textures" / "Things" / "Item" / "MakersMark_License.png",
    )

    # Reforging: a good assault rifle (two slots) with one trait, and the Reforge command's menu (MakersMark_ReforgeAdd,
    # MakersMark_ReforgeReplace). The reforge icon is the mod's own.
    card(
        "Assault rifle (good)",
        [("Traits", "-12% aim time"), ("Trait slots", "1 of 2")],
        ["Reforge:", "Add Southeastern Shoin Rifle trait (+15% range)",
         "Replace The Tona Coalition Rifle (-12% aim time) with Southeastern Shoin Rifle trait (+15% range)"],
        "reforge",
        art="AssaultRifle",
    )


if __name__ == "__main__":
    import sys
    preview() if sys.argv[1:] == ["preview"] else main()
