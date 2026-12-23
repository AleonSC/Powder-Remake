# Powder Remake

A Unity remake of Dan-Ball's classic **Powder Game**: a falling-sand physics
toy where you paint materials with the mouse and watch them fall, flow, burn
and explode.

## Opening the project

1. Install **Unity 6.7 LTS** (6000.7.1f1) through Unity Hub. Opening the project
   from Hub offers to install the right version if you don't have it.
2. In Unity Hub choose **Add > Add project from disk** and pick this folder.
3. Open `Assets/Scenes/Main.unity` and press **Play**.

Builds start in full screen at the monitor's resolution. In the editor, use
the Game view's **Play Maximized** option (or press F11 while playing) to fill
the screen.

The game also starts itself in any scene (a `RuntimeInitializeOnLoadMethod`
bootstrap creates the `PowderGameApp` object if none exists), so pressing Play
in an empty scene works too. To make a standalone build use
**File > Build Profiles** (or **Build Settings**); `Main.unity` is already in the
scene list.

## Controls

| Input | Action |
| --- | --- |
| Left / right click a menu item | Assign it to the left / right mouse button (red / blue marker) |
| Drag on the play area | Paint with that button's material or tool |
| Mouse wheel | Change pen size |
| Space | Pause / resume |
| Shift + drag | Draw a straight line with the current material |
| Ctrl+Z (⌘Z) | Undo |
| Ctrl+Y or Ctrl+Shift+Z | Redo |
| Esc | Cancel the shape being drawn, or close the save/load screen |
| F11 | Toggle full screen (in the editor: maximize the Game view) |
| ← → / A D | Walk player 1 / player 2 |
| ↑ / W | Jump (swim up in liquids) |
| ↓ / S | Punch, and shoot the material the player is carrying |

The drag direction matters for **FAN** (blow direction), **LASER** (beam
direction) and **SuperBall** (launch velocity).

## Materials

| Material | Behaviour |
| --- | --- |
| DIRT | Falls and piles up; soaks up water into mud; seeds grow in it; doesn't burn |
| WATER | Flows and levels out; puts out fire; boils to steam on anything hot (fire, magma, torches, burning wood) |
| FIRE | Rises and flickers out; ignites anything flammable |
| SEED | Buried in dirt (or ash) with water nearby or damp soil, sprouts a branching tree with leaves; any part of the tree touching water drinks it and grows a new branch, so more water means more tree. Branches that grow too far from the root with nothing under them snap off and crumble into dust (sometimes dropping a seed); dust decomposes back into dirt |
| GUNPOWDER | Explodes in small chain-reacting blasts |
| FAN | Blows air in the direction you drew it |
| ICE | Slowly freezes neighbouring water; melts near heat; falls as a solid piece and floats, mostly under water |
| SuperBall | Bounces forever |
| CLONE | Copies the first material that touches it |
| FIREWORKS | Launches a rocket when lit that bursts into coloured sparks |
| OIL | Floats on water; burns long |
| C-4 | Solid; huge explosion when lit |
| STONE | Heavy powder; formed when magma meets water |
| MAGMA | Slow, glowing liquid; ignites things; turns to stone in water |
| VIRUS | Spreads into anything it touches; burns |
| NITRO | Liquid that explodes violently |
| ANT | Walks along surfaces, climbs steps and digs through dirt |
| TORCH | Permanent flame source |
| GAS | Drifts around; very flammable |
| SOAPY | Liquid that dissolves oil and makes bubbles in the wind |
| THUNDER | Lightning bolt; electrifies metal and ignites what it hits |
| METAL | Conducts electricity; mirrors lasers (diagonal lines turn the beam 90°); falls as a solid piece and sinks in liquids |
| BOMB | Explodes on contact with anything |
| LASER | Beam that heats, melts and ignites; turned by metal mirrors |
| ACID | Dissolves most things (slowly eats metal) |
| BUBBLE | Floats up and pops |
| SMOKE | Rises and fades; fires give it off as they die |
| SAND | Powder that melts into glass in magma or laser light; lightning fuses it into glass |
| GLASS | Solid that acid can't eat; sunlight and lasers shine straight through; steam fogs up on it and drips back down as water; falls as a solid piece |
| SALT | Dissolves in water into salt water (sinks under fresh water, never freezes, boils back to salt); melts ice and snow |
| SNOW | Light, fluttering powder that drifts in the wind, floats, and melts near heat |
| WOOD | Smoulders from the outside in, throwing off fire and smoke, then crumbles to ash (seeds grow in ash); water puts it out; falls as a solid piece and floats |
| MERCURY | Heaviest liquid (stone floats on it); conducts electricity like metal |
| CLOUD | Hangs in the air and drifts with the wind; soaks up steam and rains it back out (getting darker as it fills), and very wet clouds throw lightning. Dry clouds never rain |
| STEAM | Rises and drifts; clouds absorb it. Steam that rises into the top quarter of the screen condenses into new clouds, which fade away once they've rained dry |
| CRYO | Liquid nitrogen: freezes water, puts out fire, turns magma to stone, then boils away |
| VOID | Black hole: swallows anything that touches it and sucks in the air around it |

**PLAYER:** click to drop a stick figure (up to two; the first uses the arrow
keys, the second WASD). It walks up small ledges, swims, and gets thrown
around by wind and explosions. Touching a powder or liquid picks it up (the
head turns that colour) and shooting sprays it out in front. Fire, magma,
acid, lightning, lasers, virus, cryo and void are deadly, and ten hits from
fighters knock a player out. A solid piece landing on a player crushes them; a player
buried in powder digs their way out (faster holding jump). ERASE removes a player.

**FIGHTER:** click (or hold) to drop AI stick figures, up to 64. They chase
the nearest player, jumping over walls, and kick them; with no player nearby
they wander and brawl with each other. Three hits knock a fighter out, and
the same hazards as players kill them.

### Water cycle

Water is never created or destroyed: it moves between liquid, steam, cloud
moisture and wet ground.

- **Evaporation:** water boils on anything hot. With **SUN** on (LOW or HIGH),
  open water hit by sunlight also slowly evaporates, and sunlight dries mud and
  melts snow and ice. Anything solid above casts a shadow (clouds included); the
  sunlit sky is tinted blue so you can see them.
- **Condensation:** steam soaks into clouds, forms new ones high up, or fogs up
  on cool glass and ice and drips back down.
- **Rain:** clouds rain out the steam they hold; dry clouds don't rain.
- **Soaking in:** dirt that touches water becomes darker **mud**, which seeps
  its water down into dry dirt, wicks it back up to a sunlit surface to dry,
  and waters seeds and trees.
- **Plants:** water a tree drinks is held inside it, not lost. Leaves breathe it
  out as steam, dust from snapped branches decomposes into damp soil, and
  burning wood gives it off as steam.

A lake next to a dirt hill with a buried seed, with the sun on, runs the whole
cycle by itself: the lake evaporates, clouds build, rain soaks into the hill and
the seed grows into a tree.

A **sealed glass terrarium** recycles its own water: sunlight shines through the
glass, the water inside evaporates, condenses on the walls and lid, and drips
back into the soil. Overgrown branches snap into dust and seeds that rot back
into soil and sprout new trees, so a terrarium can keep itself going.

### Drawing shapes

The drawing-mode button (bottom of the tools column) cycles **FREEHAND → LINE →
CURVE → BOX → CIRCLE**, and works with any material or ERASE:

- **LINE / BOX:** drag from one end (or corner) to the other and let go.
- **CIRCLE:** drag from the centre out to the edge.
- **CURVE:** drag from end to end and let go, then move the mouse to bend it and
  click; the curve passes through that point.

Shapes are drawn as a solid stroke as thick as PEN-S, then physics takes over:
a metal or glass curve keeps its shape, while a line of water or sand falls
apart. Fans and lasers drawn as a line point along it.

**Tools:** WIND (push air the way you drag), AIR (raise pressure, blowing
things away), DRAG (move particles), BLOCK (fixed wall that never falls), ERASE, CLEAR.

### Falling solids

METAL, GLASS, WOOD and ICE are solid but not fixed: each connected piece falls as
one, keeping its shape (so a drawn metal arch falls as an arch), unless it is
resting on something or welded to BLOCK (or another fixed thing such as a torch,
fan, clone or tree). Pieces float or sink by weight: wood and ice bob up to the
surface and metal and glass sink, but a hollow metal hull is a boat, and it goes
down if you load it with too much sand. Sealed boxes stay dry inside, and whatever
is in a hollow travels with it. To build something that hangs, attach it to a bit
of BLOCK. BLOCK, metal and glass also shield what is behind them from explosions.

### Undo and redo

**UNDO** and **REDO** (or the keys above) step back and forth through what you
did: strokes, shapes, players, CLEAR, RESET, SUN, SIDE, presets and loading. Undo
puts the whole world back to the moment before, so undoing the spark also undoes
the explosion. The last 50 steps are kept (fewer on very large screens). Presets
flicked through quickly count as one step, so UNDO returns to your own scene.

### Saving

**SAVE** and **LOAD** open ten slots with a picture and the date of each; the
world waits while you choose. Saving over a used slot takes a second click. Saves
include the sun and side settings, and are files in `Application.persistentDataPath`.
Slot 1 is the single save older versions had.

### Sound

Explosions, thunder, fireworks, landing solids, bouncing balls, fights, fire,
water, steam, lasers and electricity all make noise, louder the more there is of
it and panned to where it is. **SOUND** switches between high, low and off, and
is remembered.

### Presets

**PRESETS** (bottom right) loads ready-made scenes: left-click for the next,
right-click for the previous. They are built to fit any screen shape.

| Preset | What happens |
| --- | --- |
| TERRARIUM | Sealed glass box with a pond, soil and a seed: sunlight keeps the water cycling and the tree growing |
| WATER CYCLE | A lake evaporates, clouds build and rain on a hill of seeds |
| FOUNTAIN | A tall tank drives a jet out of a low pipe |
| U-TUBES | Three connected arms of different widths level out |
| WATERFALL | A spring runs along a ledge and arcs off it into a pool with a seed |
| VOLCANO | Lava wells out of a crater, runs into lakes, and boils them into storm clouds |
| FIREWORKS | A burning gunpowder fuse sets off fireworks one by one |
| LASER LAB | A laser emitter, a glass pane and a diagonal mirror aim a beam at sand |
| ARENA | You against six fighters |
| DEMOLITION | C-4 in wooden pillars brings a metal girder down |
| BLACK HOLE | A void swallowing streams of sand and water |
| SALT FLATS | Salt water drying to salt in strong sun |
| FOREST | Rolling hills of seeds under rain clouds |
| METAL DROP | Metal, glass, wood and ice shapes fall, sink, float or hang |
| THUNDERSTORM | Storm clouds, a metal lightning rod, and gunpowder at its foot |

**Settings:** VIEW cycles GLOW (hot and bright things light up their surroundings),
DOT (the classic flat look) and AIR (red = high pressure, blue = low, green = wind
speed). SIDE opens the screen edges so particles fall out of the
world. SUN switches sunlight off / low / high. PEN-S, SPEED, START/STOP and RESET do
what they say.

## Project layout

```
Assets/
  Scenes/Main.unity                 camera + Powder Game object
  Scripts/Simulation/               engine-independent simulation (no UnityEngine)
    Elements.cs                     material definitions and lookup tables
    World.cs                        cellular automaton + air field
    World.Momentum.cs               falling, splashing and thrown powders and liquids
    World.Pressure.cs               liquids finding their level: U-tubes, fountains, jets
    World.Shapes.cs                 lines, curves, boxes and circles of any material
    World.Rigid.cs                  metal, glass, wood and ice falling, sinking and floating as solid pieces
    Presets.cs                      the ready-made scenes
    World.Snapshot.cs               copying the whole world, save files, resizing
    History.cs                      undo and redo
    World.Sound.cs                  how loud each kind of noise is
    World.Materials.cs              sand, salt, wood, mercury, cryo, void...
    World.Weather.cs                the water cycle: sun, boiling, steam, clouds, rain, mud
    World.Plants.cs                 seeds and trees
    World.Players.cs, Player.cs     PLAYER stick figures (movement shared with fighters)
    World.Fighters.cs               FIGHTER AI and melee combat
  Scripts/Game/PowderGameApp.cs     rendering, IMGUI menu, input, main loop
  Scripts/Game/PowderGameApp.Slots.cs  the SAVE and LOAD screen
  Scripts/Game/PowderAudio.cs       plays the world's sounds
  Scripts/Game/Synth.cs             makes the sound effects
  Tests/EditMode/WorldTests.cs      NUnit physics tests
tools/run-sim-tests.sh              runs the tests with Mono, without Unity
web/                                the original HTML5/JavaScript version
```

- **Simulation.** Each step scans the grid bottom-up in a random horizontal
  direction. Powders fall and slide, liquids also spread sideways, gases
  drift up, and heavier movable particles swap places with lighter ones. Powders and liquids have
  momentum: falling accelerates (up to 8 cells a frame), fast liquid splashes
  on landing and fast powder scatters, liquid running off a ledge arcs outward,
  explosions throw loose material, and players throw what they shoot. Things
  falling into a liquid slow to a sink.
- **Water pressure.** Every couple of frames each connected body of resting
  liquid finds its level: drops move from its highest surface to its lowest
  opening. U-tubes level out, water climbs a pipe to the height of its tank,
  narrow openings well below the surface spout jets (v = sqrt(2gh)) so pipes
  become fountains and holes in a tank squirt, and wide surfaces just rise
  calmly. Each liquid levels separately, so water under oil stays put. A
  coarse 100×75 air grid (pressure + velocity, smoothed and advected every
  step) carries wind from fans, explosions and the WIND tool, and nudges
  light particles around. The simulation runs at a fixed 60 steps per second.
- **Screen shape.** The sandbox takes the shape of the window: at least the
  original 400×300 dots, growing wider (or taller) to fill the screen, e.g.
  752×300 on a 16:9 display, up to 1024×640. Resizing the window rebuilds
  the world at the new size, keeping its contents anchored to the floor and
  centred (anything that no longer fits is cropped). Saves from a different
  size load the same way.
- **Sound.** The simulation adds up how much noise of each kind every step makes and
  where. `PowderAudio` turns that into one-shot effects and the volume of a few loops.
  All of it is synthesised in code at startup, so there are no audio files.
- **Rendering.** The world is written into a point-filtered `Texture2D` each
  frame, enlarged by a whole number (so every dot comes out the same size) and
  drawn, with the menu underneath, through IMGUI (`OnGUI`), scaled to fill the
  window. Glow is a small blurred texture on top. IMGUI needs
  no extra packages and works with both the old Input Manager and the new
  Input System.

## Tests

In Unity: **Window > General > Test Runner > EditMode > Run All**.

Without Unity (needs Mono's `mcs`): `tools/run-sim-tests.sh`.

## Web version

The original browser version lives in `web/` (it does not have PLAYER, FIGHTER
or the materials from SAND onwards). Open `web/index.html` directly,
and run its tests with `cd web && npm test`.

## Not yet implemented

WHEEL, BOX, TEXT, COPY/PASTE, UPLOAD, GRID and BG modes from
the original.
