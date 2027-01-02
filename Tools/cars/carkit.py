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


HEX = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
GROUPS = {'paint': 'body', 'glass': 'windows', 'lamp': 'lamps', 'tail': 'lamps', 'amber': 'lamps', 'badge': 'badges'}


class Shaped(Car):
    """A car built from a few curves along its length, a cabin lofted from belt to roof, and
    panels laid on both. Every piece goes to the part its material belongs to.

    The shape holds: length, axles, radius, arches, curves `width`, `crease`, `shoulder`, `deck`
    and `floor` by distance from the nose, corner `radii`, the section's `tuck`, `rocker`, `edge`
    and `inner` as shares of the width, `nose` (sweep, chin, top) and `tail` (sweep, chin, from
    which height), `flare` (width, lift, material) and `flare_from`, where round the arch it
    starts in half turns, and the cabin's `front`, `back`, `w`, `z` and `bow`, each at belt and roof."""

    def __init__(self, name, **s):
        super().__init__(name, s['length'])
        self.s, self.groups = s, {}
        self.f = {k: curve(s[k]) for k in ('width', 'crease', 'shoulder', 'deck', 'floor')}
        L = self.length
        us = s.get('stations') or ([0, .03, .09, .18, .3, .45, .62] + [.8 + i * (L - 1.35) / 15 for i in range(16)]
                                   + [L - .36, L - .18, L - .06, L])
        self.body = self.loft('body', [self._section(u) for u in us], ['paint'])
        self.groups['body'] = [self.body]
        self.surface(self.body)
        for u, r in zip(s['axles'], s['arches']):
            for q in (-1, 1):
                self.cut(self.body, self.tube('arch', (q * .64, self.y(u), s['radius'] + .005), (q, 0, 0),
                                              [(0, r), (.6, r)], ['trim'], k=s.get('arch_sides', 40)))
        self._flares()
        self._cabin()

    def keep(self, ob, material):
        self.groups.setdefault(GROUPS.get(material, 'trim'), []).append(ob)
        return ob

    def _lean(self, u, x, z):
        s, L = self.s, self.length
        a, b = max(0, 1 - u / .7) ** 1.5, max(0, 1 - (L - u) / .5) ** 1.5
        x = abs(x) / .9
        (sweep, chin, top, mid), (bow, tuck, high) = s['nose'], s['tail']
        return (u + a * (sweep * x ** 2.4 + chin * max(0, mid - .02 - z) ** 1.5 + top * max(0, z - mid))
                - b * (bow * x ** 2.4 + tuck * max(0, high - z) ** 1.7))

    def _section(self, u):
        s = self.s
        w, zc, zs, zd, zb = (self.f[k](u) for k in ('width', 'crease', 'shoulder', 'deck', 'floor'))
        zs = max(zs, zc + .05)
        pts = [(0, zb), (w * s['tuck'], zb), (w * s['rocker'], zb + .09), (w, zc), (w * s['edge'], zs),
               (w * s.get('inner', .70), zd + .004), (0, zd + .016)]
        return [Vector((p.x, self.y(self._lean(u, p.x, p.y)), p.y)) for p in rounded(pts, s['radii'])]

    def _flares(self):
        s = self.s
        wide, lift, material = s.get('flare', (.022, .012, 'paint'))
        low, steps = s.get('flare_from', -.06), 14
        for u, r in zip(s['axles'], s['arches']):
            for i in range(steps):
                a0, a1 = (math.pi * (low + (1 - 2 * low) * (i + k) / steps) for k in (0, 1))
                q = [(u + math.cos(a) * d, s['radius'] + .005 + math.sin(a) * d)
                     for a, d in ((a0, r + .003), (a1, r + .003), (a1, r + wide), (a0, r + wide))]
                q = [(a, min(z, self.f['shoulder'](a) - .012)) for a, z in q]
                self.panel('side', q, lift, material, (1, 1), .04)

    # The cabin. Columns of a ring: 0 is the middle of the windscreen, 2 its corner, 3 to 8 the
    # side, 9 the corner of the rear screen, and 11 its middle.
    def ring(self, t):
        s = self.s
        m = lambda k: s[k][0] + (s[k][1] - s[k][0]) * t
        g = s.get('bulge', .045) * math.sin(math.pi * t)
        front, back, w, z, bow = m('front'), m('back'), m('w') + g, m('z') + g * .25, m('bow')
        pts = [(0, front), (w * .5, front + bow * .22), (w * .90, front + bow), (w * .99, front + bow + .09)]
        pts += [(w, front + bow + (back - front - bow) * k) for k in s.get('side', (.34, .50, .66, .80))]
        pts += [(w * .95, back - .03), (w * .86, back), (w * .43, back + .02), (0, back + .025)]
        mid, half = (s['front'][1] + s['back'][1]) / 2, max(.5, (s['back'][1] - s['front'][1]) / 2)
        return [Vector((x, self.y(u), z - (.02 * ((u - mid) / half) ** 2 - .016 * (1 - (x / w) ** 2) if t == 1 else 0)))
                for x, u in pts]

    def _cabin(self):
        rings = [self.ring(t) for t in (0, .10, .30, .55, .80, .92, 1)]
        full = [r + [Vector((-p.x, p.y, p.z)) for p in r[1:-1]][::-1] for r in rings]
        k, n = len(rings[0]), len(full[0])
        faces = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j)
                 for i in range(len(full) - 1) for j in range(n)]
        b = (len(full) - 1) * n
        faces += [tuple(dict.fromkeys((b + j, b + j + 1, b + (n - j - 1) % n, b + (n - j) % n))) for j in range(k - 1)]
        self.upper = self.mesh('upper', [p for r in full for p in r], faces, ['paint'])

    def pane(self, j0, j1, t0, t1, material='glass', off=.008, nt=4):
        """A pane between two columns and two heights (0 belt, 1 roof) of the cabin, on both sides."""
        def at(j, t):
            r, i = self.ring(t), min(int(j), 10)
            return r[i].lerp(r[i + 1], j - i)
        js = sorted({j0, j1} | set(range(math.ceil(j0), math.floor(j1) + 1)))
        v = []
        for a in range(nt + 1):
            t = t0 + (t1 - t0) * a / nt
            for j in js:
                e = at(min(j + .01, 11), t) - at(max(j - .01, 0), t)
                h = at(j, min(t + .01, .99)) - at(j, max(t - .01, 0))
                v.append(at(j, t) + h.cross(e).normalized() * off)
        w, c = len(js), len(v)
        fs = [(a * w + i, a * w + i + 1, (a + 1) * w + i + 1, (a + 1) * w + i) for a in range(nt) for i in range(w - 1)]
        return self.keep(self.mesh('pane', v + [Vector((-p.x, p.y, p.z)) for p in v],
                                   fs + [tuple(q + c for q in g) for g in fs], [material]), material)

    def screens(self, side=(3.12, 6.1), panes=((3.25, 5.0), (5.12, 5.95)), low=.16, rear=(.10, .90)):
        """The usual glazing: windscreen, side panes in one dark frame, and the rear screen."""
        self.pane(0, 1.93, .03, .97, 'trim', .004)
        self.pane(0, 1.86, .07, .93)
        self.pane(side[0], side[1], low - .05, .92, 'trim', .004)
        for a, b in panes:
            self.pane(a, b, low, .88)
        if rear:
            self.pane(8.95, 11, rear[0] - .05, rear[1] + .05, 'trim', .004)
            self.pane(9.1, 11, rear[0], rear[1])

    def louvres(self, count, top, step, deep):
        for i in range(count):
            t = top - i * step
            p, q = self.ring(t)[10], self.ring(t - deep)[10]
            x0, x1 = self.ring(t)[9].x - .07, self.ring(t - deep)[9].x - .07
            self.keep(self.mesh('slat', [Vector((a, c.y - d, c.z + e)) for a, c, d, e in (
                (-x0, p, 0, .010), (x0, p, 0, .010), (x1, q, .012, .030), (-x1, q, .012, .030),
                (-x0, p, 0, -.004), (x0, p, 0, -.004), (x1, q, .012, .018), (-x1, q, .012, .018))], HEX, ['trim']), 'trim')

    # Details.
    def panel(self, view, quad, lift, material='trim', n=(1, 1), depth=.01, both=True):
        return self.keep(self.patch('panel', view, quad, lift, material, n, depth, both), material)

    def gap(self, view, points):
        for o in self.line('gap', view, points):
            self.keep(o, 'trim')

    def hull(self, points, material, both=True):
        """Eight free corners given as (x, u, z): four below, then the four above them."""
        v = [Vector((x, self.y(u), z)) for x, u, z in points]
        return [self.keep(self.mesh('hull', [Vector((p.x * q, p.y, p.z)) for p in v], HEX, [material], angle=20), material)
                for q in ((1, -1) if both else (1,))]

    def slab(self, x, u, z, material='trim', both=True):
        self.keep(self.box('slab', (x[0], u[0], z[0]), (x[1], u[1], z[1]), material, both), material)

    def disc(self, view, a, c, r, material, out=.012, bezel='trim'):
        """A round lamp in its bezel, on both sides."""
        for q in ((-1, 1) if a else (1,)):
            d = -self.VIEWS[view]
            p = self.tree.ray_cast(self._start(view, a * q, c), -d)[0]
            self.keep(self.tube('disc', p, d, [(-.05, r), (out, r), (out + .004, r * .82), (out + .006, .001)],
                                [bezel, material], [0, 0, 1], 20, False), material)

    def pipes(self, xs, z, r, back=.17):
        for x in xs:
            for q in ((-1, 1) if x else (1,)):
                self.keep(self.tube('pipe', (q * x, self.y(self.length - back), z), (0, -1, 0),
                                    [(0, r), (.17, r), (.17, r * .8), (.03, r * .8)], ['rim', 'trim'], [0, 0, 1], 16), 'trim')

    def emblem(self, view, at, shapes, size=.05):
        """Our own badge: outlines in a unit square, x to the right and y up, around (0, `at`)."""
        g = -1 if view == 'top' else 1
        for quad in shapes:
            self.panel(view, [(x * size, at + g * y * size) for x, y in quad], .005, 'badge', (1, 1), .008, False)

    def mirrors(self, x, u, z, size=1, material='paint'):
        for q in (-1, 1):
            v, m = [], 10
            for du, a, c in ((-.12, .55, .6), (-.08, .90, .9), (0, 1, 1), (.035, .96, .96)):
                for i in range(m):
                    g = 2 * math.pi * i / m
                    h, k = math.cos(g), math.sin(g)
                    v.append(Vector((q * (x + .085 * size * a * abs(h) ** .6 * math.copysign(1, h)), self.y(u + du),
                                     z + .042 * size * c * abs(k) ** .6 * math.copysign(1, k))))
            fs = [(a * m + i, a * m + (i + 1) % m, (a + 1) * m + (i + 1) % m, (a + 1) * m + i) for a in range(3) for i in range(m)]
            self.keep(self.mesh('mirror', v, fs + [tuple(range(m))], [material]), material)
            self.keep(self.mesh('back', v[-m:], [tuple(range(m))], ['trim']), 'trim')
        a, b = x - .215, x - .035
        self.hull([(a, u - .07, z - .095), (a, u, z - .095), (b, u + .01, z - .025), (b, u - .05, z - .025),
                   (a, u - .07, z - .075), (a, u, z - .075), (b, u + .01, z - .005), (b, u - .05, z - .005)], 'trim')

    def wheel(self, rim, spokes, near, far, inner=.045, hub=.06, dish=.03, wide=.11, spoke='rim'):
        """One wheel: `spokes` blades, given by their half angles at the hub and at the rim."""
        R = self.s['radius']
        w = [self.tube('tyre', (0, 0, 0), (1, 0, 0), [(-wide - .01, rim), (-wide - .01, R - .025), (-wide + .015, R), (wide - .025, R),
                                                       (wide - .002, R - .025), (wide - .002, rim + .008), (wide - .02, rim)], ['tyre'], k=32, caps=False),
             self.tube('dish', (0, 0, 0), (1, 0, 0), [(wide - .006, rim + .010), (wide - .006, rim - .010), (dish, rim - .022), (dish - .01, .001)],
                       ['rim', 'trim'], [0, 0, 1], 32, False)]
        pt = lambda r, a, x: Vector((x, r * math.cos(a), r * math.sin(a)))
        for i in range(spokes):
            a = 2 * math.pi * i / spokes
            c = [(inner, a - near), (inner, a + near), (rim - .010, a + far), (rim - .010, a - far)]
            w.append(self.mesh('spoke', [pt(r, g, wide - (.026 if r < .2 else .016)) for r, g in c]
                               + [pt(r, g, dish + .005) for r, g in c], HEX, [spoke]))
        w.append(self.tube('hub', (0, 0, 0), (1, 0, 0), [(dish, hub), (wide - .02, hub * .96), (wide - .012, hub * .6), (wide - .011, .001)],
                           ['rim'], k=20, caps=False))
        self.rolling = self.join('wheel', w)

    def done(self, track, path=None):
        for name, obs in self.groups.items():
            self.join(name, obs)
        front, rear = self.s['axles']
        self.wheels(track, front, rear, self.s['radius'], self.rolling)
        if path:
            self.finish(path)
        return self


def main(build):
    import sys
    build(sys.argv[1])
