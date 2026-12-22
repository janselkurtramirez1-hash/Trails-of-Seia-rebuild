# Script index
Generated from headers. Paths are under Assets/.

## scripts/Camera/AnchoredParallax.cs (35 lines)
class AnchoredParallax : MonoBehaviour
Scenery parallax that needs no re-layout: the object stays exactly where it was placed whenever the camera is level with it, and drifts toward the camera the further away the camera is. 0 = fixed in the world, 1 = glued to the camera. Pure function of the camera position, so it never accumulates error.

## scripts/Camera/CameraDivisionZone.cs (360 lines)
class EnemySpawnEntry; class DivisionWave; class CameraDivisionZone : MonoBehaviour
The division currently claiming the camera/player (fight in progress or camera gliding in). True while a division fight (or its camera glide) owns the camera. Transition zones must not take the camera back then. The rectangle this zone actually uses: the collider bounds, or the 16:9 rectangle fitted

## scripts/Camera/CameraFollow.cs (342 lines)
enum CameraFollowMode; class CameraFollow : MonoBehaviour
Horizontal velocity + slight aim look-ahead so upcoming gaps & enemies read earlier. Soft vertical dead-zone so tiny hops don't bob the screen. Keeps a continuous rumble alive without overwriting a stronger active impact shake

## scripts/Camera/CameraTransitionZone.cs (112 lines)
class CameraTransitionZone : MonoBehaviour
The rectangle this zone actually uses: the collider bounds, or the 16:9 rectangle fitted inside them when use16x9Shape is on. This is the orange square drawn in the scene view. Retry while overlapping: if a division fight was still going when the player first touched this zone's edge,

## scripts/Camera/CameraZoneShape.cs (30 lines)
static class CameraZoneShape
Shared helper so division and transition zones can both present a 16:9 rectangle that matches the shape of the camera view. Largest 16:9 rectangle centred on <paramref name="source"/> that fits inside it.

## scripts/Camera/ParallaxLayer.cs (120 lines)
class ParallaxLayer : MonoBehaviour
Runs AFTER CameraFollow / CameraDivisionZone have moved the camera this frame. Capture on the first LateUpdate, AFTER every Start() (incl. CameraFollow.SnapToDivision). Snap to the nearest whole tile. The strip must hold two copies of the

## scripts/Enemies/AttackTelegraph.cs (102 lines)
class AttackTelegraph : MonoBehaviour
Circle-outline "attack incoming" indicator. Starts big, shrinks down to small over the windup time, then disappears — the attack lands the moment it vanishes. Built entirely from a LineRenderer at runtime, so there is nothing to set up in the editor.

## scripts/Enemies/BlazardEnemy.cs (397 lines)
class BlazardEnemy : FlyingEnemyBase
Semi-boss fire mage who rides a tornado across the screen. While riding he is immune (his own collider is off) and the player must break the tornado (BlazardTornado integrity) with any attack. Then he crashes, is stunned and takes full damage (Sword x1.5), before taking off again. The whole pattern runs as one attack routine:

## scripts/Enemies/BlazardTornado.cs (176 lines)
class BlazardTornado : MonoBehaviour, IDamageable
The breakable tornado Blazard rides. It sits on the TornadoHurtbox object (the collider on the enemy layer), so Missile (trigger), Beam and Sword all reach it through IDamageable. Hits do not hurt Blazard, they drain the storm integrity meter. At zero the Broken event fires and Blazard crashes. Integrity slowly regenerates when the tornado has not been hit for a while.

## scripts/Enemies/BoarBossEnemy.cs (403 lines)
class BoarBossEnemy : EnemyBase

## scripts/Enemies/BoarDebris.cs (84 lines)
class BoarDebris : MonoBehaviour

## scripts/Enemies/DamageNumber.cs (102 lines)
class DamageNumber : MonoBehaviour
Floating damage number (pooled TextMesh, no TextMeshPro / prefab needed). Call DamageNumber.Spawn(...) — EnemyBase does it for you on every hit. Rises fast then slows down (ease-out), drifting a little sideways.

## scripts/Enemies/EnemyAnimatorBase.cs (246 lines)
abstract class EnemyAnimatorBase : MonoBehaviour
Drives an enemy's Animator purely from script: it calls states directly (CrossFade / Play) and the Animator Controller needs NO transitions and NO parameters. Controller setup: just add one state per name used below, set Idle as the default state.

## scripts/Enemies/EnemyArrow.cs (52 lines)
class EnemyArrow : PoolObject
Arrow fired by RangerEnemy. Pooled via PoolManager (extends PoolObject). Prefab setup: sprite facing RIGHT + Collider2D (Is Trigger) + this script. Flies along its own right vector, so the ranger just rotates it before spawning.

## scripts/Enemies/EnemyBase.cs (996 lines)
abstract class EnemyBase : MonoBehaviour, IDamageable
Shared brain for every common enemy: health, white hit-flash, knockback stun, "do I see the player?" logic, ledge-safe walking and the charge-up telegraph. ZombieEnemy and RangerEnemy only implement Think() (movement + when to attack).

## scripts/Enemies/EnemyHealthBar.cs (174 lines)
class EnemyHealthBar : MonoBehaviour
Floating health bar above an enemy. Needs no prefab or UI: it builds itself from sprites and is NOT parented to the enemy, so it never flips when the enemy turns around. EnemyBase adds it automatically (see "Show Health Bar" on EnemyBase).

## scripts/Enemies/EnemyHealthBarDisplay.cs (87 lines)
class EnemyHealthBarDisplay : MonoBehaviour
Health bar that is a real child of an enemy prefab (Back, Trail and Fill squares), so the designer can see and restyle it in the Hierarchy. It replaces the runtime-built EnemyHealthBar on the new enemies (turn "Show Health Bar" off on them). It cancels the parent's mirror flip so it never turns backwards, shows only after the first hit, and drains a white trail.

## scripts/Enemies/FlyingEnemyBase.cs (134 lines)
abstract class FlyingEnemyBase : EnemyBase
Shared base for enemies that fly (Raven, Blazard). EnemyBase assumes walking, ledges and pathfinding, so this adds its own movement helpers: FlyTo, Orbit, StopFlying and ObstacleAvoid. The prefab's Rigidbody2D must have Gravity Scale 0 (a warning appears in the Inspector if not).

## scripts/Enemies/GlopEnemy.cs (489 lines)
class GlopEnemy : EnemyBase

## scripts/Enemies/GlopProjectile.cs (105 lines)
class GlopProjectile : PoolObject
Pooled arcing goo glob thrown by Glop. Glop gives it a launch velocity that makes it land on the player's feet after a fixed flight time. It moves under gravity itself (no Rigidbody2D needed), hurts the player on contact (the shield blocks it), and on any landing or hit it leaves a GooPuddle.

## scripts/Enemies/GooPuddle.cs (55 lines)
class GooPuddle : PoolObject
Pooled sticky puddle left by Glop. While the player stands inside it, walking speed is cut in half. It disappears by itself after a few seconds. Needs a circle trigger Collider2D on the prefab. Scales the whole puddle (1 = full size). Used for the small splash left when Glop is hit in melee.

## scripts/Enemies/MoundEnemy.cs (281 lines)
class MoundEnemy : EnemyBase
Huge, slow, mossy brute. Walks and jumps like a Zombie (but rarely and heavily). Every hard landing sends two ground shockwaves left and right that raise the floor tiles. Up close he swings a slow slam that hurts and stuns. He has super-armor (hits never stun him) and is weak to ranged damage (Missile and Beam do double).

## scripts/Enemies/MoundShockwave.cs (186 lines)
class MoundShockwave : PoolObject
Pooled ground wave sent out by the Mound when he lands. It slides along the floor, following its height, and every time it enters a new tile column it asks TileRippleEffect to raise that tile, so the visible ripple and the hitbox are in the same place. It hurts the player once per wave, and only if the player is standing on the ground. It ends at a wall, at a gap

## scripts/Enemies/PlatformerPathfinder.cs (493 lines)
enum PathMove; struct PathStep; struct PathAgentProfile; static class PlatformerPathfinder
One waypoint of a path. 'feet' is where the enemy's feet should be; 'move' is HOW it gets there from the previous waypoint (walk, jump or drop off a ledge). Describes the body/abilities of whoever is asking for a path. Graphs are cached per profile.

## scripts/Enemies/RangerAnimator.cs (41 lines)
class RangerAnimator : EnemyAnimatorBase
Ranger states (create these in the Animator Controller, no transitions needed): Idle (default), Walk, Backpedal (optional), Rise, Fall, Windup (draw bow), Strike (release), Hit, Death The ranger backs away from the player while keeping distance and strafes, so Backpedal plays when

## scripts/Enemies/RangerEnemy.cs (316 lines)
class RangerEnemy : EnemyBase

## scripts/Enemies/RavenEnemy.cs (288 lines)
class RavenEnemy : FlyingEnemyBase
Fast, fragile flyer. It circles the player, then pulls back, shows a red dive line and dives along that locked line. Only one Raven of a flock may dive at a time (a static dive lock). A hit during the windup cancels the dive; a committed dive cannot be stopped. After the dive it drifts to a stop and takes extra damage (the reward window).

## scripts/Enemies/TaintedEnemy.cs (285 lines)
class TaintedEnemy : EnemyBase
Skeleton knight with a shield. Hits from the front do nothing, hits from behind do 2.5x damage. He bashes forward in a straight dash that stuns the player, and he turns slowly: the player has to get on the other side of him and stay there for a moment before he faces them. A bash into a wall dazes him (shield down, everything hurts normally).

## scripts/Enemies/ZombieAnimator.cs (14 lines)
class ZombieAnimator : EnemyAnimatorBase
Zombie states (create these in the Animator Controller, no transitions needed): Idle (default), Walk, Rise, Fall, Windup, Strike, Hit, Death Flow: walking toward the player -> Windup while the ring shrinks -> Strike when the swing lands

## scripts/Enemies/ZombieEnemy.cs (142 lines)
class ZombieEnemy : EnemyBase
Common melee enemy: walks up to the player (jumping over terrain), stops, charges up (shrinking ring), then swings. While the attack is on cooldown it doesn't stand still — it paces back and forth around the player.

## scripts/Environment/DepthLightSource.cs (28 lines)
class DepthLightSource : MonoBehaviour; enum Kind
Marks a background house or lamp post so PlayerDepthLighting knows what is behind / above the player.

## scripts/Environment/LightFlicker.cs (36 lines)
class LightFlicker : MonoBehaviour

## scripts/Environment/PlayerDepthLighting.cs (100 lines)
class PlayerDepthLighting : MonoBehaviour
Fakes 3D depth for the player against the lit background: - house behind the player  -> player is backlit (darker, slightly cooler) - lamp post near the player -> light comes from above (head brighter) and the ground shadow sits right under the feet

## scripts/Gesture/GestureRecognizer.cs (268 lines)
class GestureRecognizer : MonoBehaviour
Recognizes the four spell shapes (circle = beam, narrow wedge = sword, upside-down triangle = shield, square = heal). Strokes are resampled, scaled to a unit box and compared point by point (position + line direction) against templates traced from the reference drawings. Start point, drawing direction and drawing

## scripts/Gesture/GestureTrailDrawer.cs (417 lines)
class GestureTrailDrawer : MonoBehaviour
Inner white-gold core ribbon. Glowing drawing tip orb. Subtle sparkling dust trailing behind the nib (unscaled so it animates smoothly during cast slow-mo).

## scripts/Gesture/WeldTipFollower.cs (65 lines)
class WeldTipFollower : MonoBehaviour
Keeps the weld sparks on the tip of the gesture trail while it is being drawn, and stops them when the trail ends. It only reads the LineRenderer, so GestureTrailDrawer and the other spell scripts are untouched.

## scripts/Level/AchievementStore.cs (394 lines)
enum AchievementTier; class AchievementDefinition; class AchievementState; static class AchievementStore; class AchievementToastUI : MonoBehaviour
Offline Stage 1 achievement store saved to Application.persistentDataPath/achievements.json. Focused strictly on Stage 1 exploration, platforming, speed, score, and combat — no skill achievements. Includes a self-spawning slanted unlock toast matching the SkillTree / PauseMenu look.

## scripts/Level/AreaTransitionZone.cs (211 lines)
enum AreaTransitionMode; class AreaTransitionZone : MonoBehaviour
How an AreaTransitionZone moves the player. Wipe closed, load another scene, the new scene wipes open. Wipe closed, move the player to a TransitionDestination in the same scene, frame the camera, wipe open.

## scripts/Level/LeaderboardStore.cs (147 lines)
class LeaderboardEntry; struct LeaderboardSubmitResult; static class LeaderboardStore
One saved run. Rows are identified by rank and date only: the character is always Seia, so there is no player name. Result of submitting a run. 1-based position in the map's top 10, or 0 when the run did not make it.

## scripts/Level/LevelEndZone.cs (159 lines)
class LevelEndZone : MonoBehaviour
The ending area of a map: a glowing pad with a column of light and a trigger. When the player steps in, the run stops, the player is locked, time is frozen and the results screen opens. The run is submitted to the offline leaderboard exactly once. It can stay locked until a CameraDivisionZone is cleared.

## scripts/Level/RunStatsStore.cs (59 lines)
static class RunStatsStore
Static numbers of the current run. It has no scene object on purpose: PlayerDeath.Retry() reloads the scene, so the run's numbers must survive a reload. BeginMap() only resets when the map id changes; ResetRun() resets on request. Id of the map this run belongs to.

## scripts/Level/RunStatsTracker.cs (141 lines)
class RunStatsTracker : MonoBehaviour; struct RunSummary
Collects the five run stats for a map scene (place the RunStatsTracker prefab in each map): time, hits taken, deaths, spells cast and drawing accuracy. The numbers are written into RunStatsStore so they survive a scene reload. The timer uses unscaled time (spell casting slows the game to 0.15 and must not cost time) and pauses while the game is

## scripts/Level/ScoreCalculator.cs (62 lines)
struct ScoreBreakdown; static class ScoreCalculator
Points each row of the results screen contributes, plus the total and the rank letter. Turns a run into a score and a rank. The formula is provisional: the GDD has no scoring numbers, so every value is a labelled constant for the designer to tune.

## scripts/Level/ScreenWipe.cs (264 lines)
enum WipeStyle; class ScreenWipe : MonoBehaviour
Look of a screen wipe. Two panels slide in from the left and right and meet in the middle. One panel sweeps across from the left.

## scripts/Level/StageIntroCinematic.cs (581 lines)
class StageIntroCinematic : MonoBehaviour
Stage opening. Black bars slide in, the camera scrolls out over the first three quarters of the map while the title and a few intro lines fade in, a white flash cuts to a fast scroll back to the start, then the player walks in from the left edge of the first platform to where the scene places them. Plays once per run (not after a retry) and can be skipped

## scripts/Level/TileRippleEffect.cs (147 lines)
class TileRippleEffect : MonoBehaviour
Visual-only tile wave. Put it on a COPY of the ground Tilemap called "GroundVisual" (no colliders, sorting order just above the real ground). RaiseAt() lifts the top tile of one column up and back down, so a shockwave looks like it travels through the floor. The real collision tilemap never moves. It registers itself in a static list, so nothing is created at runtime.

## scripts/Level/TransitionDestination.cs (18 lines)
class TransitionDestination : MonoBehaviour
Empty marker that shows where an AreaTransitionZone puts the player (TeleportWithinScene mode). Draws a gizmo so it can be placed in the Scene view.

## scripts/Player/FollowStaffTip.cs (27 lines)
class FollowStaffTip : MonoBehaviour
Keeps this object on the tip of the SeiaRig's wand (the "StaffTip" bone child). Put it on the old "wand tip" object that BasicAttackSkill spawns bolts from and that carries the muzzle VFX, so the basic attack and its muzzle flash come out of the wand tip.

## scripts/Player/HurtEffect.cs (178 lines)
class HurtEffect : MonoBehaviour

## scripts/Player/PitRespawn.cs (97 lines)
class PitRespawn : MonoBehaviour
Put this on the Player. It remembers the last SAFE spot of solid, stationary land the player stood on (solid ground under both sides of the feet, ignoring moving, crumbling, timed, bouncing, or non-static platforms so respawning never drops the player into a pit loop). When a PitZone calls Fall(), the player

## scripts/Player/PitZone.cs (77 lines)
class PitZone : MonoBehaviour
Put this on a GameObject with a BoxCollider2D set to "Is Trigger" and place it at the bottom of a pit. When the player touches it they take damage and are put back on the ledge they fell from (PitRespawn). Make the box wide enough to cover the whole pit, and tall enough that a fast fall can't skip through it.

## scripts/Player/PlayerAnimator.cs (51 lines)
class PlayerAnimator : MonoBehaviour

## scripts/Player/PlayerController.cs (407 lines)
class PlayerController : MonoBehaviour
Slows walking speed to the given multiplier (0.5 = half speed) for the given time. Hazards such as the goo puddle call this every physics step while the player overlaps them; the strongest slow wins and the timer is refreshed. True while the dash I-frames are active. PlayerHealth ignores all damage during this.

## scripts/Player/PlayerDeath.cs (273 lines)
class PlayerDeath : MonoBehaviour
Put this on the Player (next to PlayerHealth). When health hits 0 it: 1. takes control away (movement, dash, skills, spell casting, aiming), 2. plays the "Death" state on the player's Animator,

## scripts/Player/PlayerHealth.cs (173 lines)
class PlayerHealth : MonoBehaviour, IDamageable
Raised after a hit is accepted (not for shield blocks, i-frames or dash i-frames). Passes the damage dealt. Dash I-frames: the hit passes straight through (no damage, no knockback, shield untouched). The barrier took the whole hit: no damage or knockback, only the brief invincibility so one swing cannot drain it twice.

## scripts/Player/SeiaMovementJuice.cs (471 lines)
class SeiaMovementJuice : MonoBehaviour
Procedural movement & magic juice layered onto Seia without needing extra Animator clips: - Takeoff stretch & dust puff - Fall-speed-scaled landing squash, dust burst & subtle camera thump

## scripts/Player/SeiaRigAim.cs (453 lines)
class SeiaRigAim : MonoBehaviour
Puts the cutout rig's head, staff and hands on the cursor, but only while the player is clicking (basic attack / draw held), the beam is active, or the shield is active. Runs in LateUpdate so it layers on top of whatever the Animator is playing, and blends in/out.

## scripts/Player/SeiaRigLegs.cs (172 lines)
class SeiaRigLegs : MonoBehaviour
Procedural walk for the cutout rig's legs. Runs on the rig root, only touches pelvis and legs, so attacking / aiming (SeiaRigAim) keeps working on the upper body at the same time. Walking backwards (aiming behind you) plays the cycle in reverse.

## scripts/Player/SeiaRigPoses.cs (208 lines)
class SeiaRigPoses : MonoBehaviour
Swaps the cutout rig's art for the extra poses: blink (head), jump (legs) and lowered arms (when aiming down). Only toggles SpriteRenderers, so SeiaRigAim / SeiaRigLegs keep driving the bones. Put it on the rig root (next to SeiaRigAim). Sprites are found by name if left empty.

## scripts/Skills/ArenaSkillUnlocker.cs (18 lines)
class ArenaSkillUnlocker : MonoBehaviour

## scripts/Skills/LevelStartSkillReset.cs (14 lines)
class LevelStartSkillReset : MonoBehaviour
Put this in the first level only. It starts the run with a clean Skill Tree (nothing found, nothing bought), so Heal has to be found again. Later levels don't have it, so the player keeps their skills and upgrades.

## scripts/Skills/SkillPickupZone.cs (54 lines)
class SkillPickupZone : MonoBehaviour

## scripts/Skills/SkillPopup.cs (147 lines)
class SkillPopup : MonoBehaviour
The window that opens when a skill is found: a title and a short how-to. The game is paused and player input is blocked until it is closed with the OK button or Enter. Built at runtime, so no prefab or scene setup is needed.

## scripts/Skills/SkillTreeManager.cs (327 lines)
enum SkillId; static class SkillInfo; static class SkillUpgradeInfo; class SkillTreeManager : MonoBehaviour
Cost of buying the given upgrade level (1-based). The Skill Tree stays locked until the first skill has been found (the first one is Heal, midway through Level 1). Starts a fresh run: nothing found, nothing bought, starting points only. Upgrades otherwise carry over between levels, so only the first level calls this.

## scripts/Skills/SkillTreeUI.cs (1051 lines)
class SkillTreeUI : MonoBehaviour

## scripts/system/Hitstop.cs (90 lines)
class Hitstop : MonoBehaviour
Tiny impact freeze-frame (hitstop) utility. Briefly slows Time.timeScale on heavy hits, kills, blocks, and slams, while respecting existing slow-mo or pause screens. Self-spawns on demand — no scene setup required.

## scripts/system/IDamageable.cs (52 lines)
enum DamageSource; enum SwordHitPhase; struct DamageInfo; interface IDamageable
Where a hit came from. Enemies use it to resist or weaken specific attacks. Which part of the sword spell landed a Sword hit. None for every other source. Data describing one hit. The trailing fields are optional so older calls still compile.

## scripts/system/ParticlePoolObject.cs (13 lines)
class ParticlePoolObject : PoolObject

## scripts/system/PoolManager.cs (85 lines)
class PoolManager : MonoBehaviour; class ObjectInstance

## scripts/system/PoolObject.cs (9 lines)
class PoolObject : MonoBehaviour

## scripts/system/Sfx.cs (79 lines)
static class Sfx
Plays one-shot sound effects loaded from Resources/SFX. Usage: Sfx.Play("jump", 0.7f, 0.05f); Master switch. false = every Sfx.Play call is silent. Set true to bring sound back. Clip name used for footsteps. Change per region (e.g. "step_stone" in the City).

## scripts/system/SfxSurfaceSetter.cs (25 lines)
class SfxSurfaceSetter : MonoBehaviour
Chooses which footstep clip the player uses ("step_grass" or "step_stone", both in Resources/SFX). Put one in a stage to set it when the scene starts, or give it a trigger Collider2D to switch the surface when the player walks in.

## scripts/system/ShotCheck.cs (28 lines)
static class ShotCheck
Shared "is the line of fire clear?" test used by every enemy that shoots (Ranger, Glop). A projectile starting at 'from' and flying along 'direction' must not spawn inside terrain and must not hit terrain before it covers 'distance'.

## scripts/UI/AchievementsPanelUI.cs (679 lines)
class AchievementsPanelUI : MonoBehaviour
Pause-Menu / Settings-matched Achievements screen inside MainMenu's achievementsPage. Shares exact framing, dancing magenta border, diagonal accents, staggered EaseOutBack entrances, spring hover/selection physics, glowing outline pulses, gold left markers, flash feedback,

## scripts/UI/BossHealthBar.cs (92 lines)
class BossHealthBar : MonoBehaviour
Health bar at the top centre of the screen for a boss. It waits for a BlazardEnemy to appear (waves spawn it at runtime), then follows its Hit and Died events. Hidden while no boss is alive.

## scripts/UI/BouncyButton.cs (43 lines)
class BouncyButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler

## scripts/UI/ButtonPulse.cs (14 lines)
class ButtonPulse : MonoBehaviour
Gentle scale pulse so the main call-to-action button stands out. Ignores time scale.

## scripts/UI/ChompPassthrough.cs (7 lines)
class ChompPassthrough : MonoBehaviour
Put this on a full-screen swipe surface (like the skin page's carousel) so that pressing it still counts as a background press: the ZigzagBorder chomps instead of ignoring the click.

## scripts/UI/DancingBorder.cs (27 lines)
class DancingBorder : MonoBehaviour

## scripts/UI/GameSettings.cs (109 lines)
static class GameSettings
Persistent settings store shared between the Main Menu settings screen and Pause Menu. Auto-applies audio and display preferences at startup via PlayerPrefs.

## scripts/UI/ISkillCooldown.cs (10 lines)
interface ISkillCooldown
Implemented by any skill that wants a cooldown slot in the skill bar. CooldownRemaining counts down to 0 (skill usable again), CooldownDuration is the length of the full charge so the UI can draw a fraction.

## scripts/UI/LeaderboardMenuUI.cs (624 lines)
class LeaderboardMenuUI : MonoBehaviour
Pause-Menu / Settings-matched Leaderboard screen inside MainMenu's leaderboardPage. Shares exact framing, dancing magenta border, diagonal accents, staggered EaseOutBack entrances, spring hover/selection physics, glowing outline pulses, gold left markers, flash feedback,

## scripts/UI/LeaderboardPanel.cs (79 lines)
class LeaderboardPanel : MonoBehaviour
Shows the top runs of one map as a list of pre-built rows (rank, score, time, date). There is no player name column: the character is always Seia. The row of the run that just finished is highlighted. Used inside the ResultsScreen prefab. Fills the rows with the best runs of a map. highlightDateIso marks the run that just finished.

## scripts/UI/MainMenu.cs (288 lines)
class MainMenu : MonoBehaviour
Build polished Pause-Menu-styled screens inside the existing MainMenu page containers. Entering the skin selector: black zigzag swipe covers the screen, the page switches while it is black, then it swipes away.

## scripts/UI/MapCarousel.cs (357 lines)
class MapEntry; class MapCard : MonoBehaviour; class MapCarousel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler

## scripts/UI/MapScreenUI.cs (969 lines)
class Stage1ShowcaseArt; class MapScreenUI : MonoBehaviour
Pause-Menu / Settings / Achievements / Leaderboard matched Map Selection screen inside MainMenu's mapPage. Features an animated layered parallax showcase card built from Stage 1's actual art assets (Assets/New Assets/Stage 1 & PLATFORMS/PLATEAU), live Stage 1 records & achievement progress

## scripts/UI/PauseMenu.cs (913 lines)
class PauseMenu : MonoBehaviour
Esc pause menu. The whole window is built at runtime in the same look as the Skill Tree (slanted panels, magenta frame, spring-animated rows), so there is nothing to lay out in the scene. Pages: main (resume / settings / restart / main menu / exit) and settings (audio, slow-mo, graphics).

## scripts/UI/PlayerHealthBar.cs (59 lines)
class PlayerHealthBar : MonoBehaviour
Drives the health bar that lives in the scene's HUD canvas (HUD Canvas/HealthBar). The look, size and position of the bar are authored in the scene, so they can be edited in the Editor like any other UI object; this component only drains the pink fill from the right as

## scripts/UI/ResultsSceneController.cs (561 lines)
static class ResultsHandoff; class ResultsSceneController : MonoBehaviour
Carries the finished run from the level to the Results scene. Offline results scene, shown after a level is cleared. Same purple zigzag look as the skin selector: the selected skin as a close-up portrait on the left, the run stats, score, rank and the local leaderboard on the right.

## scripts/UI/ResultsScreen.cs (433 lines)
class ResultsData; class ResultsScreen : MonoBehaviour
Everything the results screen needs to show a finished run. Resident Evil style results screen. One coroutine plays the sequence on unscaled time: dim and title, the five stat rows counting up one after another, the final score, the rank letter slamming in, a blinking NEW RECORD and the leaderboard

## scripts/UI/SettingsMenu.cs (180 lines)
class SettingsMenu : MonoBehaviour
Settings page of the pause menu: audio, controls/gameplay and graphics tabs. Every control writes straight to the engine setting it represents.

## scripts/UI/SettingsPanelUI.cs (521 lines)
class SettingsPanelUI : MonoBehaviour
Pause-Menu-styled Settings screen built inside MainMenu's settingsPage. Matches PauseMenu visuals (slanted plum panels, dancing magenta border, gold accents, spring-animated rows, draggable sliders, side info card, keyboard + mouse control).

## scripts/UI/SkillCooldownUI.cs (77 lines)
class SkillCooldownUI : MonoBehaviour
One square in the skill bar. Shows the skill icon while it is ready, and a dark curtain on top that drains downwards while the skill is recharging (Plants vs. Zombies seed packet style).

## scripts/UI/SkinCarousel.cs (524 lines)
class SkinCarousel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
Character-select screen (Muse Dash style). One big close-up portrait of the selected skin, name / subtitle / HP at the left, side arrows, and a bottom bar with the description and a SELECT button. Every skin with a prefab is spawned off-screen, plays its idle animation and is drawn through a RenderTexture.

## scripts/UI/SkinSelection.cs (44 lines)
class SkinEntry; static class SkinSelection; class SkinCard : MonoBehaviour

## scripts/UI/SlantGraphic.cs (48 lines)
class SlantGraphic : MaskableGraphic

## scripts/UI/SpeedLines.cs (78 lines)
class SpeedLines : MonoBehaviour
Decorative anime-style speed lines that streak from left to right behind a menu page. Put it on a full-stretch child at the top of the page's children so the buttons draw above it.

## scripts/UI/UITween.cs (91 lines)
static class UITween; static class MenuInput

## scripts/UI/ZigzagBorder.cs (291 lines)
class ZigzagBorder : MaskableGraphic
Cinematic top/bottom zigzag borders for the PLAY -> MAP screens. Teeth sway left and right forever, colours flow purple/pink/cyan/yellow, and any click makes the jaws chomp shut and spring back open.

## scripts/UI/ZigzagSwipe.cs (196 lines)
class ZigzagSwipe : MaskableGraphic
Black full-screen swipe with zigzag edges, used to enter a level. The front edge sweeps left to right and covers the screen, the level loads while it is black, then the back edge follows through and uncovers the level.

## scripts/VFX/SpellImpactFX.cs (39 lines)
class SpellImpactFX : MonoBehaviour
Plays the impact VFX objects that live in the scene. No prefab is instantiated: each slot is a real object in the hierarchy, so the particles can be tweaked in the Inspector while the game runs.

## scripts/VFX/SpellVfxGroup.cs (43 lines)
class SpellVfxGroup : MonoBehaviour
Groups every ParticleSystem under one VFX object so a single Play/Stop call drives the whole effect. The systems live in the scene as ordinary children, so each one stays editable in the Inspector.

## scripts/Visual/CameraBackdrop.cs (44 lines)
class CameraBackdrop : MonoBehaviour
A picture that sits behind everything and always fills the camera view (like ThemeBackground, but with a sprite). Put it on an object with a SpriteRenderer; it attaches itself to the main camera.

## scripts/Visual/CinematicBorders.cs (67 lines)
class CinematicBorders : MonoBehaviour

## scripts/Visual/ThemeBackground.cs (99 lines)
class ThemeBackground : MonoBehaviour

## scripts/Gesture/Inputpen/InputSystem.cs (88 lines)
class InputSystem : MonoBehaviour
True while a window (skill popup) is open: every gameplay input reads as not pressed. When true, HorizontalRaw() returns ScriptedHorizontal even while Blocked. Used by cutscenes to walk the player.

## scripts/Gesture/Inputpen/PenAimController.cs (63 lines)
class PenAimController : MonoBehaviour

## scripts/Gesture/Inputpen/PenInputStabilizer.cs (38 lines)
class PenInputStabilizer

## scripts/Level/Mechanics/BouncePad.cs (130 lines)
class BouncePad : MonoBehaviour
Launches the player upward when they land on it from above, with elastic squash, spring ring VFX, and tiny camera kick. Squash down fast, then rebound upward slightly before settling!

## scripts/Level/Mechanics/CrumblingPlatform.cs (143 lines)
class CrumblingPlatform : MonoBehaviour
Shakes for a moment after the player lands on it, then falls away, and comes back after a few seconds. Needs a solid (non-trigger) Collider2D on it or on a child. Updates the respawn/shake anchor position (used by PlatformSummonPlatform so it never anchors at the sunk pit position).

## scripts/Level/Mechanics/FallingHazard.cs (301 lines)
class FallingHazard : MonoBehaviour
A hanging hazard that trembles with falling dust crumbs when the player approaches, then plummets under real gravity acceleration and slams into the ground with a rubble burst, shockwave ring, camera shake, and brief hitstop. Respawns cleanly with a quick pop-in.

## scripts/Level/Mechanics/MovingPlatform.cs (122 lines)
class MovingPlatform : MonoBehaviour
Kinematic platform that glides from where it is placed to "travel" away from there and back, pausing at both ends. The player standing on top is carried along. The path is drawn as a cyan line in the Scene view. Puts the platform in dormant mode (stays still) or resumes movement.

## scripts/Level/Mechanics/PlatformSummonAltar.cs (311 lines)
class PlatformSummonAltar : MonoBehaviour
Edge-of-gap rune altar. When the player stands nearby, shows a floating [E] prompt. Pressing E opens PlatformSummonOverlay; completing the rune drawing summons all linked PlatformSummonPlatform objects in a staggered Dead Cells-style cascade from below.

## scripts/Level/Mechanics/PlatformSummonOverlay.cs (702 lines)
enum SummonGuideShape; class PlatformSummonOverlay : MonoBehaviour
Runtime-built drawing overlay for summoning floating and moving platforms. Shows a sleek glowing rune guide over the live slow-mo scene, lets the player draw along it with mouse or pen tablet (in either direction), flashes gold on completion, and invokes onComplete.

## scripts/Level/Mechanics/PlatformSummonPlatform.cs (644 lines)
class PlatformSummonPlatform : MonoBehaviour; enum SummonState
Dead Cells-style elevator/summon animation for floating and moving platforms. Starts hidden below the gap, launches upward with accelerating momentum, overshoots slightly, springs into place with squash-and-stretch, impact flash, shockwave ring, sideways dust/spark burst,

## scripts/Level/Mechanics/RuneLineGraphic.cs (178 lines)
class RuneLineGraphic : MaskableGraphic
Lightweight UI graphic that draws a smooth, anti-aliased polyline with optional soft outer glow halo. Used by PlatformSummonOverlay so rune guides and drawn strokes stay razor-sharp in Screen Space Overlay.

## scripts/Level/Mechanics/TimedPlatform.cs (108 lines)
class TimedPlatform : MonoBehaviour
Appears and disappears on a fixed rhythm. It blinks for a moment before it vanishes, so the player can read it. Use "phaseSeconds" to shift neighbouring platforms against each other. Pauses or resumes the blink cycle (used by PlatformSummonPlatform while waiting to be summoned).

## scripts/Level/Mechanics/TutorialOverlay.cs (88 lines)
class TutorialOverlay : MonoBehaviour
The hint bar behind TutorialPrompt. Built at runtime, so no prefab or scene setup is needed.

## scripts/Level/Mechanics/TutorialPrompt.cs (41 lines)
class TutorialPrompt : MonoBehaviour
Shows a hint at the top of the screen while the player stands inside this trigger zone.

## scripts/Player/Skills/BasicAttackSkill.cs (45 lines)
class BasicAttackSkill : MonoBehaviour

## scripts/Player/Skills/BeamSkill.cs (938 lines)
class BeamSkill : MonoBehaviour, ISkillCooldown
Raised on the exact frame the beam erupts (used by SeiaRigAim for the heavy kickback impulse). Enemies the beam passes through before the next one stops it: none at first, one with upgrade 1, all with upgrade 3. Enhanced runtime visual layers

## scripts/Player/Skills/EnergyBallProjectile.cs (55 lines)
class EnergyBallProjectile : PoolObject

## scripts/Player/Skills/HealSkill.cs (87 lines)
class HealSkill : MonoBehaviour, ISkillCooldown
Restores health instantly. Does nothing (and spends no cooldown) while the cast is on cooldown, while the player is dead, or at full health. Returns true when health was actually restored. Upgrade 3: a few more points of health trickle in after the cast. A new cast restarts it.

## scripts/Player/Skills/ShieldSkill.cs (134 lines)
class ShieldSkill : MonoBehaviour, ISkillCooldown
Health left on the barrier of the current cast (upgrade 1). 0 without the upgrade. Tip of the wand on the rig; the shield is held there. Null if there is no rig. Keeps the shield glued to the wand tip after the rig has posed for this frame.

## scripts/Player/Skills/SpellCastController.cs (265 lines)
class SpellCastController : MonoBehaviour
Raised for every finished (not cancelled) gesture with at least 2 points. Name is null when under the match threshold; score is the recognizer's best score from 0 to 1. Heal takes no aim, so a reference is all it needs — resolve it if the field was left empty. The shape is judged from the pointer path in screen pixels; the world-space trail only drives the visible line.

## scripts/Player/Skills/SwordSkill.cs (725 lines)
class SwordSkill : MonoBehaviour, ISkillCooldown
One physical blade. The first is the original sword object; the twin (upgrade 3) is a clone made the first time it is needed. The tip of the wand: the sword orbits, is thrown from and returns to this point. Falls back to the player's body when there is no rig. Upgrade 3: a second blade, cloned from the first one the first time it is needed.

## scripts/Player/Skills/SwordSweepTrail.cs (180 lines)
class SwordSweepTrail : MonoBehaviour; enum Mode

## Editor/ArenaSceneBuilder.cs (230 lines)
static class ArenaSceneBuilder
Menu: Tools/Build Enemy Test Arena. Builds Assets/Scenes/EnemyTestArena.unity: a flat floor (with a GroundVisual copy for the Mound tile ripple), the player prefab, a ScreenWipe, a RunStatsTracker, a ResultsScreen and one CameraDivisionZone wave per enemy in a row, plus a transition zone and an end zone. Everything is a normal scene object the designer can edit.

## Editor/BuilderUtil.cs (349 lines)
static class BuilderUtil
Shared helpers for the prefab builder menu scripts (Tools/Build Enemy Prefabs, Tools/Build Level Prefabs, ...): folders, placeholder sprites made from code, child objects, serialized field setters and saving prefab assets. Creates a folder (and its parents) when it does not exist yet.

## Editor/EnemyPrefabBuilder.cs (429 lines)
static class EnemyPrefabBuilder
Menu: Tools/Build Enemy Prefabs. Builds, in edit mode, every new enemy, projectile and hazard prefab from basic shapes (Glop, Raven, Tainted, Mound, Blazard + 2 variants, GlopProjectile, MoundShockwave, GooPuddle) and saves them as real prefab assets under Assets/Prefabs. Every visual is a child called "Visual" so real art can replace it later.

## Editor/LevelBuildTools.cs (52 lines)
static class LevelBuildTools
Menu: Tools/Level/Add Transition Scenes To Build Settings. Reads the scene names typed into every AreaTransitionZone and LevelEndZone of the open scenes and adds the matching scene assets to Build Settings, so scene loading never fails in a build.

## Editor/LevelPrefabBuilder.cs (445 lines)
static class LevelPrefabBuilder
Menu: Tools/Build Level and UI Prefabs. Builds, in edit mode, the screen wipe, results screen, leaderboard panel, boss health bar, transition zone and destination, level end zone and run stats tracker prefabs from UI Images, Text and basic shapes. Also: Tools/Generate Iris Texture writes IrisHole.png, a real asset the designer can replace.

## Editor/Stage1Builder.cs (748 lines)
static class Stage1Builder
Builds the Stage 1 (Town) level in Stage_1.unity. Re-running it rebuilds the whole level. Waves are split by | and enemies by + ; Z = Zombie, R = Ranger, T = Tainted. Platforms: B block, p small plank, P wide plank (x offset from the middle, @ top height). Ground spawns go on the nearest free floor to each edge (never inside or under a block or plank).

