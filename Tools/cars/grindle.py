"""GRINDLE: our take on the American hot rod, a chopped 1930s coupe with its wheels and motor out in the open."""
from carkit import Shaped, main

L = 3.90
# A spanner's jaw.
JAW = [[(-.9, 1.6), (-.45, 1.6), (-.3, .7), (-.7, .5)], [(.9, 1.6), (.45, 1.6), (.3, .7), (.7, .5)], [(-.7, .5), (.7, .5), (.25, .1), (-.25, .1)]]


class Rod(Shaped):
    def _flares(self):
        """Nothing covers the wheels."""


def rod(c, a, b, r, material='rim'):
    """A round tube between two points given as (x, u, z)."""
    from mathutils import Vector
    a, b = (Vector((p[0], c.y(p[1]), p[2])) for p in (a, b))
    c.keep(c.tube('rod', a, b - a, [(-r * .6, r), ((b - a).length + r * .6, r)], [material], k=10), material)


def build(path=None):
    c = Rod(
        'Grindle', length=L, axles=(.46, 3.20), radius=.390, arches=(.36, .47),
        stations=[0, .03, .09, .18, .3, .5, .7, .9, 1.1, 1.3, 1.45, 1.6, 1.8, 2.0, 2.2, 2.4, 2.6, 2.8, 3.0, 3.2, 3.4, 3.55, 3.7, 3.8, 3.87, L],
        width=[(0, .235), (.2, .270), (.9, .385), (1.4, .520), (1.8, .600), (2.6, .640), (3.3, .600), (3.7, .500), (L, .36)],
        crease=[(0, .62), (1.3, .68), (2.6, .70), (L, .64)],
        shoulder=[(0, .955), (1.2, .985), (1.8, 1.000), (2.7, 1.000), (3.3, .945), (3.7, .820), (L, .70)],
        deck=[(0, .975), (1.2, 1.015), (1.8, 1.030), (2.7, 1.035), (3.2, .990), (3.6, .860), (L, .70)],
        floor=[(0, .40), (.6, .34), (3.3, .34), (L, .46)],
        radii=[.03, .06, .08, .07, .09], tuck=.90, rocker=.97, edge=.93, inner=.68,
        nose=(.02, .06, -.06, .60), tail=(.06, .20, .60),
        front=(1.62, 1.80), back=(3.02, 2.74), w=(.560, .485), z=(.985, 1.345), bow=(.10, .07), bulge=.022,
        side=(.30, .46, .58, .80))
    c.screens(side=(3.10, 7.0), panes=((3.24, 6.7),), low=.22, rear=(.38, .84))
    # Nose: an upright chrome shell round a tall grille, and lamps on a bar.
    c.panel('front', [(-.225, .46), (.225, .46), (.235, .950), (-.235, .950)], .012, 'rim', (4, 6), .03, False)
    c.panel('front', [(-.175, .50), (.175, .50), (.185, .905), (-.185, .905)], .018, n=(4, 6), depth=.02, both=False)
    for i in range(7):
        x = -.150 + i * .046
        c.panel('front', [(x, .515), (x + .016, .515), (x + .016, .890), (x, .890)], .026, 'rim', (1, 4), .02, False)
    rod(c, (-.47, .10, .76), (.47, .10, .76), .016)
    for q in (-1, 1):
        c.keep(c.tube('lamp', (q * .47, c.y(.10), .80), (0, 1, 0), [(-.13, .02), (-.08, .075), (0, .108), (.05, .112), (.060, .096), (.064, .001)], ['rim', 'lamp'], [0, 0, 0, 0, 1], 22), 'lamp')
    # Running gear: a dropped axle, arms back to the frame, and a wide axle behind.
    rod(c, (-.70, .46, .37), (.70, .46, .37), .032)
    rod(c, (-.70, 3.20, .39), (.70, 3.20, .39), .050, 'trim')
    for q in (-1, 1):
        rod(c, (q * .56, .48, .36), (q * .46, 1.45, .42), .020)
        rod(c, (q * .62, 3.10, .36), (q * .56, 2.20, .40), .024, 'trim')
    # The motor: open pipes out of the sides, and a blower through the bonnet.
    for q in (-1, 1):
        for i in range(4):
            u = .46 + i * .225
            rod(c, (q * .29, u, .70), (q * (.47 + .02 * i), u + .06, .60), .030)
        c.keep(c.tube('sidepipe', (q * .575, c.y(.46), .565), (q * .055, -1, -.06), [(0, .010), (.08, .044), (1.50, .052), (1.50, .042), (1.35, .042)],
                      ['rim', 'trim'], [0, 0, 0, 1], 14, False), 'trim')
    c.hull([(0, .56, .96), (.170, .56, .96), (.170, 1.16, .99), (0, 1.16, .99), (0, .58, 1.13), (.150, .58, 1.13), (.150, 1.14, 1.13), (0, 1.14, 1.13)], 'rim')
    for i in range(6):
        u = .62 + i * .085
        c.slab((.0, .165), (u, u + .030), (1.02, 1.145))
    c.hull([(0, .56, 1.13), (.155, .56, 1.13), (.135, 1.10, 1.13), (0, 1.10, 1.13), (0, .58, 1.245), (.155, .58, 1.245), (.105, 1.10, 1.190), (0, 1.10, 1.190)], 'rim')
    for x in (-.088, 0, .088):
        c.keep(c.tube('throat', (x, c.y(.572), 1.190), (0, 1, 0), [(0, .034), (.014, .034), (.016, .001)], ['trim'], k=14, caps=False), 'trim')
    # Flanks: a door hinged at the back.
    c.gap('side', [(1.66, .99), (1.66, .48), (2.42, .48), (2.50, .70), (2.50, 1.00)])
    c.panel('side', [(1.72, .855), (1.84, .858), (1.84, .882), (1.72, .879)], .014, 'rim', (2, 1), .02)
    # Tail: round lamps low on a boat of a tail, and a chrome bar.
    c.gap('top', [(0, 3.12), (.34, 3.12), (.28, 3.74)])
    c.disc('rear', .30, .600, .056, 'tail', .030, 'rim')
    c.emblem('rear', .58, JAW, .036)
    rod(c, (-.46, L + .03, .47), (.46, L + .03, .47), .026)
    for x in (-.24, .24):
        rod(c, (x, L - .10, .47), (x, L + .03, .47), .018)
    c.mirrors(.700, 1.80, 1.120, .7, 'rim')
    c.wheel(.235, 5, .42, .24, hub=.075, dish=.0, wide=.145)
    return c.done(.790, path)


if __name__ == '__main__':
    main(build)
