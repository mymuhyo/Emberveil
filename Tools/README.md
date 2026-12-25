# Tools

## hero3d: a picture to a playable hero
1. **Picture.** Drawn with `agy`: one character, front view, arms slightly away from the body, empty hands, plain background. `style/` holds the approved look, `results/orrin_picture.png` an example. Prompts are in `pictures/heroes.txt` and `pictures/weapons.txt`; draw one with `world3d/pictures/gen.sh hero <name> "<prompt>"` from a folder that holds `results/orrin_picture.png` as `ref/style.jpg`. `cut.py` cuts out the background (RGBA).
2. **3D on a Colab GPU** (L4 is enough). `colab new` answers 503, so the user starts the machine on the Colab website; `colab/adopt.py`, run with the CLI's own Python, links it as `orrin`. Pack this folder as `job/` in `job.tgz`, upload it, run `colab/start.py`, follow with `colab/look.py`. `setup.sh` builds everything (about 4 minutes), `fetch.sh` downloads the models, then `make_b1.py` (shape: VecShape, Direct3D-V3 1.1) and `make_b2.py` (paint: TRELLIS.2) take about 9 minutes a hero. `run.sh` also makes version A, which is no longer needed. Dropped connections are normal: just ask again. Stop the machine afterwards.
   **Many at once:** `run_all.sh <seed> <name>:<triangles>:<texture size>...` runs `all_b1.py` (shapes), `all_b2.py` (paint) and `all_b3.py` (phone size) one after the other and loads each AI model only once. On an A100, 19 models with a few repaints took about 10 units. From the laptop: `colab/start_all.py` (setup), `go_all.py` (first list), `more_all.py` (second list), `look_all.py` (progress), `watch_all.sh` (waits, and stops at a lowest balance), `pack.py` (packs what is finished). A name such as `brakka_s11` repaints the same shape with seed 11.
3. **Look.** `python sides.py <out.jpg> <model>...` shows models from four sides. One front picture is enough for a good shape. If a model is only crumbs, look for "mended points" in the log of `all_b3.py`: `phone.py` repairs points that come out without a place.
4. **Skeleton.** `HERO=results/<name> python views.py` draws a measuring grid. Write the joints in `skeleton.py` (Orrin, Brakka and the boss have files of their own) and run it, then `try.sh results <name>...` draws the weights over the models; "unassigned" must be 0. Run Python through `uv run --no-project --with numpy --with pillow`.
5. **Glow, colour, weapons.** `glow.json` marks what shines, `recolour.json` repaints wrong grey parts, `weapons.json` holds the length and grip of weapons (and the height of the big oak). `install.sh results <name>...` does all of it and copies the result to `Assets/_Game/Art/Heroes`; delete the `.bytes` it leaves in `results/`.
6. **Unity.** Add a line to `HeroBaker.BakeAll`, a `Body` in `UnitLook` and, if the colours need it, a line in `HeroImporter.Colour`. Then run Emberveil > Bake Heroes (or `dev/bin/bake "<name>,<right>,<left>,<triangles>"` for one), Build Runtime Assets and Render Portraits (portraits in Play Mode).
7. **More creatures from one body.** `hero3d/variants.py` paints other versions of a finished texture (the young beasts and the elder come from the forest guardian), then Emberveil > Repaint Creatures saves them.

VecShape includes code under Tencent's Hunyuan-FlashVDM licence: fine for private use, check it before publishing. NVIDIA's nvdiffrast is not used, because its licence is research only.

## world3d: paintings to the ground, stone and plants
1. **Paintings.** `world3d/textures/` holds square pictures that repeat without a seam, drawn with `agy`: grass, grass2 (fallen leaves), earth, cobble, slab, riverbed, cliff, masonry, bark, and cloudsea for the cloud in the Maw.
2. **Pack.** `uv run --no-project --with numpy --with pillow --with scipy python Tools/world3d/plants.py` draws the bark and the leaf sheet, then `uv run --no-project --with numpy --with pillow python Tools/world3d/pack.py` writes `terrain_color.png`, `terrain_normal.png` and `water.png` (about 30 s). The order of the layers must match `EmberveilWorld.hlsl`, `PropMesh.cs` and the count in `ArtImportRules.cs`.
3. **Unity.** Emberveil > Build Arena Scene. `WorldBuilder.Maps.cs` bakes what the ground is made of and how much sky it sees, `WorldBuilder.Scenery.cs` builds walls, plants, bridges and water, `WorldBuilder.Stone.cs` builds towers, the chasm, undergrowth and mist. `WorldBuilder.Places.cs` builds base walls and gates, watch stones, springs and rune circles. Day and night are set in `WorldLook.cs`, what only Ultra draws in `UltraDetail.cs`.
4. **The old oaks** are a generated model: `WorldBuilder.BuildOaks` reads `Art/Heroes/oak`.
5. **Next drawings.** `world3d/pictures/kit.txt` lists the pieces still wanted; run `kit.sh` from inside that folder when `agy` has pictures left.

## dev: driving the open Editor
`dev/bin/rebuild '<C#>'` compiles and runs code, `ptest` runs the play tests, `play <hero> <seconds>` starts a match, `tour <name> <seconds> <x,y,label>...` stands you at places of a running match and takes a picture of each, `poses <shot> <clips> <turn> [hero]` draws an animation sheet (after `stage3`), `cost.cs` compares ten old heroes with ten new ones, `bake` bakes single bodies, `lineup.cs` draws the creatures side by side (in a match), `see.cs` looks for places where the scene hides a hero from the camera (run it with `uc script eval --file`, outside Play Mode). Pictures go to `dev/shots`.

## matchlab: bot matches without Unity
`matchlab/run.sh 60 name` plays 60 whole matches with the game's own rules in about half a minute and prints the targets of the map plan, how often every named place, stone, spring, rune and camp is used, match length, wins, kills by area and what bots spend their time on. `dawn=easy dusk=hard` sets two levels against each other, `first=400` picks other seeds, `tell=3` tells one match as a story, `speed=1` measures what a step costs, and `SIM=<folder>` measures another copy of the rules. `heat.py build/name.csv picture.png` draws where heroes walked (blue to red) and died (white, 3 kills or more on one spot).

## simtests: the rule tests without Unity
`dotnet test Tools/simtests` runs the tests in `Assets/_Game/Tests/Sim` in about 10 seconds with the .NET 10 SDK. GitHub runs them on every pull request (`.github/workflows/rule-tests.yml`). New test files there are picked up by themselves. The play tests need Unity and are not part of it.

## The Maw and its boss

- `Assets/_Game/Editor/WorldBuilder.Maw.cs` builds the whole place, `MawView.cs` moves it, `Maw.shader` draws the cloud and `Dial.shader` the light in the floor.
- `dev/bin/maw [build]` pictures it in the Editor by day and night without starting a match (`shots/maw_sheet.png`); with `build` it makes the world again first. `dev/zoom.py` makes large crops.
- `dev/bin/bossshow` plays the boss's whole show in a match: countdown, climbing out, landing, asleep, awake, asleep again by day (`shots/b_*.png`).
- `HeroBaker.BakeBoss()` bakes only the boss, with the sleeping pose from `Doze`, and refreshes the clip list. `dev/pose.cs` pictures poses in edit mode.
- `hero3d/boss_stone.py` repaints his stone from `hero3d/paint/boss_before.png`, the untouched original.
- `dev/size.cs` counts meshes and triangles, `dev/speed.cs` measures graphics time per place, `dev/see.cs` finds places hidden from the camera.

## The living map
- `WorldBuilder.Floors.cs` and `WorldBuilder.Dress.cs` build floors, statues and rims, `FloorLight.cs` moves the light in the floor. `FogView.cs` draws the fog of war from `Sim/Vision/SightMap.cs`. `WorldLook.SendWave` sends day and night across the map.
- `WorldBuilder.Loose` finds the single stones of a tower, and `Rock.shader` (`_BREAKS`) cracks and drops them. `UnitView.cs` decides when. `Birds.cs`, `Bird.shader` and `WorldBuilder.Life.cs` are the birds.
- `Ambience.cs` decides which place is heard. `uv run --with numpy Tools/make_audio.py places` makes only the sounds of places; without a name it makes all sounds.
- `dev/bin/places [build] <name>,<x>,<y>...` pictures places by day and night (`shots/places_1.png`...). `dev/bin/fall`, `corefall` and `birds` film a tower, a guardian with a Core, and a flock in a match. `dev/wave.cs` slows the change of day and night.
- `dev/bin/errors mark` and later `dev/bin/errors` print what the Editor logged as an error in between.
- `dev/speed.cs` measures graphics time per place and `dev/speed_parts.cs` with single parts switched off (both in a match). Compare times only between parts of one run: the laptop's own power limit can hold the graphics chip at 100 to 300 of 1,300 MHz, on battery and on the charger. Read the real clock in `/sys/class/drm/card1/gt/gt0/rps_act_freq_mhz` during the run.
- `dev/profile.cs` lists the costliest processor steps of a match, `dev/loop.cs` times the parts of the match loop, `dev/drawn.cs` lists what one picture draws, `dev/speed_high.cs` measures graphics time on High with single parts switched off (all in a match).
