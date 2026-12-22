# Rules
Inferred from the existing code. Edit freely; your own rules go at the bottom and win.

## Code
- Read input only through the project's InputSystem class. It uses the legacy Input Manager and honours InputSystem.Blocked. Do not mix in the new Input System package without deciding to migrate.
- Deal damage through IDamageable and DamageInfo.
- New ground enemy: extend EnemyBase and implement Think(). New flyer: extend FlyingEnemyBase (Rigidbody2D gravity 0).
- Animator controllers need states only, no transitions.
- Pooled objects extend PoolObject, reset in OnObjectReuse(), and go through PoolManager.
- Play sounds with Sfx.Play(name); the clip goes in Resources/SFX.
- Anything that must run during slow-mo, hitstop or pause uses unscaled time. If you change Time.timeScale, restore it and fixedDeltaTime.
- Keep tuning numbers as named constants or serialized fields.

## Unity
- Layers Player, Ground, Enemy are used by gameplay. 'Forground' is spelled that way; do not rename casually.
- Sorting layers, back to front: Default, Background Lower, Background, Background objects, Ground, Player, Enemy, Closer Objects, foreground, UI.
- A new scene that gets loaded must be in Build Settings (Tools/Level/Add Transition Scenes To Build Settings).

## Danger
- Tools/Stage 1/Build Level rebuilds the whole level.
- Tools/Build Enemy Prefabs overwrites enemy prefabs.
- Commit to git before running any builder.

## My rules
- 
