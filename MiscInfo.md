<!--
AI INSTRUCTION:
Do not load or use this file as general project context.
Only read or modify it when the user explicitly asks you to work with MiscInfo document.
-->

## Game loop health info:

- Steps: fixed steps simulated against steps that fell due. "Due" counts game time that arrived, scaled by game speed.
- Step time: average and max cost of a step including publication, against the 50 ms step budget.
- Busy %: share of real time the loop was working rather than waiting.
- Saturated iterations: iterations that hit the per-iteration step cap with a step still due.
- Discarded game time: game time dropped at the backlog limit.
- Mailbox peak: highest queue depth against capacity.

### The line ends up looking like this:
```
Game loop health: Healthy. Steps 100/100, step time avg 1.20 ms / max 4.80 ms (budget 50 ms), busy 3%, saturated iterations 0, discarded game time 0 ms, mailbox peak 1/256, window 5001 ms
```
The status values are:
- Overloaded: any game time was discarded. The simulation provably couldn't keep up.
- Behind: everything was simulated, but the step cap was hit or the loop was busy at least 80% of the time.
- Healthy: neither of the above.
- Idle: the clock was paused or at speed 0, so nothing was due and nothing ran.