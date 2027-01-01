"""VELARCA: our take on the Italian wedge of the 1980s."""
import math

from carkit import Car, Vector, curve, rounded

L, WB_F, WB_R, R = 4.46, 1.00, 3.56, .335

width = curve([(0, .84), (.25, .90), (.9, .945), (1.9, .935), (2.6, .965), (3.4, 1.0), (4.1, .985), (L, .95)])
crease = curve([(0, .40), (.6, .50), (1.6, .60), (3.0, .68), (L, .70)])
shoulder = curve([(0, .47), (.35, .60), (.95, .765), (1.45, .765), (2.3, .785), (3.3, .87), (4.0, .875), (L, .85)])
deck = curve([(0, .48), (.35, .58), (.9, .70), (1.35, .745), (2.3, .78), (3.2, .845), (4.0, .865), (L, .86)])
floor = curve([(0, .165), (.25, .15), (1, .145), (3.6, .155), (L, .25)])


def lean(u, x, z):
    """The nose and tail are bowed in plan and tucked in below."""
    f, r = max(0, 1 - u / .7) ** 1.5, max(0, 1 - (L - u) / .5) ** 1.5
    a = abs(x) / .9
    return u + f * (.15 * a ** 2.4 + .3 * max(0, .36 - z) ** 1.5 + .55 * max(0, z - .36)) - r * (.05 * a ** 2.4 + .8 * max(0, .62 - z) ** 1.7)


def section(car, u):
    w, zc, zs, zd, zb = width(u), crease(u), shoulder(u), deck(u), floor(u)
    zs = max(zs, zc + .05)
    pts = [(0, zb), (w * .90, zb), (w * .955, zb + .09), (w, zc), (w * .885, zs), (w * .72, zd + .004), (0, zd + .018)]
    return [Vector((p.x, car.y(lean(u, p.x, p.y)), p.y))
            for p in rounded(pts, [.04, .07, .035, .05, .10])]


def build(path=None):
    car = Car('Velarca', L)
    us = [0, .03, .09, .18, .3, .45, .62, .8, 1.0, 1.2, 1.4, 1.65, 1.9, 2.15, 2.4, 2.65, 2.9, 3.15, 3.4, 3.65, 3.9, 4.1, 4.28, 4.4, L]
    body = car.loft('body', [section(car, u) for u in us], ['paint'])
    car.surface(body)

    # Arches, a touch flat on top like the period's.
    for u, r in ((WB_F, .362), (WB_R, .372)):
        for s in (-1, 1):
            car.cut(body, car.tube('arch', (s * .62, car.y(u), R + .005), (s, 0, 0), [(0, r), (.6, r)], ['trim'], k=40))

    parts, trim, lamps, tails, paint = [], [], [], [], []

    # A lip round each arch, where the body meets the opening.
    for u, r in ((WB_F, .362), (WB_R, .372)):
        for i in range(14):
            a0, a1 = (math.pi * (-.06 + 1.12 * (i + k) / 14) for k in (0, 1))
            q = [(u + math.cos(a) * d, R + .005 + math.sin(a) * d) for a, d in ((a0, r + .004), (a1, r + .004), (a1, r + .030), (a0, r + .030))]
            paint.append(car.patch('lip', 'side', q, .010, 'paint', (1, 1), .02))

    # Upper half: windscreen, side glass, and roof, as rings from the belt to the roof.
    def ring(t):
        mix = lambda a, b: a + (b - a) * t
        bulge = .035 * math.sin(math.pi * t)
        front, back = mix(1.30, 2.06), mix(3.72, 2.72)
        w = mix(.80, .565) + bulge
        z = mix(.70, 1.10) + bulge * .25
        bow = mix(.26, .10)
        pts = [(0, front), (w * .5, front + bow * .22), (w * .90, front + bow), (w * .99, front + bow + .09)]
        pts += [(w, front + bow + (back - front - bow) * k) for k in (.34, .50, .66, .80)]
        pts += [(w * .95, back - .03), (w * .86, back), (w * .43, back + .02), (0, back + .025)]
        drop = lambda u: 0 if t < 1 else -.02 * ((u - 2.35) / .5) ** 2
        return [Vector((x, car.y(u), z + drop(u) + (.02 * (1 - (x / w) ** 2) if t == 1 else 0))) for x, u in pts]

    levels = [0, .10, .30, .55, .80, .92, 1]
    rings = [ring(t) for t in levels]
    k = len(rings[0])
    verts, faces = [], []
    full = [r + [Vector((-p.x, p.y, p.z)) for p in r[1:-1]][::-1] for r in rings]
    n = len(full[0])
    for r in full:
        verts += r
    for i in range(len(full) - 1):
        faces += [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for j in range(n)]
    b = (len(full) - 1) * n
    faces += [tuple(dict.fromkeys((b + j, b + j + 1, b + (n - j - 1) % n, b + (n - j) % n))) for j in range(k - 1)]
    upper = car.mesh('upper', verts, faces, ['paint'])
    car.surface(upper)

    def on_ring(j0, j1, t0, t1, name, material, off, nt=4):
        """A pane on the upper half between two ring columns and two heights, inset by fractions."""
        def at(j, t):
            r = ring(t)
            i = min(int(j), k - 2)
            return r[i].lerp(r[i + 1], j - i)
        js = sorted({j0, j1} | {j for j in range(math.ceil(j0), math.floor(j1) + 1)})
        out, v = Vector, []
        for a in range(nt + 1):
            t = t0 + (t1 - t0) * a / nt
            for j in js:
                p = at(j, t)
                e = at(min(j + .01, k - 1), t) - at(max(j - .01, 0), t)
                h = at(j, min(t + .01, .99)) - at(j, max(t - .01, 0))
                nrm = h.cross(e).normalized()
                if nrm.z < 0 and abs(nrm.z) > .01:
                    nrm = -nrm
                v.append(p + nrm * off)
        w = len(js)
        f = [(a * w + i, a * w + i + 1, (a + 1) * w + i + 1, (a + 1) * w + i) for a in range(nt) for i in range(w - 1)]
        c = len(v)
        v += [Vector((-p.x, p.y, p.z)) for p in v]
        f += [tuple(q + c for q in g) for g in f]
        return car.mesh(name, v, f, [material])

    glass = [on_ring(0, 1.86, .07, .93, 'g1', 'glass', .008), on_ring(3.25, 5.0, .16, .88, 'g2', 'glass', .008),
             on_ring(5.12, 5.95, .16, .88, 'g3', 'glass', .008)]
    trim += [on_ring(0, 1.93, .03, .96, 't1', 'trim', .004), on_ring(3.12, 6.1, .11, .92, 't2', 'trim', .004),
             on_ring(8.95, 11, .05, .95, 't3', 'trim', .004)]
    # Slats over the rear screen and the motor behind it.
    for i in range(6):
        t = .90 - i * .125
        p, q = ring(t)[10], ring(t - .085)[10]
        x0, x1 = ring(t)[9].x - .07, ring(t - .085)[9].x - .07
        v = [Vector((a, b.y - d, b.z + e)) for a, b, d, e in (
            (-x0, p, 0, .010), (x0, p, 0, .010), (x1, q, .012, .034), (-x1, q, .012, .034),
            (-x0, p, 0, -.004), (x0, p, 0, -.004), (x1, q, .012, .020), (-x1, q, .012, .020))]
        trim.append(car.mesh('slat', v, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], ['trim']))

    car.surface(body)
    # Nose: a slim lamp band, a low mouth, and a chin.
    trim.append(car.patch('mouth', 'front', [(-.56, .225), (.56, .225), (.50, .325), (-.50, .325)], .004, 'trim', (10, 2), .01, False))
    for z in (.25, .275, .30):
        trim.append(car.patch('bar', 'front', [(-.52, z - .004), (.52, z - .004), (.52, z + .004), (-.52, z + .004)], .016, 'rim', (10, 1), .02, False))
    trim.append(car.patch('band', 'front', [(.20, .366), (.77, .366), (.77, .440), (.24, .440)], .004, 'trim', (6, 2), .01))
    lamps.append(car.patch('lamp', 'front', [(.40, .381), (.64, .381), (.64, .433), (.42, .433)], .009, 'lamp', (4, 1), .02))
    lamps.append(car.patch('turn', 'front', [(.655, .381), (.735, .381), (.735, .433), (.655, .433)], .009, 'amber', (2, 1), .02))
    for z in (.20,):
        trim.append(car.patch('chin', 'front', [(-.70, .185), (.70, .185), (.72, .212), (-.72, .212)], .05, 'trim', (12, 1), .08, False))
    # Bonnet: gaps of the folding lamps and the lid, and two long vents.
    parts += car.line('lid', 'top', [(0, .34), (.60, .37), (.66, 1.18), (0, 1.14)])
    parts += car.line('fold', 'top', [(.30, .40), (.58, .415), (.585, .60), (.31, .585), (.30, .40)])
    for i in range(4):
        u = .76 + i * .055
        trim.append(car.patch('vent', 'top', [(.16, u), (.50, u + .012), (.50, u + .040), (.17, u + .028)], .002, 'trim', (3, 1), .006))

    # Flanks: a dark scoop that widens to the rear wheel, under five swept fins.
    lo, hi = lambda u: .375 + .02 * (u - 2.1), lambda u: .50 + .20 * (u - 2.1)
    trim.append(car.patch('scoop', 'side', [(2.16, lo(2.16)), (3.10, lo(3.10)), (3.17, hi(3.10)), (2.10, hi(2.10))], .002, 'trim', (8, 5), .006))
    for i in range(5):
        t = (i + .5) / 5
        z = lambda u: lo(u) + (hi(u) - lo(u)) * t
        h = lambda u: .24 * (hi(u) - lo(u)) / 5 + .003
        a, c = 2.03 + .02 * i, 3.14 + .012 * i
        paint.append(car.patch('fin', 'side', [(a, z(a) - h(a)), (c, z(c) - h(c)), (c, z(c) + h(c)), (a, z(a) + h(a))], .022, 'paint', (8, 1), .035))
    parts += car.line('door', 'side', [(1.50, .745), (1.455, .52), (1.53, .265), (2.02, .26), (2.03, .375)])
    parts += car.line('doorback', 'side', [(2.06, .53), (2.44, .765)])
    trim.append(car.patch('handle', 'side', [(2.14, .685), (2.28, .695), (2.28, .712), (2.14, .702)], .003, 'trim', (2, 1), .006))
    trim.append(car.patch('sill', 'side', [(1.44, .165), (3.16, .175), (3.16, .225), (1.44, .215)], .018, 'trim', (8, 1), .05))
    for u in (.36, 4.18):
        lamps.append(car.patch('marker', 'side', [(u, .435 if u < 1 else .60), (u + .10, .442 if u < 1 else .60), (u + .10, .472 if u < 1 else .635), (u, .465 if u < 1 else .635)], .004, 'amber' if u < 1 else 'tail', (2, 1), .01))

    # Tail: one dark panel, lamps behind four slats, and the floor's fins.
    trim.append(car.patch('panel', 'rear', [(-.84, .565), (.84, .565), (.82, .785), (-.82, .785)], .003, 'trim', (12, 3), .01, False))
    for a, c, m in ((.38, .56, 'tail'), (.575, .70, 'tail'), (.715, .80, 'amber')):
        tails.append(car.patch('tail', 'rear', [(a, .60), (c, .60), (c, .755), (a, .755)], .010, m, (2, 2), .02))
    for i in range(5):
        z = .585 + i * .045
        trim.append(car.patch('slat', 'rear', [(-.83, z - .006), (.83, z - .006), (.83, z + .006), (-.83, z + .006)], .028, 'trim', (12, 1), .035, False))
    trim.append(car.patch('apron', 'rear', [(-.78, .27), (.78, .27), (.82, .42), (-.82, .42)], .012, 'trim', (16, 4), .03, False))
    trim.append(car.patch('plate', 'rear', [(-.20, .455), (.20, .455), (.20, .535), (-.20, .535)], .006, 'trim', (2, 1), .01, False))
    for x in (.14, .44, .68):
        trim.append(car.box('fin', (x - .007, L - .36, .19), (x + .007, L - .07, .33), 'trim', True))
    for x in (.22, .33):
        for s in (-1, 1):
            trim.append(car.tube('pipe', (s * x, car.y(L - .16), .335), (0, -1, 0), [(0, .042), (.15, .042), (.15, .034), (.03, .034)], ['rim', 'trim'], [0, 0, 1], 16))
    paint.append(car.patch('lip', 'top', [(-.86, L - .22), (.86, L - .22), (.84, L - .10), (-.84, L - .10)], .022, 'paint', (12, 1), .05, False))
    parts += car.line('hatch', 'top', [(.0, 3.84), (.72, 3.84), (.72, 4.20), (0, 4.20)])
    for i in range(3):
        u = 3.89 + i * .09
        trim.append(car.patch('grid', 'top', [(-.52, u), (.52, u), (.52, u + .05), (-.52, u + .05)], .003, 'trim', (6, 1), .008, False))

    # Mirrors on thin arms.
    for s in (-1, 1):
        rows = [(1.68, .55, .6), (1.72, .90, .9), (1.80, 1, 1), (1.835, .96, .96)]
        v, n = [], 10
        for u, a, b in rows:
            for k in range(n):
                g = 2 * math.pi * k / n
                c, d = math.cos(g), math.sin(g)
                v.append(Vector((s * (.955 + .085 * a * abs(c) ** .6 * math.copysign(1, c)), car.y(u), .862 + .042 * b * abs(d) ** .6 * math.copysign(1, d))))
        f = [(a * n + k, a * n + (k + 1) % n, (a + 1) * n + (k + 1) % n, (a + 1) * n + k) for a in range(3) for k in range(n)]
        paint.append(car.mesh('mirror', v, f + [tuple(range(n))], ['paint']))
        trim.append(car.mesh('back', v[-n:], [tuple(range(n))], ['trim']))
        arm = [Vector((s * x, car.y(u), z)) for x, u, z in ((.76, 1.73, .775), (.76, 1.80, .775), (.92, 1.81, .84), (.92, 1.75, .84), (.76, 1.73, .795), (.76, 1.80, .795), (.92, 1.81, .86), (.92, 1.75, .86))]
        trim.append(car.mesh('arm', arm, [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], ['trim']))

    # The badge is ours: a bright chevron, on the nose and on the tail.
    badge = []
    car.surface(body)
    for s in (-1, 1):
        badge.append(car.patch('b', 'top', [(s * .004, .275), (s * .004, .245), (s * .052, .175), (s * .034, .175)], .004, 'badge', (1, 1), .008, False))
        badge.append(car.patch('b', 'rear', [(s * .004, .455 + .36), (s * .004, .475 + .36), (s * .05, .855), (s * .035, .855)][0:4], .004, 'badge', (1, 1), .008, False))

    # Wheel: a turbine of ten blades in a deep dish.
    t, wr = [], .225
    w = [car.tube('tyre', (0, 0, 0), (1, 0, 0), [(-.11, wr), (-.11, R - .025), (-.085, R), (.085, R), (.108, R - .025), (.108, wr + .008), (.09, wr)], ['tyre'], k=32, caps=False)]
    w.append(car.tube('dish', (0, 0, 0), (1, 0, 0), [(.104, wr + .010), (.104, wr - .010), (.03, wr - .022), (.02, 0.001)], ['rim', 'trim'], [0, 0, 1], 32, False))
    for i in range(10):
        a = 2 * math.pi * i / 10
        pt = lambda r, da, x: Vector((x, r * math.cos(a + da), r * math.sin(a + da)))
        v = [pt(.045, -.30, .078), pt(.045, .30, .078), pt(wr - .012, .30, .092), pt(wr - .012, .02, .092),
             pt(.045, -.30, .03), pt(.045, .30, .03), pt(wr - .012, .30, .03), pt(wr - .012, .02, .03)]
        w.append(car.mesh('blade', v, [(0, 1, 2, 3), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], ['rim']))
    w.append(car.tube('hub', (0, 0, 0), (1, 0, 0), [(.03, .055), (.088, .052), (.096, .036), (.097, .001)], ['rim'], k=16, caps=False))
    wheel = car.join('wheel', w)

    car.join('body', [body] + paint)
    car.join('windows', glass)
    car.join('trim', trim + parts)
    car.join('lamps', lamps + tails)
    car.join('badges', badge)
    car.wheels(.825, WB_F, WB_R, R, wheel)
    if path:
        car.finish(path)
    return car


if __name__ == '__main__':
    import sys
    build(sys.argv[1])
