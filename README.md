# Emberveil

A 5v5 arena game for phones, made in Unity. You and four bots fight five others on a map that changes between day and night: when the tide turns, doors open and close, and the way to the boss is suddenly somewhere else.

![Night sweeps over the middle lane during a match](Docs/readme/night_sweeps_in.jpg)

## The map

Three lanes, a river, and a forest full of ruins. Walls, hills and tall grass block your sight, so knowing a place matters as much as winning the fight there.

**The Maw** is the home of the boss. By day you reach it from the forest on both sides, by night from the north lane.

![The Maw by day and by night](Docs/readme/maw_day_night.jpg)

**The Vault** hides a healing spring. **The Overlook** has a watch stone that keeps an eye on the area for your team, until an enemy turns it.

![The Vault with its spring, and the Overlook next to the Maw](Docs/readme/places.jpg)

## The heroes

![Orrin, Brakka, Sable, Ilyra and Tamsin](Docs/readme/heroes.jpg)

| Hero | | Role |
|---|---|---|
| **Orrin Vale** | The Hollow Bell | Tank |
| **Brakka Thorne** | Cinder of the North | Fighter |
| **Sable Wren** | The Quiet Feather | Assassin |
| **Ilyra Fen** | Keeper of Small Suns | Mage |
| **Tamsin Reed** | Longsight | Marksman |

## The bots

Every other player is a bot, so there is no online play. The bots know the places by name, remember where they last saw you, agree on team plans and use the tide. Easy, Normal and Hard change how fast and how far ahead they think. They never cheat by looking through the fog.

## Open it yourself

1. Install Unity **6000.7.1f1** with Android support.
2. Open this folder as a project. The first import takes a while.
3. Open `Assets/_Game/Scenes/Arena.unity` and press Play.

| Folder | What is inside |
|---|---|
| `Assets/_Game/Sim` | The rules of the game and the bots, without any Unity code |
| `Assets/_Game/View`, `UI` | Everything you see, hear and touch |
| `Assets/_Game/Tests` | Tests for the rules and for a full match |
| `Tools` | Scripts that make the models, textures, sounds and icons ([how they work](Tools/README.md)) |
| `Docs/map-plan` | [How the map was planned](Docs/map-plan/PLAN.md), with measurements and pictures |

## AI-made content

The 3D models and many paintings were made with AI tools. [NOTICE.md](NOTICE.md) lists which ones, and the licence limits that come with them.
