# Obstacle Level Spec

Owner: jtntjtra04
Scene: `Assets/Scenes/ObstacleLevel.unity`

## Goal
Cross a chain of floating islands from the start to the goal. Collect all 5 **Crystals** on the way to make the **Star** appear. Touching the Star completes the level.

## Layout
- 10 islands and a Star island, harder with each island.
- Each island uses the traps and Env Obj below in a different way.
- Falling off any island kills the Player (Death Zone below the whole level).
- Hearts float along the path to recover HP.
- Models: Quaternius Platformer Game Kit and Kenney Platform Kit (both CC0). Grass blocks for floors, hedges for walls, trees, bushes and rocks on large floors, and clouds under the level.

## Level Manager
State machine, built with `TickState`, `Link` and `LevelTransitions`.

| State        | Behaviour                                                                                                                   | Links                                                                                                                                 |
| ------------ | --------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------- |
| **Start**    | Asks `SpawnManager` to spawn the Player at the start Checkpoint. Counts the Crystals and hides the Star.                    | `StartFinished` → **Play** (next frame)                                                                                               |
| **Play**     | Normal gameplay. Listens to `LevelEvents.Collected`. Counts each Crystal and shows the Star when the last one is collected. | ESC: `PauseRequested` → **Pause**<br>Player dies: `Failed` → **Dying**<br>Star collected: `Completed` → **Completing**                |
| **Pause**    | Shows the Pause screen. Time, sounds and Player input stop; all are restored on exit.                                       | ESC or Continue: `ContinueRequested` → **Play**<br>Respawn: `ContinueRequested` → **Play**, then `LevelEvents.RespawnRequested` respawns the Player at the active Checkpoint (no death)<br>Back To Menu: `ExitRequested` → **Exit**                                           |
| **Dying**    | The Fail screen's dark background fades in over **Fail Fade Duration** (`LevelUIManager`) while the death effect plays. The world keeps running; Player input is off and the Player stops where it died (no falling). | Fade done, or Space: `DeathFinished` → **Fail** |
| **Fail**     | Shows the Fail screen. Time, sounds and Player input stop; all are restored on exit.                                        | Space or Retry: `RetryRequested` → **Play**, the Player respawns at the active Checkpoint<br>Back To Menu: `ExitRequested` → **Exit** |
| **Completing** | The Complete screen's dark background fades in over **Complete Fade Duration** (`LevelUIManager`) while the Star effect plays. The world keeps running; Player input is off and the Player stops where it touched the Star. | Fade done, or Space: `CompletingFinished` → **Complete** |
| **Complete** | Shows the Complete screen and plays its results (below). Time, sounds and Player input stop.                                 | Space: skips the results to their end, then `ExitRequested` → **Exit**; Back To Menu: `ExitRequested` → **Exit**                                                                                     |
| **Exit**     | Raises `LevelEvents.Exited`; `SequenceManager` goes back to the Main Menu.                                                  | -                                                                                                                                     |

- The Pause, Fail and Complete screens are the shared `LevelUIManager`. Their buttons only raise `LevelTransitions` events, so the UI needs no reference to the Level Manager.
- The Save button on the Pause and Fail screens raises `LevelEvents.SaveRequested`. The Level Manager saves into the selected profile, for the current difficulty (`SaveSystem`): the active Checkpoint's number, the level timer, the results' counts (damage taken, respawns), the collected Crystals, the broken Breakable Walls and, for each Pressure Plate (the manager's **Plates** list), which Crate / Boulder holds it down (the Player standing on it doesn't count). The time of day is the level timer, so it comes back with it. Level Select's Load restores all of them: each saved plate gets its box back on the middle of its pad, so its Gate is open at once; every other box is at its start (respawn point); it is greyed out when there is no Obstacle save.
- Level timer (the HUD's **Timer** label, top middle, set as `LevelUIManager`'s **Timer Text**): runs only in Play, so it stops while paused, dying / dead and completing / complete. Respawning keeps it running. It starts at 0 from Start, and at the saved time on Load.
- Day and night (`DayNightCycle` on the sun) run on the level timer, looping from full day: **Day Length** (190 s) → **Transition Length** (20 s, the sky and light change) → **Night Length** (190 s) → transition → day... The music and lanterns switch **Night Switch Time** (15 s) into each transition. So the sky stops whenever the timer does, and a loaded game is under the same sky.
- The cursor shows while Player input is off (Pause, Dying, Fail, Completing, Complete) and is locked while playing.

## Complete screen results
A score card in the style of Cuphead's: the Complete screen's **Results** board (`LevelResultsScreen`, set as `LevelUIManager`'s **Complete Results**). Each level gives 3 rows, each graded A to D on **Results (Complete Screen)** in its Level Manager (lower is better).

| Row | Counts | Default grades (at or below: A / B / C, more: D) |
| --- | --- | --- |
| TIME | The level timer | 4:00 / 6:00 / 9:00 |
| DAMAGE TAKEN | HP lost to traps (`PlayerEvents.Hurt`). Falling into the Death Zone kills without a hit, so it is not damage | 0 / 2 / 4 |
| RESPAWNS | Deaths (falling into the Death Zone too) plus the Pause screen's Respawn button (counted at the death, so a save from the Fail screen has it) | 0 / 1 / 3 |

- Damage and respawns count like the timer: respawning keeps them, Start resets them, Save stores them (`RunStats` in the profile) and Load goes on from them.
- Rating: A = 3 points, B = 2, C = 1, D = 0. The sum gives the stars, for n rows: 3n = 3 stars (all A), 2n or more = 2, n or more = 1, less = 0 (`LevelRating`). Obstacle (3 rows): 9 / 6 / 3; Combat (4 rows): 12 / 8 / 4.
- Animation (real time, the world is frozen): the list shows with every value and grade empty and the stars unlit. Then one row at a time, its value counts up from 0 and its grade stamps in (pops from big, with a click). Then the stars light one by one with a chime. Space skips to the end; the next Space goes back to the Main Menu. The Back To Menu button works at any time.
- The row names (TIME ...) are the scene's Label texts; the dots after them are added so they reach the value (the stars for RATING). Grade colors, star colors, timings and sounds are on `LevelResultsScreen`.

## Spawn and Checkpoints
- `ObstacleLevelManager` has **Checkpoints**: every Checkpoint in the order the Player reaches them. Element 0 is where the level starts.
- Where the Player starts:
  - From the Menu: `SequenceManager` calls `StartLevel(x, time)` and the Player starts at **Checkpoints** element x (Start = 0, Resume = the saved number); the timer starts at `time`, 0 for now.
  - Scene played directly in the editor: at **Test Checkpoint**, or element 0 when it is empty.
- Only one Checkpoint is active at a time. A Checkpoint is a flag: the pole of Quaternius' `Goal_Flag` (its base sunk under the floor, its own wavy cloth hidden) with a flat cloth. Touching it makes it the active one: its cloth and its minimap icon turn from red to green. The Checkpoint the Player starts at turns active as soon as the Player spawns on it.
- When the Player dies, the screen darkens while the death effect plays, then the Fail screen opens (Space skips the wait). Retry respawns the Player at the active Checkpoint (green).

## Death Zone
- A trigger box under the level. When the Player falls into it, the Player dies.
- A box (Crate or Boulder) never reaches it: once a falling box is falling faster than 12 m/s (about 7 m down, deeper than any drop between floors), it breaks in the air where the Player still sees it, and goes back to its start position.

## Collectibles
| Type        | Effect                                                                       | How it appears                                                                                                                                                                |
| ----------- | ---------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Heart**   | Player HP + 1 (handled by Player)                                            | `CollectibleSpawnManager` spawns one at every child spot. On every Player spawn (level start and every respawn), leftover Hearts are removed and a full set is spawned again. |
| **Crystal** | Counts toward the Star. A collected Crystal stays collected after a respawn. | Placed by hand. There are 5 in the level. The Level Manager counts them when the level starts.                                                                                |
| **Star**    | Completes the level                                                          | Placed by hand on the Star island. Stays hidden until all Crystals are collected.                                                                                             |

The Crystal count for the HUD is sent through `ObstacleLevelEvents`, which holds the events only this level uses.

## Env Obj

### Breakable Wall
- Blocks the Player. A dash destroys it and bounces the Player back (the dash ends), so a dash into a wall at an edge doesn't carry the Player over it.

### Crate (Movable) and Boulder (Dashable)
One base class, `PushableBox`. The two types of box have a different way to move them.

| Prefab | Script | How to move it |
|-|-|-|
| `Crate` | `MovableBox` | Pushed by walking or dashing. |
| `Boulder` | `DashableBox` | Pushed by a dash only. It moves on the level's 2 m grid, counted from its start: one dash moves it to the furthest grid point within `moveDistance`, or flush against something closer. So it lines up with the 1-cell pits and drops into them as a bridge, and after stopping against a wall the next push lines it up again. Its collider is 1.9 m wide (5 cm margin on each side, so it never jams in a 2 m pit) and a full 2 m tall, so a bridge of boulders is level with the road and a Crate can be pushed across it. The dash ends and the Player bounces back, also when the Boulder is blocked. A Boulder that can't move the way it is pushed (stuck against a wall or in a corner) slides back toward the Player instead, so it can never be soft-locked. Sandstone colored, so it doesn't look like the grey decor rocks. |

- A box follows the Player's speed and locks in place when nobody pushes it.
- A box whose middle is not over anything (it only rests on an edge with a corner) slides off that edge and falls, so it never hangs in the air or blocks the way.
- A Crate pushed across the seam where two floors meet can catch its bottom edge on the next floor's side (even at the same height, it sinks a hair into the floor). Pushed without moving for 0.1 s, with nothing in the way above the floor, it checks the floor just ahead: level or at most 8 cm higher, it lifts just over it and slides on; a higher step stays blocked (`MovableBox` seam hop).
- A box riding a Moving Platform is carried by velocity: each physics step the platform gives it its own velocity, with the box's X and Z unlocked for that step (`PushableBox.Carry`), so it is smoothed (interpolated) like the platform and rides smoothly, up, down and sideways. Moving its Transform made it jerk, and `MovePosition` doesn't move it while its X and Z are locked.
- When the Player respawns (Retry after dying, or the Pause screen's Respawn button), every Crate / Boulder that isn't holding a Pressure Plate down breaks and respawns at its start, so a half-pushed puzzle starts over; a box on a plate stays, so its Gate stays open (`ObstacleLevelManager.ResetLooseBoxes`, `PushableBox.ReturnToStart`). Not at the level's start, so a box Load put on its plate stays there.
- A Crate that is stuck (on every side it either can't move, or there is no room for the Player to push from, like in a corner) goes back to its start after the Player pushes it for 1 s, so the puzzle can't be soft-locked.
- A destroyed box goes back to its start position. If something is there (another box, the Player), it waits out of sight until the start is free, so it never respawns inside something.
- Every box's start is marked on the floor with yellow corner brackets (`StartMarker`), as big as the box. The box covers it at first; once the box is moved away, the Player can see where it respawns.
- A Crate passes through Spinning Blades, so a blade can't knock it off the path: the `Crate` and `Blade` layers don't collide (Project Settings > Physics > Layer Collision Matrix). The Player's ground check includes the `Crate` layer, so the Player can still stand and jump on a Crate.

### Pressure Plate and Gate
- The Player or a box pressing the Plate's red pad opens the Gate. It must cover at least `pressThreshold` (50%) of the pad, seen from above, so touching the edge does nothing. The red pad is 1 m wide: a Crate opens it when about half on it, the Player has to stand almost fully on it (the Player covers at most about 56%).
- The Plate makes no sound itself; the Gate's rumble is the feedback.
- The Gate stays open only while the Plate is pressed, and closes again when it is released. It never disappears: opening, it sinks its whole height under the ground, and while it is fully down it is hidden from the minimap.
- So to walk through, the Player leaves a box on the Plate: the Player learns the Plate works by pressing, and has to keep it pressed.

### Moving Platform (Cloud)
- A light blue cloud with a flat round top, 4.4 m across, so the Player and a box fit on it. It looks different from the white clouds under the level. Its collider is that round top, so there are no invisible square corners.
- Keeps moving along a route of points, then goes straight back to its start, again and again. It waits `waitTime` at every point.
- `startDelay` makes it wait at its start point before it moves for the first time. Platforms in a chain use it so each one waits next to the one before it, and the Player can jump from one to the next.
- Can carry the Player and the box. A wall in a box's way stops the box, and the platform goes on without it.
- Path preview: light blue dots mark the whole route, with a bigger dot at every stop, so the Player can see where it goes.

## Traps

### Spikes
A tray of spikes that acts as one trap: one collider box covers the whole spikes.
- Active: cones visible. A Player inside the trigger takes 1 damage. The spike has no cooldown of its own: the Player's invincibility after a hit decides when it can hurt again.
- Inactive: cones hidden, no damage.
- The asset of the spikes is created by myself using probuilder.
- The tray floor is one flat collider (base up to the rim), so walking or landing on it is like walking on flat ground.

| Prefab | Toggle type | Behaviour |
|-|-|-|
| `NormalSpikes` | AlwaysActive | Always visible, always hurts. |
| `PeriodicSpikes` | Periodic | Shows and hides every `toggleInterval` (2 s). |
| `HiddenSpikes` | OnPlayerTouch | Starts hidden. When the Player or a Boulder steps in, a warning sound plays, only the tips of the cones show, and the Player gets `touchGraceTime` (0.8 s) to step out. Then the cones come out and hurt at once if the Player is still on it. Stays active until the Player respawns, then hides again. |


### Spinning Blade
- A long rod with a blade on each side, spinning in place
- Built as a Center that spins (`Spinner` + a kinematic Rigidbody) and carries its rods and blades (its children) around; each blade can also spin on its own axis (`Spinner` without a Rigidbody)
- Touching a blade hurts the Player (1 damage), pushes the Player away from the blade and bumps them up, so they can recover in the air (`SpinningBlade` on each blade, the object with its collider).

## UI
The HUD (scripts in `UISystem`):

| Element | Shows | Updated from |
|-|-|-|
| Hearts (top left) | One heart per HP point; lost HP is faded | `PlayerEvents.HpChanged` |
| Low HP vignette (whole screen, behind the rest of the HUD) | At 1 HP a red vignette fades in around the screen's edges and beats like a heart (a strong and a weak pulse, 75 per minute). It fades out on death or respawn, and freezes while paused | `LowHpVignette` on the HUD's **LowHpVignette** Image (sprite `Sprites/UI/LowHpVignette.png`), from `PlayerEvents.HpChanged` |
| Crystal panel (top left) | `collected / total` and one slot per Crystal, lit when collected | `ObstacleLevelEvents.CrystalCountChanged` |
| Minimap (top right) | A round radar around the Player, north up, with an arrow (black outline) for the Player's facing. It shows the level's own floor and wall models seen from above on a dark green background, every floating floor with a soft drop shadow so it looks like a floating island (walls cast none), with faint rings and a crosshair over them; trees, rocks, clouds and other decoration are left out. Icons, each a small top-down picture of the object with a black outline: Crates, Boulders, Plates, Crystals, Checkpoints (grey, green when active), Gates and Breakable Walls (bars that turn like the object), Moving Platforms (white), Hearts and the Star. Sizes are a bit bigger than the real objects so they read clearly. A far Crystal or the Star stays on the edge to show its direction; a Crystal inside the radar sends out sonar rings | A second camera above the Player draws into a texture. It only draws the `Minimap` layer: at the start, the models of the level's floors and walls (the static box colliders) are put on it. The drop shadows are dark shapes on the `MinimapOnly` layer, which the main camera never draws. Icons come from `MinimapIcon`. The round mask, rim and dash ring use a sharp 512 px circle sprite |
| Timer (top middle) | The level timer, `mm:ss.cc` | `LevelUIManager.ShowTime` from the Level Manager; the **Timer** label is `LevelUIManager`'s **Timer Text** |
| Dash ring (bottom left) | Empties when the Player dashes and refills over the dash cooldown (2 s, 1 s in Easy) | `DashAbility.CooldownRemaining` / `Cooldown` |

## Effects and Sky
Every effect is a particle (Cartoon FX Remaster Free; the dash wind is `DashWind`, a short one-shot variant of Vefects Wind VFX URP's wind trails) and a sound (Kenney Impact and Interface Sounds), set in the Inspector with `Effect`.

| When | Played by |
|-|-|
| Player is hurt, dies, spawns, dashes (wind streaks blowing back past the Player, and a whoosh) | `LevelEffects` (listens to `PlayerEvents`) |
| Heart, Crystal, Star collected | `LevelEffects` (listens to `LevelEvents.Collected`) |
| Checkpoint activated | `LevelEffects` (listens to `LevelEvents.CheckpointActivated`) |
| Breakable Wall breaks | `BreakableWall` |
| Boulder is pushed by a dash (rock sliding) | `DashableBox` |
| Crate is pushed and moving (box sliding, keeps playing) | `MovableBox` with `LoopingSound` |
| A box breaks (falls off the level, or a stuck Crate) | `PushableBox` |
| A box comes back after it breaks | `PushableBox` |
| Gate is moving (stone gate rumble, keeps playing while it moves) | `Gate` with `LoopingSound` |
| Player steps on hidden spikes (warning) | `Spike` (sound only) |
| Hidden spikes pop up | `Spike` (sound only) |

Sounds for the crate, boulder, gate, crystal and wall break are made by me (`Assets/Audio/ObstacleLevel`). The hidden spike sounds and the dash whoosh are free sounds from Pixabay.
While paused (Pause, Fail and Complete screens), all sounds pause too. An `Effect` with **Play While Paused** keeps playing over the frozen level: the death effect uses it, so it plays behind the Fail screen.

Sky: Fantasy Skybox FREE, `FS000_Day_01`.

### When the Star appears
The Player has to know the Star appeared, wherever they are in the level:
- The sky changes from day to sunset (`FS003_Sunset`).
- A tall light beam stands on the Star.
- The Star shows on the Minimap and stays on its edge when far away, to point the way.
- The Crystal panel's hint changes to "The Star has appeared! Follow the light beam!"
- A firework and a sound play on the Star.

## Controls
Same as the Player (WASD, Space, Right Click dash, mouse camera; controller: Left Stick, South, Right Bumper, Right Stick), plus:
- **ESC** (controller **Start**) to pause and continue.
- **Space** (controller **East**) on the Fail screen to retry. On the Complete screen it skips the results, then goes back to the Main Menu. With a controller, once the D-pad / stick has picked a button, East presses that button instead.
- Controller **South** goes back: Settings to Pause, Pause continues the game.

## Planned
- Assets for the level.
- TBD
