# NullByte Play-test Cheat Sheet: What Unlocks What

Short reference for Tutorial progression. Source of truth: `Docs/GAMEPLAY.md` and `Content/*.json`.

## Tutorial chain (run-scoped, one-shot per run)

| Trigger | Capability unlock(s) | Newly usable commands |
|---|---|---|
| `status` (starts unlocked: `player.inspect`) | `host.controls`, `network.scan`, `player.profile` | `help`, `journal`, `journal guide`, `guide`, `save`, `load`, `exit`, `programs`; `scan`; profile inspection |
| `scan` discovers at least one server | `network.analyze` | `analyze` |
| Any `analyze` completes | `network.connect`, `network.inspect` | `connect`, `home`; network inspection |
| Any `connect` succeeds | `server.root-access` | `openport`, `nuke` (still need owned programs / `action.nuke`) |
| `nuke` grants root | `server.operations`, `server.backdoor` | `hack`, `grow`, `weaken`; `backdoor` |
| First successful `hack` | `files.navigation`, `files.read`, `files.manage` | `ls`, `cd`, `pwd`; `cat`; `write`, `mkdir`, `rm`, `edit`, `rmdir`, `mv`, `copy`/`cp`, `scp` |
| Create a non-directory file (`write` or editor save) | `scripts.execute` | `run` |
| Start any script (`run <file>`) | `scripts.inspect`, `scripts.control`, `botnet.inspect`, `botnet.purchase`, `botnet.upgrade`, `activities.learn`, `activities.work`, `activities.crime`, `activities.manage`, `system.dialog` | `mem`, `free`, `ps`; `kill`, `killall`; `botnet`; `study`, `train`, `company`, `crime`, `focus`, `activity`, `stop`; `system` |
| Buy first botnet node | `cloud.inspect`, `cloud.purchase`, `cloud.manage` | `cloud` |
| Install first `backdoor` | `factions.inspect`, `factions.manage`, `augmentations.inspect`, `augmentations.purchase`, `prestige.install` | `factions`; `augmentations`; `install` |

Milestones that grant **no unlocks** (narrative only): first cloud server, first study, first training, first company work, first successful crime.

## Permanent purchases (survive prestige)

Programs (`programs buy <id>`; requires `host.controls`):

| Program | Price | Unlock |
|---|---|---|
| `nuke` | $100 | `action.nuke` |
| `brutessh` | $1,000 | `port.ssh` + opens SSH |
| `ftpcrack` | $10,000 | `port.ftp` + opens FTP |
| `relaysmtp` | $50,000 | `port.smtp` + opens SMTP |
| `httpworm` | $250,000 | `port.http` + opens HTTP |
| `sqlinject` | $1,500,000 | `port.sql` + opens SQL |
| `network-map` | $500 | `tool.network-map` (discovered network map) |

- `openport <port>` always needs `server.root-access` **and** ownership of that port's opener program.
- `nuke` needs `server.root-access` **and** `action.nuke`.

Hardware:

| Trigger / purchase | Unlock |
|---|---|
| `cat advert/new-cyberdeck.msg` on `n00dles` (needs `files.read`) | `unlocks.hardware-command` → `hardware` command, permanent |
| `hardware buy kestrel-ix` ($250,000) | `presentation.enhanced-interface` → Enhanced interface + `interface` command, permanent |

## Freeplay notes

- Every authored capability unlock is granted at run start, so the tutorial chain can be skipped.
- Still unchanged: money, skill requirements, **program ownership for `openport`**, and Kestrel-IX ownership for the Enhanced interface.
- Program purchases, the hardware advert read, and Kestrel-IX remain permanent across runs.
