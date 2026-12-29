"""Quick previews in Blender. The real look comes from the game's shader."""
import math

import bpy
from mathutils import Vector

from palette import PARTS, linear


def material():
    made = bpy.data.materials.get('Preview')
    if made:
        return made
    made = bpy.data.materials.new('Preview')
    made.use_nodes = True
    shader = next(n for n in made.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    shader.inputs['Roughness'].default_value = .6
    colour = made.node_tree.nodes.new('ShaderNodeAttribute')
    colour.attribute_name = 'Preview'
    made.node_tree.links.new(colour.outputs['Color'], shader.inputs['Base Color'])
    return made


def render(thing, folder):
    mesh, scene = thing.data, bpy.context.scene
    colours = mesh.color_attributes.new('Preview', 'FLOAT_COLOR', 'CORNER')
    names, uv = list(PARTS), mesh.uv_layers['Palette'].data
    for polygon in mesh.polygons:
        base = linear(PARTS[names[mesh.attributes['part'].data[polygon.index].value]][0])
        for loop in polygon.loop_indices:
            colours.data[loop].color = [c * uv[loop].uv[1] for c in base] + [1]
    mesh.materials.append(material())

    if 'Sun' not in bpy.data.objects:
        sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN'))
        sun.data.energy, sun.rotation_euler = 3, (math.radians(45), math.radians(-20), math.radians(-150))
        camera = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera'))
        for new in (sun, camera):
            scene.collection.objects.link(new)
        scene.camera = camera
        scene.world = bpy.data.worlds.new('World')
        scene.world.use_nodes = True
        next(n for n in scene.world.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (.75, .85, 1, 1)
        scene.render.resolution_x = scene.render.resolution_y = 560
        scene.view_settings.view_transform = 'Standard'
        scene.render.image_settings.file_format = 'JPEG'
    camera = scene.camera
    corners = [Vector(c) for c in thing.bound_box]
    middle = sum(corners, Vector()) / 8
    size = max((c - middle).length for c in corners)
    camera.data.lens = 60
    # The front looks at +y here
    for view, direction in (('day', (.25, .55, 1.15)), ('front', (-.55, 1, .42))):
        away = Vector(direction).normalized()
        camera.location = middle + away * size * 3.7
        camera.rotation_euler = away.to_track_quat('Z', 'Y').to_euler()
        scene.render.filepath = str(folder / f'{thing.name}_{view}.jpg')
        bpy.ops.render.render(write_still=True)
