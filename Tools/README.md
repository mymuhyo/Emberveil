# Tools

## hero3d: a picture to a playable hero
1. **Picture.** Drawn with `agy`: one character, front view, arms slightly away from the body, empty hands, plain background. `style/` holds the approved look, `results/orrin_picture.png` an example. Cut out the background (`cut.png`, RGBA).
2. **3D on a Colab GPU** (L4 is enough). `colab new` answers 503, so the user starts the machine on the Colab website; `colab/adopt.py`, run with the CLI's own Python, links it as `orrin`. Pack this folder as `job/` in `job.tgz`, upload it, run `colab/start.py`, follow with `colab/look.py`. `setup.sh` builds everything (about 4 minutes), `fetch.sh` downloads the models, then `make_b1.py` (shape: VecShape, Direct3D-V3 1.1) and `make_b2.py` (paint: TRELLIS.2) take about 9 minutes a hero. `run.sh` also makes version A, which is no longer needed. Dropped connections are normal: just ask again. Stop the machine afterwards.
3. **Skeleton.** `HERO=results/b python views.py` draws a measuring grid. Write the joints and cut lines in `<hero>.json` (see `orrin.json`), then `python rig.py results/b.npz orrin.json orrin.bytes`; `show.py` draws the weights. Run Python through `uv run --no-project --with numpy --with pillow`.
4. **Unity.** Put `<hero>.bytes` and the `_color`, `_mask` and `_normal` pictures in `Assets/_Game/Art/Heroes`, add a line to `HeroBaker.BakeAll`, set `Body` in `UnitLook`, drop the old recipe from `CharacterBaker`, then run Emberveil > Bake Heroes, Build Runtime Assets and Render Portraits (portraits in Play Mode).

VecShape includes code under Tencent's Hunyuan-FlashVDM licence: fine for private use, check it before publishing. NVIDIA's nvdiffrast is not used, because its licence is research only.

## dev: driving the open Editor
`dev/bin/rebuild '<C#>'` compiles and runs code, `ptest` runs the play tests, `play <hero> <seconds>` starts a match, `poses <shot> <clips> <turn> [hero]` draws an animation sheet (after `stage3`), `cost.cs` compares ten old heroes with ten new ones. Pictures go to `dev/shots`.
