"""Turns the pictures and the sound of `-shots <folder> -film` into the trailer, with the title over the last seconds:
blender --background --python make_trailer.py -- <folder>/film <trailer.mp4>"""
import glob, os, sys
import bpy

film, out = (os.path.abspath(a) for a in sys.argv[-2:])
logo = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../docs/steam/store/library_logo.png")
RATE, TITLE = 30, 4.5  # pictures a second as in Film.cs, seconds of title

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
for second, loud in ((0, 1.1), (29, 1.1), (30, 3.2)):  # after the hammering of the first half come quiet scenes: rain, river, fire
    sound.volume = loud
    sound.keyframe_insert("volume", frame=1 + second * RATE)
strips.new_sound("music", os.path.join(film, "musik.wav"), 5, 1).volume = 0.95
title = strips.new_image("title", os.path.abspath(logo), 3, end - int(TITLE * RATE), fit_method="ORIGINAL")
title.frame_final_end = end + 1
title.transform.offset_y = 230  # in the sky above the village
title.blend_type = "ALPHA_OVER"
for strip, frame, value in ((title, end - int(TITLE * RATE), 0), (title, end - int((TITLE - 1) * RATE), 1)):
    strip.blend_alpha = value
    strip.keyframe_insert("blend_alpha", frame=frame)
black = strips.new_effect("black", "COLOR", 4, end - 20, length=21)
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
