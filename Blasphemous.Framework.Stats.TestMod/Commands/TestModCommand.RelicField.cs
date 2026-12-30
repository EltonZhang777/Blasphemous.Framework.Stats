using System;
using Blasphemous.Framework.Stats.TestMod.RelicVerification;
using Blasphemous.ModdingAPI;
using Blasphemous.NewbieEltonLibs.CheatConsole;

namespace Blasphemous.Framework.Stats.TestMod.Commands;

/// <summary>
/// #130 add-only subcommands. Existing 'relic' behaviour is untouched; both new commands emit
/// gameplayEffectVerified=false and request explicit player observation.
/// </summary>
internal sealed partial class TestModCommand
{
    [ModSubCommand("relicfield", "FaithPlatform family default / loaded-instance field verification (test-only)", "<status|catalog|observe|apply <field> <index>|revert|reset>", 1)]
    private void SubCommand_RelicField(string[] parameters)
    {
        RelicFieldCommandRequest request = RelicFieldCommandLine.Parse(parameters);
        if (!request.IsValid)
        {
            Emit("[statstest] relicfield: invalid arguments: " + request.Error);
            _output.Signal("[statstest] relicfield: invalid arguments; no observation or mutation was performed; gameplayEffectVerified=false");
            return;
        }
        switch (request.Action)
        {
            case "help":
                WriteLine("relicfield (TestMod only; gameplayEffectVerified=false; classification=" + RelicFieldVerificationCatalog.Classification + "):");
                WriteLine("  statstest relicfield catalog - supported fields, defaults/exceptions and lifecycle; read-only");
                WriteLine("  statstest relicfield status - read-only state/registration context; never mutates");
                WriteLine("  statstest relicfield observe - read-only fields/showing/collider/visibility; no gameplay claim");
                WriteLine("  statstest relicfield apply <firstPlatform|activationDelay|deactivationDelay> <index> - gate on owned equipped RE01 and reveal flag; stage family default + explicit loaded-instance exception in manual patch " + RelicFieldVerificationCatalog.PatchName);
                WriteLine("  after apply: run existing public 'statspatch activate " + RelicFieldVerificationCatalog.PatchName + "', then observe in game and with 'statstest relicfield observe'");
                WriteLine("  statstest relicfield revert - only when live fields equal baseline (deactivate patch first); clears staged rules and verifies baseline");
                WriteLine("  statstest relicfield reset - revert when staged, then clear TestMod harness history");
                Emit(RelicFieldVerificationCatalog.BuildCatalogLine());
                return;
            case "catalog":
                Show(RelicFieldVerificationCatalog.BuildCatalogLine(),
                    "[statstest] relicfield catalog: test-only fields/defaults/exception/lifecycle; gameplayEffectVerified=false; JSON evidence: BepInEx log");
                return;
            case "status":
                ShowOutcome(_mod.RelicFieldHarness.Status());
                return;
            case "observe":
                ShowOutcome(_mod.RelicFieldHarness.Observe());
                return;
            case "apply":
                ShowOutcome(_mod.RelicFieldHarness.Apply(request.Field, request.TargetIndex));
                return;
            case "revert":
                ShowOutcome(_mod.RelicFieldHarness.Revert());
                return;
            case "reset":
                ShowOutcome(_mod.RelicFieldHarness.Reset());
                return;
        }
    }

    [ModSubCommand("relicobjecteffect", "RE01 shared ObjectEffect runtime-effective field probes (test-only)", "<status|catalog|observe|apply <scenarioId>|revert|reset>", 1)]
    private void SubCommand_RelicObjectEffect(string[] parameters)
    {
        RelicEffectCommandRequest request = RelicEffectCommandLine.Parse(parameters);
        if (!request.IsValid)
        {
            Emit("[statstest] relicobjecteffect: invalid arguments: " + request.Error);
            _output.Signal("[statstest] relicobjecteffect: invalid arguments; no observation or mutation was performed; gameplayEffectVerified=false");
            return;
        }
        switch (request.Action)
        {
            case "help":
                WriteLine("relicobjecteffect (TestMod only; gameplayEffectVerified=false; classification=" + RelicEffectVerificationCatalog.Classification + "):");
                WriteLine("  statstest relicobjecteffect catalog - static 15-field recipe reference; no mutation; full player steps/caveats are in the JSON evidence line");
                WriteLine("  statstest relicobjecteffect status|observe - read-only RE01 DTO/flags/IsApplied/PrayerDurationAddition.Final observation");
                WriteLine("  statstest relicobjecteffect apply <scenarioId> - gate on owned, equipped RE01 vanilla baseline; apply one reversible public effectOverrides recipe");
                WriteLine("  statstest relicobjecteffect revert - public RevertValueToAllTargets, then verify captured baseline; gameplay observation stays with the player");
                WriteLine("  statstest relicobjecteffect reset - revert when active, then clear harness history");
                Emit(RelicEffectVerificationCatalog.BuildCatalogLine());
                return;
            case "catalog":
                Show(_mod.RelicEffectHarness.BuildCatalogEvidence(),
                    "[statstest] relicobjecteffect catalog: 15 runtime-effective field recipes; test-only; gameplayEffectVerified=false; JSON with player steps/caveats: BepInEx log");
                return;
            case "status":
                ShowOutcome(_mod.RelicEffectHarness.Status());
                return;
            case "observe":
                ShowOutcome(_mod.RelicEffectHarness.Observe());
                return;
            case "apply":
                ShowOutcome(_mod.RelicEffectHarness.Apply(request.ScenarioId));
                return;
            case "revert":
                ShowOutcome(_mod.RelicEffectHarness.Revert());
                return;
            case "reset":
                ShowOutcome(_mod.RelicEffectHarness.Reset());
                return;
        }
    }

    private void ShowOutcome(RelicFieldVerificationOutcome outcome)
    {
        Show(outcome.EvidenceLine, outcome.ConsoleLine);
    }

    private void ShowOutcome(RelicEffectVerificationOutcome outcome)
    {
        Show(outcome.EvidenceLine, outcome.ConsoleLine);
    }
}
