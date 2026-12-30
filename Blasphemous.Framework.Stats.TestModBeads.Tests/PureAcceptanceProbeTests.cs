using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Blasphemous.Framework.Stats.TestModBeads.Core;
using Xunit;

namespace Blasphemous.Framework.Stats.TestModBeads.Tests;

/// <summary>
/// Offline tests of the exact pure probe/gate decisions linked into the adapter. These use data
/// objects only; no Unity object, game, plugin, or production runtime implementation is instantiated.
/// </summary>
public class PureAcceptanceProbeTests
{
    private const string DeclarationId = "declaration-177";
    private const string HelloSha256 = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824";
    private static readonly string[] ExpectedArchiveEntries =
    {
        "plugins/Blasphemous.Framework.Stats.TestModBeads.dll",
        "plugins/StatsFramework.dll",
        "plugins/Blasphemous.NewbieEltonLibs.dll",
    };

    private static NativeProbe Baseline()
    {
        return new NativeProbe { Available = true, Owned = true, Equipped = true, TotalComponents = 1, ActiveComponents = 1, StrengthFinal = 20f };
    }

    private static NativeProbe ActiveNative()
    {
        return new NativeProbe { Available = true, Owned = true, Equipped = true, TotalComponents = 2, ActiveComponents = 2, StrengthFinal = 32.5f };
    }

    private static ProbeRule Rule()
    {
        return new ProbeRule
        {
            RuleKind = "UnconditionalOnEquipStat",
            EffectTypeSpecified = true, EffectType = "OnEquip",
            UseHitAsBaseValueSpecified = true, UseHitAsBaseValue = false,
            EffectModeSpecified = true, EffectMode = "Bonus", EffectModeValue = 0,
            StatTypeSpecified = true, StatType = "Strength",
            ValueTypeSpecified = true, ValueType = "Value",
            ValueSpecified = true, Value = 12.5f,
            MultiplierSpecified = true, Multiplier = 1f
        };
    }

    private static ProbeAttachment Attachment(string state = "Effective", bool present = true, bool contribution = true)
    {
        return new ProbeAttachment { Scope = "bead:RB06", State = state, Present = present, ContributionActive = contribution };
    }

    private static ProbeObservation ActiveObservation()
    {
        ProbeObservation observation = new ProbeObservation
        {
            Declaration = new ProbeDeclaration
            {
                DeclarationId = DeclarationId, DeclaredActive = true, CanonicalItemId = "RB06", State = "Effective",
                OwnedScopes = new List<string> { "bead:RB06" },
                Rules = new List<ProbeRule> { Rule() },
                Attachments = new List<ProbeAttachment> { Attachment() }
            },
            Ownership = new List<ProbeOwnership>
            {
                new ProbeOwnership { Scope = "bead:RB06", OwnerDeclarationId = DeclarationId, CanonicalItemId = "RB06" }
            }
        };
        return observation;
    }

    private static ProbeObservation CleanedObservation()
    {
        return new ProbeObservation
        {
            Declaration = new ProbeDeclaration
            {
                DeclarationId = DeclarationId, DeclaredActive = true, CanonicalItemId = "RB06", State = "Cleaned",
                OwnedScopes = new List<string>(),
                Rules = new List<ProbeRule> { Rule() },
                Attachments = new List<ProbeAttachment> { Attachment("Cleaned", false, false) }
            },
            Ownership = new List<ProbeOwnership>()
        };
    }

    private static ProbeContext CurrentContext()
    {
        return new ProbeContext
        {
            SceneLoaded = true, Scene = "game-scene", SceneEpoch = 3, SaveEpoch = 4,
            PreparedScene = "game-scene", PreparedSceneEpoch = 3, PreparedSaveEpoch = 4
        };
    }

    [Fact]
    public void FloatAndBaseline_MatchOnlyWithinExplicitToleranceAndAllNativeFields()
    {
        NativeProbe baseline = Baseline();
        Assert.True(ProbeRules.MatchesBaseline(Baseline(), baseline));
        NativeProbe near = Baseline();
        near.StrengthFinal = 20.009f;
        Assert.True(ProbeRules.MatchesBaseline(near, baseline));
        near.StrengthFinal = 20.02f;
        Assert.False(ProbeRules.MatchesBaseline(near, baseline));
        Assert.False(ProbeRules.FloatMatches(1f, 1.011f));
        Assert.False(ProbeRules.MatchesBaseline(null, baseline));
        Assert.False(ProbeRules.MatchesBaseline(new NativeProbe { Available = false }, baseline));
        Assert.False(ProbeRules.MatchesBaseline(Baseline(), null));
        NativeProbe baselineNotOwned = Baseline(); baselineNotOwned.Owned = false;
        NativeProbe baselineNotEquipped = Baseline(); baselineNotEquipped.Equipped = false;
        Assert.False(ProbeRules.MatchesBaseline(baselineNotOwned, baselineNotOwned));
        Assert.False(ProbeRules.MatchesBaseline(baselineNotEquipped, baselineNotEquipped));

        NativeProbe ownedDrift = Baseline(); ownedDrift.Owned = false;
        NativeProbe equippedDrift = Baseline(); equippedDrift.Equipped = false;
        NativeProbe totalDrift = Baseline(); totalDrift.TotalComponents = 2;
        NativeProbe activeDrift = Baseline(); activeDrift.ActiveComponents = 2;
        Assert.False(ProbeRules.MatchesBaseline(ownedDrift, baseline));
        Assert.False(ProbeRules.MatchesBaseline(equippedDrift, baseline));
        Assert.False(ProbeRules.MatchesBaseline(totalDrift, baseline));
        Assert.False(ProbeRules.MatchesBaseline(activeDrift, baseline));
    }

    [Fact]
    public void ActiveNative_RequiresExactlyOneMoreActiveAndTotalComponentAndTheDelta()
    {
        NativeProbe baseline = Baseline();
        Assert.True(ProbeRules.MatchesActiveNative(ActiveNative(), baseline));
        NativeProbe ownedDrift = ActiveNative(); ownedDrift.Owned = false;
        NativeProbe equippedDrift = ActiveNative(); equippedDrift.Equipped = false;
        NativeProbe onlyActive = ActiveNative(); onlyActive.ActiveComponents = 1;
        NativeProbe onlyTotal = ActiveNative(); onlyTotal.TotalComponents = 1;
        NativeProbe tooActive = ActiveNative(); tooActive.ActiveComponents = 3;
        NativeProbe wrongStrength = ActiveNative(); wrongStrength.StrengthFinal = 32.52f;
        Assert.False(ProbeRules.MatchesActiveNative(ownedDrift, baseline));
        Assert.False(ProbeRules.MatchesActiveNative(equippedDrift, baseline));
        Assert.False(ProbeRules.MatchesActiveNative(onlyActive, baseline));
        Assert.False(ProbeRules.MatchesActiveNative(onlyTotal, baseline));
        Assert.False(ProbeRules.MatchesActiveNative(tooActive, baseline));
        Assert.False(ProbeRules.MatchesActiveNative(wrongStrength, baseline));
        Assert.False(ProbeRules.MatchesActiveNative(new NativeProbe { Available = false }, baseline));
        Assert.False(ProbeRules.MatchesActiveNative(ActiveNative(), null));
        Assert.False(ProbeRules.MatchesActiveNative(null, baseline));
        NativeProbe activeBaselineNotOwned = Baseline(); activeBaselineNotOwned.Owned = false;
        NativeProbe activeObservedNotOwned = ActiveNative(); activeObservedNotOwned.Owned = false;
        Assert.False(ProbeRules.MatchesActiveNative(activeObservedNotOwned, activeBaselineNotOwned));
        Assert.False(ProbeRules.CanMatchActive(CurrentContext(), ActiveObservation(), ActiveNative(), activeBaselineNotOwned));
    }

    [Fact]
    public void BaselineCurrency_RequiresLoadedExactSceneAndBothUnchangedEpochs()
    {
        Assert.True(ProbeRules.IsBaselineCurrent(CurrentContext()));
        ProbeContext unloaded = CurrentContext(); unloaded.SceneLoaded = false;
        ProbeContext otherScene = CurrentContext(); otherScene.Scene = "other-scene";
        ProbeContext caseChanged = CurrentContext(); caseChanged.Scene = "Game-Scene";
        ProbeContext sceneEpochChanged = CurrentContext(); sceneEpochChanged.SceneEpoch++;
        ProbeContext saveEpochChanged = CurrentContext(); saveEpochChanged.SaveEpoch++;
        ProbeContext preparedMissing = CurrentContext(); preparedMissing.PreparedScene = string.Empty;
        Assert.False(ProbeRules.IsBaselineCurrent(null));
        Assert.False(ProbeRules.IsBaselineCurrent(unloaded));
        Assert.False(ProbeRules.IsBaselineCurrent(otherScene));
        Assert.False(ProbeRules.IsBaselineCurrent(caseChanged));
        Assert.False(ProbeRules.IsBaselineCurrent(sceneEpochChanged));
        Assert.False(ProbeRules.IsBaselineCurrent(saveEpochChanged));
        Assert.False(ProbeRules.IsBaselineCurrent(preparedMissing));
    }

    [Fact]
    public void FinalMatchGuards_RequireCurrentLifecycleValidRuntimeAndNativeFacts()
    {
        NativeProbe baseline = Baseline();
        ProbeObservation active = ActiveObservation();
        ProbeObservation cleaned = CleanedObservation();
        Assert.True(ProbeRules.CanMatchActive(CurrentContext(), active, ActiveNative(), baseline));
        Assert.True(ProbeRules.CanMatchCleanup(CurrentContext(), cleaned, Baseline(), baseline));

        ProbeContext unloaded = CurrentContext(); unloaded.SceneLoaded = false;
        ProbeContext otherScene = CurrentContext(); otherScene.Scene = "other-scene";
        ProbeContext sceneEpochChanged = CurrentContext(); sceneEpochChanged.SceneEpoch++;
        ProbeContext saveEpochChanged = CurrentContext(); saveEpochChanged.SaveEpoch++;
        ProbeContext preparedMissing = CurrentContext(); preparedMissing.PreparedScene = string.Empty;
        foreach (ProbeContext stale in new[] { unloaded, otherScene, sceneEpochChanged, saveEpochChanged, preparedMissing, null! })
        {
            Assert.False(ProbeRules.CanMatchActive(stale, active, ActiveNative(), baseline));
            Assert.False(ProbeRules.CanMatchCleanup(stale, cleaned, Baseline(), baseline));
        }

        ProbeObservation activeResidue = ActiveObservation(); activeResidue.Declaration!.Attachments[0].Present = false;
        Assert.False(ProbeRules.CanMatchActive(CurrentContext(), activeResidue, ActiveNative(), baseline));
        Assert.False(ProbeRules.CanMatchActive(CurrentContext(), null, ActiveNative(), baseline));
        NativeProbe wrongActive = ActiveNative(); wrongActive.StrengthFinal = 32.52f;
        Assert.False(ProbeRules.CanMatchActive(CurrentContext(), active, wrongActive, baseline));
        Assert.False(ProbeRules.CanMatchActive(CurrentContext(), active, ActiveNative(), null));

        ProbeObservation cleanupResidue = CleanedObservation(); cleanupResidue.Declaration!.OwnedScopes.Add("bead:RB06");
        Assert.False(ProbeRules.CanMatchCleanup(CurrentContext(), cleanupResidue, Baseline(), baseline));
        Assert.False(ProbeRules.CanMatchCleanup(CurrentContext(), null, Baseline(), baseline));
        NativeProbe wrongCleanup = Baseline(); wrongCleanup.StrengthFinal = 20.02f;
        Assert.False(ProbeRules.CanMatchCleanup(CurrentContext(), cleaned, wrongCleanup, baseline));
        Assert.False(ProbeRules.CanMatchCleanup(CurrentContext(), cleaned, Baseline(), null));
    }

    [Fact]
    public void ActiveRuntime_AcceptsMatchingDeclarationAndCleanedHistory()
    {
        ProbeObservation observation = ActiveObservation();
        Assert.Null(ProbeRules.ActiveRuntimeIssue(observation));
        observation.Declaration!.Attachments.Add(Attachment("Cleaned", false, false));
        Assert.Null(ProbeRules.ActiveRuntimeIssue(observation));
        Assert.True(ProbeRules.IsOwnedBy(observation));
    }

    [Fact]
    public void ActiveRuntime_DetectsDeclarationScopeAndOwnershipMismatch()
    {
        Assert.Equal("ACTIVE_DECLARATION_MISSING", ProbeRules.ActiveRuntimeIssue(null));
        ProbeObservation inactive = ActiveObservation(); inactive.Declaration!.DeclaredActive = false;
        Assert.Equal("ACTIVE_DECLARED_INACTIVE", ProbeRules.ActiveRuntimeIssue(inactive));
        ProbeObservation canonical = ActiveObservation(); canonical.Declaration!.CanonicalItemId = "RB203";
        Assert.Equal("ACTIVE_CANONICAL_ID_MISMATCH", ProbeRules.ActiveRuntimeIssue(canonical));
        ProbeObservation missingScope = ActiveObservation(); missingScope.Declaration!.OwnedScopes.Clear();
        Assert.Equal("ACTIVE_SCOPE_NOT_OWNED", ProbeRules.ActiveRuntimeIssue(missingScope));
        ProbeObservation extraScope = ActiveObservation(); extraScope.Declaration!.OwnedScopes.Add("other:RB06");
        Assert.Equal("ACTIVE_SCOPE_NOT_OWNED", ProbeRules.ActiveRuntimeIssue(extraScope));
        ProbeObservation noOwnership = ActiveObservation(); noOwnership.Ownership.Clear();
        Assert.Equal("ACTIVE_PUBLIC_OWNERSHIP_MISMATCH", ProbeRules.ActiveRuntimeIssue(noOwnership));
        ProbeObservation otherOwner = ActiveObservation(); otherOwner.Ownership[0].OwnerDeclarationId = "another-declaration";
        Assert.Equal("ACTIVE_PUBLIC_OWNERSHIP_MISMATCH", ProbeRules.ActiveRuntimeIssue(otherOwner));
        ProbeObservation otherCanonical = ActiveObservation(); otherCanonical.Ownership[0].CanonicalItemId = "RB203";
        Assert.Equal("ACTIVE_PUBLIC_OWNERSHIP_MISMATCH", ProbeRules.ActiveRuntimeIssue(otherCanonical));
        ProbeObservation matchingPlusForeign = ActiveObservation();
        matchingPlusForeign.Ownership.Add(new ProbeOwnership { Scope = "bead:RB06", OwnerDeclarationId = "foreign-declaration", CanonicalItemId = "RB06" });
        Assert.Equal("ACTIVE_PUBLIC_OWNERSHIP_MISMATCH", ProbeRules.ActiveRuntimeIssue(matchingPlusForeign));
        Assert.False(ProbeRules.IsOwnedBy(matchingPlusForeign));
        ProbeObservation duplicate = ActiveObservation();
        duplicate.Ownership.Add(new ProbeOwnership { Scope = "bead:RB06", OwnerDeclarationId = DeclarationId, CanonicalItemId = "RB06" });
        Assert.Equal("ACTIVE_PUBLIC_OWNERSHIP_MISMATCH", ProbeRules.ActiveRuntimeIssue(duplicate));
        Assert.False(ProbeRules.IsOwnedBy(duplicate));
        ProbeObservation wrongScope = ActiveObservation();
        wrongScope.Ownership[0].Scope = "bead:RB203";
        Assert.Equal("ACTIVE_PUBLIC_OWNERSHIP_MISMATCH", ProbeRules.ActiveRuntimeIssue(wrongScope));
        Assert.False(ProbeRules.IsOwnedBy(noOwnership));
        Assert.False(ProbeRules.IsOwnedBy(null));
    }

    [Fact]
    public void ActiveRuntime_DetectsAttachmentPresenceStateAndCountResidue()
    {
        ProbeObservation missing = ActiveObservation(); missing.Declaration!.Attachments.Clear();
        Assert.Equal("ACTIVE_ATTACHMENT_COUNT_MISMATCH", ProbeRules.ActiveRuntimeIssue(missing));
        ProbeObservation notPresent = ActiveObservation(); notPresent.Declaration!.Attachments[0].Present = false;
        Assert.Equal("ACTIVE_ATTACHMENT_FLAGS_MISMATCH", ProbeRules.ActiveRuntimeIssue(notPresent));
        ProbeObservation notContributing = ActiveObservation(); notContributing.Declaration!.Attachments[0].ContributionActive = false;
        Assert.Equal("ACTIVE_ATTACHMENT_FLAGS_MISMATCH", ProbeRules.ActiveRuntimeIssue(notContributing));
        ProbeObservation historyPresent = ActiveObservation(); historyPresent.Declaration!.Attachments.Add(Attachment("Cleaned", true, false));
        Assert.Equal("ACTIVE_HISTORICAL_ATTACHMENT_STILL_PRESENT", ProbeRules.ActiveRuntimeIssue(historyPresent));
        ProbeObservation historyContributing = ActiveObservation(); historyContributing.Declaration!.Attachments.Add(Attachment("Cleaned", false, true));
        Assert.Equal("ACTIVE_HISTORICAL_ATTACHMENT_STILL_PRESENT", ProbeRules.ActiveRuntimeIssue(historyContributing));
        ProbeObservation wrongScope = ActiveObservation(); wrongScope.Declaration!.Attachments[0].Scope = "bead:RB203";
        Assert.Equal("ACTIVE_ATTACHMENT_SCOPE_MISMATCH", ProbeRules.ActiveRuntimeIssue(wrongScope));
        ProbeObservation wrongState = ActiveObservation(); wrongState.Declaration!.Attachments[0].State = "AttachedPendingActivation";
        Assert.Equal("ACTIVE_ATTACHMENT_STATE_MISMATCH", ProbeRules.ActiveRuntimeIssue(wrongState));
        ProbeObservation twice = ActiveObservation(); twice.Declaration!.Attachments.Add(Attachment());
        Assert.Equal("ACTIVE_ATTACHMENT_COUNT_MISMATCH", ProbeRules.ActiveRuntimeIssue(twice));
        ProbeObservation nullAttachment = ActiveObservation(); nullAttachment.Declaration!.Attachments.Add(null!);
        Assert.Equal("ACTIVE_ATTACHMENT_SCOPE_MISMATCH", ProbeRules.ActiveRuntimeIssue(nullAttachment));
    }

    [Fact]
    public void ActiveRuntime_DetectsMissingOrMismatchedAuthoredRuleFields()
    {
        ProbeObservation missing = ActiveObservation(); missing.Declaration!.Rules.Clear();
        Assert.Equal("ACTIVE_RUNTIME_RULE_COUNT_MISMATCH", ProbeRules.ActiveRuntimeIssue(missing));
        ProbeObservation twoRules = ActiveObservation(); twoRules.Declaration!.Rules.Add(Rule());
        Assert.Equal("ACTIVE_RUNTIME_RULE_COUNT_MISMATCH", ProbeRules.ActiveRuntimeIssue(twoRules));
        AssertRuleIssue("ACTIVE_RUNTIME_RULE_KIND_MISMATCH", rule => rule.RuleKind = string.Empty);
        AssertRuleIssue("ACTIVE_RUNTIME_RULE_KIND_MISMATCH", rule => rule.RuleKind = null!);
        AssertRuleIssue("ACTIVE_RUNTIME_RULE_KIND_MISMATCH", rule => rule.RuleKind = "stat");
        AssertRuleIssue("ACTIVE_RUNTIME_RULE_KIND_MISMATCH", rule => rule.RuleKind = "unconditionalOnEquipStat");
        AssertRuleIssue("ACTIVE_RUNTIME_EFFECT_TYPE_MISMATCH", rule => rule.EffectType = "OnHit");
        AssertRuleIssue("ACTIVE_RUNTIME_EFFECT_TYPE_MISMATCH", rule => rule.EffectTypeSpecified = false);
        AssertRuleIssue("ACTIVE_RUNTIME_HIT_BASE_MISMATCH", rule => rule.UseHitAsBaseValue = true);
        AssertRuleIssue("ACTIVE_RUNTIME_HIT_BASE_MISMATCH", rule => rule.UseHitAsBaseValueSpecified = false);
        AssertRuleIssue("ACTIVE_RUNTIME_MODE_MISMATCH", rule => rule.EffectMode = "Current");
        AssertRuleIssue("ACTIVE_RUNTIME_MODE_MISMATCH", rule => rule.EffectModeValue = 1);
        AssertRuleIssue("ACTIVE_RUNTIME_MODE_MISMATCH", rule => rule.EffectModeSpecified = false);
        AssertRuleIssue("ACTIVE_RUNTIME_STAT_MISMATCH", rule => rule.StatType = "Defense");
        AssertRuleIssue("ACTIVE_RUNTIME_STAT_MISMATCH", rule => rule.StatTypeSpecified = false);
        AssertRuleIssue("ACTIVE_RUNTIME_VALUE_SOURCE_MISMATCH", rule => rule.ValueType = "BasedOnCurrentStat");
        AssertRuleIssue("ACTIVE_RUNTIME_VALUE_SOURCE_MISMATCH", rule => rule.ValueTypeSpecified = false);
        AssertRuleIssue("ACTIVE_RUNTIME_VALUE_MISMATCH", rule => rule.Value = 12.52f);
        AssertRuleIssue("ACTIVE_RUNTIME_VALUE_MISMATCH", rule => rule.ValueSpecified = false);
        AssertRuleIssue("ACTIVE_RUNTIME_MULTIPLIER_MISMATCH", rule => rule.Multiplier = 1.02f);
        AssertRuleIssue("ACTIVE_RUNTIME_MULTIPLIER_MISMATCH", rule => rule.MultiplierSpecified = false);
        ProbeObservation near = ActiveObservation(); near.Declaration!.Rules[0].Value = 12.509f;
        Assert.Null(ProbeRules.ActiveRuntimeIssue(near));
    }

    private static void AssertRuleIssue(string code, Action<ProbeRule> change)
    {
        ProbeObservation observation = ActiveObservation();
        change(observation.Declaration!.Rules[0]);
        Assert.Equal(code, ProbeRules.ActiveRuntimeIssue(observation));
    }

    [Fact]
    public void BaselineRuntime_AcceptsOnlyCleanDeclarationAndConflictsWithForeignOwnership()
    {
        ProbeObservation clean = CleanedObservation();
        clean.Declaration!.Attachments.Clear();
        Assert.Null(ProbeRules.BaselineRuntimeIssue(clean));
        Assert.Null(ProbeRules.BaselineRuntimeIssue(CleanedObservation()));
        Assert.Equal("BASELINE_DECLARATION_MISSING", ProbeRules.BaselineRuntimeIssue(null));
        ProbeObservation scope = CleanedObservation(); scope.Declaration!.OwnedScopes.Add("bead:RB06");
        Assert.Equal("BASELINE_RUNTIME_OWNERSHIP_PRESENT", ProbeRules.BaselineRuntimeIssue(scope));
        ProbeObservation own = CleanedObservation();
        own.Ownership.Add(new ProbeOwnership { Scope = "bead:RB06", OwnerDeclarationId = DeclarationId, CanonicalItemId = "RB06" });
        Assert.Equal("BASELINE_RUNTIME_OWNERSHIP_PRESENT", ProbeRules.BaselineRuntimeIssue(own));
        ProbeObservation foreign = CleanedObservation();
        foreign.Ownership.Add(new ProbeOwnership { Scope = "bead:RB06", OwnerDeclarationId = "other", CanonicalItemId = "RB06" });
        Assert.Equal("BEAD_OWNERSHIP_CONFLICT", ProbeRules.BaselineRuntimeIssue(foreign));
        ProbeObservation present = CleanedObservation(); present.Declaration!.Attachments[0].Present = true;
        Assert.Equal("BASELINE_RUNTIME_ATTACHMENT_PRESENT", ProbeRules.BaselineRuntimeIssue(present));
        ProbeObservation contributing = CleanedObservation(); contributing.Declaration!.Attachments[0].ContributionActive = true;
        Assert.Equal("BASELINE_RUNTIME_ATTACHMENT_PRESENT", ProbeRules.BaselineRuntimeIssue(contributing));
        ProbeObservation notCleaned = CleanedObservation(); notCleaned.Declaration!.Attachments[0].State = "RevokePendingCleanup";
        Assert.Equal("BASELINE_RUNTIME_ATTACHMENT_NOT_CLEANED", ProbeRules.BaselineRuntimeIssue(notCleaned));
    }

    [Fact]
    public void CleanupRuntime_DetectsScopeOwnershipAndPhysicalResidue()
    {
        Assert.Null(ProbeRules.CleanupRuntimeIssue(CleanedObservation()));
        Assert.Equal("CLEANUP_DECLARATION_MISSING", ProbeRules.CleanupRuntimeIssue(null));
        ProbeObservation scope = CleanedObservation(); scope.Declaration!.OwnedScopes.Add("bead:RB06");
        Assert.Equal("CLEANUP_RUNTIME_SCOPE_STILL_OWNED", ProbeRules.CleanupRuntimeIssue(scope));
        ProbeObservation own = CleanedObservation();
        own.Ownership.Add(new ProbeOwnership { Scope = "bead:RB06", OwnerDeclarationId = DeclarationId, CanonicalItemId = "RB06" });
        Assert.Equal("CLEANUP_RUNTIME_OWNERSHIP_STILL_REPORTED", ProbeRules.CleanupRuntimeIssue(own));
        ProbeObservation foreign = CleanedObservation();
        foreign.Ownership.Add(new ProbeOwnership { Scope = "bead:RB06", OwnerDeclarationId = "other", CanonicalItemId = "RB06" });
        Assert.Equal("CLEANUP_RUNTIME_OWNERSHIP_CONFLICT", ProbeRules.CleanupRuntimeIssue(foreign));
        ProbeObservation present = CleanedObservation(); present.Declaration!.Attachments[0].Present = true;
        Assert.Equal("CLEANUP_RUNTIME_PHYSICAL_RESIDUAL", ProbeRules.CleanupRuntimeIssue(present));
        ProbeObservation contributing = CleanedObservation(); contributing.Declaration!.Attachments[0].ContributionActive = true;
        Assert.Equal("CLEANUP_RUNTIME_PHYSICAL_RESIDUAL", ProbeRules.CleanupRuntimeIssue(contributing));
        ProbeObservation notCleaned = CleanedObservation(); notCleaned.Declaration!.Attachments[0].State = "RevokePendingCleanup";
        Assert.Equal("CLEANUP_RUNTIME_ATTACHMENT_NOT_CLEANED", ProbeRules.CleanupRuntimeIssue(notCleaned));
        ProbeObservation emptyHistory = CleanedObservation(); emptyHistory.Declaration!.Attachments.Clear();
        Assert.Null(ProbeRules.CleanupRuntimeIssue(emptyHistory));
        ProbeObservation unrelated = CleanedObservation();
        unrelated.Ownership.Add(new ProbeOwnership { Scope = "other:scope", OwnerDeclarationId = "other", CanonicalItemId = "RB203" });
        Assert.Null(ProbeRules.CleanupRuntimeIssue(unrelated));
    }

    [Fact]
    public void PrepareGate_PendingObligationBlocksEveryPhaseIncludingReprepareUntilExplicitCleanup()
    {
        foreach (AcceptancePhase phase in Enum.GetValues(typeof(AcceptancePhase)))
        {
            ProbeGate pending = ProbeRules.PrepareGate(phase, true);
            Assert.False(pending.Allowed);
            Assert.Equal("CLEANUP_REQUIRED_BEFORE_REPREPARE", pending.Code);
            ProbeGate gate = ProbeRules.PrepareGate(phase, false);
            bool allowed = phase == AcceptancePhase.Idle || phase == AcceptancePhase.Prepared;
            Assert.Equal(allowed, gate.Allowed);
            if (!allowed)
            {
                bool priorFailureOrIncomplete = phase == AcceptancePhase.PrepareIncomplete || phase == AcceptancePhase.PrepareFailed
                    || phase == AcceptancePhase.ApplyIncomplete || phase == AcceptancePhase.ApplyFailed
                    || phase == AcceptancePhase.CleanupIncomplete || phase == AcceptancePhase.CleanupFailedEvidence;
                Assert.Equal(priorFailureOrIncomplete ? "CLEANUP_REQUIRED_BEFORE_REPREPARE" : "FRESH_SELECT_REQUIRED", gate.Code);
            }
        }
        foreach (AcceptancePhase phase in new[]
        {
            AcceptancePhase.CleanupIncomplete, AcceptancePhase.CleanupFailedEvidence,
            AcceptancePhase.PrepareIncomplete, AcceptancePhase.PrepareFailed,
            AcceptancePhase.ApplyFailed, AcceptancePhase.ApplyIncomplete,
            AcceptancePhase.Cleaned, AcceptancePhase.ActiveObserved, AcceptancePhase.CleanupPending
        })
        {
            Assert.Equal("CLEANUP_REQUIRED_BEFORE_REPREPARE", ProbeRules.PrepareGate(phase, true).Code);
            bool priorFailureOrIncomplete = phase == AcceptancePhase.PrepareIncomplete || phase == AcceptancePhase.PrepareFailed
                || phase == AcceptancePhase.ApplyIncomplete || phase == AcceptancePhase.ApplyFailed
                || phase == AcceptancePhase.CleanupIncomplete || phase == AcceptancePhase.CleanupFailedEvidence;
            Assert.Equal(priorFailureOrIncomplete ? "CLEANUP_REQUIRED_BEFORE_REPREPARE" : "FRESH_SELECT_REQUIRED", ProbeRules.PrepareGate(phase, false).Code);
        }
    }

    [Fact]
    public void SelectGate_BlocksAllFreshEvidenceWhileObligationPending()
    {
        foreach (AcceptancePhase phase in Enum.GetValues(typeof(AcceptancePhase)))
        {
            ProbeGate denied = ProbeRules.SelectGate(phase, true);
            Assert.False(denied.Allowed);
            Assert.Equal("CLEANUP_REQUIRED_BEFORE_SELECT", denied.Code);
            Assert.True(ProbeRules.SelectGate(phase, false).Allowed);
        }
    }

    [Fact]
    public void ApplyGate_RequiresPreparedBaselineAndDischargedObligation()
    {
        Assert.True(ProbeRules.ApplyGate(AcceptancePhase.Prepared, false, true).Allowed);
        Assert.Equal("PREPARE_REQUIRED", ProbeRules.ApplyGate(AcceptancePhase.Prepared, false, false).Code);
        foreach (AcceptancePhase phase in Enum.GetValues(typeof(AcceptancePhase)))
        {
            ProbeGate pending = ProbeRules.ApplyGate(phase, true, true);
            Assert.False(pending.Allowed);
            Assert.Equal("CLEANUP_REQUIRED_BEFORE_APPLY", pending.Code);
            if (phase == AcceptancePhase.Prepared) continue;
            ProbeGate gate = ProbeRules.ApplyGate(phase, false, true);
            Assert.False(gate.Allowed);
            Assert.Equal("PREPARE_REQUIRED", gate.Code);
        }
    }

    [Fact]
    public void WriteObligation_ReleasesOnlyForConfirmedRuntimeAbsenceAndRestoredValidOrInvalidBaseline()
    {
        Assert.False(ProbeRules.CanReleaseWriteObligation(false, null, true, true));
        Assert.False(ProbeRules.CanReleaseWriteObligation(true, "ownership-residual", true, true));
        Assert.False(ProbeRules.CanReleaseWriteObligation(true, null, true, false));
        Assert.True(ProbeRules.CanReleaseWriteObligation(true, null, true, true));
        Assert.True(ProbeRules.CanReleaseWriteObligation(true, null, false, false));
        Assert.False(ProbeRules.CanReleaseWriteObligation(false, null, false, false));
    }

    [Fact]
    public void CleanupRetryAndPrepareFailureCodes_AreExplicitMappings()
    {
        Assert.True(ProbeRules.CanRetryCleanupWithBlocker("CLEANUP_REQUIRES_LOADED_GAME_SCENE"));
        Assert.True(ProbeRules.CanRetryCleanupWithBlocker("PUBLIC_OBSERVATION_UNAVAILABLE"));
        Assert.False(ProbeRules.CanRetryCleanupWithBlocker("ACTIVE_NATIVE_MISMATCH"));
        Assert.False(ProbeRules.CanRetryCleanupWithBlocker(null));
        Assert.Equal("BEAD_INVALID_DECLARATION", ProbeRules.PrepareFailureCode("Rejected"));
        Assert.Equal("BEAD_PARTIALLY_ATTACHED", ProbeRules.PrepareFailureCode("PartiallyEffective"));
        Assert.Equal("BEAD_ATTACHMENT_LOST", ProbeRules.PrepareFailureCode("AttachmentLost"));
        Assert.Equal("BEAD_CLEANUP_FAILED", ProbeRules.PrepareFailureCode("CleanupFailed"));
        Assert.Null(ProbeRules.PrepareFailureCode("Cleaned"));
        Assert.Null(ProbeRules.PrepareFailureCode("Effective"));
        Assert.Null(ProbeRules.PrepareFailureCode("Unavailable"));
        Assert.Null(ProbeRules.PrepareFailureCode(null));
    }

    [Fact]
    public void ArchiveIdentity_RealExpectedThreeEntryZipRecordsNameSizeAndSha256()
    {
        string directory = NewTempDirectory();
        string path = Path.Combine(directory, "Blasphemous.Framework.Stats.TestModBeads.zip");
        try
        {
            WriteZip(path, ExpectedArchiveEntries);
            long size = new FileInfo(path).Length;
            string expectedHash = Sha256Hex(File.ReadAllBytes(path));
            Assert.True(size > 0);
            IdentityCapture capture = FileIdentityProbe.ReadArchive(path);
            Assert.True(capture.Available, capture.Text);
            Assert.Equal("filename=" + Path.GetFileName(path) + " size-bytes=" + size + " sha256=" + expectedHash, capture.Text);
            string hash;
            string reason;
            Assert.True(FileIdentityProbe.TryHashFile(path, out hash, out reason));
            Assert.Equal(expectedHash, hash);
            Assert.Equal(string.Empty, reason);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ArchiveIdentity_ZeroByteAndArbitraryTextAreUnavailableWithoutHash()
    {
        string directory = NewTempDirectory();
        try
        {
            string empty = Path.Combine(directory, "empty.zip");
            File.WriteAllBytes(empty, new byte[0]);
            AssertArchiveUnavailable(empty);
            string text = Path.Combine(directory, "text.zip");
            File.WriteAllBytes(text, Encoding.ASCII.GetBytes("hello"));
            AssertArchiveUnavailable(text);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ArchiveIdentity_TruncatedBadSignaturesAndBadCentralDirectoryAreUnavailable()
    {
        string directory = NewTempDirectory();
        try
        {
            string valid = Path.Combine(directory, "valid.zip");
            WriteZip(valid, ExpectedArchiveEntries);
            byte[] original = File.ReadAllBytes(valid);
            string truncated = Path.Combine(directory, "truncated.zip");
            byte[] cut = new byte[original.Length - 40];
            Buffer.BlockCopy(original, 0, cut, 0, cut.Length);
            File.WriteAllBytes(truncated, cut);
            AssertArchiveUnavailable(truncated);

            string badLocal = Path.Combine(directory, "bad-local-signature.zip");
            byte[] localByte = (byte[])original.Clone();
            localByte[0] ^= 0xFF;
            File.WriteAllBytes(badLocal, localByte);
            AssertArchiveUnavailable(badLocal);

            string badCentral = Path.Combine(directory, "bad-central-signature.zip");
            byte[] centralByte = (byte[])original.Clone();
            int centralSignature = FindBytes(centralByte, new byte[] { 0x50, 0x4B, 0x01, 0x02 });
            Assert.True(centralSignature >= 0);
            centralByte[centralSignature] ^= 0xFF;
            File.WriteAllBytes(badCentral, centralByte);
            AssertArchiveUnavailable(badCentral);

            string badEocd = Path.Combine(directory, "bad-eocd.zip");
            byte[] eocdByte = (byte[])original.Clone();
            int eocdSignature = FindBytes(eocdByte, new byte[] { 0x50, 0x4B, 0x05, 0x06 });
            Assert.True(eocdSignature >= 0);
            eocdByte[eocdSignature] ^= 0xFF;
            File.WriteAllBytes(badEocd, eocdByte);
            AssertArchiveUnavailable(badEocd);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ArchiveIdentity_WrongEntryCountDuplicateDirectoryOrUnexpectedLayoutIsUnavailable()
    {
        string directory = NewTempDirectory();
        try
        {
            string missing = Path.Combine(directory, "missing-entry.zip");
            WriteZip(missing, ExpectedArchiveEntries[0], ExpectedArchiveEntries[1]);
            AssertArchiveUnavailable(missing);
            string extra = Path.Combine(directory, "extra-entry.zip");
            WriteZip(extra, ExpectedArchiveEntries[0], ExpectedArchiveEntries[1], ExpectedArchiveEntries[2], "plugins/Extra.dll");
            AssertArchiveUnavailable(extra);
            string duplicate = Path.Combine(directory, "duplicate-entry.zip");
            WriteZip(duplicate, ExpectedArchiveEntries[0], ExpectedArchiveEntries[1], ExpectedArchiveEntries[0]);
            AssertArchiveUnavailable(duplicate);
            string directoryEntry = Path.Combine(directory, "directory-entry.zip");
            WriteZip(directoryEntry, ExpectedArchiveEntries[0], ExpectedArchiveEntries[1], "plugins/");
            AssertArchiveUnavailable(directoryEntry);
            string wrongName = Path.Combine(directory, "wrong-name.zip");
            WriteZip(wrongName, ExpectedArchiveEntries[0], ExpectedArchiveEntries[1], "plugins/StatsFramework2.dll");
            AssertArchiveUnavailable(wrongName);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ArchiveIdentity_MissingOrDirectoryPathIsUnavailableWithoutClaimingHash()
    {
        string directory = NewTempDirectory();
        try
        {
            string missing = Path.Combine(directory, "missing.zip");
            AssertArchiveUnavailable(missing);
            Assert.Contains("unavailable reason=file-not-found", FileIdentityProbe.ReadArchive(missing).Text, StringComparison.Ordinal);
            AssertArchiveUnavailable(directory);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
        IdentityCapture nullCapture = FileIdentityProbe.ReadArchive(null);
        Assert.False(nullCapture.Available);
        Assert.Equal("unavailable reason=path-empty", nullCapture.Text);
        IdentityCapture whitespace = FileIdentityProbe.ReadArchive("   ");
        Assert.False(whitespace.Available);
        Assert.Equal("unavailable reason=path-empty", whitespace.Text);
    }

    [Fact]
    public void HashIdentity_AcceptsNonemptyRegularFileAndRejectsZeroByteAndMissing()
    {
        string directory = NewTempDirectory();
        string missing = Path.Combine(directory, "missing.bin");
        try
        {
            string text = Path.Combine(directory, "nonempty.bin");
            File.WriteAllBytes(text, Encoding.ASCII.GetBytes("hello"));
            string hash;
            string reason;
            Assert.True(FileIdentityProbe.TryHashFile(text, out hash, out reason));
            Assert.Equal(HelloSha256, hash);
            Assert.Equal(string.Empty, reason);

            string zero = Path.Combine(directory, "zero.bin");
            File.WriteAllBytes(zero, new byte[0]);
            Assert.False(FileIdentityProbe.TryHashFile(zero, out hash, out reason));
            Assert.Equal(string.Empty, hash);
            Assert.Equal("zero-byte", reason);

            Assert.False(FileIdentityProbe.TryHashFile(missing, out hash, out reason));
            Assert.Equal(string.Empty, hash);
            Assert.Equal("file-not-found", reason);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static string NewTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "bead-archive-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void WriteZip(string path, params string[] entryNames)
    {
        using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (string entryName in entryNames)
            {
                ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
                byte[] payload = Encoding.ASCII.GetBytes("payload:" + entryName);
                using (Stream entryStream = entry.Open())
                    entryStream.Write(payload, 0, payload.Length);
            }
        }
    }

    private static string Sha256Hex(byte[] bytes)
    {
        using (SHA256 algorithm = SHA256.Create())
        {
            byte[] digest = algorithm.ComputeHash(bytes);
            StringBuilder builder = new StringBuilder(digest.Length * 2);
            for (int index = 0; index < digest.Length; index++)
                builder.Append(digest[index].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
            return builder.ToString();
        }
    }

    private static int FindBytes(byte[] haystack, byte[] needle)
    {
        for (int index = 0; index <= haystack.Length - needle.Length; index++)
        {
            bool match = true;
            for (int offset = 0; offset < needle.Length; offset++)
            {
                if (haystack[index + offset] != needle[offset])
                {
                    match = false;
                    break;
                }
            }
            if (match) return index;
        }
        return -1;
    }

    private static void AssertArchiveUnavailable(string path)
    {
        IdentityCapture absent = FileIdentityProbe.ReadArchive(path);
        Assert.False(absent.Available);
        Assert.StartsWith("unavailable reason=", absent.Text, StringComparison.Ordinal);
        Assert.True(absent.Text.Length <= 120, "Unavailable archive text must remain bounded.");
        Assert.DoesNotContain("sha256", absent.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("filename=", absent.Text, StringComparison.Ordinal);
    }
}
