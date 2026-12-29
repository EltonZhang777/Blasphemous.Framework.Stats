# TestMod B coexistence harness implementation record (2026-12-26)

## Status and evidence boundary

**Implementation and automated checks are present; player-run runtime verification has not been attempted.**

No game launch, profile deployment, save operation, console execution in game, or gameplay observation was performed for this record. The build, xUnit, metadata, archive, and formatting results below establish only the compiled authoring surface, pure evaluation of synthetic probe ledgers, and generated package contents. They are not BepInEx loading, ModdingAPI service registration, live Stats acceptance or rejection, Items hosting, player-visible coexistence, or a gameplay pass.

The [2026-12-25 startup smoke record](2026-12-25-test-mod-startup-smoke.md) remains historical evidence only for the earlier empty TestMod A probe. It is not evidence for A's expanded harness or for B. A's implementation and automated scope remain in the [TestMod A harness record](2026-12-26-testmod-a-external-effect-harness.md). The planned cross-mod runtime observations are in the [TestMod A/B player-run plan](2026-12-26-testmod-a-b-player-run-plan.md).

## Second external consumer

`Blasphemous.Framework.Stats.TestModB` is an independent opt-in `net35` SDK project and assembly. Its `Main : BaseUnityPlugin` declares `[BepInPlugin("Blasphemous.Framework.Stats.TestModB", "Stats Framework Test Mod B", "0.1.0")]`, the ModdingAPI `3.0.1` dependency, and `[BepInDependency("Blasphemous.Framework.Stats.TestMod", "0.1.0")]` for load order after A. Its own `TestModB : BlasMod` passes B's identity, display name, author `NewbieElton`, and version `0.1.0` to ModdingAPI. `OnRegisterServices` uses B's own provider and mod instance; probe owner IDs come from that same B instance. B does not register as A.

B is an ordinary external author against the public API only:

- The project references the public Stats `RegisterVanillaItemEffect<TEffect>` extension and public Items `0.2.0` effect bases `ModItemEffectOnEquip` and `ModItemEffectOnAcquire`. Items is compile-only (`PrivateAssets="all"`, `ExcludeAssets="runtime"`).
- The project reference to TestMod A supplies only the shared read-only probe helpers and build ordering. B calls A's public `EffectProbe` external-author constructor, reads `ProbeJournal.Shared` through public `ProbeLedger`/`ProbeInspector` surfaces, and uses no A registration method, A concrete effect, `InternalsVisibleTo`, reflection lookup, or Stats/Items internal API.
- B records its own registration attempts and factory-instance deltas for observability only. A void return, an exception, or a factory observation is not treated as proof that Stats accepted or rejected a registration.

## B-owned effects and probes

Every B effect below is B's own internal sealed concrete class. It forwards author lifecycle callbacks to its public `EffectProbe`; it does not write stats, inventory, flags, saves, or registries.

| B concrete effect | Public Items base | Item and trigger | `ActivateOnce` | B probe | A peer probe | Purpose |
| --- | --- | --- | --- | --- | --- | --- |
| `AdditiveEquipRB01Effect` | `ModItemEffectOnEquip` | `RB01`, `OnEquip` | n/a | `B.Additive.Equip.RB01` | `A.Equip.RB01` | Additive candidate on the same item/trigger as A's distinct type |
| `AdditiveEquipPR01Effect` | `ModItemEffectOnEquip` | `PR01`, `OnEquip` | n/a | `B.Additive.Equip.PR01` | `A.Equip.PR01` | Second additive equip candidate on a shared item |
| `AdditiveAcquireRB01PersistentEffect` | `ModItemEffectOnAcquire` | `RB01`, `OnAcquire` | `false` | `B.Additive.Acquire.RB01.Persistent` | `A.Acquire.RB01.Persistent` | Additive persistent acquire candidate on RB01 |
| `CompetingAcquireRB01OnceEffect` | `ModItemEffectOnAcquire` | `RB01`, `OnAcquire` | `true` | `B.Conflict.Acquire.RB01.Once` | `A.Acquire.RB01.Once` | Deliberate competing once-only claim against A's accepted once-only acquisition effect |

Each probe is emitted under B's own owner ID and distinct label. The additive candidates are intended to coexist with A's separate declared types and callbacks. The competing class requests Stats' once-only claim on RB01; under the Stats contract the expected host outcome is rejection of the later claim with B's factory instance discarded and A's existing claim untouched. That outcome is a planned runtime expectation, not an observed result in this record.

`TestModBExpectedDiagnostic.BuildOnceOnlyConflict` composes the expected external diagnostic from B's compiled type identity and A's owning identity. It names B as rejected owner/type, RB01/`OnAcquire`, A as existing claimant with its accepted type, and factory discard. B only carries and prints that text as an explicitly labelled expectation. The actual `[Stats][VanillaItemEffect] Rejected:` line must be observed in the external BepInEx log, separate from B's registration marker that quotes the expectation.

## Structured checks and markers

`TestModBCommand` is the test-only `statstestb` `AutoModCommand` with `status`, `registrations`, `additive`, `conflict`, and `checks`. Its output is written through console and ModLog and carries a test-only marker classification. `status` states identity and evidence limits; `registrations` reports public-call/factory signals and the expected conflict diagnostic without calling them acceptance or rejection proof.

The public verification surface contains only `CoexistenceInspector`, `CoexistencePairObservation`, and `ConflictCoexistenceObservation`. The inspector is pure and read-only over a caller-supplied ledger's public probe snapshots and ledger-ordered event stream:

- `InspectAdditive` matches exact owner, probe label, item ID, and trigger for each side. It reads public snapshot counters for reporting and independently reads the ordered `ProbeEvent` sequence through `ProbeInspector.EventsFor`, tracking initialized instance IDs within that exact match. A side qualifies only when an `Initialize` event is followed later in ledger order by at least one `ApplyEffect` event on the same instance. It emits `[StatsBCoexistence] check=additive` and reports `BOTH_MODS_APPLY_MARKERS_OBSERVED` only when both sides have that ordered same-instance pair. Equal positive Initialize and ApplyEffect counts alone never qualify: ApplyEffect before Initialize (even with both counters positive), apply-only, initialize-only, and Initialize/ApplyEffect split across different instances are not coexistence. If neither side qualifies and at least one matched ApplyEffect event lacked an earlier Initialize for its own instance, the status is `APPLY_BEFORE_INITIALIZE_MARKERS_UNORDERED`; if one side qualifies, the status names only the other side still pending. A later qualifying pair on an instance still qualifies even if that instance also had an earlier unordered apply, and a historical qualifying pair remains observed after Dispose. `statstestb additive` summarizes all three candidate pairs and labels the output as author-callback signals only.
- `InspectConflict` matches B's competitor probe and A's once-only peer probe exactly. `CompetitorOnlyFactoryDiscarded` is a signal, not rejection proof: exactly one B competitor instance exists and every Initialize/ApplyEffect/RemoveEffect/Update/Dispose count is zero, as expected when a factory was called but no accepted host ran it. Any competitor lifecycle marker is reported as unexpected. `AcceptedOnceIntactObserved` means at least one A peer instance reported `Initialize` and no matching A peer reported `Dispose`; it is not proof Stats preserved acceptance or player-visible behavior. `statstestb conflict` emits the structured counts, prints the expected external diagnostic, and explicitly points to the external log.
- Both observation objects expose detached counters (and additive ordered-qualification flags, never live ledger access). `ToLogLine` emits stable `[StatsBCoexistence]` fields including status and counts; the additive form also states `ordering="initialize-before-applyeffect-same-instance"` and the boundary `author-callback-markers-only-not-gameplay-pass`, while the conflict form labels diagnostic visibility as external-log-only and not proven by probes.

The inspector never treats a probe marker as a replacement for the external Stats diagnostic or player observation. A real acceptance/rejection conclusion and any visible cross-mod outcome remain runtime work.

## Packaging

The solution includes B after A and Stats. B imports the shared target-project path property, validates it, and packages after `Build`. `PackageVerificationModB` collects B's own output plus `GetTargetPath` outputs of its TestMod A and Stats project references, and the resolved `Blasphemous.NewbieEltonLibs` from that build's reference copy-local paths. It stages only `plugins/` and writes the joint opt-in archive at `Blasphemous.Framework.Stats.TestModB/publish/Blasphemous.Framework.Stats.TestModB.zip`.

The joint archive is the single install input for both external consumers. A's separate archive remains the three-entry A-only verification archive. Production packaging was not edited and contains no TestMod entry or reference. Items `0.2.0` is not present in the joint archive or its staging directory.

## Automated and static checks

These results are from the uncommitted #98 working tree at base commit `a25a6abaee8737fb876524d9756b998e528a686b`, Windows, .NET SDK 10.0.401:

- `dotnet test Blasphemous.Framework.Stats.sln -c Release --no-restore --nologo -v:minimal` built Stats, TestMod A, TestMod B, both verification archives, and the test project, then passed **433 tests, 0 failed, 0 skipped**. This includes **39 TestMod B cases** (7 metadata/project/archive facts plus 32 pure inspector facts and theory rows). The focused `FullyQualifiedName~TestModB` run also passed 39/39. Compilation reported only the pre-existing `xUnit2017` warning in `ItemPatchLifecycleScenarioTests.cs`; no new or TestMod warning was reported.
- The pure inspector tests construct synthetic ledgers with A's public test probe and assert exact matching, ledger-ordered per-instance Initialize-before-ApplyEffect qualification, non-qualification when both counters are positive but ApplyEffect preceded Initialize, the unordered-marker failure status, split-instance non-pairing, initialize-only/apply-only pending states, a later qualifying pair after an earlier unordered apply, historical markers after Dispose, one-sided pending states, multiple accepted instances, and every B competitor lifecycle counter as unexpected. They establish evaluator behavior on synthetic data only; they do not execute the console command, a plugin, or a host.
- The metadata/project/archive tests assert separate assembly identity/version/runtime/dependencies and no `InternalsVisibleTo`; own BepIn plugin attributes and ModdingAPI/TestMod A dependency declarations; own `BlasMod` construction and internal command/effects; public exports only the three verification types; all four concrete bases and literal `ActivateOnce` values; the expected conflict diagnostic's owner/type text; compiled IL references only public Stats `RegisterVanillaItemEffect`, public Items bases, and the allow-listed A probe helpers; B is not in production code; the `net35` compile-only B project and its ordered project references; and exact ZIP members and byte equality with built assemblies.
- `dotnet build Blasphemous.Framework.Stats.TestModB/Blasphemous.Framework.Stats.TestModB.csproj -c Release --no-restore --nologo -v:minimal -p:GenerateDocumentationFile=true` reported 0 warnings and 0 errors. The generated XML was inspected for the exported verification surface; XML output remains disabled in the opt-in project. This is documentation/static analysis, not runtime execution.
- `dotnet format whitespace Blasphemous.Framework.Stats.sln --verify-no-changes --no-restore` exited 0. The focused `dotnet format style --verify-no-changes --no-restore --include <new C# files>` check exited 0. No formatting command was allowed to edit the tree.
- `scripts/check-crlf.ps1` confirmed all tracked C# files use CRLF. All 16 new C# files were separately byte/encoding-checked as UTF-8 without BOM, CRLF only, with final CRLF and no trailing whitespace; the changed solution retains its original UTF-8 BOM and CRLF. `git diff --check` reported no whitespace errors. New Markdown files are UTF-8 without BOM and CRLF.

### Final Release artifacts observed

SHA-256 values below are for this exact test run; they are observations, not stable release checksums. A later rebuild may produce different assembly MVIDs or ZIP metadata even from unchanged source. The hashes in the earlier #97 record describe that earlier build. Archive-entry hashes are over uncompressed entry bytes; the archive hash is over the ZIP container.

| Artifact | Bytes | SHA-256 |
| --- | ---: | --- |
| Production `publish/StatsFramework.zip` | 90229 | `3feb64c2079332af5459276c0aba8fcd6f17a85d5683e1bc6bc74576b513f88b` |
| Separate A archive `Blasphemous.Framework.Stats.TestMod/publish/Blasphemous.Framework.Stats.TestMod.zip` | 120719 | `a910ad81c3ae2fddf8786b5424a6c3339ac879fb920aadd9ba3835e38b8a20b1` |
| Joint B archive `Blasphemous.Framework.Stats.TestModB/publish/Blasphemous.Framework.Stats.TestModB.zip` | 135832 | `7e380a104ea1abbd6bf3a2a7646a9e7b281091ba928a1ea39a451feac0d5e658` |
| Built `Blasphemous.Framework.Stats/bin/Release/StatsFramework.dll` | 149504 | `a5884c46c8bae15b06f90e986b34b0cf6af573eff4ff0de93fdc506d1db1ddfd` |
| Built `Blasphemous.Framework.Stats.TestMod/bin/Release/Blasphemous.Framework.Stats.TestMod.dll` | 94720 | `df472093d8ccc3795c807ccba64457135bc97a3e974a68d5eaa44dac82f9c5cd` |
| Built `Blasphemous.Framework.Stats.TestModB/bin/Release/Blasphemous.Framework.Stats.TestModB.dll` | 44544 | `0ffc75af0311fd85c16852b96b44f2cab9bf05d79d7020f61d8c8d60a67e17f6` |
| Resolved `Blasphemous.Framework.Stats.TestModB/bin/Release/Blasphemous.NewbieEltonLibs.dll` | 65536 | `79f362ea4dd2402c99f06401cf80c800985e90e5eba46f22bb709f27ae7c2761` |

The joint B archive contains exactly these four non-empty entries, with no Items, game/host dependency, documentation, PDB, or data files. A and the same-build Stats are the shared outputs used by A's archive and production Stats by the same build:

| Joint archive entry | Bytes | Uncompressed SHA-256 |
| --- | ---: | --- |
| `plugins/Blasphemous.Framework.Stats.TestMod.dll` | 94720 | `df472093d8ccc3795c807ccba64457135bc97a3e974a68d5eaa44dac82f9c5cd` |
| `plugins/Blasphemous.Framework.Stats.TestModB.dll` | 44544 | `0ffc75af0311fd85c16852b96b44f2cab9bf05d79d7020f61d8c8d60a67e17f6` |
| `plugins/Blasphemous.NewbieEltonLibs.dll` | 65536 | `79f362ea4dd2402c99f06401cf80c800985e90e5eba46f22bb709f27ae7c2761` |
| `plugins/StatsFramework.dll` | 149504 | `a5884c46c8bae15b06f90e986b34b0cf6af573eff4ff0de93fdc506d1db1ddfd` |

The separate A archive still contains exactly `plugins/Blasphemous.Framework.Stats.TestMod.dll`, `plugins/Blasphemous.NewbieEltonLibs.dll`, and `plugins/StatsFramework.dll` with the same three bytes/hashes above, and no B entry or B identity string.

The production archive still contains exactly its original six entries: `data/Stats Framework/test_patch_enemy.json` (555 bytes, `02359279b346ebbd8b7db6690328bab7911b4468e3034e0260a94a8cf91f9a5a`), `test_patch_items.json` (2281, `975142106b4c4529c82666738f31019e50e35e1e6057c57408a3037f0da4feb0`), `test_patch_penitent.json` (283, `92c015c56aa358111457154ca71e9953ad8afbf08d7658602864f5acea352908`), `test_patch_prayer.json` (10525, `031f473809d198edcd4ec4c1013124f0acd2866cd8d89faa2c9738cc3117e58c`), `plugins/Blasphemous.NewbieEltonLibs.dll`, and `plugins/StatsFramework.dll` at the shared hashes above. TestMod A and B assemblies and names are absent. Production/A source and packaging definitions were not changed; the rebuilt production bytes are not claimed to equal the historical #97 binary hash.

## Current conclusion

The authored B project, public-only composition, structured probe/check behavior under pure tests, and generated archives are implemented. All runtime rows remain pending, including actual plugin loading order, acceptance of additive registrations, suppression of B's competing once-only lifecycle, emission and absence criteria for the external conflict diagnostic, and preservation/eventual player-visible behavior of A's accepted effect. No row in this record is a gameplay pass.
