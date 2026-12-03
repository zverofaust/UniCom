# Roadmap

Approved immediate development sequence (2026-12-01):
1. Standing-based restrictions and Authority.
2. IFF Scrambler and identity detection.
3. System Security Alert, patrols and checkpoint scans.
4. Civilian crime reporting and delayed behavioral escape from violent attacks.
5. Intimidation, surrender and coercion.
6. Cargo seizure and hijacking.
7. Civilian bounties, hunters and Commercial Hub settlement.
8. Ammunition consumption and resupply.

Contextual Hail and player status are parallel early UI foundations. Hail reuses the selected-object action grid and station rumour data; expand its available commands alongside implemented civilian interactions. Standing progresses gradually in fractional increments and supports both lawful and underworld careers. Separate persistent warrants are cancelled. Existing Wanted jurisdiction and expiry remain. See CrimeAndLaw.md.

Continue Unity compile/regression testing throughout. Later priorities: durable discovery/player state and save architecture; upgrades and specialist modules; exploration POIs, salvage, intelligence and economic balance; authoritative multiplayer persistence; art iteration. No fixed schedule.

**2026-12-02 progress:** Initial Standing progression (-10.00 to +10.00), IFF Scrambler (Standing mask only), independent Security Alert and temporary local stolen-cargo flags implemented in source. Bounties, captured-ship disposition, actual pirate infrastructure/traffic, contracts and ammunition work remain outstanding. Unity compile and regression testing pending.

**Deferred criminal work:** Nonviolent Level 1 ComSec apprehension and fine settlement (resolve current incident; details TBD), civilian bounties and hunters, ownership/disposal of captured hulls, actual pirate havens/outposts and traffic, lawful and illicit mission framework, complete lawful Standing progression and ammo economy. Do not implement fines as part of the module/Sensor polish pass.

**Outlaw follow-up:** Pirate Haven placement, access and core services are implemented in source. Ambient Pirate/Bandit traffic, Bandit Outpost generation and broader faction relationships and persistence remain to be designed and implemented. See Worldbuilding.md, NPCs.md and Economy.md.

**World events:** Ambient world events now include light and heavy station raids, bridge raids, transport piracy and randomized interstellar fleet battles. The small station raid has been playtested. Expanded variants and FTL withdrawal changes await Unity verification. Player-targeted encounters and scripted hijacking remain future work. See [NPCs](NPCs.md) and [Crime and Law](CrimeAndLaw.md).
