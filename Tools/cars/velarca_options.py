"""Other looks for the VELARCA, to choose from: razor, track, and targa."""
import math

from carkit import Car, Vector, curve, rounded

L, WB_F, WB_R, R = 4.46, 1.00, 3.56, .335
US = [0, .03, .09, .18, .3, .45, .62, .8, 1.0, 1.2, 1.4, 1.65, 1.9, 2.15, 2.4, 2.65, 2.9, 3.15, 3.4, 3.65, 3.9, 4.1, 4.28, 4.4, L]
HEX = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]

SHAPES = {
    # One straight line from the bumper to the roof, and hard edges everywhere.
    'razor': dict(
        width=[(0, .82), (.3, .88), (1.0, .955), (2.0, .93), (2.9, .985), (3.5, 1.01), (L, .97)],
        crease=[(0, .38), (.8, .46), (2.5, .52), (L, .60)],
        shoulder=[(0, .44), (.45, .60), (.95, .745), (1.5, .80), (2.6, .83), (3.5, .88), (L, .90)],
        deck=[(0, .445), (.45, .60), (.95, .735), (1.5, .79), (2.6, .83), (3.5, .88), (L, .90)],
        floor=[(0, .17), (.3, .15), (3.6, .16), (L, .30)],
        radii=[.02, .02, .010, .014, .02], tuck=.88, rocker=.93, edge=.86, sweep=.10,
        front=(.98, 1.98), back=(3.62, 2.76), w=(.80, .53), z=(.70, 1.06), bow=(.16, .05), bulge=.008, arch=(.368, .380)),
    # Round and muscular, built around a full-width wing.
    'track': dict(
        width=[(0, .80), (.25, .90), (.9, .985), (1.7, .945), (2.4, .955), (3.4, 1.03), (4.1, 1.01), (L, .96)],
        crease=[(0, .36), (.6, .52), (1.6, .56), (3.0, .64), (L, .66)],
        shoulder=[(0, .44), (.35, .60), (.95, .80), (1.6, .76), (2.3, .78), (3.4, .91), (L, .89)],
        deck=[(0, .45), (.35, .57), (.95, .70), (1.5, .745), (2.3, .78), (3.3, .88), (L, .89)],
        floor=[(0, .14), (.3, .13), (3.6, .14), (L, .30)],
        radii=[.04, .09, .10, .10, .12], tuck=.93, rocker=.965, edge=.86, sweep=.19,
        front=(1.34, 2.06), back=(3.66, 2.72), w=(.79, .56), z=(.70, 1.10), bow=(.30, .13), bulge=.045, arch=(.368, .382)),
    # Clean and low with two tones, a light bar at each end, and a lift-out roof.
    'targa': dict(
        width=[(0, .88), (.25, .925), (.9, .945), (1.9, .935), (2.8, .955), (3.5, .985), (L, .95)],
        crease=[(0, .395), (1.0, .475), (2.5, .52), (L, .60)],
        shoulder=[(0, .50), (.35, .60), (.95, .745), (1.5, .76), (2.5, .785), (3.5, .85), (L, .89)],
        deck=[(0, .51), (.35, .595), (.95, .725), (1.5, .755), (2.5, .785), (3.5, .85), (L, .895)],
        floor=[(0, .165), (.3, .15), (3.6, .155), (L, .26)],
        radii=[.03, .04, .018, .035, .06], tuck=.91, rocker=.955, edge=.885, sweep=.12,
        front=(1.32, 2.02), back=(4.02, 2.86), w=(.80, .58), z=(.71, 1.10), bow=(.20, .07), bulge=.020, arch=(.362, .368)),
}


def build(path=None, look='razor'):
    s = SHAPES[look]
    f = {k: curve(s[k]) for k in ('width', 'crease', 'shoulder', 'deck', 'floor')}
    car = Car('Velarca ' + look, L)
    two_tone = look == 'targa'

    def lean(u, x, z):
        a, b = max(0, 1 - u / .7) ** 1.5, max(0, 1 - (L - u) / .5) ** 1.5
        x = abs(x) / .9
        return (u + a * (s['sweep'] * x ** 2.4 + .3 * max(0, .34 - z) ** 1.5 + .5 * max(0, z - .36))
                - b * (.05 * x ** 2.4 + .8 * max(0, .62 - z) ** 1.7))

    def section(u):
        w, zc, zs, zd, zb = (f[k](u) for k in ('width', 'crease', 'shoulder', 'deck', 'floor'))
        zs = max(zs, zc + .05)
        pts = [(0, zb), (w * s['tuck'], zb), (w * s['rocker'], zb + .09), (w, zc), (w * s['edge'], zs), (w * .70, zd + .004), (0, zd + .016)]
        return [Vector((p.x, car.y(lean(u, p.x, p.y)), p.y)) for p in rounded(pts, s['radii'])]

    # The dark half of the two-tone body ends at the crease.
    body = car.loft('body', [section(u) for u in US], ['paint', 'trim'],
                    (lambda i, j: 1 if j <= 9 else 0) if two_tone else None)
    car.surface(body)
    for u, r in zip((WB_F, WB_R), s['arch']):
        for q in (-1, 1):
            k = 12 if look == 'razor' else 40
            car.cut(body, car.tube('arch', (q * .64, car.y(u), R + .005), (q, 0, 0), [(0, r), (.6, r)], ['trim'], k=k))
    trim, paint, lamps, badge = [], [], [], []
    P = lambda *a, **k: trim.append(car.patch('p', *a, **k))
    B = lambda *a, **k: paint.append(car.patch('b', *a, **k))
    E = lambda *a, **k: lamps.append(car.patch('l', *a, **k))
    lines = lambda view, pts: trim.extend(car.line('line', view, pts))

    steps = 12 if look == 'razor' else 14
    for u, r in zip((WB_F, WB_R), s['arch']):
        wide, lift = {'razor': (.055, .030), 'track': (.022, .012), 'targa': (.022, .008)}[look]
        for i in range(steps):
            a0, a1 = (math.pi * (-.06 + 1.12 * (i + k) / steps) for k in (0, 1))
            q = [(u + math.cos(a) * d, R + .005 + math.sin(a) * d) for a, d in ((a0, r + .003), (a1, r + .003), (a1, r + wide), (a0, r + wide))]
            q = [(a, min(z, f['shoulder'](a) - .012)) for a, z in q]
            (P if two_tone else B)('side', q, lift, 'trim' if two_tone else 'paint', (1, 1), .04)

    def ring(t):
        m = lambda p: p[0] + (p[1] - p[0]) * t
        g = s['bulge'] * math.sin(math.pi * t)
        front, back, w, z, bow = m(s['front']), m(s['back']), m(s['w']) + g, m(s['z']) + g * .25, m(s['bow'])
        pts = [(0, front), (w * .5, front + bow * .22), (w * .90, front + bow), (w * .99, front + bow + .09)]
        pts += [(w, front + bow + (back - front - bow) * k) for k in (.34, .50, .66, .80)]
        pts += [(w * .95, back - .03), (w * .86, back), (w * .43, back + .02), (0, back + .025)]
        mid = (s['front'][1] + s['back'][1]) / 2
        return [Vector((x, car.y(u), z - (.02 * ((u - mid) / .5) ** 2 - .016 * (1 - (x / w) ** 2) if t == 1 else 0))) for x, u in pts]

    rings = [ring(t) for t in (0, .10, .30, .55, .80, .92, 1)]
    full = [r + [Vector((-p.x, p.y, p.z)) for p in r[1:-1]][::-1] for r in rings]
    k, n = len(rings[0]), len(full[0])
    faces = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(len(full) - 1) for j in range(n)]
    b = (len(full) - 1) * n
    slots = [0] * len(faces)
    faces += [tuple(dict.fromkeys((b + j, b + j + 1, b + (n - j - 1) % n, b + (n - j) % n))) for j in range(k - 1)]
    slots += [1 if two_tone and j < 6 else 0 for j in range(k - 1)]
    upper = car.mesh('upper', [p for r in full for p in r], faces, ['paint', 'trim'], slots)

    def pane(j0, j1, t0, t1, material, off, nt=4):
        def at(j, t):
            r, i = ring(t), min(int(j), k - 2)
            return r[i].lerp(r[i + 1], j - i)
        js = sorted({j0, j1} | set(range(math.ceil(j0), math.floor(j1) + 1)))
        v = []
        for a in range(nt + 1):
            t = t0 + (t1 - t0) * a / nt
            for j in js:
                e = at(min(j + .01, k - 1), t) - at(max(j - .01, 0), t)
                h = at(j, min(t + .01, .99)) - at(j, max(t - .01, 0))
                v.append(at(j, t) + h.cross(e).normalized() * off)
        w, c = len(js), len(v)
        fs = [(a * w + i, a * w + i + 1, (a + 1) * w + i + 1, (a + 1) * w + i) for a in range(nt) for i in range(w - 1)]
        return car.mesh('pane', v + [Vector((-p.x, p.y, p.z)) for p in v], fs + [tuple(q + c for q in g) for g in fs], [material])

    def louvres(count, top, step, deep):
        for i in range(count):
            t = top - i * step
            p, q = ring(t)[10], ring(t - deep)[10]
            x0, x1 = ring(t)[9].x - .07, ring(t - deep)[9].x - .07
            trim.append(car.mesh('slat', [Vector((a, c.y - d, c.z + e)) for a, c, d, e in (
                (-x0, p, 0, .010), (x0, p, 0, .010), (x1, q, .012, .030), (-x1, q, .012, .030),
                (-x0, p, 0, -.004), (x0, p, 0, -.004), (x1, q, .012, .018), (-x1, q, .012, .018))], HEX, ['trim']))

    glass = [pane(0, 1.86, .07, .93, 'glass', .008)]
    trim.append(pane(0, 2.9 if two_tone else 1.93, .03, .97, 'trim', .004))

    def hit(view, a, c):
        return car.tree.ray_cast(car._start(view, a, c), car.VIEWS[view])[0]

    def disc(view, a, c, r, material, out=.012, ring_of='trim'):
        """A round lamp in its bezel, on both sides of the car."""
        for q in (-1, 1):
            p, d = hit(view, a * q, c), -car.VIEWS[view]
            lamps.append(car.tube('lamp', p, d, [(-.05, r), (out, r), (out + .004, r * .82), (out + .006, .001)], [ring_of, material], [0, 0, 1], 20, False))

    def block(x, u, z, material, both=True):
        (paint if material == 'paint' else trim).append(car.box('box', (x[0], u[0], z[0]), (x[1], u[1], z[1]), material, both))

    def hull(points, material, both=True):
        """Eight free corners given as (x, u, z)."""
        v = [Vector((x, car.y(u), z)) for x, u, z in points]
        for q in ((1, -1) if both else (1,)):
            (paint if material == 'paint' else trim).append(car.mesh('hull', [Vector((p.x * q, p.y, p.z)) for p in v], HEX, [material], angle=20))

    def pipes(xs, z, r):
        for x in xs:
            for q in ((-1, 1) if x else (1,)):
                trim.append(car.tube('pipe', (q * x, car.y(L - .17), z), (0, -1, 0), [(0, r), (.17, r), (.17, r * .8), (.03, r * .8)], ['rim', 'trim'], [0, 0, 1], 16))

    def chevron(view, z, size=1, up=True):
        g = 1 if up else -1
        for q in (-1, 1):
            badge.append(car.patch('badge', view, [(q * .004, z), (q * .004, z - g * .03 * size), (q * .052 * size, z - g * .10 * size), (q * .034 * size, z - g * .10 * size)]
                                   if view == 'top' else [(q * .004, z), (q * .004, z + .02 * size), (q * .05 * size, z + .045 * size), (q * .034 * size, z + .045 * size)],
                                   .005, 'badge', (1, 1), .008, False))

    chevron('top', .27)
    if look == 'razor':
        glass += [pane(3.3, 5.4, .18, .90, 'glass', .008)]
        trim += [pane(3.15, 5.55, .12, .94, 'trim', .004), pane(9.0, 11, .05, .95, 'trim', .004)]
        louvres(5, .90, .15, .10)
        # Nose: a thin blade of a bumper, with the lamps folded away.
        P('front', [(-.66, .20), (.66, .20), (.76, .30), (-.76, .30)], .004, 'trim', (12, 2), .01, both=False)
        P('front', [(-.72, .165), (.72, .165), (.76, .195), (-.76, .195)], .07, 'trim', (12, 1), .1, both=False)
        E('front', [(.44, .335), (.79, .335), (.79, .368), (.46, .368)], .006, 'amber', (5, 1), .012)
        E('front', [(.22, .225), (.42, .225), (.44, .278), (.22, .278)], .010, 'lamp', (3, 1), .02)
        lines('top', [(.30, .40), (.66, .44), (.67, .68), (.34, .64), (.30, .40)])
        lines('top', [(0, .36), (.22, .37), (.40, .95), (0, .93)])
        # Flanks: a low wedge-shaped duct in the door, and boxed intakes on the shoulders.
        P('side', [(1.95, .50), (2.95, .40), (3.02, .64), (2.95, .66)], .006, 'trim', (16, 14), .012)
        B('side', [(1.90, .505), (2.96, .675), (2.96, .705), (1.86, .520)], .022, 'paint', (8, 1), .035)
        hull([(.60, 2.80, .80), (.86, 2.86, .80), (.90, 3.55, .84), (.62, 3.55, .84), (.55, 2.72, .985), (.76, 2.76, .965), (.84, 3.62, .885), (.60, 3.62, .895)], 'paint')
        hull([(.615, 2.79, .84), (.825, 2.84, .84), (.825, 2.86, .84), (.615, 2.82, .84), (.575, 2.715, .970), (.745, 2.75, .950), (.745, 2.77, .950), (.575, 2.74, .970)], 'trim')
        lines('side', [(1.50, .775), (1.44, .50), (1.50, .25), (2.62, .25), (2.74, .42)])
        P('side', [(1.44, .165), (3.13, .175), (3.13, .235), (1.44, .225)], .022, 'trim', (8, 1), .05)
        # Tail: a deep dark wedge with three slanted lamps on each side.
        P('rear', [(-.74, .54), (.74, .54), (.88, .80), (-.88, .80)], .003, 'trim', (12, 3), .01, both=False)
        for i, m in enumerate(('tail', 'tail', 'amber')):
            a = .36 + i * .155
            E('rear', [(a, .60), (a + .12, .60), (a + .155, .74), (a + .035, .74)], .012, m, (2, 2), .02)
        P('rear', [(-.72, .33), (.72, .33), (.76, .46), (-.76, .46)], .012, 'trim', (16, 4), .03, both=False)
        pipes((.10, .20), .40, .042)
        for x in (.36, .56):
            block((x - .007, x + .007), (L - .36, L - .05), (.20, .36), 'trim')
        # A swept wing on two blades.
        for x in (.50,):
            hull([(x, 3.98, .87), (x + .03, 3.98, .87), (x + .03, 4.24, .87), (x, 4.24, .87), (x, 4.12, 1.10), (x + .03, 4.12, 1.10), (x + .03, 4.36, 1.12), (x, 4.36, 1.12)], 'trim')
        hull([(0, 3.98, 1.10), (.93, 4.20, 1.10), (.93, 4.50, 1.135), (0, 4.34, 1.135), (0, 3.98, 1.115), (.93, 4.20, 1.115), (.93, 4.50, 1.165), (0, 4.34, 1.165)], 'paint')
        hull([(.925, 4.17, 1.06), (.945, 4.17, 1.06), (.945, 4.53, 1.07), (.925, 4.53, 1.07), (.925, 4.17, 1.15), (.945, 4.17, 1.15), (.945, 4.53, 1.21), (.925, 4.53, 1.21)], 'paint')
    elif look == 'track':
        glass += [pane(3.25, 5.0, .16, .88, 'glass', .008), pane(5.12, 5.95, .16, .88, 'glass', .008), pane(9.1, 11, .10, .90, 'glass', .008)]
        trim += [pane(3.12, 6.1, .11, .92, 'trim', .004), pane(8.95, 11, .05, .95, 'trim', .004)]
        louvres(4, .74, .15, .035)
        # Nose: three mouths, a splitter, and round lamps under dark covers.
        P('front', [(-.34, .20), (.34, .20), (.30, .325), (-.30, .325)], .004, 'trim', (8, 2), .01, both=False)
        P('front', [(.40, .20), (.72, .215), (.70, .315), (.38, .325)], .004, 'trim', (6, 2), .01)
        hull([(0, -.07, .135), (.80, .10, .135), (.93, .62, .135), (0, .62, .135), (0, -.07, .155), (.80, .10, .155), (.93, .62, .155), (0, .62, .155)], 'trim')
        P('top', [(.38, .34), (.70, .46), (.735, .74), (.47, .62)], .004, 'trim', (6, 6), .01)
        disc('top', .52, .485, .058, 'lamp')
        disc('top', .635, .59, .058, 'lamp')
        lines('top', [(0, .33), (.28, .34), (.42, .68), (.50, 1.16), (0, 1.12)])
        for i in range(3):
            u = .74 + i * .075
            P('top', [(.07, u), (.33, u + .03), (.35, u + .07), (.07, u + .04)], .002, 'trim', (4, 1), .006)
        # Flanks: two stacked ducts, and slots that let air out behind the front wheel.
        P('side', [(2.14, .58), (2.98, .50), (3.06, .68), (2.99, .72)], .003, 'trim', (8, 4), .008)
        P('side', [(2.42, .33), (3.06, .25), (3.10, .41), (3.06, .44)], .003, 'trim', (8, 4), .008)
        for i in range(3):
            P('side', [(1.43 + i * .05, .40), (1.455 + i * .05, .40), (1.50 + i * .05, .62), (1.475 + i * .05, .62)], .003, 'trim', (1, 3), .008)
        lines('side', [(1.62, .74), (1.60, .52), (1.66, .24), (2.30, .235), (2.38, .31)])
        P('side', [(1.42, .145), (3.13, .145), (3.13, .185), (1.42, .185)], .045, 'trim', (8, 1), .08)
        # Tail: an open mesh panel with two round lamps on each side, and pipes in the middle.
        P('rear', [(-.84, .50), (.84, .50), (.84, .80), (-.84, .80)], .003, 'trim', (12, 3), .01, both=False)
        for i in range(6):
            P('rear', [(-.82, .525 + i * .048), (.82, .525 + i * .048), (.82, .533 + i * .048), (-.82, .533 + i * .048)], .008, 'tyre', (12, 1), .01, both=False)
        disc('rear', .69, .665, .088, 'tail', .03, 'rim')
        disc('rear', .48, .665, .088, 'tail', .03, 'rim')
        P('rear', [(-.74, .32), (.74, .32), (.78, .44), (-.78, .44)], .012, 'trim', (16, 4), .03, both=False)
        pipes((0, .105), .385, .045)
        for x in (.26, .46, .66):
            block((x - .007, x + .007), (L - .40, L - .05), (.205, .37), 'trim')
        # The wing grows out of the rear wings and spans the car.
        hull([(.84, 3.72, .84), (.93, 3.76, .80), (.93, L - .05, .80), (.84, L - .05, .84), (.86, 4.08, 1.135), (.91, 4.08, 1.135), (.91, L + .02, 1.16), (.86, L + .02, 1.16)], 'paint')
        hull([(0, 4.08, 1.105), (.91, 4.08, 1.105), (.91, L + .02, 1.135), (0, L + .02, 1.135), (0, 4.08, 1.125), (.91, 4.08, 1.125), (.91, L + .02, 1.16), (0, L + .02, 1.16)], 'paint')
        lines('top', [(0, 3.80), (.70, 3.80), (.70, 4.34), (0, 4.34)])
    else:
        glass += [pane(3.1, 5.55, .14, .93, 'glass', .008), pane(9.3, 11, .30, .90, 'glass', .008)]
        trim += [pane(2.9, 5.7, .08, .97, 'trim', .004), pane(9.0, 11, .05, .95, 'trim', .004)]
        louvres(3, .30, .09, .06)
        # Nose: one light bar from side to side above a dark bumper.
        P('front', [(-.84, .405), (.84, .405), (.84, .475), (-.84, .475)], .003, 'trim', (16, 2), .01, both=False)
        E('front', [(-.82, .448), (.82, .448), (.82, .464), (-.82, .464)], .008, 'lamp', (18, 1), .015, both=False)
        for i in range(3):
            E('front', [(.50 + i * .105, .415), (.585 + i * .105, .415), (.585 + i * .105, .438), (.50 + i * .105, .438)], .008, 'lamp', (1, 1), .015)
        P('front', [(-.60, .215), (.60, .215), (.66, .315), (-.66, .315)], .010, 'tyre', (12, 2), .02, both=False)
        for i in range(9):
            x = -.52 + i * .13
            P('front', [(x - .006, .22), (x + .006, .22), (x + .006, .31), (x - .006, .31)], .022, 'rim', (1, 2), .02, both=False)
        lines('top', [(0, .30), (.66, .33), (.72, 1.20), (0, 1.16)])
        P('top', [(.20, .88), (.56, .92), (.58, 1.06), (.20, 1.02)], .002, 'trim', (4, 1), .006)
        # Flanks: one long blade, straight along the crease.
        B('side', [(1.50, .560), (3.06, .600), (3.06, .640), (1.50, .585)], .016, 'paint', (10, 1), .03)
        P('side', [(2.50, .620), (3.08, .650), (3.14, .745), (2.62, .715)], .003, 'trim', (6, 2), .008)
        lines('side', [(1.50, .745), (1.455, .50), (1.52, .25), (2.52, .25), (2.56, .60)])
        # Tail: the same bar in red, in a dark frame.
        P('rear', [(-.86, .655), (.86, .655), (.85, .80), (-.85, .80)], .003, 'trim', (14, 2), .01, both=False)
        E('rear', [(-.83, .745), (.83, .745), (.83, .772), (-.83, .772)], .010, 'tail', (16, 1), .015, both=False)
        for i in range(4):
            E('rear', [(.44 + i * .095, .678), (.52 + i * .095, .678), (.52 + i * .095, .728), (.44 + i * .095, .728)], .010, 'tail' if i < 3 else 'amber', (1, 1), .015)
        P('rear', [(-.20, .47), (.20, .47), (.20, .55), (-.20, .55)], .008, 'tyre', (2, 1), .01, both=False)
        for q in (.36, .50):
            P('rear', [(q, .33), (q + .11, .33), (q + .11, .385), (q, .385)], .022, 'rim', (1, 1), .03)
            P('rear', [(q + .012, .342), (q + .098, .342), (q + .098, .373), (q + .012, .373)], .025, 'tyre', (1, 1), .01)
        B('top', [(-.87, L - .24), (.87, L - .24), (.86, L - .09), (-.86, L - .09)], .028, 'paint', (12, 1), .06, both=False)
        lines('top', [(0, 4.10), (.72, 4.10)])

    # Mirrors.
    sharp = look == 'razor'
    for q in (-1, 1):
        rows, v, m = [(1.68, .55, .6), (1.72, .90, .9), (1.80, 1, 1), (1.835, .96, .96)], [], 4 if sharp else 10
        for u, a, c in rows:
            for i in range(m):
                g = 2 * math.pi * (i + (.5 if sharp else 0)) / m
                x, z = math.cos(g), math.sin(g)
                v.append(Vector((q * (.955 + .085 * a * abs(x) ** .6 * math.copysign(1, x)), car.y(u), .875 + .042 * c * abs(z) ** .6 * math.copysign(1, z))))
        fs = [(a * m + i, a * m + (i + 1) % m, (a + 1) * m + (i + 1) % m, (a + 1) * m + i) for a in range(3) for i in range(m)]
        (trim if two_tone else paint).append(car.mesh('mirror', v, fs + [tuple(range(m))], ['trim' if two_tone else 'paint']))
        trim.append(car.mesh('back', v[-m:], [tuple(range(m))], ['trim']))
    hull([(.74, 1.73, .78), (.74, 1.80, .78), (.92, 1.81, .85), (.92, 1.75, .85), (.74, 1.73, .80), (.74, 1.80, .80), (.92, 1.81, .87), (.92, 1.75, .87)], 'trim')

    # Wheels.
    wr = .232
    w = [car.tube('tyre', (0, 0, 0), (1, 0, 0), [(-.12, wr), (-.12, R - .025), (-.095, R), (.085, R), (.108, R - .025), (.108, wr + .008), (.09, wr)], ['tyre'], k=32, caps=False)]
    pt = lambda r, a, x: Vector((x, r * math.cos(a), r * math.sin(a)))
    if look == 'razor':
        # A flat face with five round holes.
        w.append(car.tube('face', (0, 0, 0), (1, 0, 0), [(.104, wr + .010), (.104, wr - .010), (.070, wr - .022), (.078, .05), (.098, .045), (.098, .001)], ['rim'], k=32, caps=False))
        for i in range(5):
            w.append(car.tube('hole', pt(.138, 2 * math.pi * i / 5, .0), (1, 0, 0), [(.07, .050), (.083, .050), (.083, .001)], ['rim', 'trim'], [0, 1], 16, False))
    else:
        w.append(car.tube('dish', (0, 0, 0), (1, 0, 0), [(.104, wr + .010), (.104, wr - .010), (.03, wr - .022), (.02, .001)], ['rim', 'trim'], [0, 0, 1], 32, False))
        count, near, far = (5, .42, .17) if look == 'track' else (24, .10, .085)
        inner = .045 if look == 'track' else .11
        for i in range(count):
            a = 2 * math.pi * i / count
            c = [(inner, a - near), (inner, a + near), (wr - .010, a + far), (wr - .010, a - far)]
            w.append(car.mesh('spoke', [pt(r, g, .084 if r < .2 else .094) for r, g in c] + [pt(r, g, .035) for r, g in c], HEX, ['rim']))
        hub = .060 if look == 'track' else .125
        w.append(car.tube('hub', (0, 0, 0), (1, 0, 0), [(.03, hub), (.090, hub * .96), (.098, hub * .6), (.099, .001)], ['rim'], k=20, caps=False))
    wheel = car.join('wheel', w)
    car.join('body', [body] + paint)
    car.join('windows', glass)
    car.join('trim', trim)
    car.join('lamps', lamps)
    car.join('badges', badge)
    car.wheels(.825 if look != 'track' else .85, WB_F, WB_R, R, wheel)
    if path:
        car.finish(path)
    return car


if __name__ == '__main__':
    import sys
    build(sys.argv[1], sys.argv[2])
