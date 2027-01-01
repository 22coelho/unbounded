"""Builds car bodies for the game in Blender's Python module (pip install bpy).

A car is described in metres: u runs back from the nose, x to the car's right, z up.
In Blender the nose points along +Y, which the FBX exporter writes as -Z, the way
ImportedCars expects it. Every part stays at the top level of the file: with one
common parent Unity would make that parent the root, and Spawn would reset its rotation.
"""
import math


import bpy  # first: it brings the next three along
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def curve(points):
    """A smooth curve through (u, value) points that never overshoots them (monotone cubic)."""
    xs, ys = [p[0] for p in points], [p[1] for p in points]
    n = len(xs)
    d = [(ys[i + 1] - ys[i]) / (xs[i + 1] - xs[i]) for i in range(n - 1)]
    m = [d[0]] + [0 if d[i - 1] * d[i] <= 0 else 2 * d[i - 1] * d[i] / (d[i - 1] + d[i])
                  for i in range(1, n - 1)] + [d[-1]]

    def at(u):
        if u <= xs[0]:
            return ys[0]
        if u >= xs[-1]:
            return ys[-1]
        i = next(k for k in range(n - 1) if u <= xs[k + 1])
        h = xs[i + 1] - xs[i]
        t = (u - xs[i]) / h
        return ((1 + 2 * t) * (1 - t) ** 2 * ys[i] + t * (1 - t) ** 2 * h * m[i]
                + t * t * (3 - 2 * t) * ys[i + 1] + t * t * (t - 1) * h * m[i + 1])
    return at


def rounded(points, radii, steps=3):
    """A polyline with its inner corners rounded. Always the same number of points."""
    out = [Vector(points[0])]
    for i in range(1, len(points) - 1):
        a, p, b = (Vector(points[k]) for k in (i - 1, i, i + 1))
        r = min(radii[i - 1], (a - p).length * .48, (b - p).length * .48)
        s, e = p + (a - p).normalized() * r, p + (b - p).normalized() * r
        for k in range(steps + 1):
            t = k / steps
            out.append(s * (1 - t) ** 2 + p * (2 * t * (1 - t)) + e * t * t)
    out.append(Vector(points[-1]))
    return out


class Car:
    def __init__(self, name, length):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        self.name, self.length, self.tree = name, length, None

    def y(self, u):
        return self.length / 2 - u

    @staticmethod
    def material(name):
        return bpy.data.materials.get(name) or bpy.data.materials.new(name)

    def mesh(self, name, verts, faces, materials, slots=None, angle=32):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in verts], [], faces)
        for m in materials:
            me.materials.append(self.material(m))
        if slots:
            for p, s in zip(me.polygons, slots):
                p.material_index = s
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        self.smooth(ob, angle)
        return ob

    @staticmethod
    def smooth(ob, angle=32):
        ob.data.shade_smooth()
        ob.data.set_sharp_from_angle(angle=math.radians(angle))

    def loft(self, name, sections, materials, slot=None):
        """A closed body through half sections, each from the floor's middle to the roof's, mirrored."""
        k = len(sections[0])
        rows = [[Vector((-p.x, p.y, p.z)) for p in s[1:-1]][::-1] for s in sections]
        rows = [list(s) + r for s, r in zip(sections, rows)]
        n = len(rows[0])
        verts = [p for r in rows for p in r]
        faces, slots = [], []
        for i in range(len(rows) - 1):
            for j in range(n):
                faces.append((i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j))
                half = j if j < k - 1 else n - 1 - j
                slots.append(slot(i, half) if slot else 0)
        for i, base in ((0, 0), (len(rows) - 1, (len(rows) - 1) * n)):
            # Strips between the left and right halves keep the ends free of long fans.
            for j in range(k - 1):
                a, b = base + j, base + j + 1
                c, d = base + (n - j - 1) % n, base + (n - j) % n
                f = tuple(dict.fromkeys((a, b, c, d)))
                if len(f) > 2:
                    faces.append(f)
                    slots.append(slot(-1 if i == 0 else -2, j) if slot else 0)
        return self.mesh(name, verts, faces, materials, slots)

    def cut(self, ob, cutter):
        """Takes a shape out of a body. The cut walls keep the cutter's material."""
        for m in cutter.data.materials:
            if m.name not in ob.data.materials:
                ob.data.materials.append(m)
        mod = ob.modifiers.new('cut', 'BOOLEAN')
        mod.object, mod.operation, mod.solver = cutter, 'DIFFERENCE', 'EXACT'
        mod.material_mode = 'TRANSFER'
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier='cut')
        bpy.data.objects.remove(cutter)
        self.smooth(ob)

    def tube(self, name, center, axis, rings, materials, slots=None, k=24, caps=True):
        """A turned shape: rings of (distance along the axis, radius)."""
        a = Vector(axis).normalized()
        e1 = a.orthogonal().normalized()
        e2 = a.cross(e1)
        c = Vector(center)
        verts = [c + a * d + (e1 * math.cos(2 * math.pi * i / k) + e2 * math.sin(2 * math.pi * i / k)) * r
                 for d, r in rings for i in range(k)]
        faces, s = [], []
        for j in range(len(rings) - 1):
            for i in range(k):
                faces.append((j * k + i, j * k + (i + 1) % k, (j + 1) * k + (i + 1) % k, (j + 1) * k + i))
                s.append(slots[j] if slots else 0)
        if caps:
            faces += [tuple(range(k)), tuple(range((len(rings) - 1) * k, len(rings) * k))]
            s += [slots[0] if slots else 0, slots[-1] if slots else 0]
        return self.mesh(name, verts, faces, materials, s)

    def surface(self, *obs):
        """What patches are laid on from now on."""
        verts, polys = [], []
        for o in obs:
            b = len(verts)
            verts += [v.co.copy() for v in o.data.vertices]
            polys += [[b + i for i in p.vertices] for p in o.data.polygons]
        self.tree = BVHTree.FromPolygons(verts, polys)

    VIEWS = {'side': Vector((-1, 0, 0)), 'front': Vector((0, -1, 0)),
             'rear': Vector((0, 1, 0)), 'top': Vector((0, 0, -1))}

    def _start(self, view, a, b):
        return {'side': Vector((3, self.y(a), b)), 'front': Vector((a, 5, b)),
                'rear': Vector((a, -5, b)), 'top': Vector((a, self.y(b), 3))}[view]

    def patch(self, name, view, quad, lift, material, n=(1, 1), depth=.02, both=True, flat=False):
        """A panel laid on the body, seen from a side: 'side' corners are (u, z), 'front' and
        'rear' are (x, z), 'top' is (x, u). It stands `lift` proud and is closed down into the
        body by `depth`. With `both` it is repeated on the other side of the car."""
        d = self.VIEWS[view]
        nu, nv = n
        q = [Vector(p) for p in quad]
        top = []
        for j in range(nv + 1):
            for i in range(nu + 1):
                s, t = i / nu, j / nv
                p = (q[0] * (1 - s) + q[1] * s) * (1 - t) + (q[3] * (1 - s) + q[2] * s) * t
                o = self._start(view, p.x, p.y)
                hit = self.tree.ray_cast(o, d)
                if hit[0] is None:
                    raise ValueError(f'{name}: nothing of the body at {tuple(p)} from the {view}')
                top.append(hit[0] - d * lift)
        if flat:
            m = max((v.dot(-d) for v in top))
            top = [v + d * (v.dot(-d) - m) * 1 for v in top]
        low = [v + d * (lift + depth) for v in top]
        w = nu + 1
        idx = lambda i, j: j * w + i
        faces = [(idx(i, j), idx(i + 1, j), idx(i + 1, j + 1), idx(i, j + 1)) for j in range(nv) for i in range(nu)]
        b = len(top)
        rim = ([idx(i, 0) for i in range(nu)] + [idx(nu, j) for j in range(nv)]
               + [idx(i, nv) for i in range(nu, 0, -1)] + [idx(0, j) for j in range(nv, 0, -1)])
        faces += [(rim[i], rim[(i + 1) % len(rim)], rim[(i + 1) % len(rim)] + b, rim[i] + b) for i in range(len(rim))]
        verts = top + low
        if both:
            c = len(verts)
            verts = verts + [Vector((-v.x, v.y, v.z)) for v in verts]
            faces = faces + [tuple(i + c for i in f) for f in faces]
        return self.mesh(name, verts, faces, [material])

    def line(self, name, view, points, width=.008, lift=.0035, material='trim', both=True, step=.05):
        """A panel gap: a thin dark strip along a polyline on the body."""
        made = []
        for i in range(len(points) - 1):
            a, b = Vector(points[i]), Vector(points[i + 1])
            t = (b - a).normalized()
            s = Vector((-t.y, t.x)) * width / 2
            a, b = a - t * width / 2, b + t * width / 2
            made.append(self.patch(f'{name}{i}', view, [a - s, b - s, b + s, a + s], lift, material,
                                   (max(1, round((b - a).length / step)), 1), .006, both))
        return made

    def box(self, name, lo, hi, material, both=False, shear=0):
        """A block between two corners given as (x, u, z). `shear` moves its top back."""
        v = []
        for z in (0, 1):
            for x, u in ((0, 0), (1, 0), (1, 1), (0, 1)):
                v.append(Vector(((lo[0], hi[0])[x], self.y((lo[1], hi[1])[u] + shear * z), (lo[2], hi[2])[z])))
        f = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        if both:
            v += [Vector((-p.x, p.y, p.z)) for p in v]
            f += [tuple(i + 8 for i in q) for q in f]
        return self.mesh(name, v, f, [material])

    def join(self, name, obs):
        obs = [o for x in obs for o in (x if isinstance(x, list) else [x])]
        bpy.ops.object.select_all(action='DESELECT')
        for o in obs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = obs[0]
        bpy.ops.object.join()
        obs[0].name = obs[0].data.name = name
        return obs[0]

    def wheels(self, track, front, rear, radius, wheel):
        """Four anchors, with the one real wheel below the right front anchor."""
        for name, side, u in (('wheel_lf_dummy', -1, front), ('wheel_rf_dummy', 1, front),
                              ('wheel_lb_dummy', -1, rear), ('wheel_rb_dummy', 1, rear)):
            e = bpy.data.objects.new(name, None)
            e.location = (side * track, self.y(u), radius)
            bpy.context.collection.objects.link(e)
            if name == 'wheel_rf_dummy':
                wheel.parent = e

    def finish(self, path):
        """Gives every mesh texture coordinates, checks the file's rules, and exports it."""
        triangles = 0
        for o in [o for o in bpy.data.objects if o.type == 'MESH']:
            me = o.data
            uv = me.uv_layers.new(name='UVMap') if not me.uv_layers else me.uv_layers[0]
            for p in me.polygons:
                axis = max(range(3), key=lambda i: abs(p.normal[i]))
                for li in p.loop_indices:
                    co = me.vertices[me.loops[li].vertex_index].co
                    uv.data[li].uv = [co[i] for i in range(3) if i != axis]
            me.calc_loop_triangles()
            triangles += len(me.loop_triangles)
        top = [o for o in bpy.data.objects if o.parent is None]
        assert len(top) > 1, 'With one top-level part Unity would make it the root.'
        assert triangles <= 15000, f'{self.name} has {triangles} triangles.'
        bpy.ops.export_scene.fbx(filepath=path, object_types={'MESH', 'EMPTY'}, mesh_smooth_type='OFF')
        print(self.name, triangles, 'triangles,', len(top), 'top-level parts')
