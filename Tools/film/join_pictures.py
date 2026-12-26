"""Makes one nearly lossless video of the pictures and the sound of `-shots <folder> -kurz`, to cut it elsewhere:
blender --background --python join_pictures.py -- <folder>/film <raw.mp4>"""
import glob, os, sys
import bpy

film, out = (os.path.abspath(a) for a in sys.argv[sys.argv.index("--") + 1:][:2])
pictures = sorted(os.path.basename(p) for p in glob.glob(os.path.join(film, "*.jpg")))
assert pictures, "no pictures in " + film
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
strips = scene.sequence_editor_create().strips
shot = strips.new_image("film", os.path.join(film, pictures[0]), 1, 1, fit_method="ORIGINAL")
for name in pictures[1:]:
    shot.elements.append(name)
strips.new_sound("sound", os.path.join(film, "ton.wav"), 2, 1)
scene.frame_start, scene.frame_end = 1, len(pictures)
r = scene.render
r.fps, r.resolution_x, r.resolution_y, r.resolution_percentage, r.use_sequencer = 30, 1080, 1920, 100, True
scene.view_settings.view_transform = "Standard"
if hasattr(r.image_settings, "media_type"):  # Blender 5
    r.image_settings.media_type = "VIDEO"
r.image_settings.file_format = "FFMPEG"
r.ffmpeg.format, r.ffmpeg.codec, r.ffmpeg.constant_rate_factor = "MPEG4", "H264", "PERC_LOSSLESS"
r.ffmpeg.audio_codec, r.ffmpeg.audio_bitrate = "AAC", 320
r.filepath = out
bpy.ops.render.render(animation=True)
print("joined:", len(pictures), "pictures")
