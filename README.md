# LAST HAVEN

[Project Report (PDF)](LAST_HAVEN_Project_Report.pdf)

A 2D top-down zombie survival and base-building game made with Unity for **CSE 4213 Game Programming**.

It is day 41 of the outbreak. Four survivors are left in a small town. Gather supplies in the Dead City and the Forest by day, build walls and feed the town, then hold off the zombie waves at night. The game text is in Turkish.

- **Track:** 2D
- **Engine:** Unity 6000.6.3f1 (Universal Render Pipeline, 2D Renderer)
- **Platform:** Windows

## How to run

**Build:** open the build folder and run the `.exe`.

**Project:**

1. Open the repository folder in Unity Hub with the version above.
2. Open `Assets/_Project/Scenes/MainMenu.unity`.
3. Press Play.

## Goal

- **Win:** finish the ten quests. The last one, *Son Savunma* (Final Defense), is won by surviving the big horde.
- **Lose:** the player's health or the town's morale drops to zero.

## Controls

The same table is in the game, under **Kontroller** in the main menu and the pause menu.

| Action | Keyboard and mouse | PlayStation controller |
|---|---|---|
| Move | W A S D | Left stick |
| Sprint (uses stamina) | Left Shift | L2 |
| Aim | Mouse | Right stick |
| Attack / shoot | Left click | Square or R2 |
| Reload | R | R1 |
| Switch weapon | Q | L1 |
| Interact: pick up, talk | E | X |
| Build / upgrade | E | Triangle |
| Inventory | Tab | R3 |
| Enlarge / shrink map | M | D-pad up |
| Continue dialogue | E, Space or Enter | X |
| Choose a dialogue answer | 1, 2, 3 | D-pad, then X |
| Navigate menus | Arrow keys | D-pad or left stick |
| Select in menus | Enter | X |
| Pause / back | Esc | Circle or Options |

## Features by rubric criterion

Script paths are relative to `Assets/_Project/Scripts/`.

### 1. NPC and enemy AI

- **Three enemy types:**
  - *Zombi*: slow melee attacker.
  - *Hızlı Zombi*: fast melee attacker with less health.
  - *Tükürücü*: ranged. It spits acid, keeps its distance and flees at low health.
- **State machine:** Patrol, Detect, Chase, Attack, Return, Siege, Spit, Retreat, Flee and Dead. Each state is its own class in `Enemies/States/`, and `Enemies/ZombieController.cs` runs them.
- **Detection:** range plus line of sight with `Physics2D.Linecast` (`Enemies/EnemyVision.cs`). Zombies remember where they last saw the player (`Enemies/ZombieTargeting.cs`).
- **Pathfinding:** A* on a grid built from the Tilemap (`AI/GridPathfinder.cs`, `AI/PathfindingGrid.cs`).
- **Night waves:** zombies come from outside the town fence, walk to the campfire and break walls that block the way (`Enemies/States/ZombieSiegeState.cs`, `Defense/WaveDirector.cs`).
- **Tunable values:** every enemy stat is in an `EnemyData` ScriptableObject.
- **Friendly NPCs:** four townspeople with dialogue that changes with quest progress (`NPC/NPCController.cs`).

### 2. Player control and game feel

- Unity Input System with keyboard, mouse and controller support (`Core/InputReader.cs`).
- Acceleration and deceleration, sprinting with stamina, knockback, screen shake, hit flash and damage numbers (`Player/PlayerController.cs`, `Effects/`).
- Controls and an illustrated guide are available in the game.

### 3. Core loop and game state

- Gather, build, feed the town, defend at night.
- Main menu, pause, game over, victory, restart, and save / continue.
- `Core/GameManager.cs` holds the central game state.

### 4. Level design

- Three Tilemap levels: the town, the Dead City and the Forest.
- **Difficulty rises gradually:**
  - Zombie counts grow with the player's level.
  - Fast zombies first appear on the maps at level 2 and spitters at level 3.
  - Night waves get larger, and the final one is the biggest.
- **Layout guides the player:** dirt paths, lamps and trails of items lead to the objectives. Lamps at a locked exit stay off until it opens (`World/GuideLight.cs`).

### 5. 2D physics and interaction

- Rigidbody2D movement, colliders, triggers and separate layers. Zombies use continuous collision detection so they do not pass through walls.
- **Interactive objects:** item pickups, searchable containers, map exits, trees that can be cut down, building slots, breakable walls, town gates and the campfire. The player can walk through a gate, but zombies have to break it.
- **Building opens with the story:** building slots appear after the campfire is lit, and fence and gate slots after Kemal Usta gets his materials.

### 6. UI and HUD

- Health, stamina, hunger, ammo, level, gold, quest tracker, minimap and town status.
- The main HUD updates through events (`UI/HUDController.cs`).
- Menus work with mouse, keyboard and controller (`UI/MenuNavigator.cs`).

### 7. Visuals and animation

- Animator-driven idle, walk, run, attack, hurt and death animations in four directions.
- Particles, floating numbers and coins on hits, kills and pickups.
- One pixel-art style at 32 pixels per unit, with day and night lighting in the town.

### 8. Audio

- Separate music for the menu, each map, combat and the final wave, plus ambience.
- Sound effects for weapons, footsteps, zombies, pickups, building and the UI.
- Volume settings in the menu (`Audio/AudioManager.cs`, `UI/SettingsPanel.cs`).

### 9. Code architecture

- Small components grouped by system. For example, a zombie is split into control, targeting, movement, combat and state classes.
- Items, weapons, enemies, buildings, quests, dialogues and upgrades are ScriptableObjects.
- Systems communicate through events (`Core/GameEvents.cs`) and interfaces (`IInteractable`, `IDamageable`, `ICharacterMotor`).

### 10. Build, stability and performance

- Standalone Windows build.

## Project structure

```
Assets/_Project/
  Scenes/             MainMenu, DeadCity, Forest, Dev/SandBox (the town)
  Scripts/            C# code, grouped by system
  ScriptableObjects/  Game data: enemies, weapons, items, quests, buildings...
  Prefabs/  Sprites/  Animations/  Audio/  Fonts/
```

`Scripts/Editor/` holds the tools that create content and draw the maps. `Scripts/Dev/` holds test shortcuts that work only in the Unity Editor. Neither is part of the build.

## Credits

| Asset | Source | License |
|---|---|---|
| Pixelify Sans font | The Pixelify Sans Project Authors | SIL Open Font License 1.1, see `Assets/_Project/Fonts/OFL.txt` |
| Sprites and tiles | Generated with code for this project, using Claude | Project asset |
| Music and sound effects | Generated with code for this project, using Claude | Project asset |
| TextMesh Pro resources, URP, Input System, Cinemachine | Unity Technologies | Unity package licenses |

No Asset Store templates or kits are used.

## Use of AI tools

The C# code, sprites and sounds were produced with Claude, an AI assistant by Anthropic. Helin and Ayşe set the game's design and requirements, assembled and configured the project in Unity, and play-tested and tuned it.
