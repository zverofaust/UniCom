# UniCom living design reference

Canonical branch: main. Initial documentation baseline: 65d1127739435e371ee511da0a39d9215b6fd2d8 (2026-11-29). See [agent directives](../AGENTS.md).

This directory records design intent and implementation status, not a guarantee that the Unity project compiles or that every feature has been tested. Initial content reconciles retained project discussions with targeted source inspection; items not independently confirmed are marked VERIFY or APPROVED.

Status: **IMPLEMENTED** = present in source; **APPROVED** = accepted design, not necessarily built; **PROPOSED** = exploratory; **DEPRECATED** = superseded; **VERIFY** = needs source or runtime confirmation.

## Index
- [DesignPrinciples](./DesignPrinciples.md)
- [Galaxy](./Galaxy.md)
- [Navigation](./Navigation.md)
- [Exploration](./Exploration.md)
- [Ships](./Ships.md)
- [ShipSystems](./ShipSystems.md)
- [Combat](./Combat.md)
- [Economy](./Economy.md)
- [EconomyPlan](./EconomyPlan.md)
- [TravelPlan](./TravelPlan.md)
- [CrimeAndLaw](./CrimeAndLaw.md)
- [Piracy](./Piracy.md)
- [SecurityResponse](./SecurityResponse.md) (audit only)
- [NPCs](./NPCs.md)
- [Encounters](./Encounters.md)
- [Missions](./Missions.md)
- [Multiplayer](./Multiplayer.md)
- [UserInterface](./UserInterface.md)
- [Worldbuilding](./Worldbuilding.md)
- [ArtDirection](./ArtDirection.md)
- [Roadmap](./Roadmap.md)
- [DecisionLog](./DecisionLog.md)
- [CodeMap](./CodeMap.md)
- [Persistence](./Persistence.md)

## Testing
The project owner playtests every iteration in Unity and is the testing loop. Older "verification pending" notes in these files are not by themselves a backlog; ask the owner what is actually outstanding.

## Maintenance
Read relevant files before work; update them alongside approved decisions and code. Record major changes in DecisionLog. Source paths below are relative to repository root. Prototype C# lives in Assets/Scripts/Prototype/. Exact class stats live in Assets/Resources/ShipDefs/. Do not duplicate balance data unnecessarily. No runtime validation was performed for this initial documentation pass.
