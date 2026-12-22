# Project context
Snapshot: 2026-12-22, taken from the code and project settings. Design intent that is not in code is not recorded here.

## Basics
- Product: Trails of Seia rebuild. Company: DefaultCompany (still the default).
- Target: StandaloneWindows64. 2D with URP 17.6.0.

## Core loop
Run, jump, wall jump and dash through a stage, fight enemy waves in camera-locked divisions, draw spells, reach the end zone, get a score and rank.

## Spells (draw the shape while casting)
| Shape | Spell |
|---|---|
| Circle | Beam |
| Narrow wedge | Sword |
| Upside-down triangle | Shield |
| Square | Heal |

Casting: Q starts or cancels, hold Fire1 to draw. Time slows (default 0.15, player setting can change it), wand pull 0.25 s, timeout 3 s, match threshold 0.7.

## Skills
Heal, Sword, Double Jump, Dash, Shield, Beam, Basic Attack, Jump. Basic Attack and Jump are always available.
In-game hints say: Heal mid Level 1; Sword start of Level 2; Double Jump mid Level 2; Dash start of Level 3; Shield mid Level 3; Beam near end of Level 3.
Points: start 1, +2 per level completed, +1 per 10 kills. Upgrades cost 1, 1, 2 (higher jump: 1).

## Scoring (provisional, per code comment: the GDD has no numbers)
10000 base, +20 per second under par, -150 per hit, -1000 per death, +30 per accuracy percent, +25 per spell (only if the map counts spells).
Ranks: S 14000, A 11000, B 8000, C 5000, else D.

## Enemies
Zombie (melee), Ranger (arrows), Tainted (front shield, weak from behind), Glop (goo), Raven (flying diver), Mound (heavy, shockwaves, weak to ranged), Blazard (flying semi-boss, Plateau and Suburbs variants), BoarBoss.

## Scenes in Build Settings
MainMenu, Enemy test, Results, Stages/Stage_1 to Stage_5.

## Open issues seen in this snapshot
- Sfx.Enabled is false, so every Sfx.Play call is silent.
- Stage_2 to Stage_5 reference no enemy scripts, no SkillPickupZone and no platform mechanics. They look unfinished.
- Skills that hints place in Levels 2 and 3 therefore have no pickup found in those scenes.
- The 'Enemy test' scene is still in Build Settings.
- No file or PlayerPrefs write was found in SkillTreeManager, so skill progress may be lost when the game closes.
