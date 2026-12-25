"""Turns the pictures and the sound of `-shots <folder> -film` into the trailer, with a line of text for every scene
and the title over the last seconds:
blender --background --python make_trailer.py -- <folder>/film <trailer.mp4> [de]
With "de" the lines are German; film for it with -deutsch, so that the villagers speak German too."""
import glob, os, sys
import bpy

args = sys.argv[sys.argv.index("--") + 1:]
film, out = (os.path.abspath(a) for a in args[:2])
GERMAN = "de" in args[2:]
here = os.path.dirname(os.path.abspath(__file__))
logo = os.path.join(here, "../../docs/steam/store/library_logo.png")
RATE, TITLE = 30, 5  # pictures a second as in Film.cs, seconds of title

pictures = sorted(os.path.basename(p) for p in glob.glob(os.path.join(film, "*.jpg")))
assert len(pictures) > TITLE * RATE, "no pictures in " + film
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
strips = scene.sequence_editor_create().strips
end = len(pictures)

shot = strips.new_image("film", os.path.join(film, pictures[0]), 1, 1, fit_method="FIT")
for name in pictures[1:]:
    shot.elements.append(name)
sound = strips.new_sound("sound", os.path.join(film, "ton.wav"), 2, 1)
with open(os.path.join(film, "szenen.txt"), encoding="utf-8") as lines:  # first picture, loudness, English, German
    scenes = [line.rstrip("\n").split("\t") for line in lines]
font = bpy.data.fonts.load(os.path.join(here, "../../Assets/Resources/Fonts/Skranji-Bold.ttf"))
for i, (first, loud, *words) in enumerate(scenes):
    start, stop = int(first) + 1, int(scenes[i + 1][0]) + 1 if i + 1 < len(scenes) else end + 1
    for frame in (start, stop - 1):  # the loudness changes with the cut
        sound.volume = 0.8 * float(loud)
        sound.keyframe_insert("volume", frame=frame)
    text, last = words[GERMAN], i == len(scenes) - 1
    if not text:
        continue
    if last:
        start = end - int((TITLE - 1) * RATE)
    line = strips.new_effect("text", "TEXT", 6, start, length=stop - start)
    line.text, line.font, line.font_size, line.location = text.lstrip("*"), font, 66 if last else 78, (0.5, 0.56 if last else 0.115)
    line.color, line.use_outline, line.outline_color, line.outline_width = (1, 0.93, 0.78, 1), True, (0.13, 0.08, 0.05, 1), 0.09
    line.use_shadow, line.shadow_color, line.shadow_blur, line.shadow_offset = True, (0, 0, 0, 0.55), 0.03, 0.05
    line.blend_type = "ALPHA_OVER"
    for frame, value in ((start, 0), (start + 5, 1), (stop - 5, 1), (stop - 1, 1 if last else 0)):
        line.blend_alpha = value
        line.keyframe_insert("blend_alpha", frame=frame)
music = strips.new_sound("music", os.path.join(film, "musik.wav"), 5, 1)
for frame, value in ((end - 2 * RATE, 1.5), (end, 0)):  # it dies away with the picture
    music.volume = value
    music.keyframe_insert("volume", frame=frame)
title = strips.new_image("title", os.path.abspath(logo), 3, end - int(TITLE * RATE), fit_method="ORIGINAL")
title.frame_final_end = end + 1
title.transform.offset_y = 230  # in the sky above the village
title.blend_type = "ALPHA_OVER"
for strip, frame, value in ((title, end - int(TITLE * RATE), 0), (title, end - int((TITLE - 1) * RATE), 1)):
    strip.blend_alpha = value
    strip.keyframe_insert("blend_alpha", frame=frame)
black = strips.new_effect("black", "COLOR", 7, end - 20, length=21)
black.color = (0, 0, 0)
black.blend_type = "ALPHA_OVER"
for frame, value in ((end - 20, 0), (end, 1)):
    black.blend_alpha = value
    black.keyframe_insert("blend_alpha", frame=frame)

scene.frame_start, scene.frame_end = 1, end
r = scene.render
r.fps, r.resolution_x, r.resolution_y, r.resolution_percentage = RATE, 1920, 1080, 100
r.use_sequencer = True
scene.view_settings.view_transform = "Standard"
if hasattr(r.image_settings, "media_type"):  # Blender 5
    r.image_settings.media_type = "VIDEO"
r.image_settings.file_format = "FFMPEG"
r.ffmpeg.format, r.ffmpeg.codec, r.ffmpeg.constant_rate_factor = "MPEG4", "H264", "HIGH"
r.ffmpeg.audio_codec, r.ffmpeg.audio_bitrate = "AAC", 192
r.filepath = out
bpy.ops.render.render(animation=True)
print("trailer:", out, round(end / RATE, 1), "s")
