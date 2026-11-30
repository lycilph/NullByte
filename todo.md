# In progress

- Milestone "M14 — Progression and balance"
  - Crimes checked
  - next is work related balancing

	
# Todo

- Sync docs with github wiki
  - Can it generate a TOC automatically?

- General architecture
  - Start using dependency injection?

- Maybe: add cancel manual hack, weaken and grow (backdoor?)

- Factions and augments

- Tooling for game content
  - networks (including visualization)
  - move narrative content into data files

# Future ideas

- Add ports (like bitburner) - further gates higher level servers, since they need more ports to be opened before they can be rooted
- Change network command to be accesed after buying a program on the dark web
- Add connect to the api (maybe split into a network sub-api), so the user can add a small program to go directly to a known server (through a series of connects)
  - As an addon maybe implement alias' in the console, so the user can add custome commands
- Do another cleanup round (see `AIPrompts.md`)
- Change the editor integration to something that can be enabled/disabled while the game is running
- Add options for Ram usage and compilation to the NanoEditor 
- Align script method names and console commands
- Add debugdisplay to domain classes
- print/tprint destinction (script output versus player terminal output)
- Move base-cost of scripts (1.6 in ScriptRamAnalyzer) to the balance class
- When adding the wpf part make it possible for the narrative to contain images
- Script sandbox follow-ups (see `ARCHITECTURE.md`, Script sandbox and safety)
  - Move the script-facing API into its own assembly so the banned-namespace list for `NullByte.Core` is no longer needed
  - Memory and stack limits, or running scripts out of process, if the game is ever opened to untrusted scripts
  - Document the script restrictions (loops, banned APIs) in the in-game help and the tutorial
- Flesh out introduction
  - A full narrative archive with search and filtering.
  - Later acts for the SYSTEM channel (more topics and scenes, see NARRATIVE.md section 13)