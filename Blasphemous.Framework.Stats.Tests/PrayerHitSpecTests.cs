using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats.SubComponents.Prayers;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Covers the per-pass prayer spec: keying by the effect's canonical prayer target rather than the
    /// owning item, last-writer-wins for one target, and the session feeding the spec to the patches.
    /// </summary>
    [Collection("VanillaItemEffectRegistry")]
    public sealed class PrayerHitSpecTests
    {
        [Fact]
        public void EmptySpecLeavesEveryTargetInactive()
        {
            PrayerHitSpec spec = PrayerHitSpec.Empty;

            Assert.False(spec.PR03.IsActive());
            Assert.False(spec.PR07.IsActive());
            Assert.False(spec.PR09.IsActive());
            Assert.False(spec.PR12.IsActive());
            Assert.False(spec.PR14.IsActive());
        }

        [Fact]
        public void ResolveActivatesTheTargetEachEffectBelongsTo()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new List<ObjectEffectValues>
            {
                new PenitentLightBeamEffectValues { penitentColorWhileCasting = "#112233FF", hitData = CreateHitData(11f) },
                new PenitentMultishotEffectValues { beamsCount = 5, delayBetweenHitsSeconds = 0.3f, slowTimeDuration = 2f, beamShootSound = "sound" },
                new PenitentDivineLightEffectValues { totalPrayerDuration = 4f, totalLightningBoltsCount = 3 },
                new PenitentAreaAttackValues { hitData = CreateHitData(12f) },
                new PenitentCrawlerOrbsEffectValues { hitData = CreateHitData(14f) },
            });

            Assert.True(spec.PR03.IsActive());
            Assert.True(spec.PR07.IsActive());
            Assert.True(spec.PR09.IsActive());
            Assert.True(spec.PR12.IsActive());
            Assert.True(spec.PR14.IsActive());

            Assert.Equal("#112233FF", spec.PR03PenitentColorWhileCasting);
            Assert.Equal(5, spec.PR07BeamsCount);
            Assert.Equal(0.3f, spec.PR07DelayBetweenHitsSeconds);
            Assert.Equal(2f, spec.PR07SlowTimeDuration);
            Assert.Equal("sound", spec.PR07BeamShootSound);
            Assert.Equal(4f, spec.PR09TotalPrayerDuration);
            Assert.Equal(3, spec.PR09TotalLightningBoltsCount);
            Assert.Equal(11f, spec.PR03.basePrayerDamage);
            Assert.Equal(12f, spec.PR12.basePrayerDamage);
            Assert.Equal(14f, spec.PR14.basePrayerDamage);
        }

        [Fact]
        public void KeyingIsByEffectTargetRatherThanOwningItem()
        {
            // The PR09 effect is carried by a bead entry, so an owning-item-id lookup would miss it
            var bead = new InventoryItemData("RB01")
            {
                effectAdditions = [new PenitentDivineLightEffectValues { totalPrayerDuration = 7f }],
            };
            var prayer = new InventoryItemData("PR09")
            {
                effectAdditions = [new PenitentAreaAttackValues { hitData = CreateHitData(3f) }],
            };

            PrayerHitSpec spec = PrayerHitSpec.Resolve(
                bead.effectAdditions.Concat(prayer.effectAdditions));

            Assert.True(spec.PR09.IsActive());
            Assert.Equal(7f, spec.PR09TotalPrayerDuration);
            Assert.True(spec.PR12.IsActive());
            Assert.Equal(3f, spec.PR12.basePrayerDamage);
            Assert.False(spec.PR14.IsActive());
        }

        [Fact]
        public void LaterAdditionForTheSameTargetWins()
        {
            PrayerHitSpec spec = PrayerHitSpec.Resolve(new List<ObjectEffectValues>
            {
                new PenitentDivineLightEffectValues { totalPrayerDuration = 2f, hitData = CreateHitData(5f) },
                new PenitentDivineLightEffectValues { totalPrayerDuration = 9f },
            });

            // The later addition replaces the earlier one, so its unset hit data does not keep the old value
            Assert.Equal(9f, spec.PR09TotalPrayerDuration);
            Assert.Null(spec.PR09.basePrayerDamage);
            Assert.Null(spec.PR09TotalLightningBoltsCount);
        }

        [Fact]
        public void PassResolvesTheSpecFromTheActiveAdditions()
        {
            var host = new FakeItemPatchHost();
            host.AddTarget("PR09", isPrayer: true);
            var session = new PatchSession { Host = host, IsGameSceneLoaded = () => true };
            var data = new InventoryItemData("PR09")
            {
                effectAdditions = [new PenitentDivineLightEffectValues { totalPrayerDuration = 4f }],
            };
            InventoryItemStatsPatch patch = CreatePatch("pr09", data);
            session.Register(patch);
            session.SetActive(patch, true);

            session.RunItemPass();

            Assert.True(session.PrayerSpec.PR09.IsActive());
            Assert.Equal(4f, session.PrayerSpec.PR09TotalPrayerDuration);

            // Deactivating drops the additions from the next spec
            session.Deactivate(patch);

            Assert.False(session.PrayerSpec.PR09.IsActive());
            Assert.Null(session.PrayerSpec.PR09TotalPrayerDuration);
        }

        [Fact]
        public void EveryTargetKeepsTheFrameworkHitDefaults()
        {
            // A patch file written before the split only sets basePrayerDamage, so the targets have
            // to keep the defaults the old HitPatchController statics seeded
            PrayerHitSpec spec = PrayerHitSpec.Resolve(
            [
                new PenitentCrawlerOrbsEffectValues { hitData = new HitPatchData { basePrayerDamage = 150f } },
                new PenitentMultishotEffectValues { hitData = new HitPatchData { basePrayerDamage = 80f } },
                new PenitentAreaAttackValues(),
            ]);

            Assert.True(spec.PR14.IsActive());
            Assert.Equal(150f, spec.PR14.basePrayerDamage);
            Assert.Equal(1f, spec.PR14.prayerBonusEfficiency);
            Assert.Equal(0f, spec.PR14.baseDamage);
            Assert.Equal(0f, spec.PR14.attackDamageMultiplier);
            Assert.Equal(0f, spec.PR07.attackDamageMultiplier);
            Assert.True(spec.PR12.IsActive());
            Assert.Null(spec.PR12.basePrayerDamage);
            Assert.Equal(0.35f, spec.PR07.prayerBonusEfficiency);
            Assert.False(spec.PR03.IsActive());
            Assert.Equal(1f, spec.PR03.prayerBonusEfficiency);
        }
        private static HitPatchData CreateHitData(float basePrayerDamage)
        {
            return new HitPatchData
            {
                basePrayerDamage = basePrayerDamage,
                prayerBonusEfficiency = 1f,
            };
        }

        private static InventoryItemStatsPatch CreatePatch(string name, InventoryItemData data)
        {
            return new InventoryItemStatsPatch
            {
                name = name,
                activeType = BaseStatsPatch.ActiveType.Manually,
                statsPatches = [data],
            };
        }
    }
}
