"""Cuts the pictures of make_keyart.py to the sizes Steam wants and writes the title on them:
python store_pictures.py <main.png> <tall.png> <hero.png> <out folder>   (needs Pillow)
Sizes: https://partner.steamgames.com/doc/store/assets/standard and .../libraryassets"""
import os, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

main, tall, hero, out = sys.argv[1:5]
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/Resources/Fonts/Skranji-Bold.ttf")
# name: source, size, width of the title, height of its middle (both as shares of the picture), part of the source kept in view
SHEET = {
    "header": (main, (920, 430), 0.8, 0.23, (0.5, 0.48)),
    "small": (main, (462, 174), 0.94, 0.42, (0.5, 0.66)),
    "main": (main, (1232, 706), 0.8, 0.2, (0.5, 0.5)),
    "vertical": (tall, (748, 896), 0.88, 0.2, (0.6, 0.75)),
    "library_capsule": (tall, (600, 900), 0.9, 0.2, (0.5, 0.5)),
    "library_header": (main, (920, 430), 0.8, 0.23, (0.5, 0.48)),
    "library_hero": (hero, (3840, 1240), 0, 0, (0.5, 0.5)),
    "page_background": (main, (1438, 810), 0, 0, (0.5, 0.5)),
}


def title(width):
    """The name of the game in cream with a dark rim, cut to its own edges."""
    size = 200
    font = ImageFont.truetype(FONT, size)
    size = int(size * width / (font.getlength("Thatchfolk") + size * 0.2))
    font, rim = ImageFont.truetype(FONT, size), max(2, size // 13)
    picture = Image.new("RGBA", (int(width * 1.3), size * 2))
    where = (picture.width // 2, size)
    shade = Image.new("RGBA", picture.size)
    ImageDraw.Draw(shade).text((where[0], where[1] + size // 14), "Thatchfolk", (30, 16, 8, 170), font, "mm", stroke_width=rim, stroke_fill=(30, 16, 8, 170))
    picture.alpha_composite(shade.filter(ImageFilter.GaussianBlur(size / 22)))
    ImageDraw.Draw(picture).text(where, "Thatchfolk", (255, 240, 205), font, "mm", stroke_width=rim, stroke_fill=(74, 40, 20))
    return picture.crop(picture.getbbox())


os.makedirs(out, exist_ok=True)
for name, (source, size, wide, middle, view) in SHEET.items():
    picture = ImageOps.fit(Image.open(source).convert("RGB"), size, Image.LANCZOS, centering=view)
    if wide:
        words = title(size[0] * wide)
        picture.paste(words, ((size[0] - words.width) // 2, int(size[1] * middle - words.height / 2)), words)
    picture.save(os.path.join(out, name + ".png"))
title(1200).save(os.path.join(out, "library_logo.png"))
