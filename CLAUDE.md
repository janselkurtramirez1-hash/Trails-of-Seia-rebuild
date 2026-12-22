# Trails of Seia (rebuild)
2D action platformer in Unity 6000.6.5f1 (URP). The player, Seia, casts spells by drawing shapes.

## Read only what the task needs
- docs/PROJECT_CONTEXT.md: game design as implemented, stages, open issues
- docs/ARCHITECTURE.md: systems and how they connect
- docs/RULES.md: conventions to follow before changing code or scenes
- docs/SCRIPT_INDEX.md: one entry per script; search it before opening any .cs file

## Always
- Project code is in Assets/scripts and Assets/Editor. Skip third-party folders (JMO Assets, TextMesh Pro, Inguz Media Studio).
- Do not run a Tools/ builder menu without asking: builders overwrite prefabs and levels.
- After a change that affects these docs, update the matching file.
