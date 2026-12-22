# Architecture

## Player
- PlayerController: movement, wall slide/jump/climb, dash (I-frames), slows. Holds references to the skills.
- PlayerHealth (IDamageable), PlayerDeath (Retry reloads the scene), PitZone + PitRespawn.
- Visuals: cutout rig driven by SeiaRigAim, SeiaRigLegs, SeiaRigPoses, plus SeiaMovementJuice.

## Spell pipeline
InputSystem -> SpellCastController -> GestureTrailDrawer (visible line) and GestureRecognizer (screen-pixel path) -> SwordSkill / BeamSkill / ShieldSkill / HealSkill.
A spell fires only if SkillTreeManager.IsActive(id). Skills with cooldowns implement ISkillCooldown (SkillCooldownUI).

## Combat
Everything damageable implements IDamageable.TakeDamage(DamageInfo). DamageInfo carries amount, knockback, projectile flag, source (Melee, Missile, Beam, Sword), stun and sword phase.
EnemyBase holds shared behaviour; subclasses implement Think(). FlyingEnemyBase adds flight. EnemyAnimatorBase plays Animator states from script. PlatformerPathfinder handles ground paths.

## Level
- Camera: CameraFollow, CameraDivisionZone (waves and lock), CameraTransitionZone (16:9 zones).
- Flow: StageIntroCinematic -> play -> LevelEndZone -> results. AreaTransitionZone and ScreenWipe move between areas and scenes.
- Mechanics: moving, timed, crumbling, bounce and summonable platforms (altar + drawing overlay), falling hazards, tutorial prompts.

## Data and persistence
- RunStatsStore (static, survives scene reload), filled by RunStatsTracker; ScoreCalculator scores it.
- LeaderboardStore (offline). AchievementStore writes achievements.json in persistentDataPath.
- GameSettings and SkinSelection use PlayerPrefs.

## Shared services
PoolManager + PoolObject (pooling), Sfx (clips in Resources/SFX), Hitstop (timeScale), InputSystem (input wrapper).

## UI
MainMenu pages (map, skin, settings, leaderboard, achievements), PauseMenu, SkillTreeUI. Much of this UI is built at runtime in code, not laid out in the scene.

## Editor builders (Assets/Editor)
Stage1Builder, EnemyPrefabBuilder, LevelPrefabBuilder, ArenaSceneBuilder, BuilderUtil, LevelBuildTools.
