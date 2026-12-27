"""Small modelling kit for the restaurant pieces. Runs inside Blender, without any add-on.

Everything is given in Unity's axes: x right, y up, z forward, metres. The day camera looks from -z.
A piece is one mesh with one material. The first uv holds the palette part (u) and the baked ambient
occlusion (v), the second uv is in metres with u along the grain and places the detail texture.
"""
import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector
from mathutils.bvhtree import BVHTree

from palette import PARTS, WIDTH

TAU = 2 * math.pi
BURIED = 0.4
LOOKED_UNDER = 1.0   # metres. Players look up at what is higher


def to_blender(p):
    return Vector((-p[0], -p[2], p[1]))


def turn(rot):
    """Unity euler angles in degrees, applied like Unity does: z, then x, then y."""
    x, y, z = (math.radians(a) for a in rot)
    return Matrix.Rotation(y, 4, 'Y') @ Matrix.Rotation(x, 4, 'X') @ Matrix.Rotation(z, 4, 'Z')


class Piece:
    def __init__(self, name, ground=True, underside=None):
        """ground: the floor darkens the piece. underside: it can be seen from below, as is usual without ground."""
        self.name, self.ground, self.underside = name, ground, not ground if underside is None else underside
        self.verts, self.faces, self.parts, self.uvs = [], [], [], []
        self.random = random.Random(name)
        self.origin = Matrix.Identity(4)

    def at(self, pos=(0, 0, 0), rot=(0, 0, 0), scale=1):
        """Moves everything that is added after this."""
        self.origin = Matrix.Translation(pos) @ turn(rot) @ Matrix.Scale(scale, 4)
        return self

    def add(self, verts, faces, part, pos=(0, 0, 0), rot=(0, 0, 0), grain=None):
        """part is a palette name, or one name per face."""
        verts = [Vector(v) for v in verts]
        size = [max(v[a] for v in verts) - min(v[a] for v in verts) for a in range(3)]
        along = 'xyz'.index(grain) if grain else size.index(max(size))
        shift = (self.random.random() * 4, self.random.random() * 4)
        place = self.origin @ Matrix.Translation(pos) @ turn(rot)
        start = len(self.verts)
        self.verts += [place @ v for v in verts]
        for i, face in enumerate(faces):
            points = [verts[k] for k in face]
            normal = Vector((0, 0, 0))
            for a, b in zip(points, points[1:] + points[:1]):
                normal += a.cross(b)
            flat = max(range(3), key=lambda a: abs(normal[a]))
            u, v = [a for a in range(3) if a != flat]
            if v == along:
                u, v = v, u
            self.uvs.append([(p[u] + shift[0], p[v] + shift[1]) for p in points])
            self.faces.append([start + k for k in face])
            self.parts.append(part if isinstance(part, str) else part[i])

    # --- shapes

    def box(self, part, pos, size, r=0.02, rot=(0, 0, 0), seg=1, grain=None, taper=1):
        """Box with rounded edges. taper scales the top."""
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts:
            k = taper if v.co.y > 0 else 1
            v.co = Vector((v.co.x * size[0] * k, v.co.y * size[1], v.co.z * size[2] * k))
        r = min(r, min(size) * 0.49)
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=r, segments=seg, profile=0.5, affect='EDGES')
        bm.verts.index_update()
        self.add([v.co[:] for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces], part, pos, rot, grain)
        bm.free()

    def rings(self, rings, part, pos=(0, 0, 0), rot=(0, 0, 0), grain=None, closed=True):
        """Skin over rings of equally many points. A ring of one point closes the end, others get a flat cap."""
        verts, faces, parts, index = [], [], [], []
        for ring in rings:
            index.append(list(range(len(verts), len(verts) + len(ring))))
            verts += ring
        n = max(len(r) for r in rings)
        names = [part] * (len(rings) - 1) if isinstance(part, str) else part
        for a, b, name in zip(index, index[1:], names):
            for k in range(n if closed else n - 1):
                j = (k + 1) % n
                if len(a) == 1:
                    face = [a[0], b[j], b[k]]
                elif len(b) == 1:
                    face = [a[k], a[j], b[0]]
                else:
                    face = [a[k], a[j], b[j], b[k]]
                faces.append(face)
                parts.append(name)
        for ring, name in ((index[0], names[0]), (index[-1], names[-1])):
            if len(ring) > 1:
                faces.append(ring)
                parts.append(name)
        self.add(verts, faces, parts, pos, rot, grain)

    def lathe(self, part, pos, profile, n=16, rot=(0, 0, 0), wave=None, squash=(1, 1), grain='y'):
        """Turns (radius, height) points around y. wave(angle, height) scales the radius."""
        rings = []
        for r, y in profile:
            if r == 0:
                rings.append([(0, y, 0)])
                continue
            ring = []
            for k in range(n):
                a = TAU * k / n
                s = r * (wave(a, y) if wave else 1)
                ring.append((math.cos(a) * s * squash[0], y, math.sin(a) * s * squash[1]))
            rings.append(ring)
        self.rings(rings, part, pos, rot, grain)

    def ball(self, part, pos, size, n=10, rows=6, rot=(0, 0, 0), lumps=0, grain=None):
        shape = random.Random(self.random.random())
        rings = []
        for i in range(rows + 1):
            t = math.pi * i / rows
            if i in (0, rows):
                rings.append([(0, -math.cos(t) * size[1], 0)])
                continue
            ring = []
            for k in range(n):
                a = TAU * (k + 0.5 * (i % 2)) / n
                s = 1 + lumps * shape.uniform(-1, 1)
                ring.append((math.cos(a) * math.sin(t) * size[0] * s, -math.cos(t) * size[1] * s,
                             math.sin(a) * math.sin(t) * size[2] * s))
            rings.append(ring)
        self.rings(rings, part, pos, rot, grain)

    def tube(self, part, points, r, n=8, pos=(0, 0, 0), rot=(0, 0, 0), flat=1):
        """Round bar through the points. r is one radius or one per point."""
        points = [Vector(p) for p in points]
        radii = r if isinstance(r, (list, tuple)) else [r] * len(points)
        first = (points[1] - points[0]).normalized()
        side = first.cross(Vector((0, 0, 1)) if abs(first.z) < 0.9 else Vector((0, 1, 0))).normalized()
        rings = []
        for i, (p, radius) in enumerate(zip(points, radii)):
            ahead = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            side = (side - ahead * side.dot(ahead)).normalized()
            up = ahead.cross(side)
            ends = [(ahead * -radius * 0.35, 0.65)] if i == 0 else []
            ends.append((Vector((0, 0, 0)), 1))
            if i == len(points) - 1:
                ends.append((ahead * radius * 0.35, 0.65))
            for shift, k in ends:
                rings.append([(p + shift + (side * math.cos(TAU * j / n) + up * math.sin(TAU * j / n) * flat) * radius * k)[:]
                              for j in range(n)])
        self.rings(rings, part, pos, rot)

    def slab(self, part, outline, height, r=0.02, pos=(0, 0, 0), rot=(0, 0, 0), side=None, dome=0, grain=None):
        """Flat shape with a rounded edge, lying on y = 0. outline holds (x, z) points around the origin."""
        def ring(inset, y):
            out = []
            for x, z in outline:
                k = max(0.0, 1 - inset / math.hypot(x, z))
                out.append((x * k, y, z * k))
            return out
        rings = [ring(r, 0), ring(0, r), ring(0, height - r), ring(r, height), [(0, height + dome, 0)]]
        edge = side or part
        self.rings(rings, [edge, edge, edge, part], pos, rot, grain)

    # --- mesh

    def build(self):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata([to_blender(v) for v in self.verts], [], self.faces)
        palette = mesh.uv_layers.new(name='Palette')
        detail = mesh.uv_layers.new(name='Detail')
        for polygon, uvs in zip(mesh.polygons, self.uvs):
            polygon.use_smooth = True
            for loop, uv in zip(polygon.loop_indices, uvs):
                detail.data[loop].uv = uv
        # The shapes are closed, so Blender can tell the outside
        names = mesh.attributes.new('part', 'INT', 'FACE')
        names.data.foreach_set('value', [list(PARTS).index(p) for p in self.parts])
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(mesh)
        bm.free()

        thing = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(thing)
        bpy.context.view_layer.objects.active = thing
        self.drop_hidden(mesh)
        mesh.set_sharp_from_angle(angle=math.radians(65))
        weighted = thing.modifiers.new('Normals', 'WEIGHTED_NORMAL')
        weighted.keep_sharp = True
        bpy.ops.object.modifier_apply(modifier=weighted.name)

        light = self.occlusion(mesh)
        part = mesh.attributes['part'].data
        palette = mesh.uv_layers['Palette']
        for polygon in mesh.polygons:
            for loop in polygon.loop_indices:
                palette.data[loop].uv = ((part[polygon.index].value + 0.5) / WIDTH, light[loop])
        mesh.calc_loop_triangles()
        print(f'PIECE {self.name} triangles {len(mesh.loop_triangles)}')
        return thing

    def drop_hidden(self, mesh, rays=48, largest=0.3):
        """Removes the faces nobody can see: inside other shapes, or on the floor. Big faces stay, a part of them may show."""
        tree = BVHTree.FromPolygons([v.co for v in mesh.vertices], [p.vertices for p in mesh.polygons])
        directions = []
        for i in range(rays):
            up = (i + 0.5) / rays
            out = math.sqrt(1 - up * up)
            directions.append((math.cos(i * 2.39996) * out, math.sin(i * 2.39996) * out, up))

        def seen(point, normal):
            facing = normal.to_track_quat('Z', 'Y')
            start = point + normal * 0.002
            for direction in directions:
                ray = facing @ Vector(direction)
                if ray.z < -0.02 and not self.underside and start.z < LOOKED_UNDER:
                    continue
                if tree.ray_cast(start, ray)[0] is None:
                    return True
            return False

        hidden = []
        for polygon in mesh.polygons:
            corners = [mesh.vertices[v].co for v in polygon.vertices]
            points = [polygon.center] + [polygon.center.lerp(c, k) for c in corners for k in (0.5, 0.95)]
            if not self.underside and max(c.z for c in corners) < 0.02 and polygon.normal.z < -0.1:
                hidden.append(polygon.index)
            elif polygon.area < largest and not any(seen(p, polygon.normal) for p in points):
                hidden.append(polygon.index)
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in hidden], context='FACES')
        bm.to_mesh(mesh)
        bm.free()

    def occlusion(self, mesh, rays=56, reach=0.45):
        """How much of the surroundings each corner of each face sees, 0 to 1."""
        tree = BVHTree.FromPolygons([v.co for v in mesh.vertices], [p.vertices for p in mesh.polygons])
        directions = []
        for i in range(rays):
            up = math.sqrt((i + 0.5) / rays)
            out = math.sqrt(1 - up * up)
            directions.append((math.cos(i * 2.39996) * out, math.sin(i * 2.39996) * out, up))

        def look(point, normal):
            facing = normal.to_track_quat('Z', 'Y')
            start = point + normal * 0.006
            seen = 0.0
            for direction in directions:
                ray = facing @ Vector(direction)
                distance = tree.ray_cast(start, ray, reach)[3]
                if self.ground and ray.z < -1e-4:
                    floor = max(0.0, start.z) / -ray.z
                    distance = min(distance, floor) if distance is not None else floor
                seen += 1 if distance is None else min(1, distance / reach) ** 0.7
            return seen / rays

        corners = [look(v.co, v.normal) for v in mesh.vertices]
        light = [0.0] * len(mesh.loops)
        for polygon in mesh.polygons:
            for loop in polygon.loop_indices:
                vertex = mesh.loops[loop].vertex_index
                seen = corners[vertex]
                if seen < BURIED:   # a corner inside another shape would darken the visible rest of its face
                    point = mesh.vertices[vertex].co
                    seen = max(seen, *(look(point.lerp(polygon.center, k), polygon.normal) for k in (0.3, 0.6)))
                light[loop] = seen
        return light
