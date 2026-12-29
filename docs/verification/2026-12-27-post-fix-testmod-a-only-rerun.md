# Post-fix TestMod A-only runtime observation record (2026-12-27)

## Result and scope

**Partially observed, not a TestMod A gameplay pass, not a joint A+B run, and not a #100 or root completion record.** One player-approved, post-fix launch of the separate TestMod A archive was captured through the modding helper. The player reported that the game still ran normally and that the equipment interface looked normal. The same report explicitly said the player had not specifically tested the effects after equipping or removing equipment. The player then confirmed closing the game process.

This was a fix-specific recheck of the runtime verification harness after commit `2af07aa6b8ed870f7709e0d09b1cae29abc9e81a` (`fix(test-mod): repair runtime verification harness`). The evidence here is limited to that A-only session. TestMod B was not deployed, and no load, registration, callback, save, or gameplay claim is made for B from this run. No production behavior, game asset, Items source, or test-mod source was changed during this evidence review.

Evidence classes are kept separate:

- **Player observation:** the player's reported overall stability and equipment-interface appearance, and the player's explicit statement that targeted equip-effect validation was not performed.
- **Runtime machine evidence:** markers and diagnostics in the captured BepInEx and Unity logs. These show that particular code paths emitted particular lines; they do not turn the player's general stability report into item-by-item gameplay validation.
- **Automated evidence:** the Release build and xUnit result already recorded for the tested commit. They were not rerun by launching the game and are not gameplay proof.

## Identity, approval, and evidence custody

- Tested repository commit: `2af07aa6b8ed870f7709e0d09b1cae29abc9e81a`, pushed to the integration branch `issue-89-vanilla-item-mod-effects` and verified through the GitHub API as matching the remote. The integration worktree was clean at that commit before the run; this verification record is a later documentation-only addition.
- Deployment: only the separately built TestMod A verification archive, using the helper and the previously approved test profile. The user explicitly approved this A-only rerun and confirmed the test profile was available. The visited profile is the configured test profile already used for this root; no other task's profile or session was modified by the assistant.
- Built archive identity: `Blasphemous.Framework.Stats.TestMod/publish/Blasphemous.Framework.Stats.TestMod.zip`, 123066 bytes, SHA-256 `FBB0780C2AD7453F3AF06774DEC0590ACB2E6CCC4CA45283DC9F739896640ABE`. It contains the fixed TestMod A DLL, the same-build Stats DLL, and the shared NewbieEltonLibs DLL, and does not bundle Items `0.2.0`; the approved profile supplies Items at runtime.
- Automated build provenance for that archive: Release tests passed 446 of 446 at build time, with the archive rebuilt from `2af07aa`. These figures are automated build evidence only. The runtime deployment was hash-checked against the built archive before launch.
- Runtime session: helper session `e783e72e92424e25829f30b259706189`, process ID `26776`, startup classification `mod_loaded`. The assistant launched only this approved run and did not start another game process afterward.
- Custody: the user stated that they had closed the current test process. A process check found no running Blasphemous process. Helper `snapshot e783e72e92424e25829f30b259706189` then returned `Snapshot state: complete`, process `exited`, with `stop_decision: not_requested`; neither an ordinary-stop command nor a force stop was issued by the assistant. Snapshot capture time was `2026-12-27T19:25:23.104373+08:00`.
- Frozen captures retained outside the repository by the evidence review:

| Capture | Bytes | SHA-256 |
| --- | ---: | --- |
| BepInEx snapshot (`bepinex.log`) | 144386 | `016F0E296CABE614413042B7F51DB314D0DF7CEF7E695C778BFEBF9E6A6ACD4D` |
| Unity snapshot (`unity.log`) | 163045 | `8A4FE78140B8FD9A4EE59739B03F5C86B2AAD318EA61A9A22ABDF1B0B88FF12B` |

The raw captures contain host/user-specific paths and unrelated mod output, so this committed record summarizes them rather than vendoring them. Hashes bind the quotations and counts below to those exact snapshots. Relative timestamps are process-log timestamps, not stopwatch measurements by the player.

## Direct player report

After entering the requested read-only console commands, the player reported that:

- the commands had been entered as requested and their results could be inspected in the log;
- the game was still running normally;
- the equipment interface appeared normal;
- they had **not specifically tested what happened after equipping or removing equipment**;
- the current test process had been closed by the player.

There was no screenshot, video, measured statistic, timed duration comparison, or item-by-item player account. The report is direct evidence of the player's overall impression of stability and interface appearance during this run. It is not direct confirmation that the previously reported console text-overflow symptom was absent, although the bounded emissions below are relevant separate runtime evidence. Nor is it evidence that the player deliberately observed a particular item's equip effect.

## Runtime log evidence

### Startup registration and JSON patch boundary

- The BepInEx snapshot contains exactly one TestMod JSON startup record, with `[StatsCheck] scenario=jsonpatch action=startup-registration status=PREPARED`, the materialized test patch path, and `registrationCallReturned=true`. It contains zero `action=startup-registration status=PENDING` records.
- Stats itself logged `Registered custom stats patch: testmod_a_rb01_patch` before that record. The TestMod record labels the public registration return as unavailable as acceptance proof. Together these runtime lines support that the previously wrong JSON materialized-path read did not recur in this startup. They do not show that the patch was activated, reverted, changed a damage/stat value, or restored anything.
- The TestMod startup wave contains ten distinct accepted-probe factories and ten initializations for the same ten instance IDs, at approximately process time 14.57–14.98 seconds. The ten probe roles are RB01 equip, PR01 equip, HE01 equip, RE01 equip, RB01 zero-time ability, RB01 positive-time ability, PR01 modified-duration Prayer use, PR01 unmodified-duration Prayer use, RB01 once-only acquire, and RB01 persistent acquire.
- Four deliberate negative controls produced separate Stats-owned `[Warning:Stats Framework] [Stats][VanillaItemEffect] Rejected:` lines: a lowercase item ID, Prayer use on the RB01 bead, an abstract declared effect type, and a duplicate registration. The corresponding TestMod registration returns report `factoryInstancesDelta=0`; no Factory line exists for those four rejected probes. These are the expected intentional warnings, not evidence of a new failure.
- The runtime Stats warnings attributable to this A harness therefore total four, all deliberate rejection controls. No `[Error` line from Stats or TestMod was found in the captured BepInEx snapshot.

### Console command output and bounded projection

Seven CheatConsole input records were captured, in order:

```text
command
statstest
statstest status
statstest registrations
statstest scenarios
statstest probes
statstest events
```

No `prepare`, `equip`, `unequip`, `add`, `remove`, `check`, `statspatch`, or `statstestb` console input appears in this captured session.

- The changed TestMod command path emitted six distinct bounded signals: help, status, the registrations check, the scenario list, the probes summary, and the events summary. Each appears twice in the `[Message:Unknown mod] [CheatConsole Output]` echo class, giving twelve bounded echo records.
- Payload lengths after the 44-character logger prefix were 112, 117, 155, 168, 191, and 240 characters. The configured projection limit is 240 characters, and the longest signal visibly ends in `...` in both Unity console echo records.
- Long diagnostic detail stayed in TestMod-owned log lines rather than the console projection. `statstest events` replayed 67 already-recorded probe events plus four host markers into the log; this is intentional reporting by that read-only command, not 67 new runtime triggers.
- Neither frozen capture contains the targeted old exception signatures `ArgumentException`, `NullReferenceException`, `IndexOutOfRangeException`, `Unhandled exception`, `TextMesh`, `vertices`, or `too long` in a Stats/TestMod context.
- The duplicated signal echoes are recorded as a low-severity diagnostic-verbosity observation. They stay bounded and do not demonstrate a gameplay or UI failure. The filtered log list is not a screenshot of the console and cannot prove the exact visual appearance seen by the player.

### Host waves and transition observed by the log

- Startup IDs `000001..000010` were created and initialized at about 14.57–14.98 seconds and had no Apply marker in that first wave.
- A replacement wave IDs `000011..000020` was created and initialized at about 227.284–227.288 seconds. The earlier IDs `000001..000010` were disposed at about 227.494–227.498 seconds. The observed ordering is new-wave initialization followed by old-wave disposal, with distinct IDs. It is not described here as a strictly dispose-then-create rebuild.
- Native log text records the `Continue` path, mode changes, save slot `0`, `LoadGame`, and `LevelLoaded` from `MainMenu` to `D08Z01S01` (about 228.402 seconds). Native saving to slot `0` is also present. Exact player UI choices and save contents were not independently inspected. This is not a claimed ordinary gameplay-scene-to-scene transition, save reload, or new-game experiment.

### Probe callbacks emitted by the game process

Only the second-wave rows below carry live Apply/Update activity relevant to this run. Each ID was eventually disposed once during the observed exit sequence.

| Probe / instance | Log-supported callback summary | Evidence boundary |
| --- | --- | --- |
| `A.Equip.RE01`, `000014` | Initialized about 227.285 s; applied 227.417 s; removed and reapplied 228.377 s; updates included 231.773 s and 253.205 s; final disposal 309.997 s reported applies 2, removes 1, updates 2735, disposes 1. | Machine callbacks and duration only. The player did not report deliberately evaluating RE01's visible effect or any numeric player statistic. |
| `A.Equip.RB01`, `000011` | Applied 294.466 s; removed 294.648 s; reapplied 294.813 s; removed again 295.095 s; final disposal 309.999 s reported applies 2, removes 2, updates 28, disposes 1. | Same host ID was called on reapplication. The log does not identify the exact buttons. The player explicitly did not claim targeted validation of equip effects, so this is not recorded as a player-confirmed RB01 gameplay pass. |
| `A.Equip.PR01`, `000012`; `A.Equip.HE01`, `000013` | Initialized in the second wave; finally disposed at about 310.000–310.001 s with zero applies and zero updates between. | No runtime equip callback was observed for these probes in this session. |
| `A.Ability.Healing.Zero.RB01`, `000015`; `A.Ability.Healing.Positive.RB01`, `000016` | Initialized; RemoveEffect notifications arrived at about 294.65 and 295.10 s, with update telemetry reaching 28 by the second notification, but applies stayed zero throughout; both were finally disposed. | Notification-only removal is not an ability Apply. Neither zero-time nor positive-time ability behavior was actually exercised. |
| `A.Acquire.RB01.Once`, `000019` | Initialized; after the persistent acquire became active this same instance received updates but its applies stayed zero throughout; final disposal recorded updates 2735, applies 0, disposes 1. | Consistent with suppression in this one process, but no player read of `RB01_EFFECT`, deliberate reacquisition, save reload, or new game established the shared flag or persistence rule. Not a complete once-only pass. |
| `A.Acquire.RB01.Persistent`, `000020` | Applied at 227.417 s, reapplied at 228.378 s on the same host ID, updated through the session, and disposed at 310.000 s with applies 2, removes 0, updates 2735, disposes 1. | Supports reapplication/update on one live host across the observed load work. It does not establish that the player deliberately observed a persistent gameplay outcome. |

During the player-confirmed exit, host markers `ExitGame` at about 309.067 s, `LevelLoaded` from `D08Z01S01` to `MainMenu` at about 309.069 s, and `ModDispose` at about 310.002 s accompany the final disposal of the accepted probes at about 309.997–310.001 s. The final probe summaries combine startup plus runtime waves (two factories/initializations and one disposal for each accepted probe); they must not be mistaken for additional runtime triggers.

### Unrelated diagnostics retained as observed

The capture was not warning- or error-free. At startup it still contains the pre-existing non-Stats error `[Error :Level Framework Extended] Failed to load level edit file ... D03Z01S02.json: Newtonsoft.Json.JsonReaderException: Unexpected end of content while loading JObject. Path 'additions', line 1, position 16.` The source is another installed component, not Stats or TestMod. It was neither changed nor dismissed as harmless. Other general mod/game/console diagnostic text is outside this scoped runtime check. Intentional Stats rejection warnings and the duplicate bounded echo observation are described above.

## Disposition of the #100 scenario areas after this run

| Scenario area | Disposition from this A-only run |
| --- | --- |
| Accepted registrations and structured diagnostics, including rejected factories not invoked | Runtime-log-supported for one A startup: ten accepted-probe initialization signals and four deliberate Stats rejection warnings with no factory for the rejected probes. The player only reported overall normal running; this is not item-by-item gameplay validation. |
| Once-only versus persistent acquire, shared flag, persistence | Not passed. The persistent probe reapplied on one live host; the once probe had zero applies; the shared flag, normal reacquisition, save reload, and new-game behavior were not deliberately observed. |
| Equip, unequip, re-equip across representative RB, PR, HE, and RE | Not fully observed. Logs show RE01 and RB01 equip-related callbacks; PR01 and HE01 had no equip Apply. There was no targeted player outcome report or deliberate `statstest equip` preparation. The same-instance RB01 reapply signal is machine evidence only. |
| Real ability use and zero/positive duration behavior | Not observed. Both ability probes had zero applies; removal notifications alone do not qualify. |
| Real Prayer casting and modified versus unmodified duration | Not observed. Both Prayer-use probes had zero applies. |
| Premount on already-owned/equipped items before natural messages | Not established by a deliberate `statstest check premount`. The startup-to-load wave replacement is telemetry, not player confirmation of prior ownership/equipment. |
| Repeated triggers on the same active instance | Log-supported for RB01 equip reapply and persistent acquire reapply. Not a player-confirmed visible gameplay result. |
| Real rebuild: old disposal and fresh instance | Logs show the startup set disposed around load work and a distinct replacement wave. The exact player-initiated rebuild path was not deliberately established; do not overstate this row. |
| Preservation across an ordinary scene transition | Not observed. Only MainMenu-to-D08Z01S01 load and exit-to-MainMenu were logged. |
| Save reload and new game | Not deliberately performed for verification. Persistence and shared once-flag behavior remain unverified. |
| JSON patch apply/revert with external hosts intact | Not performed. Startup registration is log-supported; no activation, reversion, damage change, or restoration was observed. |
| Joint A+B additive coexistence and competing once-claim rejection | Not deployed and not observed in this session. Requires separate run approval and external A/B/Stats evidence. |
| Verification-harness runtime recheck | Runtime logs support JSON startup registration and bounded console projection without the targeted old error signatures. The player directly reported normal running and normal equipment UI; explicit visual confirmation of overflow absence and deliberate gameplay-effect validation were not provided. |

Unattempted rows are **not observed**, not failed merely because this narrow approved rerun did not exercise them. No row above is promoted from machine telemetry to a gameplay pass. #100 remains open, the joint A+B archive has not been exercised, and the final parallel review gate has not been started.
