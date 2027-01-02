<p align="center">
  <img src="Assets/_Project/Art/Icon/AppIcon.png" alt="Unbounded icon: a white blade-shaped U breaking through a red neon ring" width="160">
</p>

# Unbounded

A single-player arcade circuit racer built in Unity 6 and C#. 
Developed solely with the intention of making a simple car racing game, with no financial purposes.

[Watch the 60-second gameplay clip](docs/media/gameplay.mp4), captured from the
macOS build. It shows an earlier version, before the cars drifted through corners.

## Running the game

### The player builds

The definition-of-done builds are written to:

| Platform | Path |
| --- | --- |
| macOS (Apple Silicon) | `Builds/macOS/Unbounded.app` |
| Windows (64-bit) | `Builds/Windows/Unbounded.exe` |

Neither needs Unity installed. Launch the app or executable and the game opens
on its main screen. The built players are published on the
[v0.2.0 release](https://github.com/22coelho/unbounded/releases/tag/v0.2.0) as
`Unbounded-0.2.0-macOS-arm64.zip` and `Unbounded-0.2.0-Windows-x86_64.zip`.
`Builds/` is ignored by git, so local binaries are produced with the commands in
[Building the players](#building-the-players) rather than committed.

The macOS bundle is ad-hoc signed and not notarised, so Gatekeeper refuses the
first launch. Right-click the app and choose **Open**, or clear the quarantine
flag once with `xattr -dr com.apple.quarantine Unbounded.app`.

### In the editor

- Unity **6000.6.9f1** (the only version this project targets)
- URP 17.6, Input System 1.20, Cinemachine 6.6, Test Framework 1.8

Open the repo root in Unity Hub. Each track has a scene of
its own in `Assets/_Project/Scenes`; `Main.unity` is the entry scene. Press Play.

### Building the players

From the editor, use **Unbounded > Build macOS Player** or **Unbounded > Build
Windows Player**. From the command line, the same methods build both:

```sh
unity build . --target StandaloneOSX \
  --execute-method Unbounded.Editor.BuildScript.BuildMac

unity build . --target StandaloneWindows64 \
  --execute-method Unbounded.Editor.BuildScript.BuildWindows
```

The output paths are fixed so a hand-made build and a CI build are the same
artifact: `Builds/macOS/Unbounded.app` and `Builds/Windows/Unbounded.exe`.
Windows builds need the Unity **Windows Build Support** module installed.

The icon of both players is `Assets/_Project/Art/Icon/AppIcon.png`, set as the
default icon in the Player settings. Unity makes the smaller sizes from it, so a
new icon only needs to replace that file.

## Verification

`./verify.sh` is the definition of done in one command: it rebuilds
every scene in `Assets/_Project/Scenes` from `MainSceneBuilder`, then runs the
EditMode and PlayMode suites, shows the status, and exits 0 only if that status
is valid. Results and logs land in `Logs/verify/`, which is ignored by git.
These runs are silent: `Editor/SilentBatchRuns` mutes every batch-mode editor.

```sh
./verify.sh            # scene build + both suites + status
./verify.sh scene      # rebuild the generated scenes only
./verify.sh tests      # both suites only
./verify.sh editmode   # fast suite; the pre-push hook runs this
./verify.sh playmode   # the suite that drives the circuit
./verify.sh capture    # record a clip from the built macOS player
./verify.sh status     # did both suites pass on this exact HEAD?
```

Every run writes `Logs/verify/stamp` with each step's result and the commit and
working-tree state it came from. `./verify.sh status` says "valid for HEAD", and
exits 0, only when both suites passed on the current commit with a clean tree.
Untracked files under `Assets`, `Packages`, and `ProjectSettings` count as
changes, except the `InitTestScene` files Unity's test runner leaves behind, and
so does a commit or an edit made while a suite runs. A failed, missing, or older
suite is named and the exit code is 1. A stamp from
before each suite recorded its own commit needs one fresh run. The scene and
suite commands also refuse to start while the Unity editor has the project open:
close the editor, or use `status` to inspect the last run.

The pre-push hook runs the EditMode suite. The scene build and PlayMode suite
stay manual: the builder rewrites the generated scenes, and PlayMode takes
minutes. A scene build gives each scene thousands of renumbered lines. A full
`./verify.sh` puts a committed scene back when nothing else changed, and never
when the file had uncommitted edits. `./verify.sh scene` leaves the rebuilt scenes
in place; this shows only the real changes, and `git checkout --` discards them:

```sh
git show HEAD:Assets/_Project/Scenes/Main.unity \
  | Tools/scene-diff - Assets/_Project/Scenes/Main.unity
```

Unattended runs of a built player read these flags, defined in
`Assets/_Project/Scripts/App/AutomationMode.cs`:

| Flag | Effect |
| --- | --- |
| `-autopilot` | drive the player's car with the AI racing line |
| `-fpsLog` | log frame-time averages every ten seconds and at exit |
| `-sessionMinutes N` | quit after N minutes, so a soak ends by itself |
| `-captureClip` | write a numbered JPEG sequence at a fixed 30 fps, with the autopilot drifting through the corners |
| `-capturePath DIR` | where the sequence goes |
| `-captureSeconds N` | clip length in seconds (default 60) |

Runs with `-autopilot` or `-captureClip` never save a best lap, its splits, or
settings, so they cannot replace the player's. Every run with one of these flags is
muted, skips the main screen, and drives the default car, whatever the player has
chosen, so runs can be compared.

A visual bug is reproduced, not argued about: capture it, then compare the
frames.

## Controls

| Action | Gamepad | Keyboard |
| --- | --- | --- |
| Steer | Left stick | A / D |
| Throttle | Right trigger | W |
| Brake / reverse | Left trigger | S |
| Drift | Steer and tap the brake, or B / Circle | Steer and tap S, or Space |
| Nitro | A / Cross | Left Shift |
| Reset to track | Y / Triangle | R |
| Pause / resume | Start | Escape |
| Quit from the main screen, the pause menu, or the finish screen | Select | Q |
| Menu select | D-pad or left stick left/right | Left / Right or A / D |
| Menu change a value | D-pad or left stick up/down | Up / Down or W / S |
| Confirm a menu tile | A / Cross | Enter |
| Leave the car or track screen without changing, or the settings page | B / Circle or Start | Escape |
| Main menu from the finish screen | Start | Escape |
| Clear best lap and its splits in the pause menu | X / Square | Backspace |
| Restart after the finish | Y / Triangle | R |
| Restart from the pause menu, on any tile | Y / Triangle | R |

A key or stick still held from driving does nothing in the pause menu until it
is released, even when two opposite keys are held. A push that selects a tile does
nothing else until it returns to centre, so a diagonal push never changes a value.
Q and Select do nothing while racing. The tiles of the finish screen listen after a
second and a half, because A is also Nitro.

**The menus.** All of them look like the graphics of a race on television, in the
red and black of the icon: a strip at the top left, a row of tiles, and the keys
along the bottom. The game opens on the main screen, with the camera circling your
car and the whole field waiting on the Grid. START RACE runs the Countdown, the next
two tiles choose the car and the track, and SETTINGS holds the volume, the steering,
and clearing the best lap. MAIN MENU in the pause menu or on the finish screen leads
back and gives up that race. The row stops at its ends and only Enter, A, or the Quit
button ends the game, so the driving keys never do. `Editor/MenuBuilder` lays the
menus out. `Editor/TrackPictures` takes the pictures of the tracks: run it from the
Unbounded menu after changing one. The letters are Saira Condensed, under the SIL Open
Font License in `Art/Menus/Fonts`.

**Changing track.** TRACK opens the track screen, with a picture, the map, and the
facts of each. Left and right look at them, and nothing loads until DONE. The choice
is saved, and the game opens there next time. Every car has its own best lap on every
track.

**Changing car.** The second tile opens the car screen: ten cars (Velarca, Kamuro,
Kronwald, Neuner, Stallard, Picco, Grindle, Orvanne, Ashcombe, and Isvind) with left
and right, in eight colours with up and down, shown on the real car. DONE saves the
choice, and going back leaves the car as it was. The car cannot be changed during a
race, nor from the pause menu or the finish screen: go back to the main screen first.
The opponents drive the Kamuro to the Picco. Each car drives in its own way, so each
keeps its own best lap. The colour changes nothing but the look.

**The ten cars.** The car screen shows a bar for each stat. The numbers are
multiples of the reference car, `HandlingConfig.Default`:

| Car | Acceleration | Top speed | Handling | Nitro power | Nitro refill | Nitro tank | Without nitro |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Velarca | 0.95 | 1.28 | 0.96 | 1.20 | 0.70 | 0.95 | 212 km/h |
| Kamuro | 0.92 | 0.88 | 0.99 | 1.45 | 1.70 | 1.10 | 146 km/h |
| Kronwald | 0.90 | 1.00 | 1.03 | 0.95 | 0.95 | 1.75 | 166 km/h |
| Neuner | 1.15 | 0.95 | 1.10 | 0.70 | 0.85 | 0.90 | 158 km/h |
| Stallard | 1.35 | 1.12 | 0.92 | 1.20 | 0.75 | 0.70 | 186 km/h |
| Picco | 1.18 | 0.82 | 1.16 | 1.30 | 1.35 | 1.10 | 136 km/h |
| Grindle | 1.28 | 0.94 | 0.94 | 1.40 | 0.80 | 1.60 | 156 km/h |
| Orvanne | 0.85 | 1.20 | 1.08 | 0.80 | 0.90 | 0.80 | 199 km/h |
| Ashcombe | 1.02 | 1.14 | 0.97 | 0.85 | 1.15 | 1.50 | 189 km/h |
| Isvind | 1.45 | 0.98 | 1.07 | 0.65 | 1.75 | 0.75 | 163 km/h |

They live in `Vehicle/CarStats`, which turns them into a `HandlingConfig`. Each
bar runs from the worst of the ten to the best. Nitro power is the push at
108 km/h, and the speed nitro can reach follows the top speed. Handling has the
smallest gaps, because a few per cent of grip already decides a race, but it
shows most in a drift: three seconds of drifting from 120 km/h cost the Picco
about 7 km/h, the Velarca 20, and the Stallard 24. The
opponents drive with their cars' stats too, and `App/RaceGrid` adjusts each
driver's pace so that the field stays close.
`CarStatsTests` measures every stat, and the drift tests run in every car.

## The handling model

Handling is a pure C# model (`Vehicle/ArcadeHandlingModel`) stepped on the fixed
physics clock. `Vehicle/CarController` is a thin adapter: it reads the
Rigidbody's forward speed, lateral speed, and yaw rate, asks the model for a
frame of forces, and applies them at the front and rear axles. The model owns
the engine, brake, grip, yaw, and nitro curves; the adapter owns mass, contact
points, and physics integration. That split is what makes the behaviour
testable in EditMode without a scene.

**Longitudinal.** Throttle produces `EngineForce` at the rear axle, tapering to
zero as the car approaches `MaxSpeed` (60 m/s in the reference car), so acceleration is strongest off
the line. `BrakeForce` is split front/rear by `BrakeBias` (0.40 to the front);
a straight-line pull of the handbrake is a separate rear-only brake. Brakes use
only what turning leaves of the grip, with a small floor, so no wheel locks and a
car that brakes in a bend still turns. Below `BrakeToReverseSpeed`
(0.5 m/s) the brake becomes reverse and is capped at 14 m/s. Rolling resistance
and quadratic drag always pull the car back, and the surface multiplies engine
force, resistance, and grip.

**Lateral and yaw.** There are two axles, not one. Each turns its own slip angle
into lateral force, with the steering angle entering only the front, and the yaw
acceleration is the moment of those two forces over `YawInertia`. Slip is
sideways speed over road speed, and near a standstill that road speed is held at
a floor derived from the tyre's own stiffness. The same tyres therefore also stop
a car that slides sideways or spins on the spot, without shaking it, and their
force fades to nothing as the car comes to rest. Grip falls linearly
from full at a standstill to `HighSpeedGrip` (0.65) at `GripFadeSpeed` (60 m/s), so the car is
planted in slow corners and progressively looser when fast. Because the rear
force acts behind the centre of mass, counter-steer changes the front slip and
therefore the yaw the car actually produces.

**Grip or drift.** The car is in one of two states. Gripping, it follows the tyres
above and never slides unasked: throttle, full lock, and a quick flick of the
wheel all keep the slip angle below 3°, because the rear always holds a little
more than the front and a turn faster than the tyres can follow is damped away.
Drifting, `Vehicle/DriftControl` takes over, in the way of arcade racers such as
Asphalt 8.

**The drift.** Steer and tap the brake, or steer and press the drift button, above
`DriftMinSpeed` (10 m/s). The drift lasts while the steering is held, and the
throttle can stay down throughout. Letting the steering go for a moment widens
it; letting go for `DriftReleaseSeconds` (0.25 s), or steering the other way, ends
it, and the nose comes back in about half a second. Holding the brake makes it
tighter and slower. The nose settles at 27° to the travel, between 15° at its
widest and 34° at its tightest, and a mistake costs speed or a wide exit, never a
spin. A car's Handling decides how hard its drift
turns and how much speed it costs: the engine and the air count the same for every
car in a drift, and the tyres scrub off less the better the car handles.

**Drift pace.** Drifting is the fast way through the real corners. In the
reference car it goes round the hairpin at about 90 km/h, which grip cannot, and
a long drift through a faster corner costs about a tenth of the speed, and from
almost nothing to a sixth in the ten cars. In gentle
bends gripping stays quicker. `DriftPaceTests` proves both in every car, with the
opponents' own driver on the real Track: once drifting, and once told never to.

**Steering feel.** Steering sensitivity runs from 0.50x to 2.00x and works on
both devices. The stick is shaped by `SteeringCurve`, with the setting as its
exponent, so it changes how much of the stick's travel is near centre. A key is
always full lock, so on the keyboard the setting scales how fast the wheels turn
instead: full lock takes 0.27 s at 0.50x, 0.13 s at 1.00x, and 0.07 s at 2.00x.
Full lock stays full lock, and the car's grip never changes with the setting.

**Nitro.** In the reference car the tank holds 2.5 seconds of boost, refills in 16 seconds after a
0.8-second delay or in 3.5 seconds of drifting, and locks out when emptied until it is back to 25%. While
boosting, `NitroForce` is added with authority tapering toward `NitroTopSpeed`
(80 m/s), so the burst raises the ceiling instead of being swallowed by drag.
The same tank and the same `CarController` drive the AI, which spends nitro
only when the next 30 metres are straight.

**Grass.** The verge multiplies engine force by 0.35, rolling resistance by 8,
and lateral grip by 0.55. Cutting a corner is slower and the car slides more,
which is the penalty the track uses instead of an invisible wall.

## The Track

Only the ordered control points are authored in the scene. `Track/TrackRoot`
derives everything else at load:

- `TrackPath` builds a closed Catmull-Rom Centreline, an arc-length table, and
  sampling by distance. Sampling wraps across the seam, and projecting a world
  position returns a distance and a lateral offset.
- `TrackMeshBuilder` sweeps the Road, Kerbs, Barriers, start/finish line, and
  edge lines along that Centreline, with colliders that follow the same geometry.
  `DriveOverSurface` lets the Road and Kerbs carry a car but never block it, so
  the edge of a Kerb cannot stop a car coming back from the Grass.
- `CheckpointRoute` places four ordered gates at fixed fractions of the lap.
  A lap counts only after every gate has been passed in order, which makes the
  start/finish line impossible to cheat by cutting.
- `TrackShape` holds the widths and heights: a 26-metre Road, raised Kerbs, and
  a Barrier beyond the Grass verge. `App/BarrierScrape` lets a car slide along
  it: a light scrape costs a little speed and a head-on hit stops the car.
- `RacingLine` is derived from the Centreline and Road width: the line that bends
  least, in wide, past the inside, and out wide again. The AI follows it and leaves it to go round slower cars, and the same projection is used for
  grid placement, standings, wrong-way detection, and reset points.

There are five tracks, each raced over three laps:

| Track | Lap | Corners | Where |
| --- | --- | --- | --- |
| Green Valley | 3.7 km | 15 | a green valley in the evening |
| Neon Harbour | 5.2 km | 25 | a port city at night, past the quay and a container yard |
| Red Canyon | 6.0 km | 20 | a desert, through two gorges and under a stone arch |
| Frost Pass | 6.4 km | 22 | snowy mountains, two villages, and a cable car |
| Palm Coast | 5.5 km | 21 | a beach, a white town, and palm groves |

`Core/TrackChoice` names them and their scenes, and `TrackLayout` lists the corners
of each, a point and a radius. Green Valley takes about five minutes:
three fast sweepers, two tight lefts, the infield hairpin, a quick run down the far
side, and four tight corners back to the start straight. The scene builder saves the
result into the scene; nothing about the road, kerbs, barriers, or checkpoints
is hand-placed.

The four newer tracks get their scenery when their scene opens.
`Track/Scenery/TrackScenery` runs one plan per track (`NeonHarbourScenery` and so
on), which places buildings, rock, trees, and lamps with a seeded generator and
merges them into a few dozen meshes. `ScenerySite` keeps everything clear of the
Barriers, the paddock, and the billboards, and `TrackSceneryTests` measures it. The
scenery has no colliders. Light, sky, fog, and colours are in `Editor/TrackTheme`,
and `Tools/sky/paint_skies.py` paints the four skies. To change any of it, edit the
code and run `./verify.sh scene`.

Green Valley sits in a raised venue rather than on a flat billiard table. The
ground inside a 55 m corridor and the paddock beside the opening straight stay
flat, so every prop and the Road keep their authored heights; beyond that the
ground rolls with deterministic waves and the treeline follows the terrain. The
opening-straight grandstands carry a static-batched crowd, the corners have
marshal huts, checkered flags, tyre stacks, and yellow/black braking boards, and
sponsor boards for invented brands run down both sides. A painted arch spans the
start line. Trees, rocks, and bushes that would reach a Barrier or the Road are
left out. The Track itself stays flat: elevation is an environment change, not a
physics one.

## The race

`Race/RaceState` is pure: it owns the Countdown, the clock, the three laps, and
the finish. Laps are timed at the exact moment the car crosses the line, not at
the next drawn frame. `App/RaceController` is the scene adapter around it.
Standings order cars by laps completed, then checkpoints passed, then distance
along the Track, and update live. A finished car ranks ahead of every car still
racing, by the moment it crossed the line, and the player's place, with those
ahead of it, settles when the player finishes. The cars behind race on, and
their rows in the results table fill in as they cross the line. A car that has
backed over the line ranks where it really is, keeps its completed laps, and
starts that lap's checkpoints again. After its own finish each car steers and
brakes itself to a stop on the Road, and until the restart other cars pass
through it, so nobody still racing runs into a braking car. Restart resets the
state object and repositions every car on the Grid without reloading the scene.

A reset returns the player to the last checkpoint. If other cars are there it
uses a free lane beside the checkpoint, or a spot just behind it, never further
forward. For at least 2.5 seconds other cars pass through the player, and each
one turns solid again once it is clear. The wrong-way warning follows the
direction of travel, not the nose: driving backwards around the Track warns after
0.4 seconds, reversing warns after 2 seconds so backing out of a Barrier does
not, and rolling backwards in the race direction never does.

The AI uses the same handling model and collision rules as the player. It plans
its braking by the distance to each corner and brakes only with the grip that
turning leaves over. It grips through the gentle bends and drifts through the
real corners, with about ten drifts a lap, and refills its nitro as the player does. `AI/TrafficPlanner` watches
the cars around it: it goes round a slower or stopped car when there is Road to
use, and otherwise slows down behind it. Near a much slower or stopped car it
looks further ahead, brakes earlier, and keeps some grip in hand. A car that
appears a few metres in front of a fast opponent can still be hit. Catch-up is a
small pace boost, at most 0.03, that helps every opponent but only while the
player is more than 10 metres ahead, measured from where the cars are now, so a
reset that drops the player back ends it. It never slows a leader and never
teleports a car.

The Race is meant to be hard. In simulated races the quickest opponent needs about
289 seconds for three laps, and the last one about 7 seconds more. A scripted driver
on the keyboard in the Velarca takes between 331 seconds when careful, which is fifth
or last, and 298 when nearly perfect, which wins about half the Races. Driven that
well, the ten cars are within 10 seconds of each other. A car whose tyres are full in a bend drifts rather than run wide, so the
opponents stay on the Road at any pace. The Picco, which corners best but passes worst,
starts at the front of the Grid with the quickest car beside it, and the player starts last.

Each opponent has its own usual pace and a form drawn for every race, with a
little variation each lap, so the finish order changes from race to race.
Opponents pull out to pass each other, leave room alongside, fall into line
before tight corners, and save nitro for a pass. Form never depends on the
player's place, and restarting draws a new one. Automated runs always use the
same draws.

The chase camera is a Cinemachine rig: a damped third-person follow holds it low
and 4.8 metres behind the car, a rotation composer points the lens, and obstacle
avoidance pulls the camera in rather than letting a Barrier block the view. It
looks along the car's travel, not its nose, so in a drift the Road stays ahead
while the car shows its side and swings to the outside of the corner.
`App/ChaseCameraFeedback` also tilts the lens up to 5° in a drift and widens it
with speed; a collision adds a short, closing-speed-scaled shake. Nitro pushes the
field of view 5° wider, with a light tremor, streaks, and a blur at the edges of
the picture, drawn by `App/EdgeBlurFeature` under the HUD. A reset or restart cuts
straight to the settled view instead of sweeping across the map. The HUD carries
lap, position, race, current-lap and best-lap times, a km/h speedometer, a Nitro
meter, a map of the Track with every car on it, and the time gap to the car
ahead and the car behind. At each Checkpoint and at the line it shows for three
seconds how far the lap is ahead of the best one (green) or behind it (red). Best
laps from before the cars drifted are not shown, because they cannot be compared;
they stay saved under their old names. Every time
is rounded down to the hundredth, so the finish screen always matches the race
clock. On screens wider than 16:9 the HUD scales with the height, so every line
still fits. The Countdown is five start lights that fill red and turn green, a
one-time control hint appears after the first start, the finish screen has a
results table with every driver's time and best lap, lists the player's lap
times, and flags a new best, and a place change flashes the position label. The
pause menu can restart the race, or return to the main screen, without reloading
the scene. The player's car
carries every body, each with its own wheels, and `App/PlayerCarLook` shows the
chosen one and paints it; the map dot and the player's row in the results take the
same colour. On the main screen and the car screen a second camera circles the car on
real time, rises to look over a Barrier beside it, and hides the opponents until
it closes. Engine pitch
follows speed and throttle, tyre screech follows lateral slip, and impacts are
one-shots scaled by closing speed; all audio is synthesised and diegetic.
Barriers, other cars, and any low edge that takes real speed off the car make an
impact sound and shake the camera: driving over the Road and Kerbs is silent on
purpose, and Grass only rumbles under the tyres.

The player's car also carries the drift's visual feedback: rear-axle tyre smoke
and two world-space skid marks. The handling model decides when the rear tyres
are sliding (a drift, or 12° of slip at the tyre itself) and
the effects follow that alone, so they cannot claim a slide the physics is not
doing. A tight, slow turn does not smoke. On the Grass the wheels throw up dust
and blades. The effects are drawn once, too small to see, as the main screen opens,
so the first burst and the first drift do not stall the picture. The effect
clears itself on a reset or a restart instead of drawing a line across the map.

`App/BrakeLights` lights the tail lamps of every car, the player's and the
opponents', for as long as its driver holds the brake or the handbrake. That
includes reversing, which is the same control. The lamps stay on for a tenth of a
second after the release, so an opponent feathering the brake does not flicker.

## The cars

The ten bodies are our own, each modelled by a script in `Tools/cars`. To change
one, edit its script, install Blender's Python module with `pip install bpy`, and
write the model again, then rebuild the scene with `./verify.sh scene`:

```bash
python Tools/cars/kronwald.py Assets/_Project/Art/Cars/Kronwald.fbx
```

A model names each material after what it covers (`paint`, `glass`, `rim`), and
`Editor/CarModels` gives those names the game's own materials.

## Layout

```
Assets/_Project/
├── Art/          cars, kits, sky, surfaces, and materials
├── Audio/        reserved for imported clips; current sounds are synthesised
├── Editor/       project tooling and the build script (not shipped)
├── Prefabs/
├── Scenes/       one per track, all generated
├── Scripts/
│   ├── Core/     shared contracts and pure data types
│   ├── Vehicle/  arcade handling model and its Rigidbody adapter
│   ├── Track/    centreline spline, generated road and scenery, checkpoints
│   ├── AI/       racing-line follower
│   ├── Race/     countdown, laps, standings, restart
│   ├── UI/       HUD, menus, and finish screen
│   └── App/      composition root, race flow, verification harness
└── Tests/        EditMode (handling, track path, race) and PlayMode (drives the circuit)
```

Assembly references point inward: `UI` and `App` may reference any runtime
assembly, while `Vehicle`, `Track`, `AI`, and `Race` reference only `Core`.
Illegal dependencies fail at compile time.
