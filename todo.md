# In progress

- Ordering of output
  - Narrative output should come after normal output

- Flesh out introduction
  - Add an event on first botnet purchase
  - Events after the first training, study, work and crime has completed...
	- Should this event stop the activity after the first...
  - A full narrative archive with search and filtering.
  - Branching dialogue.

# Todo

- Maybe: add cancel manual hack, weaken and grow (backdoor?)
- A server map (that shows the discovered servers and their links)
  - Could be implemented as a program bought on the dark web? 

# Future ideas

- Test projects clean up
  - Consolidate startup/fixture/infrastructure code in a shared class
  - Use Mocks where appropriate
  - Look at the tests themselves
	- Done: ConsoleUI.Tests, Core.Tests
	- Missing: Editor.Tests, Scripting.Tests, Shell.Tests
  - OR start over with new tests...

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