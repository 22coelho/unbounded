"""ASHCOMBE: our take on the British grand tourers of the 1960s, a long round bonnet with the cabin far back."""
import math

from carkit import Shaped, main

L = 4.50
# A shield.
SHIELD = [[(-.9, 1.6), (0, 1.6), (0, .8), (-.9, .8)], [(.9, .8), (0, .8), (0, 0), (.45, .3)]]


def build(path=None):
    c = Shaped(
        'Ashcombe', length=L, axles=(.98, 3.56), radius=.335, arches=(.362, .362),
        stations=[0, .02, .06, .12, .2, .3, .42, .56, .72, .9, 1.08, 1.3, 1.55, 1.8, 2.05, 2.3, 2.6, 2.9, 3.15, 3.4, 3.65, 3.9, 4.1, 4.27, 4.39, 4.46, L],
        width=[(0, .44), (.06, .55), (.2, .67), (.5, .78), (1.0, .845), (2.0, .825), (2.8, .835), (3.5, .880), (4.1, .80), (4.4, .68), (L, .56)],
        crease=[(0, .46), (1.0, .56), (2.4, .56), (3.5, .62), (L, .60)],
        shoulder=[(0, .60), (.2, .69), (.95, .815), (1.8, .795), (2.5, .800), (3.5, .890), (4.1, .82), (L, .70)],
        deck=[(0, .61), (.2, .715), (.9, .835), (1.8, .885), (2.6, .87), (3.5, .88), (4.1, .845), (L, .70)],
        floor=[(0, .33), (.2, .24), (.6, .18), (3.6, .18), (L, .40)],
        radii=[.06, .13, .13, .12, .14], tuck=.84, rocker=.93, edge=.84, inner=.55,
        nose=(.10, .15, .25, .48), tail=(.06, .30, .60), flare=(.020, .010, 'paint'),
        front=(1.98, 2.46), back=(4.02, 3.04), w=(.715, .500), z=(.800, 1.225), bow=(.24, .12), bulge=.050,
        side=(.26, .42, .54, .72))
    c.screens(side=(3.10, 7.0), panes=((3.22, 5.02), (5.14, 6.75)), low=.19, rear=(.30, .90))
    # Nose: an oval mouth with a chrome lip and one bar, and lamps set back in the wings.
    oval = lambda a, r=1: (.335 * r * math.cos(a), .490 + .092 * r * math.sin(a))
    k = 7
    for i in range(k):
        a, b = (-math.pi / 2 + math.pi * j / k for j in (i, i + 1))
        (x0, z0), (x1, z1) = oval(a), oval(b)
        c.panel('front', [(-max(x0, .004), z0), (max(x0, .004), z0), (max(x1, .004), z1), (-max(x1, .004), z1)], .004, n=(8, 1), both=False)
    ring = [oval(2 * math.pi * i / 28) for i in range(29)]
    for o in c.line('lip', 'front', ring, .016, .014, 'rim', False):
        c.keep(o, 'rim')
    c.panel('front', [(-.315, .482), (.315, .482), (.315, .498), (-.315, .498)], .014, 'rim', (8, 1), .015, False)
    c.disc('front', 0, .490, .042, 'badge', .024, 'rim')
    c.disc('front', .540, .655, .092, 'lamp', .026, 'rim')
    c.disc('front', .500, .440, .036, 'amber', .016, 'rim')
    c.hull([(.36, .02, .355), (.60, .11, .355), (.66, .26, .355), (.36, .12, .355), (.36, .00, .405), (.61, .09, .405), (.67, .26, .405), (.36, .12, .405)], 'rim')
    # Bonnet: a long bulge with louvres beside it.
    c.panel('top', [(0, .42), (.10, .46), (.20, 1.90), (0, 1.80)], .030, 'paint', (3, 14), .04)
    for i in range(9):
        u = 1.02 + i * .07
        c.panel('top', [(.30, u), (.44, u), (.44, u + .036), (.30, u + .036)], .003, n=(2, 1), depth=.006)
    c.gap('top', [(0, .36), (.40, .42), (.56, 1.00), (.60, 1.94)])
    # Flanks: a door, a chrome handle and wheel nuts to match.
    c.gap('side', [(2.16, .80), (2.10, .54), (2.18, .27), (2.96, .27), (3.06, .54), (3.06, .83)])
    c.panel('side', [(2.86, .700), (3.00, .704), (3.00, .724), (2.86, .720)], .014, 'rim', (2, 1), .02)
    c.panel('side', [(1.42, .215), (3.12, .215), (3.12, .240), (1.42, .240)], .016, 'rim', (8, 1), .03)
    # Tail: slim standing lamps, half bumpers, and two pipes side by side in the middle.
    c.panel('rear', [(.440, .560), (.545, .560), (.530, .685), (.440, .685)], .010, 'rim', (2, 3), .03)
    c.panel('rear', [(.450, .600), (.535, .600), (.522, .676), (.450, .676)], .020, 'tail', (2, 2), .03)
    c.panel('rear', [(.450, .568), (.535, .568), (.535, .594), (.450, .594)], .020, 'amber', (2, 1), .03)
    c.panel('rear', [(-.21, .520), (.21, .520), (.21, .620), (-.21, .620)], .006, n=(4, 2), both=False)
    c.emblem('rear', .665, SHIELD, .024)
    c.panel('rear', [(.22, .440), (.58, .440), (.58, .495), (.22, .495)], .035, 'rim', (8, 1), .06)
    c.pipes((.055,), .360, .040, .16)
    c.mirrors(.870, 2.28, .900, .75, 'rim')
    c.wheel(.245, 24, .10, .022, hub=.055, dish=.01)
    return c.done(.745, path)


if __name__ == '__main__':
    main(build)
