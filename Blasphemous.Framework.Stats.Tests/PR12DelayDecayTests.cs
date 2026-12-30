using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.Patches.ItemPatches;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using Blasphemous.NewbieEltonLibs.Serialization;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// PR12's independent per-target delay decay. Synthetic iterators prove only the wait
    /// projection; real native ordering, Unity waits and in-game evidence remain pending.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PR12DelayDecayTests
    {
        private const string Pr12 = "PR12";

        [Fact]
        public void OmittedDelayDecayIsAbsentAndExplicitZeroAndPositiveRoundTrip()
        {
            InventoryItemData omitted = ReadBack(Serialize(new InventoryItemData(Pr12)));
            Assert.Null(omitted.runtimeTuning);

            InventoryItemData data = ReadBack(Serialize(new InventoryItemData(Pr12)
            {
                runtimeTuning = Tuning(0f),
            }));
            Assert.Equal(0f, data.runtimeTuning.pr12.delayDecayCoefficient);

            data = ReadBack(Serialize(new InventoryItemData(Pr12)
            {
                runtimeTuning = Tuning(0.35f),
            }));
            Assert.Equal(0.35f, data.runtimeTuning.pr12.delayDecayCoefficient);
        }

        [Fact]
        public void InvalidDelayDecayIsRejectedAndDiagnosedWithoutPublishing()
        {
            foreach (float invalid in new[] { -0.1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Fixture f = CreateFixture();
                InventoryItemData data = ReadBack(Serialize(new InventoryItemData(Pr12)
                {
                    runtimeTuning = Tuning(invalid),
                }));

                PrayerRuntimeApplyResult result = f.Port.Acquire(
                    new object(), f.Target, data.itemId, data.runtimeTuning);

                Assert.True(result.Rejected);
                Assert.Null(f.Port.PR12DelayDecayCoefficientOverride);
                Assert.Equal(0.8f, f.Port.ResolvePR12DelayDecayCoefficient());
                Assert.False(f.Port.TryResolvePR12DelayDecayOverride(out _));
                string diagnostic = Assert.Single(f.Runtime.Diagnostics);
                Assert.Contains("PR12", diagnostic);
                Assert.Contains("accepted-target delay-decay coefficient", diagnostic);
                Assert.Contains("must be a finite, non-negative number", diagnostic);
            }
        }

        [Fact]
        public void WrongOwnerAndUnknownPR12FieldsAreRejectedWithoutRemapping()
        {
            Fixture wrong = CreateFixture("PR03");
            PrayerRuntimeApplyResult wrongResult = wrong.Port.Acquire(
                new object(), wrong.Target, "PR03", Tuning(0.5f));
            Assert.True(wrongResult.Rejected);
            Assert.Null(wrong.Port.PR12DelayDecayCoefficientOverride);
            Assert.Contains("PR12", Assert.Single(wrong.Runtime.Diagnostics));

            Fixture unknown = CreateFixture();
            string json = Serialize(new InventoryItemData(Pr12) { runtimeTuning = Tuning(0.5f) });
            JObject root = JObject.Parse(json);
            ((JObject)root["runtimeTuning"]!["pr12"]!)["decayScale"] = 2f;
            InventoryItemData data = ReadBack(root.ToString(Formatting.None));
            PrayerRuntimeApplyResult unknownResult = unknown.Port.Acquire(
                new object(), unknown.Target, Pr12, data.runtimeTuning);
            Assert.True(unknownResult.Rejected);
            Assert.Null(unknown.Port.PR12DelayDecayCoefficientOverride);
            Assert.Contains("decayScale", Assert.Single(unknown.Runtime.Diagnostics));
        }

        [Fact]
        public void PublishedOverrideIsIdempotentUpdatableAndReleasedBackToNative()
        {
            Fixture f = CreateFixture();
            object owner = new object();

            Assert.True(f.Port.Acquire(owner, f.Target, Pr12, Tuning(0.5f)).Published);
            Assert.Equal(0.5f, f.Port.PR12DelayDecayCoefficientOverride);
            Assert.Equal(0.5f, f.Port.ResolvePR12DelayDecayCoefficient());
            Assert.True(f.Port.TryResolvePR12DelayDecayOverride(out float resolved));
            Assert.Equal(0.5f, resolved);

            Assert.True(f.Port.Acquire(owner, f.Target, Pr12, Tuning(0.5f)).AlreadyApplied);
            Assert.True(f.Port.Acquire(owner, f.Target, Pr12, Tuning(0f)).Published);
            Assert.Equal(0f, f.Port.ResolvePR12DelayDecayCoefficient());

            PrayerRuntimeReleaseResult release = f.Port.Release(owner);
            Assert.True(release.HadBinding);
            Assert.True(release.Restored);
            Assert.Null(f.Port.PR12DelayDecayCoefficientOverride);
            Assert.Equal(0.8f, f.Port.ResolvePR12DelayDecayCoefficient());
            Assert.False(f.Port.TryResolvePR12DelayDecayOverride(out _));
            Assert.Empty(f.Runtime.Diagnostics);
        }

        [Fact]
        public void ConflictingOwnerCannotReplaceThePublishedOverride()
        {
            Fixture f = CreateFixture();
            object first = new object();
            object second = new object();
            Assert.True(f.Port.Acquire(first, f.Target, Pr12, Tuning(0.5f)).Published);

            Assert.True(f.Port.Acquire(second, f.Target, Pr12, Tuning(0.2f)).Rejected);

            Assert.Equal(0.5f, f.Port.ResolvePR12DelayDecayCoefficient());
            Assert.Contains("already owned", Assert.Single(f.Runtime.Diagnostics));
            Assert.True(f.Port.Release(first).Restored);
        }

        [Fact]
        public void SyntheticAcceptedTargetWaitsFollowTheCoefficientWithoutChangingOtherYields()
        {
            object marker = new object();
            var inner = new ScriptedEnumerator(
                Wait(1f), marker, Wait(0.8f), Wait(0.64f));
            var adjusted = new PR12DelayDecayEnumerator(inner, 0.5f);

            Assert.True(adjusted.MoveNext());
            Assert.Equal(1f, Seconds(adjusted.Current), 5);
            Assert.True(adjusted.MoveNext());
            Assert.Same(marker, adjusted.Current);
            Assert.True(adjusted.MoveNext());
            Assert.Equal(0.5f, Seconds(adjusted.Current), 5);
            Assert.True(adjusted.MoveNext());
            Assert.Equal(0.25f, Seconds(adjusted.Current), 5);
            Assert.False(adjusted.MoveNext());
            adjusted.Dispose();
            Assert.True(inner.Disposed);
        }

        [Fact]
        public void ZeroCoefficientYieldsZeroDelayAfterTheFirstAcceptedTarget()
        {
            var adjusted = new PR12DelayDecayEnumerator(
                new ScriptedEnumerator(Wait(0.35f), Wait(0.28f), Wait(0.224f)), 0f);

            Assert.True(adjusted.MoveNext());
            Assert.Equal(0.35f, Seconds(adjusted.Current), 5);
            Assert.True(adjusted.MoveNext());
            Assert.Equal(0f, Seconds(adjusted.Current), 5);
            Assert.True(adjusted.MoveNext());
            Assert.Equal(0f, Seconds(adjusted.Current), 5);
        }

        [Fact]
        public void NativeWaitDecayIsUnchangedWhenTheProjectionHasNativeRatio()
        {
            var adjusted = new PR12DelayDecayEnumerator(
                new ScriptedEnumerator(Wait(1f), Wait(0.8f), Wait(0.64f)), 0.8f);

            Assert.True(adjusted.MoveNext());
            Assert.Equal(1f, Seconds(adjusted.Current), 5);
            Assert.True(adjusted.MoveNext());
            Assert.Equal(0.8f, Seconds(adjusted.Current), 5);
            Assert.True(adjusted.MoveNext());
            Assert.Equal(0.64f, Seconds(adjusted.Current), 5);
        }

        [Fact]
        public void DelayPatchTargetsOnlyTheNativePR12CoroutineAndProjectionIsNotInjectedByDefault()
        {
            Type patch = typeof(PenitentAreaAttack_DamageCoroutine_PR12DelayDecay_Patch);
            var info = (HarmonyPatch)Attribute.GetCustomAttribute(patch, typeof(HarmonyPatch));
            Assert.NotNull(info);
            Assert.Equal(typeof(Tools.Items.PenitentAreaAttack), info.info.declaringType);
            Assert.Equal("DamageCoroutine", info.info.methodName);
            MethodInfo postfix = patch.GetMethod(
                "Postfix", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(postfix);
            Assert.NotNull(postfix!.GetCustomAttribute<HarmonyPostfix>());
            Assert.Contains(postfix.GetParameters(), p =>
                p.ParameterType == typeof(IEnumerator) && p.Name == "__result");

            Fixture f = CreateFixture();
            Assert.False(f.Port.TryResolvePR12DelayDecayOverride(out _));
            Assert.Equal(0.8f, f.Port.ResolvePR12DelayDecayCoefficient());
        }

        private static WaitForSeconds Wait(float seconds)
        {
            var wait = (WaitForSeconds)FormatterServices.GetUninitializedObject(typeof(WaitForSeconds));
            FieldInfo field = typeof(WaitForSeconds).GetField("m_Seconds", BindingFlags.Instance | BindingFlags.Public);
            Assert.NotNull(field);
            field!.SetValue(wait, seconds);
            return wait;
        }

        private static float Seconds(object value)
        {
            Assert.IsType<WaitForSeconds>(value);
            return (float)typeof(WaitForSeconds)
                .GetField("m_Seconds", BindingFlags.Instance | BindingFlags.Public)!
                .GetValue(value)!;
        }

        private static InventoryItemData ReadBack(string json)
        {
            return JsonConvert.DeserializeObject<InventoryItemData>(
                json, JsonSerializerSettingsFactory.CreateStatsPatchSettings())!;
        }

        private static string Serialize(InventoryItemData data)
        {
            return JsonConvert.SerializeObject(
                data, Formatting.None, JsonSerializerSettingsFactory.CreateStatsPatchSettings());
        }

        private static PrayerRuntimeTuning Tuning(float? coefficient)
        {
            return new PrayerRuntimeTuning
            {
                pr12 = new PR12PrayerRuntimeTuning { delayDecayCoefficient = coefficient },
            };
        }

        private static Fixture CreateFixture(string itemId = Pr12)
        {
            var items = new FakeItemPatchHost();
            FakeItemTarget target = items.AddTarget(itemId, isPrayer: true);
            var runtime = new FakePrayerRuntimeHost();
            var port = new PrayerRuntimeStatePort(runtime);
            return new Fixture { Target = target, Runtime = runtime, Port = port };
        }

        private sealed class Fixture
        {
            internal FakeItemTarget Target { get; set; } = null!;
            internal FakePrayerRuntimeHost Runtime { get; set; } = null!;
            internal PrayerRuntimeStatePort Port { get; set; } = null!;
        }

        private sealed class ScriptedEnumerator : IEnumerator, IDisposable
        {
            private readonly object[] _yields;
            private int _index = -1;
            internal ScriptedEnumerator(params object[] yields) { _yields = yields; }
            internal bool Disposed { get; private set; }
            public object? Current => _index >= 0 && _index < _yields.Length ? _yields[_index] : null;
            public bool MoveNext() => ++_index < _yields.Length;
            public void Reset() => _index = -1;
            public void Dispose() => Disposed = true;
        }
    }
}
