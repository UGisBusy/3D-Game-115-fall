# Combat Level Spec

Scene: `Assets/Scenes/CombatLevel.unity`

## Goal
Survive all 6 enemy Waves in the arena. When the last Wave is cleared, the **Star** appears in the center. Touching the Star completes the level.

## Level Manager (level logic)
`CombatLevelManager`, a state machine, same states as the Obstacle level:
- Start: spawns the Player at the center, then Play.
- Play: runs the Waves. ESC pauses, the Player dying goes to Dying, the Star goes to Completing.
- Dying: the Fail screen's background darkens while the death effect plays (**Fail Fade Duration** on `LevelUIManager`), then Fail. The dead Player stops where it died (no falling). Space skips it.
- Completing: the same for the Complete screen while the Star effect plays (**Complete Fade Duration**), then Complete. The Player stops where it touched the Star. Space skips it.
- Pause / Fail / Complete: the shared `LevelUIManager` screens.
- Pause screen's Respawn button: continues, then restarts the current Wave like Retry, without a death (enemies cleared, Player at the center with full HP and Fireballs).
- Complete: the results board plays (see Complete screen results below). The first Space skips it to the end, the next one goes back to the Main Menu.
- Exit: back to the Main Menu.

Complete screen results (rows of the Complete screen's **Results** board, graded on **Results (Complete Screen)** in `CombatLevelManager`):
| Row | Counts | Default grades (at or below: A / B / C, more: D) |
| --- | --- | --- |
| TIME | The level timer | 2:30 / 3:30 / 5:00 |
| DAMAGE TAKEN | HP lost to Enemies (`PlayerEvents.Hurt`) | 0 / 2 / 4 |
| MISSED SHOTS | Fireballs that hit no Enemy or shield: a wall, the floor, or nothing before they time out (`CombatEvents.ProjectileMissed`). Fireballs removed by a respawn don't count | 2 / 5 / 10 |
| RESPAWNS | Deaths plus the Pause screen's Respawn button (counted at the death, so a save from the Fail screen has it) | 0 / 1 / 3 |

- Damage, missed shots and respawns count like the timer: Retry keeps them, Start resets them, Save stores them (`RunStats` in the profile) and Load goes on from them.
- See the Obstacle spec's Complete screen results for the board, the star rating and the animation (shared `LevelResultsScreen`).

Waves:
- Read from the Waves File. `EnemySpawner` places the enemies.
- The first starts 3 s after the level starts, each next one 5 s after the current one is cleared.
- After the last Wave is cleared, the Star spawns at the center.

Retry (Fail screen):
- All enemies and waiting groups are removed, the Player respawns at the center, and every Collectible Spot clears.
- The Wave the Player died in starts again after 3 s. Waves already cleared stay cleared.

Checkpoint = Wave number:
- Start from Checkpoint starts at that Wave (`StartLevel(wave, time)`). Played directly in the editor: **Test Checkpoint**.
- Save button (Pause / Fail screen): saves the Wave in progress, the level timer and the results' counts (damage taken, missed shots, respawns) into the selected profile (`SaveSystem`, 3 profiles chosen in the Main Menu's Load page).
- Level Select's Load starts at the saved Wave, time and counts; it is greyed out when the selected profile has no Combat save.

Level timer (the HUD's **Timer** label, top middle, set as `LevelUIManager`'s **Timer Text**):
- Runs only in Play, so it stops while paused, dying / dead and completing / complete. Retry keeps it running.
- Starts at 0 from Start, and at the saved time on Load.


## Enemy
- Any enemy that falls below the floor (y < -5, **Fall Death Y** on `Enemy`) dies, so a Wave can't get stuck
- Light
  - Move Faster
- Heavy
  - Move Slower
  - High Hp, speed up when damaged
  - Slam when player get closed (a white dust cloud spreads over the slam area)
- Charge
  - Charge forward long distance
  - Strong knock back while charging
- Jump
  - Jump and land on predicted location
- Shield
  - Has a shield blocking fireballs
  - Break the shield by dash into it, bounces player backward
  - Stunned for a while after the shield breaks, then runs faster


## Enemy Waves
- 6 waves
- Introduce all types in early waves (1~3)
- More and combination of multiples enemy at later waves (4~6)
- Restart the wave which player died to


## Enemy Spawns
- 4 spawn areas.
- Spawn warning: 1.5 s before a group appears.
- A group's Random area is picked when it is queued, so the warning is in the right place.


## Collectible Spots
- 4 spots that spawn a collectible helping the player
- They hold one collectible at a time, and spawn another 10 s after it is taken
- Collectible spawns (picked by weight):
  - Fireball Charge (weight 3, 75%): refill 2 charges of fireball
  - Heart (weight 1, 25%): HP + 1
- Cleared after player respawn


## Fireball Ability
- Hold Left Click 1 second to charge, with a magic circle on the ground
  - Only on the ground: in the air the charge drains like when not holding (the circle stays on the floor below)
  - Getting hit empties the whole charge at once
  - While charging: move slow, can't jump, keep facing the walking direction
- Shoot fireball when release at full charge; the charge drains while not charging
  - The fireball flies where the camera looks. The Player turns to that direction, holds it for 0.4 s, then turns back to the walking direction
  - The old behaviour (face the camera the whole charge) is the **Face Aim While Charging** option on `BowAbility`
- Limited 5 charges, start and respawn set charges to 5
- [TODO?] Rename in code (they still call bow and arrow)



## Effects and Sounds
`LevelEffects` (shared with the Obstacle level: Player hurt / dies / spawns / dashes, Heart and Fireball Charge pickups) and `CombatEffects` (listens to `CombatEvents`). Each has a **Master Volume**. Sounds marked "at position" get quieter far from the camera.

| When                                                                  | Sound                                                        |
| --------------------------------------------------------------------- | ------------------------------------------------------------ |
| Enemies appear                                                        | spawn sound                                                  |
| Enemy dies (at position)                                              | heavy punch                                                  |
| Heavy slam / Charge rush / Jump take-off / Jump landing (at position) | ground boom / rushing wind / hop / thud                      |
| Shield blocks a fireball / breaks (at position)                       | metal hit / wall break                                       |
| Charging                                                              | low hum that rises with the charge; a short "ting" when full |
| Fireball fired / hits anything (at position)                          | fire launch / soft poof                                      |
| Heart / Fireball Charge picked up                                     | two-note chime / rising "fwip" (orange sparkle)              |
| A Wave cleared (`WaveAnnouncer`)                                      | bell ding                                                    |
| Last Wave cleared                                                     | the Obstacle level's "Star appeared" effect                  |

The combat sounds were generated for this level (`Assets/Audio/CombatLevel`); the rest are the Obstacle level's and the Kenney packs'.

Wave announcements (`WaveAnnouncer`): a big text pops up in the upper middle of the screen and fades out:
- a Wave starts (with the spawn warning): "Wave X Start!" (no sound);
- a Wave is cleared: "Wave Clear!" with the ding; after the last Wave: "All Waves Clear!".


## HUD
`UI/Canvas` and `MinimapCamera` started as copies of the Obstacle level's HUD, so both levels look the same; edit them in the scene.

| Element | Shows | Updated from |
|-|-|-|
| Hearts (top left) | One heart per HP point; lost HP is faded | `PlayerEvents.HpChanged` |
| Low HP vignette (whole screen, behind the rest of the HUD) | At 1 HP a red vignette fades in around the screen's edges and beats like a heart (a strong and a weak pulse, 75 per minute). It fades out on death or respawn, and freezes while paused | `LowHpVignette` on the HUD's **LowHpVignette** Image (sprite `Sprites/UI/LowHpVignette.png`), from `PlayerEvents.HpChanged` |
| Fireball panel (top left) | `left / max` and one fireball icon per Fireball the Bow holds: full color while loaded, dimmed once fired. Under it the hint "Hold LMB to charge, release to fire! Pick up charges ⚡ to refill!" (TextMeshPro; the ⚡ is the emoji sprite Charge in the ProfileIcons sprite asset, found by its character) | `PlayerEvents.ArrowsChanged` (`FireballPanel`) |
| Minimap (top right) | The Obstacle level's radar, but still: it always shows the whole arena (**Follow Player** off: the map shows what `MinimapCamera` sees where it is placed, over the arena's center with Size 17.4; move it or change its Size to reframe), and the Player's arrow moves on it. Only the arena's Floor, Walls and 4 Pillars are drawn, as flat colors, sand floor and light stone walls and pillars (**Map Models**, drawn only by the map camera; **Find Level** is off), no props. Icons: enemies, Fireball Charge pickups (lightning), Heart pickups, the Star | `Minimap`, `MinimapIcon` on `EnemyBase`, `CollectibleFireballCharge`, `CollectibleHeart` and `CombatStar` (a variant of `CollectibleStar`, the Combat Level Manager's Star) |
| Timer (top middle) | The level timer, `mm:ss.cc` (see Level timer above) | `LevelUIManager.ShowTime` from the Level Manager; the **Timer** label is `LevelUIManager`'s **Timer Text** |
| Dash ring + RMB (bottom left) | Empties when the Player dashes and refills over the cooldown | `DashAbility.CooldownRemaining` |
