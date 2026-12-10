# Living economy: saving (stage 3)

For [Economy plan](EconomyPlan.md) stage 3. **Owner approved all three proposals (2026-12-09). IMPLEMENTED on `living-economy`; owner tested and passed 2026-12-09.** All figures are provisional. Incompatible saves are expected: no save conversion, and no separate save file (owner, [issue #84](EconomyPlan.md)).

## What exists today
- The game clock (`marketTime`, saved as `clock`) advances only while the game is running. Cooldowns, market schedules and mission deadlines all use it, so they already stand still while the game is closed.
- The economy is built from the galaxy seed. It is brought up to date only when the Economy Report is open, and its state is not saved. After Quit and Continue it would start again from time zero.
- Autosave writes the whole pilot save every 15 seconds, as readable (indented) JSON.

## 1. Time while the game is closed
**Proposal: the economy pauses with the game, like everything else.**
- It is tied to the game clock, so a pilot who is away for a week finds the galaxy as they left it.
- Alternative, not preferred: catch up by real time away. This would let a player skip cooldowns and shortages by quitting, and a long absence would need a very long catch-up.

## 2. What is saved, and where
Inside the pilot save, as one new section (save version raised, old saves not loaded). Nothing is stored that can be worked out again from the galaxy seed (colony and station lists, trip times, tuning figures).

| Saved | Details |
|---|---|
| Time | Cycles run so far, and the developer fast-forward offset |
| Each colony | Shortage or surplus of each good and its running condition, industry input and output stock, Hub stock, goods on the way, the ship being built and its progress, last cycle's running share, ship work done |
| Cargo ships | How many of each type, and when each is next free |
| Ships on the way | Where from and to, arrival time, which ship, what it carries |
| Counters | Fuel turn, trips, ships built and lost, goods lost (for the report) |

- **Size, estimated:** about 0.3 MB at 250 systems and 0.6 MB at 500, against roughly 15 KB for a pilot save now.
- To keep autosave cheap, numbers are written to one decimal place in a compact text block, and the block is made only when the economy has stepped a cycle since the last save. The other autosaves (every 15 seconds) reuse it.

## 3. Running the economy during play
Today it runs only while the report is open. From this stage, it steps one cycle (10 game minutes) at a time as the clock reaches it, whether or not the report is open.
- At 500 systems one cycle costs about 16 ms, one slow frame every 10 minutes. I would first accept this and measure it in Unity; if it shows as a hitch, the step can be split over several frames.
- The fast-forward buttons stay a developer tool and move only the economy, as now. After loading, the economy keeps its own time, so a pilot who fast-forwarded will see the economy still ahead of the game clock.

## 4. Checking it
- A test: save the economy part-way, restore it into a fresh economy, run both on, and require them to be identical (every stock, every ship, every counter).
- The Economy Report's numbers must be unchanged by Quit and Continue.

Stage 5 added claims and the Charter flows to the saved text (state version 2). The posted market board of [EconomyMarket](EconomyMarket.md) is saved too (state version 6, 2026-12-10).

## What the owner would check
- Open the report, note some figures and the hours shown, press Fast-forward 10 hours, note them again, then Quit and Continue: the report must show the same figures, including ships on the way.
- Play for 10 or more minutes with the report closed, open it: the economy hours have moved on with the clock.
- Save time and file size at 250 and 500 systems (I will give the numbers to look for), and the 500-system cycle step.
- Fast-forward, destroy a quarter of the ships, save and continue: recovery carries on as before.

## Decisions (owner, 2026-12-09)
1. The economy pauses with the game. 2. Old-save compatibility does not matter. 3. The possible hitch at 500 systems is accepted until measured.

## As built
Code: `EconomySaveState.cs` (`Capture` and `Restore` on `EconomySimulation`), with the pilot save and clock wiring in `EconomyPanel.cs`, `Saving.cs`, `PilotSave.cs` and one line in `SpaceMovementPrototype.FixedUpdate`.
- **Format:** one text block of numbers, written exactly (not rounded), so a restored economy carries on identically. Size measured outside Unity: about 100 KB at 250 systems and 200 KB at 500 (the estimate above of 0.3 and 0.6 MB was too high). It is made again only when the economy has stepped a cycle or the report's test button changed it.
- **Save version 7** adds `economyState`. Older saves still load; their economy starts fresh and runs on to the saved clock, which is exactly what it would have been. A damaged block, or one from another galaxy, is refused and the economy is started again, with a warning in the Console.
- **During play** the economy steps with the game clock every fixed update (one cycle per 10 game minutes), report open or not. Measured outside Unity: about 2.5 ms per cycle at 250 systems and about 11 ms at 500.
- **Fast-forward:** after loading, the economy keeps any developer fast-forward it had (it stays ahead of the clock until the clock catches up).
- **Fixed on the way:** a ship on two trips in one cycle could lose track of its first cargo if it was destroyed; every cargo a destroyed ship carries is now lost.
- **Tests:** a saved and restored economy matches one that never stopped (after losses and with ships on their way), and wrong or damaged text is refused.