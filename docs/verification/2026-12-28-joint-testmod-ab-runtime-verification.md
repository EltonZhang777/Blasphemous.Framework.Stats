# Joint TestMod A+B runtime verification record (2026-12-28)

## Scope, authorization, and status

This record covers one player-run joint TestMod A+B session, started after the
JSON-patch loading and console-output repairs recorded in the
[post-fix A-only rerun](2026-12-27-post-fix-testmod-a-only-rerun.md). The user
approved a cold startup, read-only `statstestb` diagnostics, and a real RB01
equip/unequip/re-equip cycle. They also approved the helper launch with the
joint archive below. No other scenario was authorized for this launch.

The user reported that the round showed no in-game visible anomalies and that
testing was complete. This is a player report about the round as a whole.
It is not an item-by-item confirmation of stats, healing, prayer timing, or
save behavior. The machine evidence below is telemetry and log extraction, not
a replacement for a player's gameplay observation. Automated tests are reported
separately from both.

**Outcome: a scoped runtime record, not a full #100 gameplay pass.** The joint
session exercised the public registrations, observed additive equip and
persistent-acquire callbacks on both mods' hosts, and recorded the expected
once-only conflict for B. Many of the planned gameplay scenarios remain
explicitly not observed in the coverage matrix. No further launch or profile
change is authorized by this record.

## Build and session identity

- Tested commits: `2af07aa6b8ed870f7709e0d09b1cae29abc9e81a` (harness repairs).
  The working tree also contained this record and the A-only record as
  documentation at capture time; neither changes a runtime assembly.
- Joint archive: `Blasphemous.Framework.Stats.TestModB` Release publish zip,
  139769 bytes, SHA-256
  `81CCDC0D35DC129F4CFB8BBDA657E84D5D53545AE8175AF33885245964F8BE07`.
  The helper deployed its four entries: TestMod A, TestMod B, the Stats
  assembly built with this fix, and the shared NewbieEltonLibs assembly. Items
  is supplied by the approved profile as version 0.2.0 and is not in the zip.
- The same build produced the separate A archive, 123066 bytes, SHA-256
  `FBB0780C2AD7453F3AF06774DEC0590ACB2E6CCC4CA45283DC9F739896640ABE`,
  and the production archive, 90235 bytes, SHA-256
  `B16ECE9228BC23F24666C48CD8D6B111C153A28A7241081DC6F0F5BEFF4066C7`.
  Production packages contain no verification mod. Release xUnit passed 446 of
  446 tests for the fixed source revision at build time. That automated result
  is separate from this gameplay record.
- Profile: the single approved profile (`渎神_mod测试_开发中mod`). No game
  assets, saves, or other profiles were edited by the assistant, and the Items
  repository was not changed.
- Helper session `7aa334e6837c4d62aa28df330411ef3d`, PID 17032, target TestModB.
  The helper recorded launch at 2026-12-28 12:33:37.378548 +08:00. Its snapshot
  was captured at 2026-12-28 12:46:06.138715 +08:00 as `complete`, with the game
  process exited. `stop_decision` was `not_requested` and `cleanup_state` was
  `pending`; the assistant did not stop, clean, or archive any other helper
  session. The approved profile was the only target of deployment.

## Frozen evidence and limitations

The runtime logs were frozen read-only before this record was written:

| Evidence | Size (bytes) | SHA-256 |
| --- | ---: | --- |
| BepInEx helper log | 182581 | `F6A6048E18A81B0C95436FA28956EAC23816F091E61BBEB20D456418BB94427C` |
| Unity player log mirror | 213309 | `0EABAABB56A8E2B3699E604A9B7F5105818466083628C075B58729990664C8F0` |
| Helper session manifest | 16610 | `E229FC0E5D6C45D51AD8B71312956F73A48405781401D3641F03B7752417A89E` |

The BepInEx snapshot ends in the middle of a probe record for instance 27's
shutdown disposal. The Unity mirror contains the complete shutdown wave. All
event counts below use complete parseable probe rows, and missing BepInEx tail
rows are never counted as absent callbacks. That this capture is truncated is
an evidence limitation; the logs are not described as error-free. Probe
`timestamp` values are game-process elapsed seconds, not wall-clock times.
Console commands have a verified input order and log line positions, but no
wall-clock timestamp of their own.

## Startup, registrations, and diagnostics

Both plugins reached their startup-ready markers. A logged its declared
external-consumer identity and B logged its distinct `external-test-consumer-B`
identity, dependency on A, and declared load order after A's plugin. Stats
initialized both hosts; these are two separate owners and plugin identities,
not two registrations made by A.

Stats logged A's JSON inventory patch as registered. The following TestMod check
record reported `status=PREPARED` with a materialized file path present and
`registrationCallReturned=true`; Stats did not author that check record. No
repair-targeted PENDING state or old loader exception was observed in this
capture. The harness did not issue a JSON apply or revert during this round.

A's ten accepted public registrations each produced one factory instance at
startup. Four intentional negative probes were rejected with Stats-owned
warnings: lowercase item ID `rb01`, `OnPrayerUse` on a non-Prayer item, abstract
`Items.ModItemEffectOnEquip` from the Items 0.2.0 assembly, and a duplicate
owner/item/type registration of `EquipRB01Effect`. Each corresponding A
check showed `factoryInstancesDelta=0`, and no factory marker exists for those
four labels. These are expected validation diagnostics, not game failures.

B registered its additive effects through the same public API. Its accepted
equip callbacks were initialized alongside A's. B also attempted a competing
once-only RB01 acquire effect. Stats itself emitted the process-lifetime
conflict warning for owner `TestModB`, item `RB01`, trigger `OnAcquire`, type
`CompetingAcquireRB01OnceEffect`: A already held the once-only reservation with
its `AcquireRB01OnceEffect`; B's later registration was rejected and its
factory instance was discarded. That B instance had a Factory marker but no
Initialize, Apply, Remove, Update, or Dispose callback in either complete log
mirror. A later line in B's own diagnostics quotes the expected warning with a
`TestModB` owner prefix; it is an inspector quotation, not a second Stats
emission.

There were five Stats-attributable intentional warnings in this round: A's
four probes and B's competing once-only registration. No Stats-owned Error or
Exception was found. Unrelated startup errors remained in the baseline:
LevelFrameworkExtended reported an `Unexpected end of content while loading
JObject` at `Path 'additions'` for a `D03Z01S02.json`, and CustomBackgrounds
reported asset and null-reference problems including invalid animation import
for `StartupLogo`. Those errors are not dismissed as harmless; their root
cause and gameplay effect were not investigated here. The player reported no
in-game visible anomaly in this round.

## Console actions and bounded output

The captured console input order was:

| Order | Input | Observed role |
| ---: | --- | --- |
| 1 | `help` | Native CheatConsole command listing, not a Stats command. |
| 2 | `statstestb` | B harness help. |
| 3 | `statstestb status` | B host/plugin identity and counters. |
| 4 | `statstestb registrations` | B accepted and conflict registration context. |
| 5 | `statstestb conflict` | Inspector view of the competing once-only effect. |
| 6 | `statstestb additive` | First partial additive-coexistence signal. |
| 7 | `statstestb checks` | Detailed additive checks, kept in the log; projected summary on the console. |
| 8 | `health set 100` | Native command that changed health; not a Stats or TestMod mutation. |
| 9 | `statstestb conflict` | Repeated inspector view after gameplay callbacks. |
| 10 | `statstestb additive` | Repeated signal after gameplay callbacks. |

No `statstest` A command was entered. In particular the player did not use
the harness's prepare, equip, add, remove, trigger, rebuild, reload, or patch
actions to stage a scenario. The gameplay visits, native health command, and
save markers recorded in the log are real session activity, not controlled
harness scripts. Each bounded `statstestb` reply appeared in the BepInEx log,
with CheatConsole echoing displayed lines. The longest complete custom projected
reply line was 188 characters. Longer structured diagnostic details were
written to the TestMod B log entry rather than all being sent through the
fixed-size console renderer. The repair-targeted
`String too long for TextMeshGenerator` and `Mesh can not have more than
65000 vertices` errors from the earlier run were not present. Echo duplication
of bounded replies was observable and is not presented as a game or Stats
failure.

The first `additive` result was `1/3 PARTIAL_ADDITIVE_COEXISTENCE_MARKERS_OBSERVED`
(the persistent acquire pair had callbacks on both hosts, while the RB and PR
equip pairs did not yet have applies). The first `checks` detail reported the
same partial status. After the RB01 callbacks, `additive` reported `2/3` with
the same partial wording, and the later `conflict` still reported
`B_FACTORY_ONLY_DISCARD_ACCEPTED_ONCE_DISPOSED factoryDiscard=true
AIntact=false`. The details showed B competitor factory instances 1, none
initialized/applied/removed/disposed; A's accepted once type had two observed
instances from the two lifecycle waves. `AIntact=false` here is the inspector's
aggregate lifetime check over all observed instances of A's accepted role: one
of the two accepted once hosts had been disposed, so it is not a finding that
Stats lost A's accepted registration. A's current-wave host ID 23 was still
initialized, and the process-lifetime claim held against B. The inspector did
not label this a clean pass, and neither does this record.

## Machine callback telemetry

The following are actual public-contract callback notifications recorded by the
harness probes. The probe records the callback and its own counters; it does
not read a player's stat sheet, prove a visual effect, or turn a removal
notification into an ability/prayer invocation.

### Startup wave and lifecycle replacement

The first lifecycle wave was created around 15.0 seconds elapsed: A accepted
instances 01-10 and B additive instances 11-13 each produced Factory and then
Initialize. B's competing instance 14 produced only Factory. First-wave hosts
were initialized before the game loaded the session's existing New Game Plus
state; they did not acquire gameplay application callbacks before replacement.

During load work around 531.7 seconds, Stats/Items created a fresh second wave:
A instances 15-24 and B additive instances 25-27 produced fresh Factory and
Initialize markers. The old first-wave instances 01-13 were then disposed at
about 531.916-531.920 seconds. No ID from the first wave was reused. B's
rejected instance 14 had no lifecycle disposal because it was never initialized
as an effect host. This is direct runtime evidence of fresh host instances and
disposal of their predecessors during a load-driven replacement. It was not a
deliberately staged rebuild experiment, and the stale first-wave hosts have no
claim of exercising a gameplay effect before disposal.

### Second-wave callbacks, in log order

| Accepted probe (instance) | Observed callback sequence and final counters |
| --- | --- |
| A Equip RB01 (15) and B additive Equip RB01 (25) | Initialized at 531.705 and 531.709 respectively. Apply at 617.617; Remove at 632.153/632.154; Apply at 639.546; Remove then Apply again at 643.227; Remove then Apply again at 654.300/654.301; final Remove at 656.541/656.542. Each ended with initializes 1, applies 4, removes 4, updates 1344, disposes 1. |
| A Equip RE01 (18) | Initialized near 531.706. Apply at 531.851; Remove then Apply at 532.858; again at 643.226; again at 654.299. Final counters: initializes 1, applies 4, removes 3, updates 4210, disposes 1. |
| A Acquire Persistent RB01 (24) and B additive Acquire Persistent RB01 (27) | Both initialized near 531.708-531.709. Apply at 531.852; again at 532.858, 643.226, and 654.300 on the same instance. No Remove; final counters for each: initializes 1, applies 4, removes 0, updates 4210, disposes 1. |
| A Ability Healing zero (19) and positive (20) | Both initialized near 531.706-531.707. Applies 0. Remove notifications only, at 632.153/632.154, 643.227, 654.300, and 656.542. Updates 1299, disposes 1. These are removal notifications, not successful ability invocations. |
| A Equip PR01 (16), A Equip HE01 (17), and B additive Equip PR01 (26) | Initialized as accepted hosts, but Applies 0, Removes 0, Updates 0, disposes 1 through the complete Unity mirror. |
| A PrayerUse PR01 modified (21) and unmodified (22) | Initialized, but Applies 0, Removes 0, Updates 0, disposes 1. No prayer was cast by the approved actions, and no timing or duration-modifier result is claimed. |
| A Acquire once-only RB01 (23) | Initialized as an accepted host near 531.708; Updates 4210 and disposes 1, but Applies 0 and Removes 0 for its whole observed life. This is consistent with suppression but does not prove the Items flag value, exercise a deliberate reacquisition, or validate new-game reset. |

A's equip RB01 and B's additive equip RB01 initialized before their first
apply, stayed separate owners/instances, and received matching activation
notifications in the same log regions. The four RB01 applies do not mean four
staged player cycles: the paired Remove/Apply notifications at 643.227 and
654.300-654.301 occur in the level-change bursts alongside refresh callbacks
on the persistent hosts. Those bursts are distinguishable from the first plain
Apply at 617.617, the later plain Remove at 632.153/632.154, and the re-Apply
at 639.546. The player's round-level report is not used to assign intent or a
visual outcome to every transition.

Native lifecycle markers place the gameplay portion in this environment:
StatsHost recorded `LoadGame` at 531.872 seconds and `LevelLoaded` for
`MainMenu -> D08Z01S01` at 532.882. It later recorded `D08Z01S01 -> D01Z03S06`
at 643.239 and `D01Z03S06 -> D08Z01S01` at 654.316. The log also contains native
New Game Plus, save, and level markers. Instance IDs 18, 24, and 27 were
initialized once before those visits and retained their identity through the
logged level changes; their refresh callbacks coincide with the transitions.
This is machine support for host preservation over logged level changes, not a
player-confirmed audit of each room transition. No save file was read or
edited by the assistant, and exact save contents and all player UI choices
are not inferred from scene names.

At the end of the session, around 702.529-702.532 seconds, the Unity mirror
records disposal of every remaining second-wave accepted host 15-27. The
BepInEx snapshot contains twenty complete Dispose rows and the truncated start
of the remaining shutdown tail; the mirror supplies all twenty-six complete
dispose rows across both waves. The second-wave dispose counter is 1 for each
accepted host. B's rejected instance remains outside the initialized lifecycle.

## Coverage of the planned #100 scenarios

Expected behavior is taken from the approved requirements: accepted effects
initialize and receive real driver callbacks; unsupported registrations are
diagnosed without constructing a factory; independent additive effects coexist;
a competing once-only effect is rejected; and gameplay outcomes require actual
player observation. "Not observed" means this round supplies no valid evidence
for that row, not that the product failed.

| Planned scenario | Expected in an accepting run | What this round establishes | Status / limitation |
| --- | --- | --- | --- |
| 1. Accepted registration and structured diagnostics; rejected registration makes no factory | Accepted factories initialize; known invalid/duplicate cases are rejected with attributable diagnostics and no rejected instance | Both hosts initialized. A's ten factories include its intended set; four negatives had zero factory calls. Stats' own warning rejected B's competing once instance after Factory, which was never initialized or disposed as a host. Projected replies were bounded; full details stayed in the ModLog. | Runtime-log supported for registration/diagnostics. The conflict is intentional; this is not gameplay validation. |
| 2. Once-only versus persistent acquire, shared flag and persistence | Only persistent representations keep applying; once-only suppresses repeated acquisition and resets under the specified lifecycle | A23 once ended with applies 0; A24 and B27 persistent each applied four times on one instance. First-wave acquire hosts had no gameplay applies before disposal. | Partially instrumented, not established end-to-end. No deliberate reacquisition/new-game reset was run and the Items once flag was not read. No player-observed once/persistent gameplay result. |
| 3. Representative equip/unequip/re-equip for RB, PR, HE, RE, including RB01 | Real equip state changes notify the mounted independent effects; inactive families are not fabricated | A/B RB01 callbacks matched in time, A's RE01 equip refreshed through transitions, and RB01 ended with four applies/four removes on A15 and B25. PR and HE probes received no equip applies. A-only prior record had the analogous RB/RE callbacks with other families inactive. | Player-authorized RB01 cycle occurred and player reported no visible anomaly for the whole round. No item-specific stat/visual observation; PR/HE equip were not exercised. Not a full family or gameplay pass. |
| 4. Ability effects for zero and positive healing, real availability and duration | Successful real ability uses produce the callback with the right availability/duration behavior | A19/A20 received four Remove notifications each and no Apply. | Not observed. Remove notifications alone do not establish a use or healing result. |
| 5. Prayer-use effects with actual cast timing and duration modifier | A real cast invokes the PrayerUse effects with valid timing | A21/A22 remained at applies 0 with no updates; no player report about a cast. | Not observed. No claim about trigger timing, Prayer EffectTime, or modifier behavior. |
| 6. Mount before natural add/equip on an already-owned/equipped save | Registration occurs early enough that the effect is mounted before the driver's natural activation for owned/equipped state | A host had to initialize before its later equip/persistent applies. The second wave was initialized during load work shortly before the logged LoadGame/LevelLoaded markers; no restart-after-upgrade or already-equipped inventory audit was staged. | Not established as a complete player scenario. There is evidence of initialization preceding later callbacks, but no inventory/save inspection proving every pre-owned state was correctly covered. |
| 7. Repeated triggers on the same host instance | Callback repeats without creating a new effect instance | A15/B25 repeatedly applied, A18 refreshed, and A24/B27 persistent acquire applied four times each while keeping one instance ID. | Runtime-log supported for these observed callbacks. Not a player item-by-item gameplay result and not evidence for unobserved triggers. |
| 8. Dispose old host and create a fresh instance after a real rebuild | Old instance is disposed and a new ID is initialized for later activity | The accepted first-wave hosts of both mods were disposed during load work after fresh IDs 15-27 initialized; first-wave IDs never reappeared in second-wave activity. Final exit disposed remaining instances. | Runtime-log supported for load-triggered replacement and fresh identity. Not a deliberately forced rebuild; no first-wave gameplay effect before disposal and no player visual verification of the replacement. |
| 9. Preserve the host across an ordinary scene transition | Live host identity survives a normal environment change without being torn down as a rebuild | A18, A24, and B27 initialized before the logged D08 -> D01 -> D08 level visits and retained their IDs/counters through them. Other accepted instances also survived to final shutdown. | Runtime-log supported for identity across logged level changes. The player did not provide per-transition observations; this is not proof of all ordinary scene types or of visual preservation. |
| 10. Save reload and new game, including the shared once flag | Reload/new-game lifecycle produces the specified fresh hosts and persistence/reset outcomes, verified without stale references | One in-process LoadGame into existing New Game Plus caused the observed replacement wave. No second in-process save reload, no deliberate new-game start after effects were active, and no once-flag readout. Native save markers exist but file contents were not inspected. | Not fully observed. Startup-after-load and ordinary visits are insufficient for full save/new-game reset behavior. |
| 11. Apply/revert a JSON patch on the same item with an external host and instance intact | JSON state returns to baseline while tracked external hosts are excluded from export/deletion and retain correct identity | Startup recorded A's patch registered/PREPARED with registration returning. No JSON apply, revert, snapshot, or deletion command was issued in this round. | Not observed at runtime. JSON exclusion remains a code and automated-test result, not a gameplay claim for this round. |
| 12. B additive coexistence and B's competing once rejection with A's accepted effect intact | B's independent effects coexist; Stats rejects only the incompatible once registration; A's accepted effect remains usable/visible | Both RB equip hosts applied in step; both persistent acquire hosts applied repeatedly. B's once competitor never initialized, while A's accepted role initialized in both waves and its current-wave host ID 23 stayed live until shutdown. B's inspector ended at partial 2/3 and intact=false on its aggregate lifetime check because the prior-wave accepted host had been disposed. | Partially supported at the public callback level. B's additive effects are active in logs and the one conflict is isolated. No player-observed result distinguishing A from B, no tested visual outcome for either mod, and A once-only suppression was not re-triggered. Not a full gameplay pass. |

## Interpretation and remaining gate

The round materially advances verification beyond the A-only record: both real
mod owners were initialized through the public registration API in one approved
profile; the bounded-diagnostic repair held during actual console use; the
expected competing once-only warning came from Stats with zero lifecycle on
B's discarded host; and the RB equip pair and persistent acquire pair generated
pristine same-instance callback telemetry alongside genuine load, visit, save,
and exit activity. The player reported no visible in-game anomaly for the round.

It does not complete every scenario or turn automated tests into player
evidence. Ability use, prayer timing, the full family matrix, deliberate
new-game/reload reset, JSON apply/revert, and item-specific visible gameplay
results remain without affirmative runtime observation. Those are evidence
limits, not reported product failures. The narrow launch approval is exhausted;
no additional run may be started from this record without a new, explicit
player decision on scope and launch.
