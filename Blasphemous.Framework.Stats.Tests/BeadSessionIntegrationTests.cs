using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.Beads;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Beads;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Gameplay.GameControllers.Entities;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Drives the real process-wide <see cref="PatchSession"/> through its supported activation
    /// lifecycle, the public inventory data facade, and the public read-only observation. Game state
    /// is supplied only by mechanical fakes; these tests do not exercise Unity objects or the game.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class BeadSessionIntegrationTests
    {
        [Fact]
        public void SerializedExistingJsonShapeIsAdmittedByTheSessionAndChangesOnlyTheRuntimeContribution()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var legacyHost = new FakeItemPatchHost();
            legacyHost.AddTarget("RB06");
            using var current = new CurrentSessionScope(legacyHost, world);

            var original = new InventoryItemData("RB06")
            {
                effectAdditions =
                [
                    new ObjectEffect_StatValues
                    {
                        statType = EntityStats.StatsTypes.Strength,
                        value = 12.5f,
                        // Leave multiplier and the other game-native defaults omitted.
                    }
                ]
            };
            string json = Serialize(original);
            Assert.Contains("ObjectEffect_StatValues", json);
            InventoryItemData data = JsonConvert.DeserializeObject<InventoryItemData>(
                json, JsonSerializerSettingsFactory.CreateStatsPatchSettings())!;
            InventoryItemStatsPatch patch = CreateItemPatch("bead-in-json-lifecycle", data);
            current.Register(patch);

            Assert.True(current.Session.Activate(patch));

            BeadStatAttachmentRequest attach = Assert.Single(world.AttachRequests);
            Assert.Equal("bead:RB06", attach.Scope);
            Assert.Equal("RB06", attach.CanonicalItemId);
            Assert.Equal(12.5f, attach.Rule.Value);
            Assert.True(attach.Rule.ValueSpecified);
            Assert.False(attach.Rule.MultiplierSpecified);
            Assert.True(world.IsContributing("fake:1"));
            Assert.True(current.Session.IsApplied(patch));
            Assert.False(current.Session.GetApplier(data).IsApplied);
            Assert.Empty(legacyHost.Calls);
            Assert.Empty(legacyHost.Diagnostics);

            // The only public observation is read-only and reports both the declaration identity
            // resolved from the live target and its actual physical contribution.
            BeadRuntimeObservation observed = StatsPatchRegister.BeadObservation;
            BeadDeclarationObservation declaration = Observed(patch);
            Assert.Equal("RB06", declaration.DeclaredItemId);
            Assert.Equal("RB06", declaration.CanonicalItemId);
            Assert.Equal(patch.name, declaration.SourcePatchName);
            Assert.True(declaration.DeclaredActive);
            Assert.Equal(BeadLifecycleState.Effective, declaration.State);
            Assert.Equal(new[] { "bead:RB06" }, declaration.OwnedScopes);
            Assert.Equal(8, declaration.Rules[0].StatTypeValue);
            Assert.Equal("Strength", declaration.Rules[0].StatType);
            Assert.Equal("UnconditionalOnEquipStat", declaration.Rules[0].RuleKind);
            Assert.Equal(1f, declaration.Rules[0].Multiplier);
            BeadAttachmentObservation physical = Assert.Single(declaration.Attachments);
            Assert.True(physical.Present);
            Assert.True(physical.ContributionActive);
            Assert.Equal("RB06", Assert.Single(observed.Ownership).CanonicalItemId);
            Assert.Contains(observed.Receipts, x => x.Kind == BeadReceiptKind.AttachEffective && x.Generation == physical.Generation);
            Assert.Empty(observed.Diagnostics);

            // Applying again through the direct data method re-enters the same runtime decision and
            // does not add another ObjectEffect_Stat to the live bead.
            data.SetValueToAllTargets();
            current.Session.RunItemPass();
            Assert.Single(world.AttachRequests);
            Assert.Single(StatsPatchRegister.BeadObservation.Receipts, x => x.Kind == BeadReceiptKind.AttachEffective);
            Assert.Empty(legacyHost.Calls);

            Assert.True(current.Session.Deactivate(patch));
            Assert.Empty(StatsPatchRegister.BeadObservation.Ownership);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Observed(patch).State);
            Assert.False(world.IsContributing("fake:1"));
            Assert.True(world.IsPresent("fake:1"));
            Assert.Single(world.CleanupRequests);
            Assert.Empty(legacyHost.Calls);

            // The Destroy request is not completion. Only the observed physical removal settles it.
            world.CompleteDestroy("fake:1");
            current.Session.RunItemPass();
            Assert.Equal(BeadLifecycleState.Cleaned, Observed(patch).State);
            Assert.Contains(StatsPatchRegister.BeadObservation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);

            Assert.True(current.Session.Activate(patch));
            Assert.Equal(BeadLifecycleState.Effective, Observed(patch).State);
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.True(world.IsContributing("fake:2"));
            Assert.Empty(legacyHost.Calls);
        }

        [Fact]
        public void DirectInventoryDataMethodsAreRuntimeFacadeCommandsAndCannotBypassActivationOrOwnership()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB07", "instance-7");
            var legacyHost = new FakeItemPatchHost();
            legacyHost.AddTarget("RB07");
            using var current = new CurrentSessionScope(legacyHost, world);

            InventoryItemData data = StatData("RB07", 3.25f);
            InventoryItemStatsPatch patch = CreateItemPatch("bead-direct-facade-lifecycle", data);
            current.Register(patch);

            // Inactive declaration: the facade command is diagnosed and performs no write, including
            // no legacy applier fallback.
            data.SetValueToAllTargets();
            Assert.Empty(world.AttachRequests);
            Assert.Empty(world.CleanupRequests);
            Assert.DoesNotContain(StatsPatchRegister.BeadObservation.Declarations,
                x => x.SourcePatchName == patch.name && x.DeclaredItemId == data.itemId);
            Assert.Contains(StatsPatchRegister.BeadObservation.Diagnostics,
                x => x.Code == BeadIssueCodes.InactiveRequest && x.Phase == "facade.apply");
            Assert.Empty(legacyHost.Calls);

            current.Session.SetActive(patch, true);
            data.SetValueToAllTargets();
            Assert.Single(world.AttachRequests);
            Assert.True(world.IsContributing("fake:1"));
            Assert.Equal(BeadLifecycleState.Effective, Observed(patch).State);

            // SetValueTo and RevertValueTo validate the supplied Unity object and then delegate to
            // these same two facade commands. Their validation calls a native Unity operator, which
            // cannot run in an offline xUnit process; the all-targets entry points below exercise
            // the complete runtime path that the object-taking overloads reach after validation.
            data.SetValueToAllTargets();
            Assert.Single(world.AttachRequests);
            Assert.Equal(BeadLifecycleState.Effective, Observed(patch).State);

            // RevertValueToAllTargets also uses the facade: logical ownership and physical contribution end
            // immediately, while cleanup remains explicitly pending.
            data.RevertValueToAllTargets();
            Assert.Empty(StatsPatchRegister.BeadObservation.Ownership);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Observed(patch).State);
            Assert.False(world.IsContributing("fake:1"));
            Assert.True(world.IsPresent("fake:1"));
            Assert.Single(world.CleanupRequests);

            data.RevertValueToAllTargets();
            Assert.Single(world.CleanupRequests);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Observed(patch).State);
            Assert.Empty(legacyHost.Calls);

            world.CompleteDestroy("fake:1");
            Assert.True(current.Session.Deactivate(patch));
            Assert.Equal(BeadLifecycleState.Cleaned, Observed(patch).State);
            Assert.Single(StatsPatchRegister.BeadObservation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);

            data.SetValueToAllTargets();
            Assert.Single(world.AttachRequests);
            Assert.Equal(BeadLifecycleState.Cleaned, Observed(patch).State);
            Assert.Empty(legacyHost.Calls);

            // Reactivation rebuilds a fresh generation through the normal lifecycle, not through
            // the stale direct-method call above.
            Assert.True(current.Session.Activate(patch));
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.True(world.IsContributing("fake:2"));
            BeadDeclarationObservation reactivated = Observed(patch);
            Assert.Equal(BeadLifecycleState.Effective, reactivated.State);
            Assert.True(reactivated.Attachments.Single(x => x.State == BeadLifecycleState.Effective).Generation
                > reactivated.Attachments.Single(x => x.State == BeadLifecycleState.Cleaned).Generation);

            data.RevertValueToAllTargets();
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Observed(patch).State);
            Assert.Empty(legacyHost.Calls);
        }

        [Fact]
        public void FacadeRevertPersistsAcrossAutomaticReconciliationUntilExplicitApplyOrActivation()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB07", "instance-7");
            var legacyHost = new FakeItemPatchHost();
            legacyHost.AddTarget("RB07");
            using var current = new CurrentSessionScope(legacyHost, world);
            InventoryItemData data = StatData("RB07", 3.25f);
            InventoryItemStatsPatch patch = CreateItemPatch("bead-facade-durable-revert", data);
            current.Register(patch);
            Assert.True(current.Session.Activate(patch));
            Assert.True(world.IsContributing("fake:1"));

            // Revert revokes logical ownership now. The still-active patch must not silently attach
            // again on an ordinary automatic pass while cleanup is pending or after it is complete.
            data.RevertValueToAllTargets();
            Assert.Empty(StatsPatchRegister.BeadObservation.Ownership);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Observed(patch).State);
            current.Session.RunItemPass();
            current.Session.RunItemPass();
            Assert.Single(world.AttachRequests);
            Assert.Single(world.CleanupRequests);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Observed(patch).State);

            world.CompleteDestroy("fake:1");
            current.Session.RunItemPass();
            current.Session.RunItemPass();
            Assert.Equal(BeadLifecycleState.Cleaned, Observed(patch).State);
            Assert.Single(world.AttachRequests);
            Assert.Empty(StatsPatchRegister.BeadObservation.Ownership);
            Assert.True(current.Session.IsApplied(patch) == false);

            // The explicit direct apply is the facade command that requests the entry again. Its
            // first pass settles cleanup; the second admits and attaches a fresh generation.
            data.SetValueToAllTargets();
            Assert.Equal(2, world.AttachRequests.Count);
            BeadDeclarationObservation reapplied = Observed(patch);
            Assert.Equal(BeadLifecycleState.Effective, reapplied.State);
            Assert.True(reapplied.Attachments.Single(x => x.State == BeadLifecycleState.Effective).Generation
                > reapplied.Attachments.Single(x => x.State == BeadLifecycleState.Cleaned).Generation);

            // An explicit activation is also an apply request. Re-declaring the active patch clears
            // the durable revert only when the caller asks for activation again.
            data.RevertValueToAllTargets();
            world.CompleteDestroy("fake:2");
            current.Session.RunItemPass();
            Assert.Equal(BeadLifecycleState.Cleaned, Observed(patch).State);
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.True(current.Session.Activate(patch));
            Assert.Equal(3, world.AttachRequests.Count);
            Assert.Equal(BeadLifecycleState.Effective, Observed(patch).State);
            Assert.True(world.IsContributing("fake:3"));
            Assert.Equal(0, StatsPatchRegister.BeadObservation.Diagnostics.Count(x => x.Code == BeadIssueCodes.InactiveRequest));
            Assert.Empty(legacyHost.Calls);
            Assert.Empty(legacyHost.Diagnostics);
        }

        [Fact]
        public void DeactivationOutsideASafeBoundaryRevokesLogicalOwnershipNowAndDefersEveryWorldCall()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            using var current = new CurrentSessionScope(new FakeItemPatchHost(), world);
            InventoryItemStatsPatch patch = CreateItemPatch("bead-outside-scene-deactivate", StatData("RB06", 7f));
            current.Register(patch);
            Assert.True(current.Session.Activate(patch));
            Assert.True(world.IsContributing("fake:1"));

            current.Session.IsGameSceneLoaded = () => false;
            Assert.False(current.Session.Deactivate(patch));

            BeadDeclarationObservation revoked = Observed(patch);
            Assert.False(revoked.DeclaredActive);
            Assert.Empty(revoked.OwnedScopes);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, revoked.State);
            Assert.Empty(StatsPatchRegister.BeadObservation.Ownership);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Assert.Single(revoked.Attachments).State);
            Assert.Contains(StatsPatchRegister.BeadObservation.Diagnostics,
                x => x.Code == BeadIssueCodes.CleanupPending && x.DeclarationId == revoked.DeclarationId);
            // Physical evidence has not changed: the game object still exists and contributes.
            Assert.True(world.IsPresent("fake:1"));
            Assert.True(world.IsContributing("fake:1"));
            Assert.Empty(world.CleanupRequests);
            Assert.Empty(world.ObserveCleanupRequests);

            // The next explicitly safe game boundary is the first code allowed to ask the world
            // for cleanup. Queued destruction is still pending, not completed cleanup.
            current.Session.RunItemPass();
            Assert.Single(world.CleanupRequests);
            Assert.True(world.IsPresent("fake:1"));
            Assert.False(world.IsContributing("fake:1"));
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Observed(patch).State);

            world.CompleteDestroy("fake:1");
            current.Session.RunItemPass();
            BeadDeclarationObservation cleaned = Observed(patch);
            Assert.Equal(BeadLifecycleState.Cleaned, cleaned.State);
            Assert.Equal(BeadLifecycleState.Cleaned, Assert.Single(cleaned.Attachments).State);
            Assert.False(world.IsPresent("fake:1"));
            Assert.True(cleaned.Rules.Count > 0); // history remains observable after cleanup
        }

        [Fact]
        public void FacadeApplyOutsideASafeBoundaryMakesNoWorldCallsAndTheNextLoadedPassApplies()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            using var current = new CurrentSessionScope(new FakeItemPatchHost(), world);
            InventoryItemData data = StatData("RB06", 4f);
            InventoryItemStatsPatch patch = CreateItemPatch("bead-facade-deferred-apply", data);
            current.Register(patch);
            current.Session.IsGameSceneLoaded = () => false;

            Assert.False(current.Session.Activate(patch));
            data.SetValueToAllTargets();

            Assert.True(current.Session.IsActive(patch));
            Assert.False(current.Session.IsApplied(patch));
            Assert.Empty(world.ObservedIds);
            Assert.Empty(world.ObserveAttachmentTokens);
            Assert.Empty(world.ObserveCleanupRequests);
            Assert.Empty(world.AttachRequests);
            Assert.Empty(world.CleanupRequests);
            Assert.False(world.IsContributing("fake:1"));

            current.Session.IsGameSceneLoaded = () => true;
            current.Session.RunItemPass();
            Assert.Single(world.AttachRequests);
            Assert.True(world.IsContributing("fake:1"));
            Assert.Equal(BeadLifecycleState.Effective, Observed(patch).State);
        }

        [Fact]
        public void FacadeRevertOutsideASafeBoundaryDefersCleanupAndExplicitApplyOutsideClearsItsRevocation()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            using var current = new CurrentSessionScope(new FakeItemPatchHost(), world);
            InventoryItemData data = StatData("RB06", 5f);
            InventoryItemStatsPatch patch = CreateItemPatch("bead-facade-deferred-revert", data);
            current.Register(patch);
            Assert.True(current.Session.Activate(patch));
            Assert.True(world.IsContributing("fake:1"));
            int observedBeforeFacadeCommands = world.ObservedIds.Count;
            Assert.True(observedBeforeFacadeCommands > 0);

            current.Session.IsGameSceneLoaded = () => false;
            data.RevertValueToAllTargets();

            BeadDeclarationObservation revoked = Observed(patch);
            Assert.True(revoked.DeclaredActive);
            Assert.Empty(revoked.OwnedScopes);
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, revoked.State);
            Assert.Empty(StatsPatchRegister.BeadObservation.Ownership);
            Assert.Contains(StatsPatchRegister.BeadObservation.Diagnostics,
                x => x.Code == BeadIssueCodes.CleanupPending && x.Phase == "facade.revert"
                    && x.DeclarationId == revoked.DeclarationId);
            Assert.Contains(StatsPatchRegister.BeadObservation.Receipts,
                x => x.Kind == BeadReceiptKind.CleanupPending && x.Phase == "facade.revert");
            Assert.DoesNotContain(StatsPatchRegister.BeadObservation.Receipts, x => x.Kind == BeadReceiptKind.Cleaned);
            Assert.Empty(world.CleanupRequests);
            Assert.Empty(world.ObserveCleanupRequests);
            Assert.Equal(observedBeforeFacadeCommands, world.ObservedIds.Count);
            Assert.True(world.IsPresent("fake:1"));
            Assert.True(world.IsContributing("fake:1"));

            // An explicit apply outside the safe boundary clears only the durable logical revocation.
            // It still sends no world call and leaves the already-pending physical cleanup obligation
            // truthfully observable until a loaded pass can perform it.
            data.SetValueToAllTargets();
            Assert.Equal(observedBeforeFacadeCommands, world.ObservedIds.Count);
            Assert.Empty(world.ObserveAttachmentTokens);
            Assert.Empty(world.ObserveCleanupRequests);
            Assert.Single(world.AttachRequests);
            Assert.Empty(world.CleanupRequests);
            Assert.True(world.IsContributing("fake:1"));
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Observed(patch).State);

            // Entering a safe pass performs the deferred physical cleanup. Replacement still waits
            // for its confirmation, but the revocation was cleared so the later pass may reattach.
            current.Session.IsGameSceneLoaded = () => true;
            current.Session.RunItemPass();
            Assert.Single(world.CleanupRequests);
            Assert.False(world.IsContributing("fake:1"));
            Assert.True(world.IsPresent("fake:1"));
            Assert.Equal(BeadLifecycleState.RevokePendingCleanup, Observed(patch).State);
            Assert.Single(world.AttachRequests);

            world.CompleteDestroy("fake:1");
            current.Session.RunItemPass();
            Assert.Equal(2, world.AttachRequests.Count);
            Assert.Equal(BeadLifecycleState.Effective, Observed(patch).State);
            Assert.True(world.IsContributing("fake:2"));
        }

        [Fact]
        public void RejectedPrayerOnlyPayloadOnALiveBeadNeverReachesLegacyOrPrayerHitAggregation()
        {
            var world = new FakeBeadWorld();
            world.AddBead("RB06", "instance-1");
            var legacyHost = new FakeItemPatchHost();
            legacyHost.AddTarget("RB06");
            using var current = new CurrentSessionScope(legacyHost, world);

            var data = new InventoryItemData("RB06")
            {
                effectAdditions = [new PenitentMultishotEffectValues { beamsCount = 4, delayBetweenHitsSeconds = 0.2f }]
            };
            InventoryItemStatsPatch patch = CreateItemPatch("bead-prayer-only-rejected", data);
            current.Register(patch);

            Assert.True(current.Session.Activate(patch));

            BeadDeclarationObservation declaration = Observed(patch);
            Assert.Equal(BeadLifecycleState.Rejected, declaration.State);
            Assert.Empty(declaration.OwnedScopes);
            Assert.Empty(declaration.Rules);
            Assert.Contains(StatsPatchRegister.BeadObservation.Diagnostics,
                x => x.Code == BeadIssueCodes.UnsupportedRule && x.DeclarationId == declaration.DeclarationId && x.Phase == "normalization");
            Assert.Empty(world.AttachRequests);
            Assert.Empty(StatsPatchRegister.BeadObservation.Ownership);
            Assert.Empty(legacyHost.Calls);
            Assert.Empty(legacyHost.Diagnostics);
            Assert.False(current.Session.GetApplier(data).IsApplied);
            Assert.False(current.Session.IsApplied(patch));
            Assert.False(current.Session.PrayerSpec.PR07.IsActive());
            Assert.Null(current.Session.PrayerSpec.PR07BeamsCount);
        }

        private static InventoryItemData StatData(string id, float value)
        {
            return new InventoryItemData(id)
            {
                effectAdditions =
                [
                    new ObjectEffect_StatValues
                    {
                        effectType = ObjectEffect.EffectType.OnEquip,
                        effectMode = ObjectEffect_Stat.EffectMode.Bonus,
                        valueType = ObjectEffect_Stat.ValueType.Value,
                        statType = EntityStats.StatsTypes.Strength,
                        value = value,
                        multiplier = 1f,
                        useHitAsBaseValue = false
                    }
                ]
            };
        }

        // The process-wide session deliberately retains registrations from earlier tests. Select
        // this test's declaration rather than assuming that the runtime observes only one patch.
        private static BeadDeclarationObservation Observed(InventoryItemStatsPatch patch)
        {
            return Assert.Single(StatsPatchRegister.BeadObservation.Declarations,
                x => x.SourcePatchName == patch.name && x.DeclaredItemId == patch.statsPatches[0].itemId);
        }

        private static string Serialize(InventoryItemData data)
        {
            return JsonConvert.SerializeObject(data, Formatting.None, JsonSerializerSettingsFactory.CreateStatsPatchSettings());
        }

        private static InventoryItemStatsPatch CreateItemPatch(string name, InventoryItemData data)
        {
            return new InventoryItemStatsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data]
            };
        }

        /// <summary>
        /// Installs the mechanical ports on the process-wide session and restores every seam and
        /// deactivates every patch registered by the test, even when an assertion fails.
        /// </summary>
        private sealed class CurrentSessionScope : IDisposable
        {
            private readonly IItemPatchHost _originalHost;
            private readonly IBeadWorld _originalBeadHost;
            private readonly Func<bool> _originalSceneCheck;
            private readonly Action<string> _originalConflictReporter;
            private readonly List<BaseStatsPatch> _registered = new List<BaseStatsPatch>();

            internal PatchSession Session { get; }

            internal CurrentSessionScope(IItemPatchHost host, IBeadWorld world)
            {
                Session = PatchSession.Current;
                _originalHost = Session.Host;
                _originalBeadHost = Session.BeadHost;
                _originalSceneCheck = Session.IsGameSceneLoaded;
                _originalConflictReporter = Session.ReportConflict;
                Session.Host = host;
                Session.BeadHost = world;
                Session.IsGameSceneLoaded = () => true;
                Session.ReportConflict = _ => { };
            }

            internal void Register(BaseStatsPatch patch)
            {
                Assert.True(Session.Register(patch), "The fixture patch name must be unique.");
                _registered.Add(patch);
            }

            public void Dispose()
            {
                foreach (BaseStatsPatch patch in _registered)
                    Session.SetActive(patch, false);
                Session.Host = _originalHost;
                Session.BeadHost = _originalBeadHost;
                Session.IsGameSceneLoaded = _originalSceneCheck;
                Session.ReportConflict = _originalConflictReporter;
            }
        }
    }
}
