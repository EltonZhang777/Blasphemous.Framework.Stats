using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Tools.Items;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the exact RE02 IncorruptHandBell data contract, export/JSON typing, and the Relic-only
    /// in-place override lifecycle through the plain-data host. These tests do not execute the Unity
    /// component lifecycle.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class RelicIncorruptHandBellTests
    {
        private static readonly JsonSerializerSettings Settings =
            JsonSerializerSettingsFactory.CreateStatsPatchSettings();

        private const string BellValuesTypeName =
            "Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Relics.IncorruptHandBellValues";

        [Fact]
        public void TheRegistryMapsTheBellToItsExactValuesTypeInBothDirections()
        {
            Assert.True(EffectTypeRegistry.TryResolveJsonType(
                typeof(IncorruptHandBell), out Type jsonType, out string scriptDiagnostic));
            Assert.Equal(typeof(IncorruptHandBellValues), jsonType);
            Assert.Null(scriptDiagnostic);

            Assert.True(EffectTypeRegistry.TryResolveScriptType(
                typeof(IncorruptHandBellValues), out Type scriptType, out string jsonDiagnostic));
            Assert.Equal(typeof(IncorruptHandBell), scriptType);
            Assert.Null(jsonDiagnostic);

            Assert.Same(jsonType, EffectTypeRegistry.ScriptTypeToJsonType[typeof(IncorruptHandBell)]);
            Assert.Same(scriptType, EffectTypeRegistry.JsonTypeToScriptType[typeof(IncorruptHandBellValues)]);

            object created = EffectTypeRegistry.CreateJsonValuesInstance(typeof(IncorruptHandBell), out _);
            Assert.IsType<IncorruptHandBellValues>(created);
            ObjectEffectValues snapshot = EffectTypeRegistry.CreateReadValuesInstance(typeof(IncorruptHandBell), out _);
            Assert.IsType<IncorruptHandBellValues>(snapshot);

            Assert.False(EffectTypeRegistry.TryResolveScriptType(
                typeof(UnregisteredIncorruptHandBellValues), out _, out string unregisteredDiagnostic));
            Assert.Contains("No script type is registered", unregisteredDiagnostic);
        }

        [Fact]
        public void TheBellValuesClassCarriesOnlyTheNullableDetectionDistance()
        {
            FieldInfo[] declared = typeof(IncorruptHandBellValues)
                .GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            FieldInfo distance = Assert.Single(declared);
            Assert.Equal("interactionDistance", distance.Name);
            Assert.Equal(typeof(float?), distance.FieldType);

            FieldInfo[] allPublic = typeof(IncorruptHandBellValues).GetFields(BindingFlags.Public | BindingFlags.Instance);
            string[] inherited = typeof(ObjectEffectValues)
                .GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(field => field.Name)
                .ToArray();
            Assert.Equal(inherited.OrderBy(name => name), allPublic.Select(field => field.Name).Where(name => name != "interactionDistance").OrderBy(name => name));

            string[] excluded = ["audioId", "intensityConfiguration", "audioIntensity", "haloColor", "haloDuration"];
            Assert.DoesNotContain(allPublic, field => excluded.Contains(field.Name));
            Assert.True(typeof(ObjectEffectValues).IsAssignableFrom(typeof(IncorruptHandBellValues)));
            Assert.Equal(typeof(ObjectEffectValues), typeof(IncorruptHandBellValues).BaseType!.BaseType);
        }

        [Fact]
        public void AnIncorruptHandBellOverridePairRoundTripsAsExactRegisteredTypes()
        {
            var data = new InventoryItemData("RE02")
            {
                effectOverrides =
                [
                    new ObjectEffectOverrideValues
                    {
                        match = new IncorruptHandBellValues { interactionDistance = 50f },
                        values = new IncorruptHandBellValues { interactionDistance = 12.5f },
                    },
                ],
            };

            string before = Serialize(data);
            JObject root = JObject.Parse(before);
            JArray overrides = Assert.IsType<JArray>(root["effectOverrides"]);
            JObject entry = Assert.IsType<JObject>(overrides[0]);
            JObject matchJson = Assert.IsType<JObject>(entry["match"]);
            JObject valuesJson = Assert.IsType<JObject>(entry["values"]);

            Assert.StartsWith(BellValuesTypeName, (string?)matchJson["$type"]);
            Assert.StartsWith(BellValuesTypeName, (string?)valuesJson["$type"]);
            Assert.DoesNotContain(typeof(ObjectEffectValues).FullName, (string?)matchJson["$type"], StringComparison.Ordinal);
            Assert.Equal(50f, (float?)matchJson["interactionDistance"]);
            Assert.Equal(12.5f, (float?)valuesJson["interactionDistance"]);
            Assert.Null(matchJson["audioId"]);
            Assert.Null(matchJson["intensityConfiguration"]);
            Assert.Null(matchJson["haloDuration"]);

            InventoryItemData readBack = JsonConvert.DeserializeObject<InventoryItemData>(before, Settings)!;
            ObjectEffectOverrideValues readEntry = Assert.Single(readBack.effectOverrides);
            IncorruptHandBellValues match = Assert.IsType<IncorruptHandBellValues>(readEntry.match);
            IncorruptHandBellValues values = Assert.IsType<IncorruptHandBellValues>(readEntry.values);
            Assert.Equal(50f, match.interactionDistance);
            Assert.Equal(12.5f, values.interactionDistance);
            Assert.Equal(before, Serialize(readBack));
            Assert.Equal(before, Serialize(data));
        }

        [Fact]
        public void ExportingALiveRelicBellExposesItsExactTypeAndDistance()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            var live = new IncorruptHandBellValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                triggerOnlyOnce = true,
                pingTime = 0.4f,
                timeToWait = 3f,
                useWhenCastingPrayer = true,
                interactionDistance = 50f,
            };
            FakeItemComponent bell = AddBell(target, live);
            var data = new InventoryItemData("RE02");

            data.GetValueFrom(target, host);

            IncorruptHandBellValues exported = Assert.IsType<IncorruptHandBellValues>(Assert.Single(data.vanillaEffects));
            Assert.Same(live, exported);
            Assert.Equal(50f, exported.interactionDistance);
            Assert.Equal(ObjectEffect.EffectType.OnEquip, exported.effectType);
            Assert.Equal(0.4f, exported.pingTime);
            Assert.Equal(3f, exported.timeToWait);
            Assert.Equal(1, bell.ReadCount);

            string json = Serialize(data);
            JObject root = JObject.Parse(json);
            JObject exportedJson = Assert.IsType<JObject>(Assert.IsType<JArray>(root["vanillaEffects"])[0]);
            Assert.StartsWith(BellValuesTypeName, (string?)exportedJson["$type"]);
            Assert.Equal(50f, (float?)exportedJson["interactionDistance"]);
            Assert.Null(exportedJson["audioId"]);
            Assert.Null(exportedJson["intensityConfiguration"]);
            Assert.Null(exportedJson["haloColor"]);

            InventoryItemData readBack = JsonConvert.DeserializeObject<InventoryItemData>(json, Settings)!;
            IncorruptHandBellValues restored = Assert.IsType<IncorruptHandBellValues>(Assert.Single(readBack.vanillaEffects));
            Assert.Equal(50f, restored.interactionDistance);
            Assert.Equal(ObjectEffect.EffectType.OnEquip, restored.effectType);
        }

        [Fact]
        public void AnOverrideWritesTheLiveRelicBellInPlaceAndRevertRestoresOnlyCapturedFields()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            IncorruptHandBellValues original = OriginalBell(50f);
            FakeItemComponent bell = AddBell(target, original);
            FakeItemComponent flag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "INCORRUPT_HAND_BELL",
                limitTime = false,
            });
            host.Equip(target);
            int callsBeforeApply = host.Calls.Count;
            InventoryItemData data = CreateOverridePatch("RE02",
                Override(new IncorruptHandBellValues { interactionDistance = 50f },
                    new IncorruptHandBellValues { interactionDistance = 12.5f }));
            string dtoBefore = Serialize(data);
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.True(applier.IsApplied);
            Assert.Equal(2, target.Components.Count);
            Assert.Contains(bell, target.Components);
            Assert.Contains(flag, target.Components);
            Assert.False(bell.Destroyed);
            Assert.False(bell.Disabled);
            Assert.Equal(
                new[] { "apply-values:IncorruptHandBell" },
                host.Calls.Skip(callsBeforeApply).ToArray());
            IncorruptHandBellValues applied = Assert.IsType<IncorruptHandBellValues>(bell.AppliedValues);
            Assert.Equal(12.5f, applied.interactionDistance);
            Assert.Null(applied.effectType);
            Assert.Null(applied.abilityName);
            Assert.Null(applied.limitTime);
            Assert.Null(applied.effectTime);
            Assert.Null(applied.triggerOnlyOnce);
            Assert.Null(applied.pingTime);
            Assert.Null(applied.timeToWait);
            Assert.Null(applied.percentToExecute);
            Assert.Null(applied.conditions);
            Assert.Null(applied.stoppingConditions);
            Assert.Null(applied.activationFxSound);
            Assert.Equal(50f, original.interactionDistance);

            IncorruptHandBellValues live = Assert.IsType<IncorruptHandBellValues>(bell.Values);
            Assert.NotSame(original, live);
            Assert.Equal(12.5f, live.interactionDistance);
            Assert.Equal(ObjectEffect.EffectType.OnEquip, live.effectType);
            Assert.Equal("", live.abilityName);
            Assert.False(live.limitTime);
            Assert.True(live.triggerOnlyOnce);
            Assert.Equal(0.4f, live.pingTime);
            Assert.Equal(3f, live.timeToWait);
            Assert.Equal(100, live.percentToExecute);
            Assert.True(live.useWhenCastingPrayer);
            Assert.Equal("", live.activationFxSound);
            Assert.Same(original.conditions, live.conditions);
            Assert.Same(original.stoppingConditions, live.stoppingConditions);
            Assert.Equal("INCORRUPT_HAND_BELL", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.Equal(dtoBefore, Serialize(data));

            int callsAfterApply = host.Calls.Count;
            Assert.True(applier.Apply());
            Assert.Equal(callsAfterApply, host.Calls.Count);
            Assert.Equal(2, target.Components.Count);
            Assert.Same(bell, target.Components[0]);
            Assert.Equal(12.5f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.Equal(dtoBefore, Serialize(data));

            // A game-side change to a field this patch never wrote must survive revert.
            ((IncorruptHandBellValues)bell.Values).pingTime = 0.75f;
            int callsBeforeRevert = host.Calls.Count;

            Assert.True(applier.Revert());

            Assert.False(applier.IsApplied);
            Assert.Equal(2, target.Components.Count);
            Assert.Contains(bell, target.Components);
            Assert.False(bell.Destroyed);
            Assert.Equal(
                new[] { "apply-values:IncorruptHandBell" },
                host.Calls.Skip(callsBeforeRevert).ToArray());
            IncorruptHandBellValues restored = Assert.IsType<IncorruptHandBellValues>(bell.Values);
            Assert.Equal(50f, restored.interactionDistance);
            Assert.Equal(0.75f, restored.pingTime);
            Assert.Equal(0.4f, original.pingTime);
            Assert.Equal(ObjectEffect.EffectType.OnEquip, restored.effectType);
            Assert.Equal("", restored.abilityName);
            Assert.False(restored.limitTime);
            Assert.True(restored.triggerOnlyOnce);
            Assert.Equal(3f, restored.timeToWait);
            Assert.Equal(100, restored.percentToExecute);
            Assert.True(restored.useWhenCastingPrayer);
            Assert.Equal("", restored.activationFxSound);
            Assert.Equal("INCORRUPT_HAND_BELL", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.Equal(dtoBefore, Serialize(data));

            int callsAfterRevert = host.Calls.Count;
            Assert.False(applier.Revert());
            Assert.Equal(callsAfterRevert, host.Calls.Count);
        }

        [Fact]
        public void AChangedBellWriteCapturesOnlyTheWrittenFieldAcrossMultipleOverrides()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            FakeItemComponent bell = AddBell(target, OriginalBell(50f));
            InventoryItemData data = CreateOverridePatch("RE02",
                Override(new IncorruptHandBellValues { interactionDistance = 50f },
                    new IncorruptHandBellValues { interactionDistance = 20f }),
                Override(new IncorruptHandBellValues { interactionDistance = 20f },
                    new IncorruptHandBellValues { interactionDistance = 7.5f }),
                Override(new IncorruptHandBellValues { interactionDistance = 7.5f },
                    new IncorruptHandBellValues { interactionDistance = 10f, pingTime = 0.9f }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            IncorruptHandBellValues live = Assert.IsType<IncorruptHandBellValues>(bell.Values);
            Assert.Equal(10f, live.interactionDistance);
            Assert.Equal(0.9f, live.pingTime);
            Assert.Equal(3, host.Calls.Count(call => call == "apply-values:IncorruptHandBell"));

            ((IncorruptHandBellValues)bell.Values).timeToWait = 8f;
            Assert.True(applier.Revert());

            IncorruptHandBellValues restored = Assert.IsType<IncorruptHandBellValues>(bell.Values);
            Assert.Equal(50f, restored.interactionDistance);
            Assert.Equal(0.4f, restored.pingTime);
            Assert.Equal(8f, restored.timeToWait);
        }

        [Fact]
        public void AnOverrideThatMatchesTheLiveBellValuesDoesNotWriteOrCallLifecycleHooks()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            IncorruptHandBellValues original = OriginalBell(50f);
            FakeItemComponent bell = AddBell(target, original);
            InventoryItemData data = CreateOverridePatch("RE02",
                Override(new IncorruptHandBellValues { interactionDistance = 50f },
                    new IncorruptHandBellValues { interactionDistance = 50f }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
            Assert.Null(bell.AppliedValues);

            Assert.True(applier.Revert());
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
        }

        [Fact]
        public void ANullBellDistanceIsNotAWriteAndAnEmptyValueSetIsDiagnosed()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            IncorruptHandBellValues original = OriginalBell(50f);
            FakeItemComponent bell = AddBell(target, original);
            InventoryItemData nullWrite = CreateOverridePatch("RE02",
                Override(new IncorruptHandBellValues { interactionDistance = 50f },
                    new IncorruptHandBellValues()));
            var applier = new ItemPatchApplier(nullWrite, host);

            Assert.True(applier.Apply());
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("Invalid effectOverrides[0]")
                && diagnostic.Contains("write"));
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);

            InventoryItemData nullCondition = CreateOverridePatch("RE02",
                Override(new IncorruptHandBellValues(),
                    new IncorruptHandBellValues { interactionDistance = 12.5f }));
            var second = new ItemPatchApplier(nullCondition, host);

            Assert.True(second.Apply());
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("Invalid effectOverrides[0]")
                && diagnostic.Contains("condition"));
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
        }

        [Fact]
        public void AMissingBellComponentIsDiagnosedAndNoOtherComponentIsWritten()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            ItemFlagValues flagOriginal = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "INCORRUPT_HAND_BELL",
                limitTime = false,
            };
            FakeItemComponent flag = AddItemFlag(target, flagOriginal);
            var effectOriginal = new ObjectEffectValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                effectTime = 1f,
            };
            FakeItemComponent baseEffect = new FakeItemComponent(typeof(ObjectEffect)) { Values = effectOriginal };
            target.Components.Add(baseEffect);
            int callsBefore = host.Calls.Count;
            InventoryItemData data = CreateOverridePatch("RE02",
                Override(new IncorruptHandBellValues { interactionDistance = 50f },
                    new IncorruptHandBellValues { interactionDistance = 12.5f }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("No live components matched effectOverrides[0]")
                && diagnostic.Contains("IncorruptHandBellValues")
                && diagnostic.Contains("RE02"));
            Assert.Equal(callsBefore, host.Calls.Count);
            Assert.Same(flagOriginal, flag.Values);
            Assert.Same(effectOriginal, baseEffect.Values);
            Assert.Equal(2, target.Components.Count);
            Assert.True(applier.Revert());
            Assert.Equal(callsBefore, host.Calls.Count);
        }

        [Fact]
        public void AnAmbiguousBellMatchIsDiagnosedAndNeitherBellNorAnotherComponentIsWritten()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            IncorruptHandBellValues firstOriginal = OriginalBell(50f);
            IncorruptHandBellValues secondOriginal = OriginalBell(50f);
            secondOriginal.pingTime = 0.65f;
            FakeItemComponent first = AddBell(target, firstOriginal);
            FakeItemComponent second = AddBell(target, secondOriginal);
            FakeItemComponent flag = AddItemFlag(target, new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "INCORRUPT_HAND_BELL",
                limitTime = false,
            });
            int callsBefore = host.Calls.Count;
            InventoryItemData data = CreateOverridePatch("RE02",
                Override(new IncorruptHandBellValues { interactionDistance = 50f },
                    new IncorruptHandBellValues { interactionDistance = 12.5f }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("Found 2 live components")
                && diagnostic.Contains("effectOverrides[0]")
                && diagnostic.Contains("IncorruptHandBellValues"));
            Assert.Equal(callsBefore, host.Calls.Count);
            Assert.Same(firstOriginal, first.Values);
            Assert.Same(secondOriginal, second.Values);
            Assert.Equal("INCORRUPT_HAND_BELL", Assert.IsType<ItemFlagValues>(flag.Values).flagName);
            Assert.Equal(3, target.Components.Count);
            Assert.True(applier.Revert());
            Assert.Equal(callsBefore, host.Calls.Count);
        }

        [Fact]
        public void ABaseObjectEffectConditionNoLongerSelectsALiveBell()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            IncorruptHandBellValues original = OriginalBell(50f);
            FakeItemComponent bell = AddBell(target, original);
            InventoryItemData data = CreateOverridePatch("RE02",
                Override(new ObjectEffectValues { effectType = ObjectEffect.EffectType.OnEquip },
                    new ObjectEffectValues { effectTime = 99f }));
            var applier = new ItemPatchApplier(data, host);

            Assert.False(EffectTypeRegistry.Matches(original, new ObjectEffectValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
            }));

            Assert.True(applier.Apply());
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("No live components matched effectOverrides[0]")
                && diagnostic.Contains("ObjectEffectValues"));
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
            Assert.Equal(50f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.True(applier.Revert());
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
        }

        [Fact]
        public void ABellConditionDoesNotWriteToABaseObjectEffectOrAnItemFlag()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            var baseOriginal = new ObjectEffectValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                pingTime = 0.4f,
                timeToWait = 3f,
            };
            FakeItemComponent baseEffect = new FakeItemComponent(typeof(ObjectEffect)) { Values = baseOriginal };
            target.Components.Add(baseEffect);
            var flagOriginal = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = "INCORRUPT_HAND_BELL",
                limitTime = false,
            };
            FakeItemComponent flag = AddItemFlag(target, flagOriginal);
            InventoryItemData data = CreateOverridePatch("RE02",
                Override(new IncorruptHandBellValues { interactionDistance = 50f },
                    new IncorruptHandBellValues { interactionDistance = 12.5f }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("No live components matched effectOverrides[0]")
                && diagnostic.Contains("IncorruptHandBellValues"));
            Assert.Empty(host.Calls);
            Assert.Same(baseOriginal, baseEffect.Values);
            Assert.Same(flagOriginal, flag.Values);
            Assert.True(applier.Revert());
            Assert.Empty(host.Calls);
        }

        [Fact]
        public void ABaseObjectEffectOverrideNeverWritesTheBellOrAnotherEffect()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            IncorruptHandBellValues bellOriginal = OriginalBell(50f);
            FakeItemComponent bell = AddBell(target, bellOriginal);
            var baseOriginal = new ObjectEffectValues { effectType = ObjectEffect.EffectType.OnEquip, effectTime = 1f };
            FakeItemComponent baseEffect = new FakeItemComponent(typeof(ObjectEffect)) { Values = baseOriginal };
            target.Components.Add(baseEffect);
            InventoryItemData data = CreateOverridePatch("RE02",
                Override(new ObjectEffectValues { effectType = ObjectEffect.EffectType.OnEquip },
                    new ObjectEffectValues { effectTime = 4f }));
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.Same(baseOriginal, baseEffect.Values);
            Assert.Same(bellOriginal, bell.Values);
            ObjectEffectValues appliedBase = Assert.IsType<ObjectEffectValues>(baseEffect.AppliedValues);
            Assert.False(appliedBase is IncorruptHandBellValues);
            Assert.Equal(new[] { "apply-values:ObjectEffect" }, host.Calls.ToArray());
            Assert.Equal(50f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.Same(bell, target.Components[0]);
            Assert.False(bell.Destroyed);

            Assert.True(applier.Revert());
            Assert.Same(baseOriginal, baseEffect.Values);
            Assert.Same(bellOriginal, bell.Values);
        }

        [Fact]
        public void AnUnregisteredBellValuesSubtypeIsDiagnosedAndNeverPartiallyWritten()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            FakeItemComponent bell = AddBell(target, OriginalBell(50f));
            string singleOverrideType = typeof(UnregisteredIncorruptHandBellValues).AssemblyQualifiedName!;
            string json = "{\"itemId\":\"RE02\",\"effectOverrides\":[{\"match\":{\"$type\":\"" + singleOverrideType
                + "\",\"interactionDistance\":50.0},\"values\":{\"$type\":\"" + singleOverrideType
                + "\",\"interactionDistance\":12.5}}]}";
            InventoryItemData data = JsonConvert.DeserializeObject<InventoryItemData>(json, Settings)!;
            Assert.All(data.effectOverrides, entry =>
            {
                Assert.IsType<UnregisteredIncorruptHandBellValues>(entry.match);
                Assert.IsType<UnregisteredIncorruptHandBellValues>(entry.values);
            });
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());
            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("Invalid effectOverrides[0]")
                && diagnostic.Contains("registered"));
            Assert.Empty(host.Calls);
            Assert.Equal(50f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.True(applier.Revert());
            Assert.Empty(host.Calls);
        }

        [Fact]
        public void UnsupportedPresentationFieldsInJsonAreDiagnosedAndNeverWritten()
        {
            string json = "{\"itemId\":\"RE02\",\"effectOverrides\":[{\"match\":{\"$type\":\""
                + BellValuesTypeName + ", StatsFramework\",\"interactionDistance\":50.0},\"values\":{\"$type\":\""
                + BellValuesTypeName + ", StatsFramework\",\"audioId\":\"MOD_AUDIO\",\"intensityConfiguration\":[],"
                + "\"audioIntensity\":4,\"haloColor\":{},\"haloDuration\":9.0}}]}";
            InventoryItemData data = JsonConvert.DeserializeObject<InventoryItemData>(json, Settings)!;
            ObjectEffectOverrideValues entry = Assert.Single(data.effectOverrides);
            Assert.IsType<IncorruptHandBellValues>(entry.match);
            IncorruptHandBellValues values = Assert.IsType<IncorruptHandBellValues>(entry.values);
            Assert.Null(values.interactionDistance);

            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            IncorruptHandBellValues original = OriginalBell(50f);
            FakeItemComponent bell = AddBell(target, original);
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("Invalid effectOverrides[0]")
                && diagnostic.Contains("write"));
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
            Assert.True(applier.Revert());
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
        }

        [Fact]
        public void UnsupportedPresentationFieldsMixedWithSupportedFieldsAreDiagnosedForBothSides()
        {
            string json = "{\"itemId\":\"RE02\",\"effectOverrides\":[{\"match\":{\"$type\":\""
                + BellValuesTypeName + ", StatsFramework\",\"interactionDistance\":50.0},\"values\":{\"$type\":\""
                + BellValuesTypeName + ", StatsFramework\",\"interactionDistance\":12.5,\"audioId\":\"MOD_AUDIO\",\"haloDuration\":9.0}}]}";
            InventoryItemData data = JsonConvert.DeserializeObject<InventoryItemData>(json, Settings)!;
            ObjectEffectOverrideValues entry = Assert.Single(data.effectOverrides);
            IncorruptHandBellValues values = Assert.IsType<IncorruptHandBellValues>(entry.values);
            Assert.Equal(12.5f, values.interactionDistance);

            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            IncorruptHandBellValues original = OriginalBell(50f);
            FakeItemComponent bell = AddBell(target, original);
            var applier = new ItemPatchApplier(data, host);

            Assert.True(applier.Apply());

            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("Invalid effectOverrides[0]")
                && diagnostic.Contains("refusing to write unsupported fields in `values`")
                && diagnostic.Contains("audioId")
                && diagnostic.Contains("haloDuration"));
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
            Assert.Equal(50f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);

            string matchJson = "{\"itemId\":\"RE02\",\"effectOverrides\":[{\"match\":{\"$type\":\""
                + BellValuesTypeName + ", StatsFramework\",\"interactionDistance\":50.0,\"intensityConfiguration\":[],"
                + "\"audioIntensity\":4},\"values\":{\"$type\":\"" + BellValuesTypeName
                + ", StatsFramework\",\"interactionDistance\":12.5}}]}";
            InventoryItemData matchData = JsonConvert.DeserializeObject<InventoryItemData>(matchJson, Settings)!;
            var matchApplier = new ItemPatchApplier(matchData, host);

            Assert.True(matchApplier.Apply());

            Assert.Contains(host.Diagnostics, diagnostic =>
                diagnostic.Contains("Invalid effectOverrides[0]")
                && diagnostic.Contains("refusing to match on unsupported fields in `match`")
                && diagnostic.Contains("audioIntensity")
                && diagnostic.Contains("intensityConfiguration"));
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
            Assert.Equal(50f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.True(matchApplier.Revert());
            Assert.Empty(host.Calls);
            Assert.Same(original, bell.Values);
        }

        [Fact]
        public void ABellOverrideSurvivesRepeatedPassesAndDeactivationRestoresTheCapturedDistance()
        {
            var host = new FakeItemPatchHost();
            FakeItemTarget target = host.AddTarget("RE02", isRelic: true);
            IncorruptHandBellValues original = OriginalBell(50f);
            FakeItemComponent bell = AddBell(target, original);
            InventoryItemData data = CreateOverridePatch("RE02",
                Override(new IncorruptHandBellValues { interactionDistance = 50f },
                    new IncorruptHandBellValues { interactionDistance = 8.5f }));
            string dtoBefore = Serialize(data);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            InventoryItemStatsPatch patch = CreateItemPatch("bell-override", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Equal(8.5f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.Single(target.Components);
            Assert.Same(bell, target.Components[0]);
            Assert.NotEmpty(host.Calls);
            int callsAfterFirstPass = host.Calls.Count;
            Assert.Equal(dtoBefore, Serialize(data));
            Assert.Contains("apply-values:IncorruptHandBell", host.Calls);
            Assert.DoesNotContain("destroy:IncorruptHandBell", host.Calls);
            Assert.DoesNotContain("add:IncorruptHandBell", host.Calls);

            session.RunItemPass();
            Assert.Equal(callsAfterFirstPass, host.Calls.Count);
            Assert.Single(target.Components);
            Assert.Same(bell, target.Components[0]);
            Assert.Equal(8.5f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.Equal(dtoBefore, Serialize(data));

            int callsBeforeDeactivate = host.Calls.Count;
            session.Deactivate(patch);

            Assert.False(session.GetApplier(data).IsApplied);
            Assert.Equal(50f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.Equal(3f, Assert.IsType<IncorruptHandBellValues>(bell.Values).timeToWait);
            Assert.Single(target.Components);
            Assert.Same(bell, target.Components[0]);
            Assert.False(bell.Destroyed);
            Assert.Equal(callsBeforeDeactivate + 1, host.Calls.Count);
            Assert.Equal("apply-values:IncorruptHandBell", host.Calls[host.Calls.Count - 1]);
            Assert.Equal(dtoBefore, Serialize(data));
            int callsAfterDeactivate = host.Calls.Count;

            session.RunItemPass();
            Assert.Equal(callsAfterDeactivate, host.Calls.Count);
            Assert.Equal(50f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.Equal(dtoBefore, Serialize(data));

            session.SetActive(patch, true);
            session.RunItemPass();
            Assert.True(session.GetApplier(data).IsApplied);
            Assert.Equal(8.5f, Assert.IsType<IncorruptHandBellValues>(bell.Values).interactionDistance);
            Assert.Single(target.Components);
            Assert.Same(bell, target.Components[0]);
            Assert.Equal(dtoBefore, Serialize(data));
        }

        [Fact]
        public void TheExactValuesAdapterReadsAndWritesTheVanillaBellFieldInPlace()
        {
            var bell = (IncorruptHandBell)FormatterServices.GetUninitializedObject(typeof(IncorruptHandBell));
            FieldInfo field = typeof(IncorruptHandBell).GetField(
                "interactionDistance", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            Assert.NotNull(field);
            field.SetValue(bell, 50f);

            var reader = new IncorruptHandBellValues();
            reader.GetValueFrom((object)bell);
            Assert.Equal(50f, reader.interactionDistance);
            Assert.Equal(ObjectEffect.EffectType.OnEquip, reader.effectType);

            var writer = new IncorruptHandBellValues { interactionDistance = 12.5f };
            writer.SetValueTo((object)bell);
            Assert.Equal(12.5f, (float)field.GetValue(bell));

            var nullWriter = new IncorruptHandBellValues();
            nullWriter.SetValueTo((object)bell);
            Assert.Equal(12.5f, (float)field.GetValue(bell));
        }

        private static IncorruptHandBellValues OriginalBell(float distance)
        {
            return new IncorruptHandBellValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                abilityName = "",
                limitTime = false,
                effectTime = 0f,
                usePrayerDurationAddition = false,
                triggerOnlyOnce = true,
                onlyWhenUsingPrayer = false,
                percentToExecute = 100,
                pingTime = 0.4f,
                timeToWait = 3f,
                useWhenCastingPrayer = true,
                conditions = new List<ObjectEffect.Condition>(),
                stoppingConditions = new List<ObjectEffect.Condition>(),
                activationFxSound = "",
                interactionDistance = distance,
            };
        }

        private static FakeItemComponent AddBell(FakeItemTarget target, IncorruptHandBellValues values)
        {
            var component = new FakeItemComponent(typeof(IncorruptHandBell)) { Values = values };
            target.Components.Add(component);
            return component;
        }

        private static FakeItemComponent AddItemFlag(FakeItemTarget target, ItemFlagValues values)
        {
            var component = new FakeItemComponent(typeof(ItemFlag)) { Values = values };
            target.Components.Add(component);
            return component;
        }

        private static ObjectEffectOverrideValues Override(ObjectEffectValues match, ObjectEffectValues values)
        {
            return new ObjectEffectOverrideValues { match = match, values = values };
        }

        private static InventoryItemData CreateOverridePatch(string itemId, params ObjectEffectOverrideValues[] overrides)
        {
            return new InventoryItemData(itemId) { effectOverrides = overrides.ToList() };
        }

        private static InventoryItemStatsPatch CreateItemPatch(string name, InventoryItemData data)
        {
            return new InventoryItemStatsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
        }

        private static string Serialize(InventoryItemData data)
        {
            return JsonConvert.SerializeObject(data, Formatting.None, Settings);
        }

        private sealed class UnregisteredIncorruptHandBellValues : IncorruptHandBellValues
        {
        }
    }
}
