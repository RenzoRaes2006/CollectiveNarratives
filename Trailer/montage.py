# Montage van de trailer in Blender (zonder venster):
#   blender -b --factory-startup --python montage.py -- <map met f_#####.jpg> <soundtrack.wav> <uit.mp4> [preview]
# De beelden komen uit Unity (Tools > Kerst > Trailerbeelden renderen). 30 fps, 1550 beelden = 51,67 s.
import bpy, os, sys

args = sys.argv[sys.argv.index('--') + 1:]
frames_dir, wav, out = args[0], args[1], args[2]
preview = len(args) > 3 and args[3] == 'preview'
FPS, TOTAL = 30, 1550

scene = bpy.context.scene
scene.render.fps = FPS
scene.frame_start, scene.frame_end = 1, TOTAL
scene.render.resolution_x, scene.render.resolution_y = (960, 540) if preview else (1920, 1080)
scene.render.resolution_percentage = 100
se = scene.sequence_editor_create()
strips = se.strips if hasattr(se, 'strips') else se.sequences


def fade(strip, keys):
    """keys: [(seconde, alpha)]"""
    for sec, a in keys:
        strip.blend_alpha = a
        strip.keyframe_insert('blend_alpha', frame=int(round(sec * FPS)) + 1)


def setp(obj, value, *names):
    for n in names:
        if hasattr(obj, n):
            try:
                setattr(obj, n, value)
                return
            except Exception:
                pass


# ---- beeld
files = sorted(f for f in os.listdir(frames_dir) if f.startswith('f_') and f.endswith('.jpg'))
first = int(files[0][2:7])
img = strips.new_image('beeld', os.path.join(frames_dir, files[0]), 1, first + 1)
for f in files[1:]:
    img.elements.append(f)
img.blend_type = 'ALPHA_OVER'
if preview:
    img.transform.scale_x = img.transform.scale_y = 0.5
fade(img, [(3.0, 0.0), (4.2, 1.0), (49.2, 1.0), (51.3, 0.0)])
# De nacht iets optillen zodat de sneeuw ook op een laptopscherm leesbaar is.
try:
    mod = img.modifiers.new('licht', 'BRIGHT_CONTRAST')
    mod.bright, mod.contrast = 6.0, 8.0
except Exception as e:
    print('geen helderheidsmodifier:', e)

# ---- titels
font = None
for p in (r'C:\Windows\Fonts\georgia.ttf',):
    if os.path.exists(p):
        font = bpy.data.fonts.load(p)
bold = bpy.data.fonts.load(r'C:\Windows\Fonts\georgiab.ttf') if os.path.exists(r'C:\Windows\Fonts\georgiab.ttf') else font
K = 0.5 if preview else 1.0


def title(text, t0, t1, size, y, channel, fnt=None, fin=0.8, fout=0.8, alpha=1.0):
    f0, f1 = int(t0 * FPS) + 1, int(t1 * FPS) + 1
    try:
        s = strips.new_effect(text[:20], 'TEXT', channel, f0, length=f1 - f0)
    except TypeError:
        s = strips.new_effect(text[:20], 'TEXT', channel, f0, frame_end=f1)
    s.text = text
    s.font_size = size * K
    if fnt or font:
        s.font = fnt or font
    s.color = (0.93, 0.91, 0.86, 1.0)
    s.location = (0.5, y)
    setp(s, 'CENTER', 'alignment_x', 'align_x')
    setp(s, 'CENTER', 'anchor_x')
    setp(s, 'CENTER', 'anchor_y', 'align_y')
    setp(s, True, 'use_shadow')
    setp(s, 1.0, 'wrap_width')
    s.blend_type = 'ALPHA_OVER'
    fade(s, [(t0, 0.0), (t0 + fin, alpha), (t1 - fout, alpha), (t1, 0.0)])
    return s


title('Collective Narratives', 0.3, 3.4, 96, 0.54, 3)
title('presents', 0.9, 3.4, 52, 0.42, 4)
title('Christmas Eve.', 6.2, 9.3, 64, 0.16, 3)
title('A quiet night in.', 11.2, 14.6, 64, 0.16, 3)
title('You are not alone.', 31.3, 33.8, 64, 0.16, 3, fin=0.5, fout=0.4)
title('HOME   TOGETHER', 46.3, 51.5, 140, 0.70, 3, fnt=bold, fin=1.2, fout=1.2)
title('A collective VR story  –  work in progress', 47.3, 51.5, 46, 0.59, 4, fin=1.0, fout=1.2)

# ---- geluid
snd = strips.new_sound('soundtrack', wav, 6, 1)

# ---- uitvoer
r = scene.render
setp(r.image_settings, 'VIDEO', 'media_type')
setp(r.image_settings, 'FFMPEG', 'file_format')
r.ffmpeg.format = 'MPEG4'
r.ffmpeg.codec = 'H264'
r.ffmpeg.constant_rate_factor = 'MEDIUM' if preview else 'HIGH'
r.ffmpeg.ffmpeg_preset = 'GOOD'
r.ffmpeg.gopsize = 30
r.ffmpeg.audio_codec = 'AAC'
r.ffmpeg.audio_bitrate = 192
r.use_file_extension = False
r.filepath = out
scene.render.use_sequencer = True

if len(args) > 4:  # losse controlebeelden: seconden gescheiden door komma's
    setp(r.image_settings, 'IMAGE', 'media_type')
    r.image_settings.file_format = 'JPEG'
    for sec in args[4].split(','):
        scene.frame_set(int(float(sec) * FPS) + 1)
        r.filepath = out + '_%s.jpg' % sec.replace('.', '_')
        bpy.ops.render.render(write_still=True)
else:
    bpy.ops.render.render(animation=True)
print('MONTAGE KLAAR', out)
