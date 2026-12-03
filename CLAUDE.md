# UniCom
Unity 6.3 LTS (6000.3.26f1), URP, new Input System only. Prototype C# lives in Assets/Scripts/Prototype/.
Read AGENTS.md at the start of every session.
## Rules
- Read Design/README.md and the relevant Design/*.md before changing a system.
- Never read whole large files (SensorDisplay.cs, WorldTraffic.cs, GalaxyChunkPrototype.cs): search for the
  symbol, then read only that section.
- Do not edit .meta, .unity, .prefab or ProjectSettings files without asking me first.
- You make the commits, but only after I say I have tested the changes and they passed.
  - One commit per issue or request, with a plain-English summary and description. Include its Design/ updates.
  - Show me the planned commits (messages and files) before making them. Commit only what passed.
  - Never commit files you did not change for that work without asking me.
  - "Closes #N" only for issues that passed and have no open question.
  - I push, from GitHub Desktop. Do not push, pull, switch or create branches, merge, discard changes,
    or rewrite history. Read-only git commands (status, diff, log) are fine.
- The user is not a programmer: explain changes in plain English and tell me exactly what to test in Unity.
- Refactors must not change behavior; no features or balance changes mixed in.
