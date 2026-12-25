# Emberveil: the new map

Goal: a map with the depth of Dota 2 and the clear structure of a CS2 map, that still plays in about 10 to 12 minutes on a phone. This plan covers the ground, the rules on it, the bots that use it, and how it looks and moves. Heroes, items and online play are outside it.

Everything marked *measured* comes from bot matches run with the game's own rules on 24 December 2026.

## 1. What is wrong today

![Today's map](pictures/now_map.jpg)

| Measured on today's map (148 matches; fairness over 367) | Result |
|---|---|
| Ground that carries 80% of all hero time | 31% |
| Ground almost nobody touches (under 0.1 hero-seconds a match) | 32% |
| Kills away from lanes and bases | 17% |
| Shrine captures per match | 0.2 |
| Kills by someone who was hiding in the last 4 seconds | about 3% |
| Fairness, Dawn wins | 195 of 367, within normal luck |

Four causes, all visible in the code:

1. **There are no walls.** The map is three roads and six round isles. The only obstacle is empty air, which you can see across.
2. **Everything is one height, and sight is a plain circle.** Only tall grass hides anyone, so there is nothing to scout and nowhere to surprise from.
3. **North and south are the same place** drawn twice, so there is no reason to prefer one.
4. **The bots never choose the shrine**, never prepare for a bridge change, and plan with the health of enemies they cannot see.

![Where heroes spend time today; white dots are kills](pictures/now_heat.jpg)

## 2. What "Dota 2 level" and "like CS2" mean here

| Borrowed idea | What it becomes in Emberveil |
|---|---|
| Dota: hills, trees and night limit what you see | Real sight lines, two hills, a low river, a Day and a Night tide |
| Dota: the boss lair changes with day and night | The doors of both lairs change with every tide |
| Dota: reasons to leave your lane, at known times | A match clock with something new to contest at least every 90 seconds |
| CS2: every place has a name and a job | Named places, each with a purpose, a risk and at least two ways in |
| CS2: chokes, connectors and timed rotations | Doors 5 to 6 m wide, and lane-to-lane walks of about 8 seconds |
| CS2: two sites that play differently | The north is open and high; the south is rooms and corners |

**The rule for every corner:** a place stays on the map only if it has a reason to go there, a danger in going there and a second way out. If the match data shows nobody uses it, it is changed or removed.

## 3. The new map

![Blueprint](pictures/blueprint.jpg)

This layout is already grey-boxed and has been walked by the real pathfinding: every place is reachable in both tides, nothing is sealed off, and both sides mirror. Watch stones, springs, runes and the raised bases are drawn on it but not simulated yet.

| Place | Job | Ways in |
|---|---|---|
| **The Maw** (north) | Boss on an island inside a ring chasm. You can see and shoot across, not walk | Stone bridge always; both forest sides by Day; the north lane by Night |
| **Sunken Court** (south) | Shrine in a flooded ruin with four pillars to fight around | Two side doors always; the south lane by Day; the middle by Night |
| **Overlook** (one each) | Hill with a watch stone. Sees down into forest and river, unseen from below | Two ramps |
| **Elder Grove** | Block of old trees to circle and lose a chaser | Open all round |
| **Vault** | Small room with a healing spring. Safe until someone takes the other door | Two doors |
| **Long Hall** | Long straight view for archers and mages, deadly for others | Four |
| **River** | Low, fast, exposed. Tide runes appear here | Both lairs, the middle lane and the forest |
| **Lane doors** | Back Gate, Mid Door, Tower Path, North Door, Broken Gate, Colonnade, South Door | Where ambushes start |
| **Bases** | Raised terrace, low wall, three gates. Attackers cannot see up until they climb | Three gates |

| Walk, measured | Today | New |
|---|---|---|
| Middle to north lane, Day / Night | 13.5 s / 6.5 s | 8.8 s / 7.6 s |
| Middle to south lane, Day / Night | 6.5 s / 13.5 s | 8.5 s / 8.6 s |
| Fountain to middle | 13.1 s | 13.9 s |
| Fountain to north lane | 14.9 s | 16.2 s |
| Walkable ground | 6,856 m² | 9,732 m² (+42%) |

![Clay model of the same layout](pictures/clay_map.jpg)
![The Maw from the game camera](pictures/clay_maw.jpg)
![The Sunken Court from the game camera](pictures/clay_court.jpg)

Already known to need changing: the tide bridges are too wide, the forest near each base is too empty, and the tall walls hide heroes (see section 6).

## 4. Rules of the ground

- **Walls and trees** block walking and sight. **Chasms** block walking only. **Ledges** block walking but let you look down.
- **Height:** you see your own level and below. Attacking from above shows you for a moment, the same rule tall grass uses now. No random misses.
- **Dashes** cross walls up to 2.5 m thick, at marked spots only.
- **Tide:** every 90 seconds, with the 10-second warning the game already has. Day: normal sight. Night: shorter sight, brighter magic, different doors.
- **Watch stone:** stand 2 seconds to claim it. It watches its area for your team until an enemy turns it.
- **Healing spring:** one heal, back after 60 seconds, and the enemy can steal it.
- **Tide runes:** two appear in the river at each tide change, one north and one south.
- **Forest camps:** 12 instead of 4. In each half, one camp gives a strong team-coloured blessing.

| Time | What happens |
|---|---|
| 0:08 | First waves |
| 0:25 | Forest camps wake |
| 2:00 | First Night tide, first runes, the shrine wakes |
| 3:00 | The boss wakes |
| 3:30, then every 90 s | Tide change and new runes |
| After 8:00 | Boss blessing also strengthens the waves in every lane, so matches end |

## 5. The game brain

The most important test result: **the new ground alone does not fix the game.**

| Measured (148, 75 and 329 matches) | Shrine per match | Kills in the court | Ground carrying 80% of time |
|---|---|---|---|
| Today's map, today's bots | 0.2 | 0.3% | 31% |
| New map with sight lines, today's bots | 0.1 | 0.9% | 26% |
| New map, a few extra lines of bot logic | 4.0 | 6.8% | 30% |

So the brain is built with the ground, not after it:

1. **Knows places.** Bots plan by named place and door instead of walking to a point.
2. **Honest knowledge.** Bots remember where they last saw an enemy and guess from there. No reading hidden health.
3. **One scored decision.** Boss, shrine, camp, spring, stone, ambush, defend, push and retreat are compared on value, danger and walking time.
4. **Team calls.** One shared call at a time, with roles: who starts, who guards the door, who keeps the lanes.
5. **Uses the ground.** Waits in grass, claims stones first, enters by the second door, never walks into the dark on low health.
6. **Plans ahead for the tide** when the warning sounds.
7. **Fair difficulty.** Easy, Normal and Hard differ in reaction, foresight and teamwork, never in cheating.
8. **Helps you too.** The same brain can give short hints such as "The court opens in 10 seconds".

## 6. How it looks and moves

The look you approved stays: semi-realistic, bold shapes, golden light and a cloud sea (`Tools/hero3d/style/scenes.jpg`). This is what gets the map from today's plain shapes to that.

Concepts for the Maw, not yet chosen:

![Maw, version A](pictures/concept_maw_a.jpg)
![Maw, version B](pictures/concept_maw_b.jpg)

- **Ground:** six painted materials that blend by height (grass, earth, cobble, wet stone, moss, ruin slab), calm in contrast so heroes stand out.
- **A real kit:** about 24 models made on your Colab GPU like Orrin: trees, rocks, ruin walls, gates, pillars, tower, guardian, Core, shrine, watch stone, spring, camp beasts and the boss.
- **Light:** soft shade and still shadows baked into one map-wide picture; live shadows only for things that move. Richer than now and cheaper to draw.
- **Two moods:** golden Day and violet Night. The change sweeps across the map in about 4 seconds while bridges rise.
- **Living ground:** grass bends around heroes, water ripples and foams, banners and leaves follow one wind, birds leave when a fight starts, waterfalls fall off the edges.
- **Structures that react:** towers turn and charge, crack at half health and collapse in pieces; the boss sleeps, wakes and climbs out of the chasm.
- **Fog of war:** unseen ground turns dusky and soft, never black, on both the screen and the minimap.
- **Sound by place:** wind in the north, dripping stone in the south, the river between.

**Camera rules, from the clay test.** A 2.5 m wall hides about 1.9 m of ground behind it. So walls on the near side of a path stay under 1.5 m, tall trees stand only on the far side, and anything covering a hero fades.

## 7. How it is built

- **One map file** drives walking, sight, bots, visuals, minimap and camera limits. Today the map size is typed separately into the camera, the minimap, the ground shader and the world builder.
- **The rules stay free of Unity code**, so a map test can play hundreds of matches a minute and draw the heat map after every change.
- **Speed:** with sight lines on, a rules step still takes about 0.07 ms on this laptop, the same as without them. Today's world is 266 meshes and 704,000 triangles; that is the ceiling for the new one.
- **Unity's GPU Resident Drawer is not planned.** Unity warns that it can slow a game limited by the GPU, and the world is already merged into chunks.

## 8. Steps, and what each must prove

| Step | You get | It passes when |
|---|---|---|
| **1. Ground** | Map file, walls, heights, sight lines, new minimap, clay visuals in Unity | All tests pass, every place reachable in both tides, no hero hidden by a wall |
| **2. Brain** | Bots that know places, remember, call plays and use the tide | 80% of time covers at least 40% of the ground; under 15% nearly untouched; at least 40% of kills away from lanes and bases (17% today, 34% in the quick test); shrine 2 to 4 per match |
| **3. Reasons** | Stones, springs, runes, 12 camps, base gates. **First test app for your phone** | Every named place is used in most matches; median match 10 to 12 minutes (relaxed later, see below); Dawn wins 48 to 52% over 2,000 matches |
| **4. One finished corner** | The Maw at final quality, Day and Night | You compare it with the approved picture and say yes |
| **5. The whole map** | The remaining places, both moods, fog, life, sound | Same quality everywhere, triangles within today's ceiling |
| **6. Phone** | Finished app | At least 60 FPS on Medium on your phone, with no heat problem in a full match |

**Step 1 is built (24 December 2026).** The game now runs on the new map.

![The finished step 1 map from above](pictures/step1_map.jpg)

- Checked: 31 of 31 rules tests and 4 of 4 Play Mode tests pass, no ground is sealed off in either tide, and both halves are identical.
- World cost: 227 meshes and 498,000 triangles, against 266 and 704,000 before.
- Bots still play the old way: 80% of their time is on 26% of the ground and the shrine falls in about 1 match in 8. That is step 2.
- Not built yet from section 4: dashes still cross a wall of any thickness when they end on open ground; the 2.5 m limit and the marked spots are missing. Night does not shorten sight yet.
- Moved to step 3 as planned: 8 of the 12 camps, stones, springs, runes and the raised bases.

**The look of steps 4 and 5 is built too (24 December 2026).** You asked for the finished graphics first, so the order changed.

![The Maw by day](pictures/look_maw_day.jpg)

- Everything is made by code from the map file: ruins laid block by block, boulders, trees, tall grass, water, falls, bridges, gates and towers. If a wall moves in step 3, one rebuild draws it in its new place, so no art is wasted.
- Painted surfaces come from `agy` pictures (grass, leaves, earth, cobbles, slabs, river bed, cliff, masonry); see `Tools/README.md`.
- The tide now changes the light: golden day, violet night with fireflies and glowing mushrooms, over four seconds.
- Maw picture A was used as the target.
- World cost: 258 meshes and 293,000 triangles, against a ceiling of 266 and 704,000.
- **Ultra** is made for the Galaxy S24 Ultra: a meadow of short living grass that sways and bends around heroes (one mesh of 3,600 blades, repeated in 191 fields), shadows twice as sharp, and shadows for small stones and plants. On the test laptop it costs about 28% more than High. The meadow comes on top of the triangle ceiling, on Ultra only.
- Nothing solid hides a hero: rays through the real scene find 6 of 9,732 spots covered, four of them by thin lantern posts. Trees at the edge open up for a hero behind them.
- No Colab units were used for this part.

Still open from step 5: sound of places, and a boss that belongs in the Maw.

## 9. Cost and risks

- **Colab:** the earlier estimate was about 4 units for nine models, so 24 models should need about 11. Proposed limit: 18 of the 148 you had earlier today. The first batch is only the Maw, to learn the real cost before the rest. You start the GPU on the website, as before.
- **Boss animation:** the skeleton tool was made for people. The boss should stand on two legs, or it needs extra work.
- **Too many new things at once:** if step 3 feels crowded on the phone, the springs go first, then the stones.
- **Fairness:** with the extra bot logic, Dawn won 168 of 329 grey-box matches, which is even. The 2,000-match check in step 3 confirms it on the finished rules.
- **Match length:** the new layout ran a little short, 9.6 minutes in the middle of the range against about 10.3 today. Tower strength is tuned in step 3.
- **Publishing:** part of the 3D tool has a licence that is fine for private use and must be checked before any release.

## Sources

Dota 2: [fog of war and height](https://liquipedia.net/dota2/Fog_of_war), [the 7.33 map update](https://liquipedia.net/dota2/Archive:Version_7.33), [boss lairs and the day cycle](https://liquipedia.net/dota2/Roshan). Counter-Strike: [choke points](https://worldofleveldesign.com/categories/csgo-tutorials/csgo-principles-choke-point-level-design.php), [map layouts](https://worldofleveldesign.com/categories/csgo-tutorials/csgo-how-to-design-gameplay-map-layouts.php), [what decides map balance](https://dignitas.gg/articles/what-makes-a-map-ct-sided-the-factors-that-define-map-design). Unity: [GPU Resident Drawer performance](https://docs.unity3d.com/Manual/urp/gpu-resident-drawer-performance.html).

The grey-box, its layout file and the match tester are in `greybox/`.

**All characters are new too (24 December 2026, app 0.5.0).**

![The new creatures at their true sizes](pictures/new_creatures.jpg)

- Drawn with `agy`, modelled on Colab (about 10 units), given skeletons and weapons here: Brakka, Sable, Ilyra, Tamsin, three minions, the forest guardian, the shrine warden, the boss, eight more weapons and the old oaks in the forest. Nothing is left of the toy figures.
- Thirty-two minions in a lane cost about 1 ms more per picture on the test laptop than none.
- The Core now stands in the exact middle of its round plaza (it was 2.5 m off) and the guardian on the plaza's outer ring. The minions' starting line moved with them, so all distances between them are as before.
- Fixed: the red edges of the screen stayed on after the first hit and never faded.
- World cost: 259 meshes and 336,000 triangles, against a ceiling of 266 and 704,000.
- 11 of 9,732 spots are covered for the camera (6 before): six behind leaves at the northern edge of the top lane, three behind lanterns, two behind stones.

![The base with the Core in the middle](pictures/base_day.jpg)

**Step 2 is built (24 December 2026).** The bots have a new brain, and all four targets are met.

![Where heroes walked and died, before and now](pictures/step2_heat.jpg)

| The same 60 matches | Old brain | New brain | Target |
|---|---|---|---|
| Ground that carries 80% of hero time | 28% | 46% | at least 40% |
| Ground nearly untouched | 34% | 11% | under 15% |
| Kills away from lanes and bases | 20% | 43% | at least 40% |
| Shrine captures a match | 0.35 | 3.5 | 2 to 4 |
| Kills that start from tall grass | 5% | 12% | |
| Match length, middle value | 12.6 min | 13.1 min | 10 to 12 in step 3 |

- **Places:** 61 named spots and 8 lair doors, each with the true walking distance to everywhere in both tides.
- **Memory:** a team knows only what its heroes see and what the game announces. A test changes the health and position of hidden enemies and checks that nobody on the other team notices.
- **One decision:** lane, camp, ambush, scouting and the team's call are compared as gold a second, with danger and walking time.
- **Team calls:** Court, Maw, push, defend or hunt, one at a time, with a starter, strikers and a guard at the likely door. If enemies are already inside, strikers come through the second door.
- **Tide:** the warning makes both teams think again, and routes use the doors that will be open on arrival.
- **Strength:** the new brain won 44 of 48 matches against the old one, 22 from each side.
- **Difficulty:** Easy won 2 of 40 against Normal, Normal 13 of 40 against Hard. Hard reacts faster, remembers longer, sidesteps arrows and attacks one target together.
- **Hints:** one line under the score says what your team is about to do. It stays off until the tutorial is finished.
- **One rule changed:** the shrine now returns after 170 seconds like the boss, not 110. At 110 seconds, teams that see its value took it about 6 times a match.
- **Cost:** a rules step costs about the same as before. Measuring the places adds a moment before the first match only: an estimated 0.1 seconds at full speed, not yet timed on the phone.
- Checked: 38 of 38 rules tests (6 new) and 4 of 4 Play Mode tests pass. `Tools/matchlab` repeats the measurements of the new brain; the old one was measured from a temporary copy.
- Still open: stones, springs, runes and the other camps are not on the map yet, so the brain does not weigh them (step 3). Not yet played on the phone.

**Step 3 is built (24 December 2026, app 0.6.0).** The first test app of the new map is `Builds/Emberveil-0.6.0.apk`.

![The front gate of the raised base](pictures/step3_gate.jpg)
![The forest elder beside a watch stone](pictures/step3_elder.jpg)
![A healing spring near the base](pictures/step3_spring.jpg)
![A tide rune in the south river](pictures/step3_rune.jpg)

The user relaxed the match length on 24 December: longer than 12 to 13 minutes is fine, about 8 to 9 is the minimum, and only a few matches may be shorter.

| 2,000 matches, Normal against Normal | Result | Target |
|---|---|---|
| Named places used in most matches | 69 of 69 | all |
| Dawn wins | 48.7% (974) | 48 to 52% |
| Match length, middle value of each 400 | 12.3 to 12.8 min | longer is fine |
| Matches under 9 min / under 8 min | 0.9% / 1 match | only a few |
| Ground that carries 80% of hero time | 46% | at least 40% |
| Ground nearly untouched | 12% | under 15% |
| Kills away from lanes and bases | 48 to 50% (43% in step 2) | at least 40% |
| Shrine captures a match | 3.3 | 2 to 4 |

![Where heroes walked and died in 400 of these matches](pictures/step3_heat.jpg)

- **Watch stones** (4): two seconds beside one turns it, then its light holds for 40 seconds. It sees 12 m for its team, but not into tall grass. Each hero who helps to turn it gets 30 gold.
- **Healing springs** (4): 25% health and 30% mana, back after 60 seconds. A hero in good shape does not use it up. Your team only knows that a spring is empty after looking.
- **Tide runes** (2 at each tide): Swiftness, Fury, Warding or Insight, plus 50 gold and experience.
- **Forest camps** (12): six packs of two young beasts, four lone guardians, two elders. The elder's blessing makes hits burn and slow for 75 seconds, and passes to whoever defeats the bearer.
- **Bases:** a terrace 1.2 m high with a wall and three gates. The wall blocks walking, and nobody below sees up.
- **Night:** heroes see 11 m instead of 13.
- **After 8:00** the boss blessing strengthens waves in all lanes to 1.6 times (1.3 before).
- **Bots** weigh stones, springs, runes and the kind of camp against everything else, and drink on the way home. They also guard inner towers more.
- **On screen:** marks on the minimap show only what your team knows. Timers beside the health bar show your powers. Each kind of place is explained once, also after the tutorial.
- **Difficulty:** Easy won 1 of 40 against Normal, Hard won 25 of 40 against Normal.
- **How places were counted:** used means heroes spent at least 3 seconds within 5 m. The least used is the south lane at the inner towers (54 to 65% of matches). That point and its northern twin were moved 5 m along the lane, because everyone cuts the corner where they stood.
- **Hidden from the camera:** 31 of 9,552 spots (11 before). Fourteen of the 20 new ones are beside the gate posts, the other six are the stones and wellheads themselves.
- Checked: 49 of 49 rules tests (11 new) and 4 of 4 Play Mode tests pass.
- Still open: dashes cannot cross thin walls yet (section 4). Not yet played on the phone.

**Step 4 is built (25 December 2026, app 0.7.0).** The Maw is at final quality, by day and by night. You said to go on, so it passed.

![The approved picture, and the Maw in the game by day and by night](pictures/step4_side_by_side.jpg)

![The boss's show](pictures/step4_boss.jpg)

- **Rock:** square columns with grass tops step down into the chasm. The floor is laid from about 80 cut stones, with four standing stones around it, roots and ivy over the edge, and crystals in the walls. The stone bridge has an arch, a balustrade and crystal lamps.
- **Cloud:** a painted sea of cloud drifts around the island in four layers, and the walls sink into it softly. The river quickens toward the edge and falls in.
- **It tells you something:** the ring in the floor and the four stones fill up until the boss returns. In the last 6 seconds the cloud races and the ground rumbles. In a fight you can see, the light turns from blue to red-violet.
- **The boss** climbs out of the cloud, leaps onto the island and sleeps there. A hit wakes him, and 4.5 seconds after the last hit he goes back to sleep. He is now light grey-green stone, as in the picture, and a tenth larger to look at. The rules did not change.
- Checked: 49 of 49 editor tests and 4 of 4 Play Mode tests pass. 32 of 9,552 places are hidden from the camera (31 before).
- Cost: the Maw is 19,700 triangles of 382,000 in the whole world (ceiling 704,000). On the test laptop a picture takes 18.8 ms at the Maw and 18.2 to 18.6 ms at two other places.
- **Different from the picture on purpose:** the chasm is narrower, because its width is part of the rules. There are no large trees at the edge, because they would hide heroes.

**Step 5 is built (25 December 2026, app 0.8.0).** Every place has the finish of the Maw, by day and by night, and the map is alive.

![Eight places by day and by night](pictures/step5_places.jpg)

![The living map](pictures/step5_living.jpg)

- **Places:** paved circles with inlaid suns (west) and moons (east) in the bases, medallions in the lanes, carved statues of the heroes, a broken giant in the southern gardens, and cliffs that sink into the cloud at the rim. The light in the floor shows the health of towers, guardians and Cores.
- **Day and night** sweep across the map in 4 seconds as a front of light: day comes from the west base, night from the east base.
- **Fog of war:** what your team does not see turns dusky, on the screen and on the minimap. It follows exactly the rules that hide units, and a test compares the two.
- **Towers, guardians and Cores** lean toward their target and gather light before a shot. Below half health they crack, and at the end they fall apart stone by stone. The ruin stays for the rest of the match.
- **Life:** 16 flocks of birds fly up when a fight or a hero comes near and return later. Banners and flags move in the same wind as the grass.
- **Sound by place:** wind in the northern leaves, dripping stone in the south, water in the river, a hum in the bases, breath in the Maw and thin wind at the rim. By day birds sing, by night crickets and an owl take over.
- **Checked:** 51 of 51 editor tests and 4 of 4 Play Mode tests pass. 30 of 9,552 places are hidden from the camera (32 before). The world has 520,292 triangles (ceiling 704,000) in 383 meshes, more than the 266 of the old world.
- **Speed:** on the phone (Galaxy S24 Ultra) 0.8.0 runs at 90 to 100 FPS on High, as reported by the user. The laptop gives no times to compare with step 4: its own power limit held the graphics chip at 100 to 300 of 1,300 MHz, on battery and on the charger. Measured side by side, fog of war costs about 5% of a picture; birds and breaking towers cost nothing measurable. The floors, statues and cloud of this step were not measured on their own.
- **Small things left:** the north-west rim ends in a straight line in places, and trees hide part of the western colossus.

**Step 6 is built (25 December 2026, app 0.8.1).** The goal was at least 60 FPS on Medium and no heat problem in a full match. The phone (Galaxy S24 Ultra) reaches 90 to 100 FPS on High with 0.8.0, which draws more than Medium, and gets warm, which the user accepts. 0.8.1 then removes work nobody sees:

- **Fog of war** was the most expensive step of the match loop on the processor, about twice the rules. Sight lines now jump over open ground (`MapGrid.HasSight`), and the fog remembers what a standing unit sees (`SightMap`). On the laptop a lookup fell from 1.2 to 0.7 ms with the first change; the second saves another 30 to 50% in a running match.
- **Menus and the pause** draw at most 60 pictures a second instead of up to 120, because the whole map stands behind them.
- **The look is unchanged:** no shader, texture or graphics setting was touched, and the fog picture equals the first version in all 236,544 cells compared. 60 whole bot matches play out exactly as before. 53 of 53 editor tests and 4 of 4 Play Mode tests pass.
- **Nothing cheap is left on the graphics side.** On High, turning shadows off completely would save about 10% of a picture; screen effects, mist and the interface 1 to 2% each. Going further means changing the look.
- Not measured: how much cooler the phone gets. If it ever gets hot, "Frame rate" in the settings (30, 60, 90 or 120) is the first thing to lower.

**The dash rule of section 4 is built (25 December 2026).** A dash goes through a wall only at a marked spot, and only if the wall is at most 2.5 m thick. Before, it crossed any wall as long as it ended on open ground.

- **Marked spots** (5 in each half): two into the Vault, two into the Sunken Court beside its gates, and one through the spur between the Highwood and the north river. The way around is 9 to 18 m, or 6 m by the Court when its gate is open. They are `DashSpots` in `MapData.cs`.
- **The long forest walls have none,** because they are 2.6 m thick. A spot there needs a thinner wall first.
- **Unchanged:** dashes still fly over chasms and ledges. A closed gate counts as a wall. Sable's Nightfold is not a dash and still appears behind its target.
- **Bots** on Normal and Hard take a spot when it shortens their way, and no bot leaps at someone behind a wall it cannot pass. Easy bots do not look for the spots.

| 2,000 matches each, Normal against Normal | Old rule | New rule | Target |
|---|---|---|---|
| Dawn wins | 49.1% (983) | 49.3% (986) | 48 to 52% |
| Match length, middle value | 12.4 min | 12.6 min | longer is fine |
| Matches under 9 min / under 8 min | 1.0% / 0.0% | 0.9% / 0.1% | only a few |
| Ground that carries 80% of hero time | 45.8% | 45.9% | at least 40% |
| Ground nearly untouched | 11.8% | 11.7% | under 15% |
| Kills away from lanes and bases | 48.6% | 48.7% | at least 40% |
| Shrine captures a match | 3.33 | 3.35 | 2 to 4 |
| Dashes through a wall a match | 3.8, anywhere | 2.2, at the spots | |

- Checked: 65 of 65 rules tests (12 new) pass, run with .NET outside Unity.
- **Visible in the game:** every spot has a doorstep of cut stone on both sides of its wall, with arrows of light that run toward it, readable by day and by night (`WorldBuilder.DashSpots.cs`). One tree on the spur moved 2 m along its wall, because its crown covered a doorstep.
- **The aiming line** and the landing circle of a dash end where the dash will (`GroundMarkers.cs`, by the same `Nav.DashEnd`).
- Checked in a match: Brakka, Sable and Tamsin through all five kinds of spot in both directions. The wall covers part of a hero for about a tenth of a second, and columns and arches in front open up.
