<p align="center"><img src="assets/badge-256.png" width="128" alt=""></p>

# Lens

A MelonLoader mod for playing A Township Tale on PC VR at a higher frame rate, by having the game draw less. Every
setting that changes the picture starts at the game's own, so installing Lens changes nothing you can see; you choose what to trade. The one thing on from the start is skipping a camera the headset never shows (`OverviewCamera`). It works
on clients only and does nothing on a server or a client without graphics.

## Settings

Under `[Lens]` in `UserData/MelonPreferences.cfg`. A change made while the game runs (in a mods menu, or by
reloading the file) applies straight away, so you can compare in the headset.

### Resolution and anti-aliasing

| Setting | What it does | To try |
| --- | --- | --- |
| `RenderScale` | The resolution each eye renders at, as a share of the headset's. The biggest saving there is, and the most visible. SteamVR's own resolution setting multiplies with it. | `0.8` |
| `Msaa` | Anti-aliasing samples (the game's 2). In VR the game renders forward, so this applies to everything; off shows jagged edges, and saves about as much as `RenderScale = 0.8`. | `0` |
| `Anisotropic` | Keeps ground and walls seen at a shallow angle sharp: `Off`, `On` (where a texture asks) or `Forced`. Looks better, for almost nothing on current graphics cards. | `Forced` |
| `DesktopView` | What the game's desktop window shows: `OneEye` or `Off`. The headset is unaffected; streamers will want to keep it. | `OneEye` |

### Shadows

| Setting | What it does | To try |
| --- | --- | --- |
| `FireShadows` | Fires and torches cast shadows, and each shadowed one renders the scene six more times. `Hard` drops the soft edges, `Off` the shadows. Towns full of torches gain the most. | `Off` |
| `FireShadowDistance` | Fires farther away than this, in metres, cast no shadows. Their shadows are small by then; it's much cheaper than `FireShadows = Off` for most of the look. | `20` |
| `FireShadowResolution` | Fire and torch shadow resolution: `Low`, `Medium`, `High` or `VeryHigh`. | `Low` |
| `SmallShadowSize` | Things in the world smaller than this, in metres across, cast no shadows: grass tufts, pebbles, small items and the like. | `0.5` |
| `ShadowDistance` | How far away shadows are drawn. The game moves it with the frame rate; Lens holds it. | `40` |
| `ShadowCascades` | Sun shadow cascades. Fewer is faster, with blurrier shadows near you. | `2` |
| `ShadowResolution` | Shadow map resolution: `Low`, `Medium`, `High` or `VeryHigh`. | `Medium` |
| `SunShadows` | The sun's and moon's shadows: `Hard` or `Off`. | `Hard` |
| `PixelLights` | How many lights are drawn fully at once (the game's 5); the rest are drawn the cheap way. | `3` |

### Distance

| Setting | What it does | To try |
| --- | --- | --- |
| `TreeDistance` | How far trees keep their detailed models, as a multiple. | `0.75` |
| `LodBias` | The same for grass and props. | `0.7` |
| `ViewDistance` | How far you can see, in metres. Nothing past it is drawn. | `600` |
| `CullDistance` | How far small things on the default layer are drawn, in metres (the game's 100). | `60` |

### Extras

| Setting | What it does |
| --- | --- |
| `OtherPlayersCameras` | `false` hides the viewfinder of a camera another player holds; each one shown renders the whole scene again. |
| `OverviewCamera` | Off by default: in VR, Lens skips the scene's "Overview Camera", which renders the whole scene again from a fixed spot far off and isn't shown in the headset (FastTale found it, and measured skipping it as a large CPU saving). `true` keeps it. Without a headset it stays on, as it's the only view there is. |
| `Bloom` | `false` turns off the glow around bright things. |
| `Grass` | `false` hides the small grass tufts. |
| `WaterReflections` | `false` stops water mirroring the scene, which renders it again for each such water. The render report shows whether any does. |
| `OffscreenSkinning` | `false` stops animating the skin of characters out of view where the game asks to keep it. Their skeletons still move. |
| `SkinWeights` | Bones that move each point of a character's skin: `1`, `2` or `4`. The Quest build uses `2`. |
| `UploadMs`, `UploadBufferMb` | Time a frame and buffer size for sending loaded textures and meshes to the graphics card. More means fewer hitches walking into new areas; try `4` and `64`. |
| `WarmShaders` | On by default: prepares every shader variant the game ships as each scene loads, so materials don't stutter the first time they're seen. The game only does this on some platforms, not PC; it takes about 50 ms. |

### Experimental: looks

Under `[LensExperimental]`, for making the game look better rather than run faster. Nothing here does anything until
`Enabled = true`, and most of it costs a little frame time. None of it can make anything brighter than the game has
it, thin the fog or hide the game's own effects (injury draining the colour, fades, the death effect), so it gives no
advantage over other players.

| Setting | What it does | To try |
| --- | --- | --- |
| `AmbientOcclusion` | Shading in creases, corners and where things meet the ground. It's the game's own effect, which it ships switched off. Costs GPU time. | `0.75` |
| `SkyLight` | The game lights everything in shade with one flat ambient colour, whichever way it faces. This keeps that colour for surfaces facing up and gives sideways and downward ones less, so cliffs and walls in shade read as shapes. `0` to `1`. | `0.8` |
| `Contrast` | Contrast added to the game's own, `0` to `50`. It adds colour too: `15` with `Vibrance = 20` is already garish. | `8` |
| `Vibrance` | Colour added to the game's own, in percent. It applies before the game's colour effects, so injury still drains it. | `10` |
| `SoftParticles` | Smoke, fire and dust fade out where they meet the ground and walls instead of cutting a hard line through them. Only particles whose shaders support it change; it made no visible difference in testing so far. | `true` |

On the tablet, the preset row sets them all at once. Each preset turns soft particles on too:

| Preset | `AmbientOcclusion` | `SkyLight` | `Contrast` | `Vibrance` |
| --- | --- | --- | --- | --- |
| Subtle | `0.5` | `0.5` | `5` | `5` |
| Balanced | `0.75` | `0.8` | `8` | `10` |
| Rich | `1` | `1` | `12` | `15` |

Tested in game (December 2026) with screenshots at midday and at night: each setting on its own and all of them
together only ever made the picture darker or more colourful, never brighter, and the injury effect still drains
the colour with `Vibrance` on. The sun's and moon's shadows are already at full strength, so there's no setting
for darker shadows.

The render report shows the ambient light, the sun's shadow strength, ambient occlusion and the colour grading as
they are, with these applied.

## On the tablet

With [TabletUILib](https://github.com/SmoothieBrain/TabletUILib) installed too, Lens is on the tablet's wheel. Each
row shows a setting; press it to step to the next value. The experimental settings are on their own page, shown
once its first row turns them on. A change applies at once and the tablet asks to keep it:
unless you press Keep within 15 seconds of the last change, everything goes back to how it was. Nothing is saved
until you keep it. Lens works the same without TabletUILib, with the settings in the file only.

## Auto quality

Press Auto quality on the tablet, or set `AutoQuality = true`, then stand still somewhere busy once the world has
loaded in. Lens measures the game as it is, then adds one saving at a time, the ones you'd notice least first:
torch shadows further off and at lower detail, no shadows from small things, simpler distant grass, props and trees,
hard torch shadows, 2 shadow cascades, bloom off, less anti-aliasing, hard sun shadows, a lower render scale, and so
on. Each step takes 14 seconds. It keeps a saving only if it helped, and stops once the headset gets 95% of its
frames on time with the busier of GPU and CPU under 85% of a frame. The result is saved. Undo on the tablet puts
back what you had before, and Stop does the same during a run. It needs SteamVR, and it never undoes a saving you'd
already set yourself.

## What costs the most

With `RenderReport` on (the default), Lens logs what the game is rendering once each scene has settled: every
camera and what it draws to, the lights and which cast shadows, post-processing effects, reflection probes,
terrain, water reflections and the quality settings. Much of that is set in the game's scenes, not its code, so
this is the place to see it.

To measure every setting at once, set `Benchmark = true` and stand still somewhere busy (a town with torches lit)
once you're in game. Lens waits for the world to finish loading in, then tries each setting on its own for 40
seconds against the game's own settings either side, and logs a table of the GPU and CPU time each takes, from
SteamVR, with a copy in `UserData/Lens/`. It takes about half an hour, puts every setting back and turns itself off.

A frame that misses the headset's rate (6.9 ms on a 144 Hz headset) has SteamVR drop to half the rate, so a
saving matters most when it gets the GPU's time under that line: on a first test in the world, the game's own
settings took 9 to 12 ms a frame at 144 Hz, and `RenderScale = 0.8` or `Msaa = 0` each brought it back to about 130 fps.

To check one change by hand, use SteamVR's frame timing graph (in SteamVR's settings, under Developer): it shows the GPU's
and CPU's time for each frame. Change one setting at a time.

## Install

Put `Lens.dll` from the latest release in the game's `Mods` folder.

## Building

`dotnet build -c Release`, with `GameDir` in `Local.props` set to a client install with MelonLoader and TabletUILib's `TabletUILib-PC.dll` saved as `lib/TabletUILib.dll`. CI builds
against [att-stubs](https://github.com/ChatonIsHere/att-stubs) and releases each push to main as YY.M.N.

## Credits

Lens started as a fork of [FastTale](https://github.com/CircuitLord/FastTale) by CircuitLord: the Overview Camera,
MSAA, bloom and grass settings are from it. MIT licensed; see `LICENSE`.

Lens is an unofficial fan-made mod, not made or endorsed by Alta. It contains no game files.

Icon: <a href="https://www.flaticon.com/free-icons/lens" title="lens icons">Lens icons created by Magnific - Flaticon</a>
