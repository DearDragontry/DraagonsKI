"""Cuts three short upright videos from the scenes of `-shots <folder> -kurz`, joined by join_pictures.py:
python make_shorts.py <raw.mp4> <szenen.txt> <out folder> [de|en] [hand|epochs|friends] [still seconds,...]
Needs ffmpeg, numpy and Pillow. With seconds at the end it writes only pictures of these moments."""
import os, subprocess, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "../..")
W, H, RATE, HZ = 1080, 1920, 30, 48000
CREAM, GOLD, BROWN = (255, 238, 200), (255, 196, 74), (52, 30, 18)
END = 4  # seconds of title

# Each cut lies on a beat of the music (half a second). Shots: scene, start in it, seconds, loudness of its own sound.
# Words: from, to, German, English; *so* is gold. They stay clear of the buttons that the apps lay over the lower quarter.
SHORTS = {
    "hand": dict(music="11", shots=[("town", 0, 2, 0.6), ("one", 0.25, 3, 1.3), ("reed", 0.2, 1, 1.2), ("clay", 0.2, 1, 1.2), ("beside", 0, 2, 1.2), ("house4", 0, 5, 1), ("dusk", 0, END, 0.6)], words=[
        (0, 2, "Dieses Dorf hat\n*5619 Teile*", "This village has\n*5,619 parts*"),
        (2, 5, "*Jedes* setzt du\nvon Hand", "You place *every one*\nby hand"),
        (5, 6, "Schilf schneiden", "Cut the reeds"), (6, 7, "Lehm stechen", "Dig the clay"), (7, 9, "Nach Hause tragen", "Carry it home"),
        (9, 14, "Und *bauen!*", "And *build!*")]),
    "epochs": dict(music="4", size=88, shots=[("wide", 0, 2, 0.6), ("grow", 0, 7.5, 1), ("lake", 0, 1.5, 1), ("west", 0, 3, 1), ("rome", 0, 1.5, 1), ("castle", 0, 1.5, 1),
                                              ("street", 0, 3, 1), ("city", 0, 1.5, 1), ("dusk", 0, END, 0.6)], words=[
        (0, 2, "Aus einem Lager\nwird eine *Stadt*", "One camp becomes\na whole *town*"),
        (2, 3.5, "*um 7800 v. Chr.*\nDas Lager", "*around 7800 BC*\nThe Camp"),
        (3.5, 5, "*um 5500 v. Chr.*\nDie ersten Bauern", "*around 5500 BC*\nThe First Farmers"),
        (5, 6.5, "*um 5200 v. Chr.*\nDas Dorf", "*around 5200 BC*\nThe Village"),
        (6.5, 8, "*um 5000 v. Chr.*\nDas geschützte Dorf", "*around 5000 BC*\nThe Guarded Village"),
        (8, 9.5, "*um 4900 v. Chr.*\nDas Handwerkerdorf", "*around 4900 BC*\nThe Craft Village"),
        (9.5, 11, "*um 3900 v. Chr.*\nDas Dorf am See", "*around 3900 BC*\nThe Lake Village"),
        (11, 12.5, "*um 1500 v. Chr.*\nDie Bronzezeit", "*around 1500 BC*\nThe Bronze Age"),
        (12.5, 14, "*um 600 v. Chr.*\nDas Keltendorf", "*around 600 BC*\nThe Celtic Village"),
        (14, 15.5, "*um 150 n. Chr.*\nDie Römerzeit", "*around AD 150*\nThe Roman Age"),
        (15.5, 17, "*um 1050 n. Chr.*\nDas Dorf unter der Burg", "*around AD 1050*\nThe Castle Village"),
        (17, 18.5, "*um 1300 n. Chr.*\nDas Fachwerkhaus", "*around AD 1300*\nThe Timber House"),
        (18.5, 20, "*um 1400 n. Chr.*\nDie Marktstadt", "*around AD 1400*\nThe Market Town"),
        (20, 21.5, "*um 1500 n. Chr.*\nDie Freie Stadt", "*around AD 1500*\nThe Free City")]),
    "friends": dict(music="23", shots=[("four", 0, 5, 1.2), ("carry", 0, 2, 1.2), ("timber", 0, 5, 1), ("deer", 0, 2.5, 1.5), ("dog", 0, 1.5, 1.5), ("greet", 0, 3, 1.2), ("fire", 0, END, 1.5)], words=[
        (0, 2.5, "Du, 3 Freunde\nund *4 Äxte*", "You, 3 friends\nand *4 axes*"), (2.5, 5, "Was soll schon\n*schiefgehen?*", "What could\n*go wrong?*"),
        (5, 7, "Zusammen *tragen*", "Carry *together*"), (7, 12, "Zusammen *bauen*", "Build *together*"), (12, 14.5, "Zusammen Hirschen\n*nachlaufen*", "Chase deer\n*together*"),
        (14.5, 16, "Und der *Hund*\nspielt mit", "And the *dog*\nplays along"), (16, 19, "Online-Koop für\n*1 bis 4 Spieler*", "Online co-op for\n*1 to 4 players*")]),
}
CLOSING = {"de": ("Aufbauspiel für 1 bis 4 Spieler", "Bald auf Steam"), "en": ("A building game for 1 to 4 players", "Coming soon to Steam")}


def font(size):
    return ImageFont.truetype(os.path.join(ROOT, "Assets/Resources/Fonts/Skranji-Bold.ttf"), size)


def words(text, size, most=930):
    """Lines of text with a thick dark edge and a soft shadow, cropped."""
    lines, gold, plain = [], False, text.replace("*", "")
    while max(font(size).getlength(l) for l in plain.split("\n")) > most:
        size -= 2
    f, edge = font(size), max(5, size // 9)
    step, high = int(size * 1.16), int(size * 1.16) * (plain.count("\n") + 1) + 4 * edge
    page = Image.new("RGBA", (W, high))
    pen = ImageDraw.Draw(page)
    for pass_ in range(2):  # all edges first, so that none covers a neighbour
        gold = False
        for i, line in enumerate(text.split("\n")):
            x = (W - f.getlength(line.replace("*", ""))) / 2
            for k, piece in enumerate(line.split("*")):
                gold = gold if k == 0 else not gold
                at = (x, i * step + edge)
                pen.text(at, piece, font=f, fill=BROWN if pass_ == 0 else GOLD if gold else CREAM, stroke_width=edge if pass_ == 0 else 0, stroke_fill=BROWN)
                x += f.getlength(piece)
    return shadowed(page)


def shadowed(page):
    big = Image.new("RGBA", (page.width + 60, page.height + 60))
    dark = Image.new("RGBA", page.size, (20, 10, 5, 255))
    dark.putalpha(page.getchannel("A").point(lambda a: a * 6 // 10))
    big.paste(dark, (30, 40))
    big = big.filter(ImageFilter.GaussianBlur(10))
    big.alpha_composite(page, (30, 30))
    return big.crop(big.getbbox())


def lay(frame, image, y, scale=1.0, alpha=1.0):
    """Puts an image on a frame, its middle at height y."""
    if scale != 1:
        image = image.resize((max(1, round(image.width * scale)), max(1, round(image.height * scale))), Image.BILINEAR)
    x0, y0 = (W - image.width) // 2, round(y - image.height / 2)
    image = image.crop((max(0, -x0), 0, min(image.width, W - x0), image.height))
    x0, a = max(0, x0), np.asarray(image)
    part = frame[y0:y0 + a.shape[0], x0:x0 + a.shape[1]]
    k = (a[..., 3:].astype(np.uint16) * round(alpha * 256)) >> 8
    part[:] = (part * (255 - k) + a[..., :3] * k) // 255


def pop(t):
    """Size of something that appeared t seconds ago: it springs up in a fifth of a second."""
    return 1 if t >= 0.27 else 0.6 + 0.48 * min(1, t / 0.17) if t < 0.17 else 1.08 - 0.08 * (t - 0.17) / 0.1


def sound(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-vn", "-ac", "2", "-ar", str(HZ), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, 2)


def make(name, lang, raw, scenes, own, out, stills=()):
    plan = SHORTS[name]
    total = sum(s[2] for s in plan["shots"])
    texts = [(a, b, words(de if lang == "de" else en, plan.get("size", 112) if a else 112)) for a, b, de, en in plan["words"]]
    logo = Image.open(os.path.join(ROOT, "docs/steam/store/library_logo.png")).convert("RGBA")
    logo = shadowed(logo.resize((960, round(960 * logo.height / logo.width)), Image.LANCZOS))
    closing = [words(t, s) for t, s in zip(CLOSING[lang], (62, 84))]
    mix = np.zeros((int(total * HZ), 2), np.float32)
    song = sound(os.path.join(HERE, "music", plan["music"] + ".ogg"))[:len(mix)]
    fade = np.ones(len(mix), np.float32)
    fade[-int(1.2 * HZ):] = np.linspace(1, 0, int(1.2 * HZ)) ** 1.5
    mix[:len(song)] += song * 0.55
    at = 0
    for scene, start, long, loud in plan["shots"]:
        piece = own[int((scenes[scene] / RATE + start) * HZ):][:int(long * HZ)] * loud
        ramp = np.minimum(1, np.minimum(np.arange(len(piece)), np.arange(len(piece))[::-1]) / 400)  # no click at the cut
        mix[int(at * HZ):][:len(piece)] += piece * ramp[:, None]
        at += long
    chime = sound(os.path.join(ROOT, "Assets/Resources/Sounds/done_1.ogg"))
    i = int((total - END + 0.3) * HZ)
    mix[i:i + len(chime)] += chime[:len(mix) - i] * 0.5
    mix *= fade[:, None]

    def frame(picture, n):
        t = n / RATE
        for a, b, image in texts:
            if a <= t < b:
                lay(picture, image, 400, pop(t - a), min(1, (b - t) / 0.12))
        t -= total - END
        if t > 0.3:
            lay(picture, logo, 470, pop(t - 0.3))
        for k, (after, y) in enumerate(((0.8, 650), (1.3, 770))):
            if t > after:
                lay(picture, closing[k], y, pop(t - after))
        return picture

    def pictures(only=None):
        n = 0
        for scene, start, long, _ in plan["shots"]:
            count, first = round(long * RATE), scenes[scene] + round(start * RATE)
            wanted = range(count) if only is None else [k for k in range(count) if n + k in only]
            if only is None:
                pipe = subprocess.Popen(["ffmpeg", "-v", "error", "-ss", f"{max(0, first - 0.5) / RATE:.4f}", "-i", raw, "-frames:v", str(count), "-an", "-pix_fmt", "rgb24", "-f", "rawvideo", "-"], stdout=subprocess.PIPE)
                read = lambda k: pipe.stdout.read(W * H * 3)
            else:
                read = lambda k: subprocess.run(["ffmpeg", "-v", "error", "-ss", f"{max(0, first + k - 0.5) / RATE:.4f}", "-i", raw, "-frames:v", "1", "-an", "-pix_fmt", "rgb24", "-f", "rawvideo", "-"], capture_output=True).stdout
            for k in wanted:
                data = read(k)
                assert len(data) == W * H * 3, (scene, k, "is missing")
                yield n + k, frame(np.frombuffer(data, np.uint8).reshape(H, W, 3).copy(), n + k)
            n += count

    os.makedirs(out, exist_ok=True)
    path = os.path.join(out, f"Thatchfolk-Short-{name}-{lang}")
    if stills:
        for n, picture in pictures({round(s * RATE) for s in stills}):
            Image.fromarray(picture).save(f"{path}-{n / RATE:04.1f}.jpg", quality=88)
        return
    level = subprocess.run(["ffmpeg", "-v", "info", "-f", "f32le", "-ar", str(HZ), "-ac", "2", "-i", "-", "-af", "ebur128", "-f", "null", "-"], input=mix.tobytes(), capture_output=True).stderr.decode()
    lufs = float(level.rsplit("I:", 1)[1].split()[0])
    gain = 10 ** ((-14 - lufs) / 20)  # as loud as the apps play everything
    tmp = path + ".f32"
    mix.tofile(tmp)
    enc = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(RATE), "-i", "-", "-f", "f32le", "-ar", str(HZ), "-ac", "2", "-i", tmp,
                            "-vf", "scale=out_color_matrix=bt709:out_range=tv", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-c:v", "libx264", "-preset", "medium", "-crf", "18", "-pix_fmt", "yuv420p",
                            "-af", f"volume={gain:.4f},alimiter=limit=0.84:level=false", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", "-shortest", path + ".mp4"], stdin=subprocess.PIPE)
    for _, picture in pictures():
        enc.stdin.write(picture.tobytes())
    enc.stdin.close()
    assert enc.wait() == 0
    os.remove(tmp)
    print(path + ".mp4", total, "s")


if __name__ == "__main__":
    raw, list_, out, *rest = sys.argv[1:]
    scenes = {}
    for line in open(list_, encoding="utf-8"):
        first, _, *what = line.rstrip("\n").split("\t")
        if what and what[0]:
            scenes[what[0]] = int(first)
    langs = [r for r in rest if r in ("de", "en")] or ["de", "en"]
    names = [r for r in rest if r in SHORTS] or list(SHORTS)
    stills = [float(x) for r in rest if r[0].isdigit() for x in r.split(",")]
    own = sound(raw)
    for name in names:
        for lang in langs:
            make(name, lang, raw, scenes, own, out, stills)
