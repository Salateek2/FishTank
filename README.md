# 🐟 FishTank

**Eat or be eaten.** Start as a tiny minnow in a big ocean, gobble up smaller fish to grow, and work your way up the food chain until you rule the tank. Just don't get eaten on the way.

![Swimming through the reef](Media/swimming1.gif)

**▶ [Play it in your browser](https://salateek2.github.io/FishTank/)**

---

## How to play

Eat fish **smaller** than you. Steer clear of anything **bigger**. Each fish you eat fills the growth bar at the top of the screen. Fill it and you level up:

**MINNOW → SWIMMER → HUNTER → BRUISER → APEX**

You have a few lives. Every time something bigger catches you, you lose one.

![Exploring the shipwreck](Media/boat.gif)

### Controls

| | Keyboard & mouse | Gamepad | Touch |
|---|---|---|---|
| **Swim** | Fish follows the cursor, or **WASD** / arrow keys | Left stick | Drag a finger the way you want to go |
| **Boost** | Hold **left click**, **Space** or **Shift** | **A** / right trigger | Hold a second finger down |
| **Missions + pause** | **Tab** | Select | Tap the **MISSIONS** button |

Boost uses up the boost bar, so save some for when you need it.

### Reading the water

- 🟢 **Green marker**: food. Eat it.
- 🔴 **Red marker**: danger. Swim away.
- ❗ **Flashing red**: it's about to lunge at you. Dodge sideways or boost.
- 🟣 **Lionfish** are poisonous.
- 🟡 **Pufferfish** are spiky until they get tired.
- ✨ A glowing pearl in the dark might be an **anglerfish**...

---

## Features

### 🔥 Combos and feeding frenzy
Eat fish quickly one after another to build a **combo**. Combos fill the **FRENZY** bar, and when it's full a feeding frenzy kicks in: for a short time you can eat *everything*, even fish much bigger than you.

![Feeding frenzy in the Sunken Ruins](Media/goldFrenzy2.gif)

### 💰 Treasure and power-ups
There are **61 treasure chests** hidden around the ocean. Open them to find power-ups:

- **SHIELD**: a bubble that protects you from one hit
- **MAGNET**: pulls nearby food towards you for a few seconds
- **RUSH**: unlimited boost for a few seconds

Find every chest to become a **Master Explorer**.

### 🎯 Missions
You always have three missions on the go, like *"Eat 9 fish from a school"*, *"Dodge 3 lunges"* or *"Catch a puffer off guard"*. Finish one for bonus points and a power-up, and a new, slightly harder one takes its place. Press **Tab** to see them all.

### 🗺️ A whole ocean to explore
Swim between eight different areas, each with its own look and its own fish:

- The Abyss
- Glow Cave
- Kelp Forest
- Sunny Shallows
- Coral Gardens
- Shipwreck Bay
- Sunken Ruins
- Castaway Beach

---

## Running the project

1. Install **Unity 6000.6.8f1** (or a close Unity 6 version) through Unity Hub.
2. Clone this repo and open the folder in Unity Hub.
3. Open `Assets/Scenes/FishTank.unity` and press **Play**.

Built with the **Universal Render Pipeline** and the **Input System** package.

### Builds
- **WebGL**: the web build lives in [`docs/`](docs/), so it can be served by GitHub Pages.
- **Android**: there's a build helper in [`Assets/FishTank/Editor/AndroidBuild.cs`](Assets/FishTank/Editor/AndroidBuild.cs). Phones get touch controls automatically.

### Where the code is
All the game scripts are in [`Assets/FishTank/Scripts/`](Assets/FishTank/Scripts/):

| Script | What it does |
|---|---|
| `GameManager.cs` | Rules, levels, lives, score, frenzy and power-ups |
| `PlayerFish.cs` | Your fish and its controls |
| `AIFish.cs` | How the other fish swim, school, hunt and lunge |
| `FishSpawner.cs` | Fills each area with the right fish |
| `Missions.cs` | The mission system |
| `World.cs` | The ocean's areas and boundaries |
| `Hud.cs` | Score, bars, missions panel and how-to-play screen |
| `Juice.cs` | The effects that make eating feel good |
| `CameraRig.cs` | The camera that follows you |

---

## License

© 2026 Michal Rabinovich. All rights reserved.

You're welcome to play the game and look through the code. Please don't copy, change, redistribute or reuse any part of this project, including the code, models, art and other assets, without written permission. See [LICENSE](LICENSE).
