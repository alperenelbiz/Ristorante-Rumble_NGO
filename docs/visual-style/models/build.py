"""Makes all models of the restaurants and the arena and the two textures they share, straight into the project:

    Blender -b --factory-startup -P docs/visual-style/models/build.py -- [Piece ...] [--pictures folder]

Without names it makes every piece. --pictures also renders each one from the day camera's angle and from the front.
"""
import math
import sys
from pathlib import Path

import bpy

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import arena
import pictures
import textures
from pieces import ALL

ART = HERE.parents[2] / 'Assets/Art'


def export(thing, path):
    bpy.ops.object.select_all(action='DESELECT')
    thing.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF',
                             use_mesh_modifiers=False, bake_anim=False, path_mode='STRIP', colors_type='NONE')


def main():
    arguments = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    folder = None
    if '--pictures' in arguments:
        at = arguments.index('--pictures')
        folder = Path(arguments[at + 1])
        del arguments[at:at + 2]

    for thing in list(bpy.data.objects):
        bpy.data.objects.remove(thing)
    textures.save(ART / 'Restaurant')
    for group, makers in {**ALL, 'Arena': arena.pieces()}.items():
        (ART / group).mkdir(parents=True, exist_ok=True)
        for make in makers:
            piece = make()
            if arguments and piece.name not in arguments:
                continue
            thing = piece.build()
            export(thing, ART / group / f'{piece.name}.fbx')
            if folder:
                pictures.render(thing, folder)
            bpy.data.objects.remove(thing)


main()
