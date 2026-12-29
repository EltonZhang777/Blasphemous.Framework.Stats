using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Framework.Inventory;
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
    /// Pins the shared Relic ObjectEffect consumption matrix to the static vanilla evidence. The
    /// probes below mirror the relevant branches of ObjectEffect and EventManager as pure data; they
    /// are not a Unity runtime test and do not simulate frame timing or random rolls.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class RelicObjectEffectConsumptionMatrixTests
    {
        private const string Reveal = "REVEAL_FAITH_PLATFORMS";
        private const string Bell = "INCORRUPT_HAND_BELL";

        [Fact]
        public void EveryTriggerHasATruthfulRelicRow()
        {
            ObjectEffect.EffectType[] all = (ObjectEffect.EffectType[])Enum.GetValues(typeof(ObjectEffect.EffectType));
            Assert.Equal(
                all.Select(x => x.ToString()).OrderBy(x => x, StringComparer.Ordinal),
                RelicObjectEffectConsumptionMatrix.Triggers.Select(x => x.EffectType.ToString()).OrderBy(x => x, StringComparer.Ordinal));

            var expected = new Dictionary<ObjectEffect.EffectType, RelicEffectTriggerReach>
            {
                [ObjectEffect.EffectType.OnEquip] = RelicEffectTriggerReach.RuntimeEffective,
                [ObjectEffect.EffectType.OnUse] = RelicEffectTriggerReach.UnsupportedOnRelic,
                [ObjectEffect.EffectType.OnHitEnemy] = RelicEffectTriggerReach.RuntimeEffective,
                [ObjectEffect.EffectType.OnInitialization] = RelicEffectTriggerReach.RuntimeEffective,
                [ObjectEffect.EffectType.OnUpdate] = RelicEffectTriggerReach.RuntimeEffective,
                [ObjectEffect.EffectType.OnHitReceived] = RelicEffectTriggerReach.RuntimeEffective,
                [ObjectEffect.EffectType.OnceOnTimer] = RelicEffectTriggerReach.RuntimeEffective,
                [ObjectEffect.EffectType.OnBreakBreakable] = RelicEffectTriggerReach.RuntimeEffective,
                [ObjectEffect.EffectType.OnKillEnemy] = RelicEffectTriggerReach.RuntimeEffective,
                [ObjectEffect.EffectType.OnAdquisition] = RelicEffectTriggerReach.RuntimeEffective,
                [ObjectEffect.EffectType.OnPenitentDead] = RelicEffectTriggerReach.NotDispatchedToRelic,
                [ObjectEffect.EffectType.OnAbilityCast] = RelicEffectTriggerReach.ConditionalOnAbilityResolution,
            };

            foreach (KeyValuePair<ObjectEffect.EffectType, RelicEffectTriggerReach> pair in expected)
            {
                RelicEffectTriggerRow row = RelicObjectEffectConsumptionMatrix.Trigger(pair.Key);
                Assert.Equal(pair.Value, row.Reach);
                Assert.False(string.IsNullOrWhiteSpace(row.Evidence));
                Assert.False(string.IsNullOrWhiteSpace(row.Notes));
                Assert.Contains("ObjectEffect.cs", row.Evidence);
            }

            RelicEffectTriggerRow onUse = RelicObjectEffectConsumptionMatrix.Trigger(ObjectEffect.EffectType.OnUse);
            Assert.Contains("non-Prayer", onUse.Evidence);
            RelicEffectTriggerRow dead = RelicObjectEffectConsumptionMatrix.Trigger(ObjectEffect.EffectType.OnPenitentDead);
            Assert.Contains("InventoryManager.OnPenitentDead", dead.Evidence);
            Assert.Contains("no Relic", dead.Evidence);
        }

        [Fact]
        public void TheMatrixCoversEveryMappedRelicEffectField()
        {
            string[] dtoFields = typeof(ObjectEffectValues)
                .GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(field => field.Name)
                .Concat(new[] { nameof(ItemFlagValues.flagName) })
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(
                dtoFields,
                RelicObjectEffectConsumptionMatrix.Fields
                    .Select(field => field.FieldName)
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToArray());
            Assert.Equal(15, RelicObjectEffectConsumptionMatrix.Fields.Count);

            foreach (RelicEffectFieldRow row in RelicObjectEffectConsumptionMatrix.Fields)
            {
                Assert.True(row.RuntimeEffectiveOnRelic, $"{row.FieldName} is expected to be runtime-effective in some Relic configuration.");
                Assert.False(string.IsNullOrWhiteSpace(row.Applicability));
                Assert.False(string.IsNullOrWhiteSpace(row.InertWhen));
                Assert.False(string.IsNullOrWhiteSpace(row.VanillaEvidence));
                if (row.FieldName == nameof(ItemFlagValues.flagName))
                {
                    Assert.Equal(typeof(ItemFlag).Name, row.SourceType);
                    Assert.Contains("EventManager.SetFlag", row.VanillaEvidence);
                }
                else
                {
                    Assert.Equal(typeof(ObjectEffect).Name, row.SourceType);
                    Assert.Contains("ObjectEffect.cs", row.VanillaEvidence);
                }
            }
        }

        [Fact]
        public void EveryRuntimeEffectiveFieldIsExercisedByAVanillaConsumptionProbe()
        {
            Dictionary<string, Action> probes = CreateConsumptionProbes();
            Assert.Equal(
                RelicObjectEffectConsumptionMatrix.Fields
                    .Where(field => field.RuntimeEffectiveOnRelic)
                    .Select(field => field.FieldName)
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToArray(),
                probes.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray());
            Assert.Equal(15, probes.Count);

            foreach (KeyValuePair<string, Action> probe in probes)
                probe.Value();
        }

        [Fact]
        public void InertCombinationsProduceTruthfulDiagnostics()
        {
            var cases = new List<(string Name, ObjectEffectValues Values, bool IsItemFlag, string[] Fragments)>
            {
                ("OnUse is unsupported on a Relic",
                    Effect(values => values.effectType = ObjectEffect.EffectType.OnUse),
                    false,
                    new[] { "OnUse", "non-Prayer", "no runtime effect" }),
                ("OnPenitentDead is not dispatched to Relics",
                    Effect(values => values.effectType = ObjectEffect.EffectType.OnPenitentDead),
                    false,
                    new[] { "OnPenitentDead", "wearRellics", "no runtime effect" }),
                ("OnAbilityCast without an ability name cannot run",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnAbilityCast;
                        values.abilityName = "";
                    }),
                    false,
                    new[] { "OnAbilityCast", "abilityName", "Update returns" }),
                ("abilityName is ignored outside OnAbilityCast",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.abilityName = "SomeAbility";
                    }),
                    false,
                    new[] { "abilityName", "ignored unless effectType is OnAbilityCast" }),
                ("duration fields are ignored without LimitTime",
                    Effect(values =>
                    {
                        values.limitTime = false;
                        values.effectTime = 5f;
                        values.usePrayerDurationAddition = true;
                    }),
                    false,
                    new[] { "effectTime", "usePrayerDurationAddition", "limitTime is true", "no EffectTime countdown" }),
                ("LimitTime duration fields are shadowed by PingTime on OnUpdate",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnUpdate;
                        values.limitTime = true;
                        values.triggerOnlyOnce = true;
                        values.effectTime = 5f;
                        values.usePrayerDurationAddition = true;
                    }),
                    false,
                    new[] { "effectTime does not set the countdown", "usePrayerDurationAddition is not read", "PingTime branch" }),
                ("LimitTime duration fields are shadowed by PingTime when triggerOnlyOnce is false",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.limitTime = true;
                        values.triggerOnlyOnce = false;
                        values.effectTime = 5f;
                        values.usePrayerDurationAddition = true;
                    }),
                    false,
                    new[] { "effectTime does not set the countdown", "usePrayerDurationAddition is not read", "PingTime branch" }),
                ("pingTime is ignored for a one-shot non-OnUpdate trigger",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.triggerOnlyOnce = true;
                        values.pingTime = 0.2f;
                    }),
                    false,
                    new[] { "pingTime", "OnUpdate or triggerOnlyOnce is false" }),
                ("timeToWait is ignored outside OnceOnTimer",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.timeToWait = 5f;
                    }),
                    false,
                    new[] { "timeToWait", "OnceOnTimer" }),
                ("hit-only fields are ignored on OnEquip",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.onlyWhenUsingPrayer = false;
                        values.percentToExecute = 50;
                    }),
                    false,
                    new[] { "onlyWhenUsingPrayer", "percentToExecute", "hit-triggered multi type" }),
                ("timer-dependent fields are ignored when no countdown can start",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.limitTime = false;
                        values.triggerOnlyOnce = true;
                        values.stoppingConditions = new List<ObjectEffect.Condition>
                        {
                            CreateCondition(ObjectEffect.ConditionType.WhenExecutionDone, 1f),
                        };
                        values.useWhenCastingPrayer = false;
                    }),
                    false,
                    new[] { "stoppingConditions", "useWhenCastingPrayer", "no countdown timer can start" }),
                ("a zero EffectTime without a prayer-duration addition cannot arm a LimitTime countdown",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.limitTime = true;
                        values.triggerOnlyOnce = true;
                        values.effectTime = 0f;
                        values.usePrayerDurationAddition = false;
                        values.stoppingConditions = new List<ObjectEffect.Condition>
                        {
                            CreateCondition(ObjectEffect.ConditionType.WhenExecutionDone, 1f),
                        };
                        values.useWhenCastingPrayer = false;
                    }),
                    false,
                    new[] { "stoppingConditions", "useWhenCastingPrayer", "no countdown timer can start" }),
                ("a hit trigger at 100 percent takes no random application roll",
                    Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnHitEnemy;
                        values.percentToExecute = 100;
                    }),
                    false,
                    new[] { "percentToExecute is 100 or greater", "does not roll", "percentToExecute < 100" }),
                ("an empty activation sound is silent",
                    Effect(values => values.activationFxSound = ""),
                    false,
                    new[] { "activationFxSound is the empty string", "PlayFxSound returns", "no activation sound" }),
                ("empty ItemFlag name is inert data",
                    new ItemFlagValues
                    {
                        effectType = ObjectEffect.EffectType.OnEquip,
                        flagName = "",
                        limitTime = false,
                    },
                    true,
                    new[] { "ItemFlag.flagName is null or empty", "EventManager.SetFlag returns early", "IsApplied" }),
                ("RE02 bell flag writes engine state without a vanilla gameplay consumer",
                    new ItemFlagValues
                    {
                        effectType = ObjectEffect.EffectType.OnEquip,
                        flagName = Bell,
                        limitTime = false,
                    },
                    true,
                    new[] { Bell, "no vanilla gameplay consumer", "engine state only", "not gameplay-driving" }),
                ("RE03 empty flag name writes no flag state",
                    new ItemFlagValues
                    {
                        effectType = ObjectEffect.EffectType.OnEquip,
                        flagName = "",
                        limitTime = false,
                    },
                    true,
                    new[] { "ItemFlag.flagName is null or empty", "no flag state is written" }),
                ("RE07 empty flag name writes no flag state",
                    new ItemFlagValues
                    {
                        effectType = ObjectEffect.EffectType.OnEquip,
                        flagName = "",
                        limitTime = false,
                    },
                    true,
                    new[] { "ItemFlag.flagName is null or empty", "no flag state is written" }),
            };

            foreach ((string name, ObjectEffectValues values, bool isItemFlag, string[] fragments) in cases)
            {
                string text = string.Join(" ", RelicObjectEffectConsumptionMatrix.DescribeInertness(values, isItemFlag));
                foreach (string fragment in fragments)
                    Assert.True(text.Contains(fragment), $"{name}: expected `{fragment}` in `{text}`.");
            }
        }

        [Fact]
        public void TheRevealFaithPlatformsFlagHasNoInertnessDiagnosticAndIsGameplayDriving()
        {
            var values = new ItemFlagValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                flagName = Reveal,
                limitTime = false,
                triggerOnlyOnce = true,
            };

            Assert.Empty(RelicObjectEffectConsumptionMatrix.DescribeInertness(values, isItemFlag: true));
            Assert.Equal(RelicFlagCoverage.GameplayDriving, RelicObjectEffectConsumptionMatrix.ClassifyFlag(Reveal));
        }

        [Fact]
        public void OnlyTheAuditedRevealFlagIsClaimedAsGameplayDriving()
        {
            Assert.Equal(2, RelicObjectEffectConsumptionMatrix.FlagConsumers.Count);
            RelicFlagConsumerRow reveal = RelicObjectEffectConsumptionMatrix.FlagConsumer(Reveal);
            Assert.Equal("RE01", reveal.CarrierItemId);
            Assert.True(reveal.HasVanillaGameplayConsumer);
            Assert.Contains("FaithPlatform.cs", reveal.Evidence);

            RelicFlagConsumerRow bell = RelicObjectEffectConsumptionMatrix.FlagConsumer(Bell);
            Assert.Equal("RE02", bell.CarrierItemId);
            Assert.False(bell.HasVanillaGameplayConsumer);
            Assert.Contains("no gameplay reader", bell.Evidence);

            Assert.Equal(RelicFlagCoverage.GameplayDriving, RelicObjectEffectConsumptionMatrix.ClassifyFlag(Reveal));
            Assert.Equal(RelicFlagCoverage.EngineStateOnly, RelicObjectEffectConsumptionMatrix.ClassifyFlag(Bell));
            Assert.Equal(RelicFlagCoverage.EngineStateOnly, RelicObjectEffectConsumptionMatrix.ClassifyFlag("SOME_UNAUDITED_FLAG"));
            Assert.Equal(RelicFlagCoverage.NoEffect, RelicObjectEffectConsumptionMatrix.ClassifyFlag(""));
            Assert.Equal(RelicFlagCoverage.NoEffect, RelicObjectEffectConsumptionMatrix.ClassifyFlag(null));
        }

        private static Dictionary<string, Action> CreateConsumptionProbes()
        {
            return new Dictionary<string, Action>
            {
                [nameof(ObjectEffectValues.effectType)] = () =>
                {
                    Assert.True(IsTimeBasedEvent(Effect(values => values.effectType = ObjectEffect.EffectType.OnUpdate)));
                    Assert.False(IsTimeBasedEvent(Effect(values => values.effectType = ObjectEffect.EffectType.OnEquip)));
                    Assert.True(IsHitTrigger(ObjectEffect.EffectType.OnHitEnemy));
                    Assert.False(IsHitTrigger(ObjectEffect.EffectType.OnEquip));
                },
                [nameof(ObjectEffectValues.abilityName)] = () =>
                {
                    Assert.True(AbilityCastCanRun(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnAbilityCast;
                        values.abilityName = "SomeAbility";
                    }), abilityResolved: true));
                    Assert.False(AbilityCastCanRun(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnAbilityCast;
                        values.abilityName = null;
                    }), abilityResolved: true));
                    Assert.False(AbilityCastCanRun(Effect(values => values.abilityName = "SomeAbility"), abilityResolved: true));
                },
                [nameof(ObjectEffectValues.limitTime)] = () =>
                {
                    Assert.Equal(5f, DurationSeconds(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.limitTime = true;
                        values.effectTime = 5f;
                    }), prayerAddition: 2f));
                    Assert.Equal(0f, DurationSeconds(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.limitTime = false;
                        values.effectTime = 5f;
                    }), prayerAddition: 2f));
                    Assert.Equal(0f, DurationSeconds(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnUpdate;
                        values.limitTime = true;
                        values.triggerOnlyOnce = true;
                        values.effectTime = 5f;
                    }), prayerAddition: 2f));
                    Assert.False(KeepsMultiHitApplied(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnHitEnemy;
                        values.limitTime = false;
                    })));
                    Assert.True(KeepsMultiHitApplied(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnHitEnemy;
                        values.limitTime = true;
                    })));
                },
                [nameof(ObjectEffectValues.effectTime)] = () =>
                {
                    Assert.Equal(3f, DurationSeconds(Effect(values =>
                    {
                        values.limitTime = true;
                        values.effectTime = 3f;
                    }), prayerAddition: 0f));
                    Assert.Equal(8f, DurationSeconds(Effect(values =>
                    {
                        values.limitTime = true;
                        values.effectTime = 8f;
                    }), prayerAddition: 0f));
                    Assert.Equal(0f, DurationSeconds(Effect(values =>
                    {
                        values.limitTime = true;
                        values.triggerOnlyOnce = false;
                        values.effectTime = 8f;
                    }), prayerAddition: 0f));
                },
                [nameof(ObjectEffectValues.usePrayerDurationAddition)] = () =>
                {
                    Assert.Equal(10f, DurationSeconds(Effect(values =>
                    {
                        values.limitTime = true;
                        values.effectTime = 8f;
                        values.usePrayerDurationAddition = true;
                    }), prayerAddition: 2f));
                    Assert.Equal(8f, DurationSeconds(Effect(values =>
                    {
                        values.limitTime = true;
                        values.effectTime = 8f;
                        values.usePrayerDurationAddition = false;
                    }), prayerAddition: 2f));
                    Assert.Equal(0f, DurationSeconds(Effect(values =>
                    {
                        values.limitTime = true;
                        values.triggerOnlyOnce = false;
                        values.effectTime = 8f;
                        values.usePrayerDurationAddition = true;
                    }), prayerAddition: 2f));
                },
                [nameof(ObjectEffectValues.triggerOnlyOnce)] = () =>
                {
                    Assert.False(IsTimeBasedEvent(Effect(values => values.triggerOnlyOnce = true)));
                    Assert.True(IsTimeBasedEvent(Effect(values => values.triggerOnlyOnce = false)));
                    Assert.Equal(0f, PingInterval(Effect(values =>
                    {
                        values.triggerOnlyOnce = true;
                        values.pingTime = 1.2f;
                    })));
                    Assert.Equal(1.2f, PingInterval(Effect(values =>
                    {
                        values.triggerOnlyOnce = false;
                        values.pingTime = 1.2f;
                    })));
                },
                [nameof(ObjectEffectValues.onlyWhenUsingPrayer)] = () =>
                {
                    Assert.True(HitGate(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnHitEnemy;
                        values.onlyWhenUsingPrayer = false;
                    }), prayerCasting: false));
                    Assert.False(HitGate(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnHitEnemy;
                        values.onlyWhenUsingPrayer = true;
                    }), prayerCasting: false));
                    Assert.True(HitGate(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnHitEnemy;
                        values.onlyWhenUsingPrayer = true;
                    }), prayerCasting: true));
                },
                [nameof(ObjectEffectValues.percentToExecute)] = () =>
                {
                    ObjectEffectValues low = Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnHitEnemy;
                        values.percentToExecute = 20;
                    });
                    ObjectEffectValues high = Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnHitEnemy;
                        values.percentToExecute = 80;
                    });
                    Assert.False(RandomRollAllowsApply(low, roll: 50));
                    Assert.True(RandomRollAllowsApply(high, roll: 50));
                    Assert.True(RandomRollAllowsApply(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnHitEnemy;
                        values.percentToExecute = 100;
                    }), roll: 99));
                },
                [nameof(ObjectEffectValues.pingTime)] = () =>
                {
                    Assert.Equal(0.4f, PingInterval(Effect(values =>
                    {
                        values.triggerOnlyOnce = false;
                        values.pingTime = 0.4f;
                    })));
                    Assert.Equal(1.2f, PingInterval(Effect(values =>
                    {
                        values.triggerOnlyOnce = false;
                        values.pingTime = 1.2f;
                    })));
                    Assert.Equal(0.7f, PingInterval(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnUpdate;
                        values.triggerOnlyOnce = true;
                        values.pingTime = 0.7f;
                    })));
                },
                [nameof(ObjectEffectValues.timeToWait)] = () =>
                {
                    Assert.Equal(3f, InitialTimerWait(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnceOnTimer;
                        values.timeToWait = 3f;
                    })));
                    Assert.Equal(8f, InitialTimerWait(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnceOnTimer;
                        values.timeToWait = 8f;
                    })));
                    Assert.Equal(0f, InitialTimerWait(Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.timeToWait = 8f;
                    })));
                },
                [nameof(ObjectEffectValues.useWhenCastingPrayer)] = () =>
                {
                    Assert.False(PausesCountdownDuringPrayer(Effect(values =>
                    {
                        values.limitTime = true;
                        values.effectTime = 5f;
                        values.useWhenCastingPrayer = true;
                    }), prayerCasting: true));
                    Assert.True(PausesCountdownDuringPrayer(Effect(values =>
                    {
                        values.limitTime = true;
                        values.effectTime = 5f;
                        values.useWhenCastingPrayer = false;
                    }), prayerCasting: true));
                    Assert.False(PausesCountdownDuringPrayer(Effect(values =>
                    {
                        values.limitTime = false;
                        values.effectTime = 5f;
                        values.useWhenCastingPrayer = false;
                    }), prayerCasting: true));
                    Assert.False(PausesCountdownDuringPrayer(Effect(values =>
                    {
                        values.limitTime = true;
                        values.triggerOnlyOnce = true;
                        values.effectTime = 0f;
                        values.usePrayerDurationAddition = false;
                        values.useWhenCastingPrayer = false;
                    }), prayerCasting: true));
                },
                [nameof(ObjectEffectValues.conditions)] = () =>
                {
                    ObjectEffectValues noConditions = Effect(_ => { });
                    ObjectEffectValues needsExecution = Effect(values =>
                    {
                        values.effectType = ObjectEffect.EffectType.OnEquip;
                        values.conditions = new List<ObjectEffect.Condition>
                        {
                            CreateCondition(ObjectEffect.ConditionType.WhenExecutionDone, 1f),
                        };
                    });
                    Assert.True(CheckAllApplyingConditions(noConditions, executionDone: false));
                    Assert.False(CheckAllApplyingConditions(needsExecution, executionDone: false));
                    Assert.True(CheckAllApplyingConditions(needsExecution, executionDone: true));
                },
                [nameof(ObjectEffectValues.stoppingConditions)] = () =>
                {
                    ObjectEffectValues noStopping = Effect(values =>
                    {
                        values.limitTime = true;
                        values.effectTime = 5f;
                    });
                    ObjectEffectValues stopsOnExecution = Effect(values =>
                    {
                        values.limitTime = true;
                        values.effectTime = 5f;
                        values.stoppingConditions = new List<ObjectEffect.Condition>
                        {
                            CreateCondition(ObjectEffect.ConditionType.WhenExecutionDone, 1f),
                        };
                    });
                    Assert.False(StoppingConditionStopsCountdown(noStopping, executionDone: true));
                    Assert.True(StoppingConditionStopsCountdown(stopsOnExecution, executionDone: true));
                    Assert.False(StoppingConditionStopsCountdown(stopsOnExecution, executionDone: false));
                    Assert.False(StoppingConditionStopsCountdown(Effect(values =>
                    {
                        values.limitTime = false;
                        values.triggerOnlyOnce = true;
                        values.stoppingConditions = stopsOnExecution.stoppingConditions;
                    }), executionDone: true));
                    Assert.False(StoppingConditionStopsCountdown(Effect(values =>
                    {
                        values.limitTime = true;
                        values.triggerOnlyOnce = true;
                        values.effectTime = 0f;
                        values.usePrayerDurationAddition = false;
                        values.stoppingConditions = stopsOnExecution.stoppingConditions;
                    }), executionDone: true));
                },
                [nameof(ObjectEffectValues.activationFxSound)] = () =>
                {
                    Assert.True(PlaysActivationSound(Effect(values => values.activationFxSound = "SOME_SOUND")));
                    Assert.False(PlaysActivationSound(Effect(values => values.activationFxSound = "")));
                    Assert.False(PlaysActivationSound(Effect(values => values.activationFxSound = null)));
                },
                [nameof(ItemFlagValues.flagName)] = () =>
                {
                    Assert.True(EventManagerSetFlagWrites(Reveal));
                    Assert.False(EventManagerSetFlagWrites(""));
                    Assert.False(EventManagerSetFlagWrites(null));
                    Assert.Equal(RelicFlagCoverage.GameplayDriving, RelicObjectEffectConsumptionMatrix.ClassifyFlag(Reveal));
                    Assert.Equal(RelicFlagCoverage.EngineStateOnly, RelicObjectEffectConsumptionMatrix.ClassifyFlag(Bell));
                    Assert.Equal(RelicFlagCoverage.NoEffect, RelicObjectEffectConsumptionMatrix.ClassifyFlag(""));
                },
            };
        }

        private static ObjectEffectValues Effect(Action<ObjectEffectValues> configure)
        {
            var values = new ObjectEffectValues
            {
                effectType = ObjectEffect.EffectType.OnEquip,
                limitTime = false,
                effectTime = 0f,
                usePrayerDurationAddition = false,
                triggerOnlyOnce = true,
                onlyWhenUsingPrayer = false,
                percentToExecute = 100,
                pingTime = 0.4f,
                timeToWait = 3f,
                useWhenCastingPrayer = true,
                activationFxSound = "",
            };
            configure(values);
            return values;
        }

        // The test process references the game assembly without a Unity runtime; allocate the plain
        // serializable condition data object without invoking its game-side constructor.
        private static ObjectEffect.Condition CreateCondition(ObjectEffect.ConditionType type, float value)
        {
            var condition = (ObjectEffect.Condition)FormatterServices.GetUninitializedObject(typeof(ObjectEffect.Condition));
            condition.type = type;
            condition.value = value;
            return condition;
        }

        // ObjectEffect.cs:551-554
        private static bool IsTimeBasedEvent(ObjectEffectValues values)
        {
            return values.effectType == ObjectEffect.EffectType.OnUpdate
                || values.effectType == ObjectEffect.EffectType.OnceOnTimer
                || !(values.triggerOnlyOnce ?? true);
        }

        // ObjectEffect.cs:557-560
        private static bool IsHitTrigger(ObjectEffect.EffectType? effectType)
        {
            return effectType == ObjectEffect.EffectType.OnHitEnemy
                || effectType == ObjectEffect.EffectType.OnKillEnemy
                || effectType == ObjectEffect.EffectType.OnHitReceived
                || effectType == ObjectEffect.EffectType.OnBreakBreakable;
        }

        // ObjectEffect.cs:178-194: Type.GetType fails or returns null for an empty name; Update returns while ability is null.
        private static bool AbilityCastCanRun(ObjectEffectValues values, bool abilityResolved)
        {
            return values.effectType == ObjectEffect.EffectType.OnAbilityCast
                && !string.IsNullOrEmpty(values.abilityName)
                && abilityResolved;
        }

        // ObjectEffect.cs:383-394: EffectTime countdown is the else-if after the PingTime branch.
        private static float DurationSeconds(ObjectEffectValues values, float prayerAddition)
        {
            if (!(values.limitTime ?? false))
                return 0f;
            bool usesPingBranch = values.effectType == ObjectEffect.EffectType.OnUpdate
                || !(values.triggerOnlyOnce ?? true);
            if (usesPingBranch)
                return 0f;
            float effectTime = values.effectTime ?? 0f;
            return (values.usePrayerDurationAddition ?? false) ? effectTime + prayerAddition : effectTime;
        }

        // ObjectEffect.cs:390-393: CanBeTriggeredMultiple && !LimitTime resets IsApplied after applying.
        private static bool KeepsMultiHitApplied(ObjectEffectValues values)
        {
            return !(IsHitTrigger(values.effectType) && !(values.limitTime ?? false));
        }

        // ObjectEffect.cs:233-297: hit handlers require !OnlyWhenUsingPrayer or an active prayer cast.
        private static bool HitGate(ObjectEffectValues values, bool prayerCasting)
        {
            return prayerCasting || !(values.onlyWhenUsingPrayer ?? false);
        }

        // ObjectEffect.cs:363-364: Random.Range(0, 100) <= percentToExecute, only below 100 for hit-triggered multiples.
        private static bool RandomRollAllowsApply(ObjectEffectValues values, int roll)
        {
            if (!IsHitTrigger(values.effectType))
                return true;
            int percent = values.percentToExecute ?? 100;
            if (percent >= 100)
                return true;
            return roll <= percent;
        }

        // ObjectEffect.cs:391-393 and 178-194.
        private static float PingInterval(ObjectEffectValues values)
        {
            bool usesPing = values.effectType == ObjectEffect.EffectType.OnUpdate || !(values.triggerOnlyOnce ?? true);
            return usesPing ? (values.pingTime ?? 0.4f) : 0f;
        }

        // ObjectEffect.cs:353-356: Only OnceOnTimer arms timeLeft = TimeToWait before the first application.
        private static float InitialTimerWait(ObjectEffectValues values)
        {
            return values.effectType == ObjectEffect.EffectType.OnceOnTimer ? (values.timeToWait ?? 3f) : 0f;
        }

        // ObjectEffect.cs:353-356, 383-394, 65-139: Update reads the timer only while timeLeft > 0.
        private static bool HasPositiveCountdown(ObjectEffectValues values)
        {
            if (values.effectType == ObjectEffect.EffectType.OnUpdate
                || !(values.triggerOnlyOnce ?? true)
                || values.effectType == ObjectEffect.EffectType.OnceOnTimer)
            {
                return true;
            }
            if (!(values.limitTime ?? false))
                return false;
            return (values.effectTime ?? 0f) > 0f || values.usePrayerDurationAddition == true;
        }

        // ObjectEffect.cs:73-83: Update checks UseWhenCastingPrayer only after timeLeft > 0.
        private static bool PausesCountdownDuringPrayer(ObjectEffectValues values, bool prayerCasting)
        {
            return HasPositiveCountdown(values) && !(values.useWhenCastingPrayer ?? true) && prayerCasting;
        }

        // ObjectEffect.cs:428-461: all conditions must pass; WhenExecutionDone reads IsOnExecution.
        private static bool CheckAllApplyingConditions(ObjectEffectValues values, bool executionDone)
        {
            foreach (ObjectEffect.Condition condition in values.conditions ?? new List<ObjectEffect.Condition>())
            {
                if (condition.type == ObjectEffect.ConditionType.WhenExecutionDone && !executionDone)
                    return false;
            }
            return true;
        }

        // ObjectEffect.cs:73-108 and 464-497: stopping conditions are checked only while timeLeft > 0.
        private static bool StoppingConditionStopsCountdown(ObjectEffectValues values, bool executionDone)
        {
            if (!HasPositiveCountdown(values))
                return false;
            return (values.stoppingConditions ?? new List<ObjectEffect.Condition>())
                .Any(condition => condition.type == ObjectEffect.ConditionType.WhenExecutionDone && executionDone);
        }

        // ObjectEffect.cs:380-388 and 398-405: non-empty ActivationFxSound plays after the effect applies.
        private static bool PlaysActivationSound(ObjectEffectValues values)
        {
            return !string.IsNullOrEmpty(values.activationFxSound);
        }

        // EventManager.cs:82-137: SetFlag returns early for a null or empty id; otherwise it writes a flag entry.
        private static bool EventManagerSetFlagWrites(string? flagName)
        {
            return !string.IsNullOrEmpty(flagName);
        }
    }
}
