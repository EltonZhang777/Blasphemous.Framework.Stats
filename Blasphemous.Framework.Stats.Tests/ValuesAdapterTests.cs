using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.NewbieEltonLibs.Serialization;
using Framework.Inventory;
using Newtonsoft.Json;
using System.Runtime.Serialization;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Pins the dispatch contract of <see cref="ValuesAdapter{TTarget}"/>: typed hits, one-level
    /// fallback, mismatch handling and null targets.
    /// </summary>
    public sealed class ValuesAdapterTests
    {
        private static readonly JsonSerializerSettings Settings =
            JsonSerializerSettingsFactory.CreateStatsPatchSettings();

        [Theory]
        [InlineData("ObjectEffectValues")]
        [InlineData("ObjectEffect_StatValues")]
        public void NonGenericJsonTypeTargetsStillDeserialize(string typeName)
        {
            string qualifiedName =
                $"Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.{typeName}, StatsFramework";
            string json = $"{{\"$type\":\"{qualifiedName}\"}}";

            ObjectEffectValues values =
                JsonConvert.DeserializeObject<ObjectEffectValues>(json, Settings)!;

            Assert.Equal(typeName, values.GetType().Name);
        }

        [Fact]
        public void TypedReadAndWriteCallTheHooks()
        {
            TestRootAdapter adapter = new();
            TestBaseTarget target = new() { Value = "read" };

            adapter.GetValueFrom(target);
            Assert.Equal(1, adapter.ReadCount);

            adapter.SetValueTo(target);
            Assert.Equal(1, adapter.WriteCount);
        }

        [Fact]
        public void ObjectDispatchCallsTheTypedEntryOnAHit()
        {
            TestRootAdapter adapter = new();
            TestBaseTarget target = new();

            adapter.GetValueFrom((object)target);
            Assert.Equal(1, adapter.ReadCount);

            adapter.SetValueTo((object)target);
            Assert.Equal(1, adapter.WriteCount);
        }

        [Fact]
        public void AMoreSpecificTierFallsBackToItsParentTier()
        {
            TestStatAdapter adapter = new();

            adapter.GetValueFrom((object)new TestDerivedTarget());
            Assert.Equal(1, adapter.DerivedReadCount);
            Assert.Equal(1, adapter.ReadCount);

            adapter.GetValueFrom((object)new TestBaseTarget());
            Assert.Equal(1, adapter.DerivedReadCount);
            Assert.Equal(2, adapter.ReadCount);
        }

        [Fact]
        public void MismatchedObjectWarnsAndSkips()
        {
            TestRootAdapter adapter = new();

            adapter.GetValueFrom((object)new object());
            adapter.SetValueTo((object)new object());

            Assert.Equal(0, adapter.ReadCount);
            Assert.Equal(0, adapter.WriteCount);
        }

        [Fact]
        public void NullTargetWarnsAndSkips()
        {
            TestRootAdapter adapter = new();

            adapter.GetValueFrom((TestBaseTarget)null!);
            adapter.SetValueTo((TestBaseTarget)null!);
            adapter.GetValueFrom((object)null!);
            adapter.SetValueTo((object)null!);

            Assert.Equal(0, adapter.ReadCount);
            Assert.Equal(0, adapter.WriteCount);
        }

        [Fact]
        public void BaseAccessorIsUsableWhereADerivedAccessorIsExpected()
        {
            TestRootAdapter adapter = new();
            IValueAccessor<TestDerivedTarget> accessor = adapter;
            TestDerivedTarget target = new();

            accessor.GetValueFrom(target);
            accessor.SetValueTo(target);

            Assert.Equal(1, adapter.ReadCount);
            Assert.Equal(1, adapter.WriteCount);
        }

        [Fact]
        public void DerivedTierInterfaceCallsTheDerivedHooks()
        {
            CountingStatAdapter adapter = new();
            IValueAccessor<ObjectEffect_Stat> accessor = adapter;
            ObjectEffect_Stat target = (ObjectEffect_Stat)FormatterServices
                .GetUninitializedObject(typeof(ObjectEffect_Stat));

            accessor.GetValueFrom(target);
            accessor.SetValueTo(target);

            Assert.Equal(1, adapter.DerivedReadCount);
            Assert.Equal(1, adapter.DerivedWriteCount);
        }

        private class TestBaseTarget
        {
            public string Value { get; set; } = string.Empty;
        }

        private sealed class TestDerivedTarget : TestBaseTarget
        {
        }

        private class TestRootAdapter : ValuesAdapter<TestBaseTarget>
        {
            public int ReadCount { get; private set; }

            public int WriteCount { get; private set; }

            protected override void Read(TestBaseTarget obj)
            {
                ReadCount++;
                Value = obj.Value;
            }

            protected override void Write(TestBaseTarget obj)
            {
                WriteCount++;
                obj.Value = Value;
            }

            public string Value { get; set; } = string.Empty;
        }

        private sealed class CountingStatAdapter : ObjectEffect_StatValues
        {
            public int DerivedReadCount { get; private set; }

            public int DerivedWriteCount { get; private set; }

            protected override void Read(ObjectEffect_Stat obj)
            {
                DerivedReadCount++;
            }

            protected override void Write(ObjectEffect_Stat obj)
            {
                DerivedWriteCount++;
            }
        }

        private sealed class TestStatAdapter : TestRootAdapter
        {
            public int DerivedReadCount { get; private set; }

            public void GetValueFrom(TestDerivedTarget obj)
            {
                DerivedReadCount++;
                base.GetValueFrom((TestBaseTarget)obj);
            }

            public override void GetValueFrom(object obj)
            {
                if (obj is TestDerivedTarget target)
                {
                    GetValueFrom(target);
                }
                else
                {
                    base.GetValueFrom(obj);
                }
            }
        }
    }
}
