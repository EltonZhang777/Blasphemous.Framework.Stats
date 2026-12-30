using Blasphemous.Framework.Stats.Patches;
using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Plain-data <see cref="IPrayerRuntimeHost"/> for exercising the Prayer runtime-state port
    /// without Unity. Fake item targets come from <see cref="FakeItemPatchHost"/>; this host owns
    /// the single fake equipped-sword controller and records every read, write and diagnostic.
    /// </summary>
    internal sealed partial class FakePrayerRuntimeHost : IPrayerRuntimeHost
    {
        private readonly List<string> _calls = [];
        private readonly List<string> _routeCalls = [];
        private readonly List<string> _diagnostics = [];
        private FakeSwordController _controller = null!;
        private FakePR07MultishotController _pr07Controller = null!;
        private FakePR09StormController _pr09Controller = null!;
        private readonly List<PR08ShieldSystemFields> _pr08WriteMasks = [];
        private readonly List<PR08ShieldSystemFields> _pr08RestoreMasks = [];
        private readonly List<PR101GuardianFields> _pr101WriteMasks = [];
        private readonly List<PR101GuardianFields> _pr101RestoreMasks = [];
        private readonly List<PR05CherubSystemFields> _pr05WriteMasks = [];
        private readonly List<PR05CherubSystemFields> _pr05RestoreMasks = [];

        /// <summary>
        /// Simulated shared Penitent DamageMultiplier.Final read by the native guardian hit
        /// formula. It is deliberately read-only: no host operation can write it.
        /// </summary>
        internal const float SharedPenitentDamageMultiplier = 1.5f;

        private readonly List<PR201PlacementFields> _pr201PlacementWriteMasks = [];
        private readonly List<PR201PlacementFields> _pr201PlacementRestoreMasks = [];
        private readonly List<PR201PortalFields> _pr201PortalWriteMasks = [];
        private readonly List<PR201PortalFields> _pr201PortalRestoreMasks = [];
        private readonly List<PR15ToxicCloudEffectFields> _pr15EffectWriteMasks = [];
        private readonly List<PR15ToxicCloudEffectFields> _pr15EffectRestoreMasks = [];
        private readonly List<PR15GeneratedCloudFields> _pr15CloudWriteMasks = [];
        private readonly List<PR15GeneratedCloudFields> _pr15CloudRestoreMasks = [];
        private readonly List<PR203TrapLoopFields> _pr203WriteMasks = [];
        private readonly List<PR203TrapLoopFields> _pr203RestoreMasks = [];
        private readonly List<PR03BeamAreaFields> _pr03WriteMasks = [];
        private readonly List<PR03BeamAreaFields> _pr03RestoreMasks = [];
        private readonly List<PR14ProjectileFields> _pr14WriteMasks = [];
        private readonly List<PR14ProjectileFields> _pr14RestoreMasks = [];
        private readonly List<PR09GeneratedAreaFields> _pr09AreaWriteMasks = [];
        private readonly List<PR09GeneratedAreaFields> _pr09AreaRestoreMasks = [];

        internal IReadOnlyList<string> Calls => _calls;
        internal IReadOnlyList<string> RouteCalls => _routeCalls;
        internal IReadOnlyList<string> Diagnostics => _diagnostics;
        internal FakeSwordController Controller => _controller;
        internal FakePR07MultishotController PR07Controller => _pr07Controller;
        internal FakePR09StormController PR09Controller => _pr09Controller;
        internal IReadOnlyList<PR08ShieldSystemFields> PR08WriteMasks => _pr08WriteMasks;
        internal IReadOnlyList<PR08ShieldSystemFields> PR08RestoreMasks => _pr08RestoreMasks;
        internal int PR08ReadCount { get; private set; }
        internal IReadOnlyList<PR203TrapLoopFields> PR203WriteMasks => _pr203WriteMasks;
        internal IReadOnlyList<PR203TrapLoopFields> PR203RestoreMasks => _pr203RestoreMasks;
        internal int PR203ReadCount { get; private set; }

        /// <summary>
        /// Simulated native <c>Penitent.Stats.PrayerStrengthMultiplier.Final</c>. It is a game
        /// attribute read by the native PR203 effect, not an input the framework may write.
        /// </summary>
        internal float PrayerStrengthMultiplier { get; set; } = 1f;

        /// <summary>
        /// Simulated native <c>Penitent.Stats.PrayerDurationAddition.Final</c>. It is a game
        /// attribute read by the native PR203 coroutine, not an input the framework may write.
        /// </summary>
        internal float PrayerDurationAddition { get; set; }

        internal IReadOnlyList<PR101GuardianFields> PR101WriteMasks => _pr101WriteMasks;
        internal IReadOnlyList<PR101GuardianFields> PR101RestoreMasks => _pr101RestoreMasks;
        internal int PR101ReadCount { get; private set; }
        internal IReadOnlyList<PR05CherubSystemFields> PR05WriteMasks => _pr05WriteMasks;
        internal IReadOnlyList<PR05CherubSystemFields> PR05RestoreMasks => _pr05RestoreMasks;
        internal int PR05ReadCount { get; private set; }
        internal IReadOnlyList<PR201PlacementFields> PR201PlacementWriteMasks => _pr201PlacementWriteMasks;
        internal IReadOnlyList<PR201PlacementFields> PR201PlacementRestoreMasks => _pr201PlacementRestoreMasks;
        internal IReadOnlyList<PR201PortalFields> PR201PortalWriteMasks => _pr201PortalWriteMasks;
        internal IReadOnlyList<PR201PortalFields> PR201PortalRestoreMasks => _pr201PortalRestoreMasks;
        internal int PR201PlacementReadCount { get; private set; }
        internal int PR201PortalReadCount { get; private set; }
        internal IReadOnlyList<PR15ToxicCloudEffectFields> PR15EffectWriteMasks => _pr15EffectWriteMasks;
        internal IReadOnlyList<PR15ToxicCloudEffectFields> PR15EffectRestoreMasks => _pr15EffectRestoreMasks;
        internal IReadOnlyList<PR15GeneratedCloudFields> PR15CloudWriteMasks => _pr15CloudWriteMasks;
        internal IReadOnlyList<PR15GeneratedCloudFields> PR15CloudRestoreMasks => _pr15CloudRestoreMasks;
        internal int PR15EffectReadCount { get; private set; }
        internal int PR15CloudReadCount { get; private set; }
        internal IReadOnlyList<PR03BeamAreaFields> PR03WriteMasks => _pr03WriteMasks;
        internal IReadOnlyList<PR03BeamAreaFields> PR03RestoreMasks => _pr03RestoreMasks;
        internal int PR03ReadCount { get; private set; }
        internal IReadOnlyList<PR14ProjectileFields> PR14WriteMasks => _pr14WriteMasks;
        internal IReadOnlyList<PR14ProjectileFields> PR14RestoreMasks => _pr14RestoreMasks;
        internal int PR14ReadCount { get; private set; }
        internal int PR14SpeedReadCount { get; private set; }
        internal IReadOnlyList<PR09GeneratedAreaFields> PR09AreaWriteMasks => _pr09AreaWriteMasks;
        internal IReadOnlyList<PR09GeneratedAreaFields> PR09AreaRestoreMasks => _pr09AreaRestoreMasks;
        internal int PR09AreaReadCount { get; private set; }
        internal int ReadCount { get; private set; }

        internal FakeSwordController InstallSwordController(float lifeDrain = 0.25f)
        {
            _controller = new FakeSwordController(lifeDrain);
            return _controller;
        }

        internal void RemoveSwordController()
        {
            _controller = null!;
        }

        internal void DestroySwordController()
        {
            if (_controller != null)
                _controller.Alive = false;
        }

        internal FakePR07MultishotController InstallPR07Controller(
            float slowTimeDuration = 0.08f,
            string shotSound = "native-shot",
            float damageStrength = 1.5f,
            object hit = null!,
            float areaWidth = 2f,
            float maxRange = 15f,
            bool canBeParried = false)
        {
            _pr07Controller = new FakePR07MultishotController(
                slowTimeDuration,
                shotSound,
                damageStrength,
                hit ?? "native-hit",
                areaWidth,
                maxRange,
                canBeParried);
            return _pr07Controller;
        }

        internal void RemovePR07Controller()
        {
            _pr07Controller = null!;
        }

        internal void DestroyPR07Controller()
        {
            if (_pr07Controller != null)
                _pr07Controller.Alive = false;
        }

        internal FakePR09StormController InstallPR09Controller(
            float seconds = 2f,
            float offset = 2f,
            int totalAreas = 10,
            float distanceBetweenAreas = 1f,
            int poolSize = 20)
        {
            _pr09Controller = new FakePR09StormController(
                seconds,
                offset,
                totalAreas,
                distanceBetweenAreas,
                poolSize);
            return _pr09Controller;
        }

        internal void RemovePR09Controller()
        {
            _pr09Controller = null!;
        }

        internal void DestroyPR09Controller()
        {
            if (_pr09Controller != null)
                _pr09Controller.Alive = false;
        }

        internal FakePR08ShieldSystem InstallPR08ShieldSystem(
            float radius = 2f,
            float frequency = 2f,
            float followSpeed = 3f,
            float deployTime = 5f,
            float firstShieldStrength = 18f,
            float secondShieldStrength = 18f)
        {
            return new FakePR08ShieldSystem(
                radius,
                frequency,
                followSpeed,
                deployTime,
                firstShieldStrength,
                secondShieldStrength);
        }

        internal void DestroyPR08ShieldSystem(FakePR08ShieldSystem shieldSystem)
        {
            if (shieldSystem != null)
                shieldSystem.Alive = false;
        }

        internal FakePR203TrapLoop InstallPR203TrapLoop(
            object owner,
            int numPulses = 3,
            float waitTimeToShowEachTrap = 0.1f,
            float lightningChargeLapse = 0.05f,
            float waitTimeBetweenPulses = 1.2f,
            float waitTimeToHideEachTrap = 0.1f,
            int baseLightningDamage = 10,
            float effectTimeToPulsesRatio = 0.6f)
        {
            return new FakePR203TrapLoop(
                this,
                owner,
                numPulses,
                waitTimeToShowEachTrap,
                lightningChargeLapse,
                waitTimeBetweenPulses,
                waitTimeToHideEachTrap,
                baseLightningDamage,
                effectTimeToPulsesRatio);
        }

        internal void DestroyPR203TrapLoop(FakePR203TrapLoop loop)
        {
            if (loop != null)
                loop.Alive = false;
        }

        internal FakePR101Guardian InstallPR101Guardian(
            object ownerTarget,
            float baseStrength = 180f,
            float actionCooldown = 0.7f,
            float attackDistance = 2f,
            float followDistanceMin = 2f,
            float followDistanceMax = 5f)
        {
            return new FakePR101Guardian(
                ownerTarget,
                baseStrength,
                actionCooldown,
                attackDistance,
                followDistanceMin,
                followDistanceMax);
        }

        internal void DestroyPR101Guardian(FakePR101Guardian guardian)
        {
            if (guardian != null)
                guardian.Alive = false;
        }

        internal FakePR05CherubSystem InstallPR05CherubSystem(
            float minDistanceAttack = 10f,
            float checkEnemyLapse = 1f,
            float[]? cherubBaseDamages = null)
        {
            return new FakePR05CherubSystem(
                minDistanceAttack,
                checkEnemyLapse,
                cherubBaseDamages);
        }

        internal void DestroyPR05CherubSystem(FakePR05CherubSystem cherubSystem)
        {
            if (cherubSystem != null)
                cherubSystem.Alive = false;
        }

        internal FakePR201Portal InstallPR201Portal(
            float baseStrength = 200f,
            int areaCount = 12,
            float areaDuration = 1f,
            float areaSpacing = 1f)
        {
            return new FakePR201Portal(baseStrength, areaCount, areaDuration, areaSpacing);
        }

        internal void DestroyPR201Portal(FakePR201Portal portal)
        {
            if (portal != null)
                portal.Alive = false;
        }

        internal FakePR03BeamArea InstallPR03BeamArea(
            float timeBetweenTicks = 0.28f,
            float loopSeconds = 1f,
            bool unavoidable = true,
            float groundDetectionRange = 8f)
        {
            return new FakePR03BeamArea(timeBetweenTicks, loopSeconds, unavoidable, groundDetectionRange);
        }

        internal void DestroyPR03BeamArea(FakePR03BeamArea beamArea)
        {
            if (beamArea != null)
                beamArea.Alive = false;
        }

        internal FakePR14Projectile InstallPR14Projectile(
            float projectileSpeed = 16f,
            bool multiHit = true,
            int hitCount = 3,
            float lifetime = 2f,
            bool unavoidable = true,
            float accelerationX = -8f,
            float accelerationY = 0f,
            int directionX = 1)
        {
            return new FakePR14Projectile(
                projectileSpeed,
                multiHit,
                hitCount,
                lifetime,
                unavoidable,
                accelerationX,
                accelerationY,
                directionX);
        }

        internal void DestroyPR14Projectile(FakePR14Projectile projectile)
        {
            if (projectile != null)
                projectile.Alive = false;
        }

        internal FakePR09GeneratedArea InstallPR09GeneratedArea(
            float damage = 20f,
            float timeBetweenTicks = 0.12f,
            float loopSeconds = 0.5f,
            bool unavoidable = true)
        {
            return new FakePR09GeneratedArea(damage, timeBetweenTicks, loopSeconds, unavoidable);
        }

        internal void DestroyPR09GeneratedArea(FakePR09GeneratedArea area)
        {
            if (area != null)
                area.Alive = false;
        }

        internal void ClearRouteCalls()
        {
            _routeCalls.Clear();
        }

        public string GetNativePrayerId(object target)
        {
            return target is FakeItemTarget fake && fake.IsPrayer
                ? fake.ItemId
                : null!;
        }

        public bool IsTargetAlive(object target)
        {
            return target is FakeItemTarget fake && fake.IsPrayer && fake.Alive;
        }

        public object ResolveEquippedSwordController()
        {
            return _controller != null && _controller.Alive ? (object)_controller : null!;
        }

        public bool IsControllerAlive(object controller)
        {
            return ReferenceEquals(_controller, controller)
                && _controller != null
                && _controller.Alive;
        }

        public float ReadEquippedSwordLifeDrain(object controller)
        {
            FakeSwordController fake = ExpectLive(controller);
            ReadCount++;
            _calls.Add("read-drain:" + Format(fake.LifeDrainedByPrayerUse));
            return fake.LifeDrainedByPrayerUse;
        }

        public void WriteEquippedSwordLifeDrain(object controller, float value)
        {
            FakeSwordController fake = ExpectLive(controller);
            _calls.Add("write-drain:" + Format(value));
            fake.LifeDrainedByPrayerUse = value;
        }

        public object ResolvePR07MultishotController()
        {
            return _pr07Controller != null && _pr07Controller.Alive
                ? (object)_pr07Controller
                : null!;
        }

        public bool IsPR07MultishotControllerAlive(object controller)
        {
            return ReferenceEquals(_pr07Controller, controller)
                && _pr07Controller != null
                && _pr07Controller.Alive;
        }

        public PR07MultishotControllerState ReadPR07MultishotController(object controller)
        {
            FakePR07MultishotController fake = ExpectLivePR07(controller);
            _routeCalls.Add(
                "read-pr07:" + Format(fake.SlowTimeDuration) + ":" + fake.ShotSound);
            return new PR07MultishotControllerState
            {
                SlowTimeDuration = fake.SlowTimeDuration,
                ShotSound = fake.ShotSound,
                DamageStrength = fake.DamageStrength,
                Hit = fake.Hit,
                AreaWidth = fake.AreaWidth,
                MaxRange = fake.MaxRange,
                CanBeParried = fake.CanBeParried,
            };
        }

        public void WritePR07MultishotOverride(object controller, PR07MultishotOverride overrides)
        {
            FakePR07MultishotController fake = ExpectLivePR07(controller);
            _routeCalls.Add(
                "write-pr07:" +
                (overrides.SlowTimeDuration.HasValue ? Format(overrides.SlowTimeDuration.Value) : "<omit>") +
                ":" + (overrides.ShotSound ?? "<omit>"));
            if (overrides.SlowTimeDuration.HasValue)
                fake.SlowTimeDuration = overrides.SlowTimeDuration.Value;
            if (overrides.ShotSound != null)
                fake.ShotSound = overrides.ShotSound;
            if (overrides.AreaWidth.HasValue)
                fake.AreaWidth = overrides.AreaWidth.Value;
            if (overrides.MaxRange.HasValue)
                fake.MaxRange = overrides.MaxRange.Value;
            if (overrides.CanBeParried.HasValue)
                fake.CanBeParried = overrides.CanBeParried.Value;
            if (!overrides.PreserveNativeHit)
            {
                fake.DamageStrength = 1f;
                if (overrides.HitData != null)
                    fake.Hit = "modded-hit";
            }
        }

        public void RestorePR07MultishotController(object controller, PR07MultishotControllerState original)
        {
            FakePR07MultishotController fake = ExpectLivePR07(controller);
            _routeCalls.Add(
                "restore-pr07:" + Format(original.SlowTimeDuration) + ":" + original.ShotSound);
            fake.SlowTimeDuration = original.SlowTimeDuration;
            fake.ShotSound = original.ShotSound;
            fake.DamageStrength = original.DamageStrength;
            fake.Hit = original.Hit;
            fake.AreaWidth = original.AreaWidth;
            fake.MaxRange = original.MaxRange;
            fake.CanBeParried = original.CanBeParried;
        }

        public object ResolvePR09StormController()
        {
            return _pr09Controller != null && _pr09Controller.Alive
                ? (object)_pr09Controller
                : null!;
        }

        public bool IsPR09StormControllerAlive(object controller)
        {
            return ReferenceEquals(_pr09Controller, controller)
                && _pr09Controller != null
                && _pr09Controller.Alive;
        }

        public int ReadPR09StormPoolSize(object controller)
        {
            FakePR09StormController fake = ExpectLivePR09(controller);
            _routeCalls.Add("read-pool-pr09:" + fake.PoolSize);
            return fake.PoolSize;
        }

        public PR09StormControllerState ReadPR09StormController(object controller)
        {
            FakePR09StormController fake = ExpectLivePR09(controller);
            _routeCalls.Add(
                "read-pr09:" + Format(fake.Seconds) + ":" + Format(fake.Offset) + ":" +
                fake.TotalAreas + ":" + Format(fake.DistanceBetweenAreas));
            return new PR09StormControllerState
            {
                Seconds = fake.Seconds,
                Offset = fake.Offset,
                TotalAreas = fake.TotalAreas,
                DistanceBetweenAreas = fake.DistanceBetweenAreas,
            };
        }

        public void WritePR09StormOverride(object controller, PR09StormOverride overrides)
        {
            FakePR09StormController fake = ExpectLivePR09(controller);
            _routeCalls.Add(
                "write-pr09:" +
                (overrides.Seconds.HasValue ? Format(overrides.Seconds.Value) : "<omit>") + ":" +
                (overrides.Offset.HasValue ? Format(overrides.Offset.Value) : "<omit>") + ":" +
                (overrides.TotalAreas.HasValue ? overrides.TotalAreas.Value.ToString(CultureInfo.InvariantCulture) : "<omit>") + ":" +
                (overrides.DistanceBetweenAreas.HasValue ? Format(overrides.DistanceBetweenAreas.Value) : "<omit>"));
            if (overrides.Seconds.HasValue)
                fake.Seconds = overrides.Seconds.Value;
            if (overrides.Offset.HasValue)
                fake.Offset = overrides.Offset.Value;
            if (overrides.TotalAreas.HasValue)
                fake.TotalAreas = overrides.TotalAreas.Value;
            if (overrides.DistanceBetweenAreas.HasValue)
                fake.DistanceBetweenAreas = overrides.DistanceBetweenAreas.Value;
        }

        public void RestorePR09StormController(object controller, PR09StormControllerState original)
        {
            FakePR09StormController fake = ExpectLivePR09(controller);
            _routeCalls.Add(
                "restore-pr09:" + Format(original.Seconds) + ":" + Format(original.Offset) + ":" +
                original.TotalAreas + ":" + Format(original.DistanceBetweenAreas));
            fake.Seconds = original.Seconds;
            fake.Offset = original.Offset;
            fake.TotalAreas = original.TotalAreas;
            fake.DistanceBetweenAreas = original.DistanceBetweenAreas;
        }

        public bool IsPR09GeneratedAreaAlive(object generatedOwner)
        {
            return generatedOwner is FakePR09GeneratedArea area
                && area.Alive;
        }

        public PR09GeneratedAreaState ReadPR09GeneratedAreaState(object generatedOwner)
        {
            FakePR09GeneratedArea fake = ExpectLivePR09Area(generatedOwner);
            PR09AreaReadCount++;
            _routeCalls.Add(
                "read-pr09-area:" + Format(fake.Damage) + ":" + Format(fake.TimeBetweenTicks) + ":" +
                Format(fake.LoopSeconds) + ":" + (fake.Unavoidable ? "true" : "false"));
            return new PR09GeneratedAreaState
            {
                Damage = fake.Damage,
                TimeBetweenTicks = fake.TimeBetweenTicks,
                LoopSeconds = fake.LoopSeconds,
                Unavoidable = fake.Unavoidable,
            };
        }

        public void WritePR09GeneratedAreaState(
            object generatedOwner,
            PR09GeneratedAreaState state,
            PR09GeneratedAreaFields fields)
        {
            FakePR09GeneratedArea fake = ExpectLivePR09Area(generatedOwner);
            _pr09AreaWriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr09-area:" + fields + ":" + Format(state.Damage) + ":" +
                Format(state.TimeBetweenTicks) + ":" + Format(state.LoopSeconds) + ":" +
                (state.Unavoidable ? "true" : "false"));
            if ((fields & PR09GeneratedAreaFields.Damage) != 0)
                fake.Damage = state.Damage;
            if ((fields & PR09GeneratedAreaFields.TimeBetweenTicks) != 0)
                fake.TimeBetweenTicks = state.TimeBetweenTicks;
            if ((fields & PR09GeneratedAreaFields.LoopSeconds) != 0)
                fake.LoopSeconds = state.LoopSeconds;
            if ((fields & PR09GeneratedAreaFields.Unavoidable) != 0)
                fake.Unavoidable = state.Unavoidable;
        }

        public void RestorePR09GeneratedAreaState(
            object generatedOwner,
            PR09GeneratedAreaState original,
            PR09GeneratedAreaFields fields)
        {
            FakePR09GeneratedArea fake = ExpectLivePR09Area(generatedOwner);
            _pr09AreaRestoreMasks.Add(fields);
            _routeCalls.Add(
                "restore-pr09-area:" + fields + ":" + Format(original.Damage) + ":" +
                Format(original.TimeBetweenTicks) + ":" + Format(original.LoopSeconds) + ":" +
                (original.Unavoidable ? "true" : "false"));
            if ((fields & PR09GeneratedAreaFields.Damage) != 0)
                fake.Damage = original.Damage;
            if ((fields & PR09GeneratedAreaFields.TimeBetweenTicks) != 0)
                fake.TimeBetweenTicks = original.TimeBetweenTicks;
            if ((fields & PR09GeneratedAreaFields.LoopSeconds) != 0)
                fake.LoopSeconds = original.LoopSeconds;
            if ((fields & PR09GeneratedAreaFields.Unavoidable) != 0)
                fake.Unavoidable = original.Unavoidable;
        }

        public bool IsPR08ShieldSystemAlive(object generatedOwner)
        {
            return generatedOwner is FakePR08ShieldSystem shieldSystem
                && shieldSystem.Alive;
        }

        public bool IsPR08ShieldChildAlive(
            object generatedOwner,
            int childIndex,
            object capturedChild)
        {
            if (childIndex < 0 || childIndex > 1
                || !(generatedOwner is FakePR08ShieldSystem shieldSystem)
                || !shieldSystem.Alive
                || !(capturedChild is FakePR08ShieldChild child)
                || !ReferenceEquals(child.OwnerSystem, shieldSystem)
                || !child.Alive)
            {
                return false;
            }

            return ReferenceEquals(
                childIndex == 0 ? shieldSystem.FirstShield : shieldSystem.SecondShield,
                child);
        }

        public bool TryResolvePR08ShieldChildIndex(
            object generatedOwner,
            object shieldChild,
            out int childIndex)
        {
            childIndex = -1;
            if (!(generatedOwner is FakePR08ShieldSystem shieldSystem)
                || !shieldSystem.Alive
                || !(shieldChild is FakePR08ShieldChild child)
                || !ReferenceEquals(child.OwnerSystem, shieldSystem)
                || !child.Alive)
            {
                return false;
            }

            if (ReferenceEquals(shieldSystem.FirstShield, child))
                childIndex = 0;
            if (ReferenceEquals(shieldSystem.SecondShield, child))
            {
                if (childIndex == 0)
                {
                    childIndex = -1;
                    return false;
                }
                childIndex = 1;
            }
            return childIndex >= 0;
        }

        public PR08ShieldSystemState ReadPR08ShieldSystemState(object generatedOwner)
        {
            FakePR08ShieldSystem fake = ExpectLivePR08(generatedOwner);
            PR08ReadCount++;
            _routeCalls.Add(
                "read-pr08:" + Format(fake.Radius) + ":" + Format(fake.Frequency) + ":" +
                Format(fake.FollowSpeed) + ":" + Format(fake.DeployTime));
            return new PR08ShieldSystemState
            {
                Radius = fake.Radius,
                Frequency = fake.Frequency,
                FollowSpeed = fake.FollowSpeed,
                DeployTime = fake.DeployTime,
                FirstShield = CapturePR08Child(fake.FirstShield),
                SecondShield = CapturePR08Child(fake.SecondShield),
            };
        }

        public void WritePR08ShieldSystemState(
            object generatedOwner,
            PR08ShieldSystemState state,
            PR08ShieldSystemFields fields)
        {
            FakePR08ShieldSystem fake = ExpectLivePR08(generatedOwner);
            _pr08WriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr08:" + fields + ":" +
                Format(state.Radius) + ":" + Format(state.Frequency) + ":" +
                Format(state.FollowSpeed) + ":" + Format(state.DeployTime));

            if ((fields & PR08ShieldSystemFields.Radius) != 0)
                fake.Radius = state.Radius;
            if ((fields & PR08ShieldSystemFields.Frequency) != 0)
                fake.Frequency = state.Frequency;
            if ((fields & PR08ShieldSystemFields.FollowSpeed) != 0)
                fake.FollowSpeed = state.FollowSpeed;
            if ((fields & PR08ShieldSystemFields.DeployTime) != 0)
                fake.DeployTime = state.DeployTime;
            if ((fields & PR08ShieldSystemFields.FirstShieldStrength) != 0)
                WritePR08ChildStrength(fake, 0, state.FirstShield);
            if ((fields & PR08ShieldSystemFields.SecondShieldStrength) != 0)
                WritePR08ChildStrength(fake, 1, state.SecondShield);
        }

        public void RestorePR08ShieldSystemState(
            object generatedOwner,
            PR08ShieldSystemState original,
            PR08ShieldSystemFields fields)
        {
            FakePR08ShieldSystem fake = ExpectLivePR08(generatedOwner);
            _pr08RestoreMasks.Add(fields);
            _routeCalls.Add(
                "restore-pr08:" + fields + ":" +
                Format(original.Radius) + ":" + Format(original.Frequency) + ":" +
                Format(original.FollowSpeed) + ":" + Format(original.DeployTime));

            if ((fields & PR08ShieldSystemFields.Radius) != 0)
                fake.Radius = original.Radius;
            if ((fields & PR08ShieldSystemFields.Frequency) != 0)
                fake.Frequency = original.Frequency;
            if ((fields & PR08ShieldSystemFields.FollowSpeed) != 0)
                fake.FollowSpeed = original.FollowSpeed;
            if ((fields & PR08ShieldSystemFields.DeployTime) != 0)
                fake.DeployTime = original.DeployTime;
            if ((fields & PR08ShieldSystemFields.FirstShieldStrength) != 0)
                WritePR08ChildStrength(fake, 0, original.FirstShield);
            if ((fields & PR08ShieldSystemFields.SecondShieldStrength) != 0)
                WritePR08ChildStrength(fake, 1, original.SecondShield);
        }

        private static PR08ShieldChildState CapturePR08Child(FakePR08ShieldChild child)
        {
            if (child == null || !child.Alive)
                return new PR08ShieldChildState();

            return new PR08ShieldChildState
            {
                Owner = child,
                Strength = child.Strength,
            };
        }

        private void WritePR08ChildStrength(
            FakePR08ShieldSystem fake,
            int childIndex,
            PR08ShieldChildState state)
        {
            if (!IsPR08ShieldChildAlive(fake, childIndex, state.Owner))
            {
                throw new InvalidOperationException(
                    "The fake PR08 shield-child binding must not write a missing or replaced child.");
            }

            ((FakePR08ShieldChild)state.Owner).Strength = state.Strength;
        }

        public bool IsPR101GuardianAlive(object generatedOwner)
        {
            return generatedOwner is FakePR101Guardian guardian
                && guardian.Alive;
        }

        public bool IsPR101GuardianOwnedBy(object generatedOwner, object publishedTarget)
        {
            return generatedOwner is FakePR101Guardian guardian
                && guardian.Alive
                && ReferenceEquals(guardian.OwnerTarget, publishedTarget);
        }

        public PR101GuardianState ReadPR101GuardianState(object generatedOwner)
        {
            FakePR101Guardian fake = ExpectLivePR101(generatedOwner);
            PR101ReadCount++;
            _routeCalls.Add(
                "read-pr101:" + Format(fake.BaseStrength) + ":" + Format(fake.ActionCooldown) + ":" +
                Format(fake.AttackDistance) + ":" + Format(fake.FollowDistanceMin) + ":" +
                Format(fake.FollowDistanceMax));
            return new PR101GuardianState
            {
                BaseStrength = fake.BaseStrength,
                ActionCooldown = fake.ActionCooldown,
                AttackDistance = fake.AttackDistance,
                FollowDistanceMin = fake.FollowDistanceMin,
                FollowDistanceMax = fake.FollowDistanceMax,
            };
        }

        public void WritePR101GuardianState(
            object generatedOwner,
            PR101GuardianState state,
            PR101GuardianFields fields)
        {
            FakePR101Guardian fake = ExpectLivePR101(generatedOwner);
            _pr101WriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr101:" + fields + ":" +
                Format(state.BaseStrength) + ":" + Format(state.ActionCooldown) + ":" +
                Format(state.AttackDistance) + ":" + Format(state.FollowDistanceMin) + ":" +
                Format(state.FollowDistanceMax));

            if ((fields & PR101GuardianFields.BaseStrength) != 0)
                fake.BaseStrength = state.BaseStrength;
            if ((fields & PR101GuardianFields.ActionCooldown) != 0)
                fake.ActionCooldown = state.ActionCooldown;
            if ((fields & PR101GuardianFields.AttackDistance) != 0)
                fake.AttackDistance = state.AttackDistance;
            if ((fields & PR101GuardianFields.FollowDistanceMin) != 0)
                fake.FollowDistanceMin = state.FollowDistanceMin;
            if ((fields & PR101GuardianFields.FollowDistanceMax) != 0)
                fake.FollowDistanceMax = state.FollowDistanceMax;
        }

        public void RestorePR101GuardianState(
            object generatedOwner,
            PR101GuardianState original,
            PR101GuardianFields fields)
        {
            FakePR101Guardian fake = ExpectLivePR101(generatedOwner);
            _pr101RestoreMasks.Add(fields);
            _routeCalls.Add(
                "restore-pr101:" + fields + ":" +
                Format(original.BaseStrength) + ":" + Format(original.ActionCooldown) + ":" +
                Format(original.AttackDistance) + ":" + Format(original.FollowDistanceMin) + ":" +
                Format(original.FollowDistanceMax));

            if ((fields & PR101GuardianFields.BaseStrength) != 0)
                fake.BaseStrength = original.BaseStrength;
            if ((fields & PR101GuardianFields.ActionCooldown) != 0)
                fake.ActionCooldown = original.ActionCooldown;
            if ((fields & PR101GuardianFields.AttackDistance) != 0)
                fake.AttackDistance = original.AttackDistance;
            if ((fields & PR101GuardianFields.FollowDistanceMin) != 0)
                fake.FollowDistanceMin = original.FollowDistanceMin;
            if ((fields & PR101GuardianFields.FollowDistanceMax) != 0)
                fake.FollowDistanceMax = original.FollowDistanceMax;
        }

        public bool IsPR05CherubSystemAlive(object generatedOwner)
        {
            return generatedOwner is FakePR05CherubSystem cherubSystem
                && cherubSystem.Alive;
        }

        public bool IsPR05CherubChildAlive(
            object generatedOwner,
            int childIndex,
            object capturedChild)
        {
            if (childIndex < 0 || childIndex >= PrayerRuntimeGates.PR05CherubSlotCount
                || !(generatedOwner is FakePR05CherubSystem cherubSystem)
                || !cherubSystem.Alive
                || !(capturedChild is FakePR05CherubChild child)
                || !ReferenceEquals(child.OwnerSystem, cherubSystem)
                || !child.Alive)
            {
                return false;
            }

            return ReferenceEquals(cherubSystem.Slots[childIndex], child);
        }

        public bool TryResolvePR05CherubChildIndex(
            object generatedOwner,
            object cherubChild,
            out int childIndex)
        {
            childIndex = -1;
            if (!(generatedOwner is FakePR05CherubSystem cherubSystem)
                || !cherubSystem.Alive
                || !(cherubChild is FakePR05CherubChild child)
                || !ReferenceEquals(child.OwnerSystem, cherubSystem)
                || !child.Alive)
            {
                return false;
            }

            for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
            {
                if (!ReferenceEquals(cherubSystem.Slots[i], child))
                    continue;
                if (childIndex >= 0)
                {
                    childIndex = -1;
                    return false;
                }
                childIndex = i;
            }
            return childIndex >= 0;
        }

        public bool TryResolvePR05CherubSystem(object cherubChild, out object generatedOwner)
        {
            generatedOwner = null!;
            if (!(cherubChild is FakePR05CherubChild child)
                || !child.Alive
                || child.OwnerSystem == null
                || !child.OwnerSystem.Alive)
            {
                return false;
            }

            generatedOwner = child.OwnerSystem;
            return true;
        }

        public PR05CherubSystemState ReadPR05CherubSystemState(object generatedOwner)
        {
            FakePR05CherubSystem fake = ExpectLivePR05(generatedOwner);
            PR05ReadCount++;
            _routeCalls.Add(
                "read-pr05:" + Format(fake.MinDistanceAttack) + ":" + Format(fake.CheckEnemyLapse));
            var state = new PR05CherubSystemState
            {
                MinDistanceAttack = fake.MinDistanceAttack,
                CheckEnemyLapse = fake.CheckEnemyLapse,
            };
            for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
                state.Children[i] = CapturePR05Child(fake.Slots[i]);
            return state;
        }

        public void WritePR05CherubSystemState(
            object generatedOwner,
            PR05CherubSystemState state,
            PR05CherubSystemFields fields)
        {
            FakePR05CherubSystem fake = ExpectLivePR05(generatedOwner);
            _pr05WriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr05:" + fields + ":" +
                Format(state.MinDistanceAttack) + ":" + Format(state.CheckEnemyLapse));

            if ((fields & PR05CherubSystemFields.MinDistanceAttack) != 0)
                fake.MinDistanceAttack = state.MinDistanceAttack;
            if ((fields & PR05CherubSystemFields.CheckEnemyLapse) != 0)
                fake.CheckEnemyLapse = state.CheckEnemyLapse;
            for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
            {
                if ((fields & PR05CherubFields.ChildBit(i)) != 0)
                    WritePR05ChildDamage(fake, i, state.Children[i]);
            }
        }

        public void RestorePR05CherubSystemState(
            object generatedOwner,
            PR05CherubSystemState original,
            PR05CherubSystemFields fields)
        {
            FakePR05CherubSystem fake = ExpectLivePR05(generatedOwner);
            _pr05RestoreMasks.Add(fields);
            _routeCalls.Add(
                "restore-pr05:" + fields + ":" +
                Format(original.MinDistanceAttack) + ":" + Format(original.CheckEnemyLapse));

            if ((fields & PR05CherubSystemFields.MinDistanceAttack) != 0)
                fake.MinDistanceAttack = original.MinDistanceAttack;
            if ((fields & PR05CherubSystemFields.CheckEnemyLapse) != 0)
                fake.CheckEnemyLapse = original.CheckEnemyLapse;
            for (int i = 0; i < PrayerRuntimeGates.PR05CherubSlotCount; i++)
            {
                if ((fields & PR05CherubFields.ChildBit(i)) != 0)
                    WritePR05ChildDamage(fake, i, original.Children[i]);
            }
        }

        private static PR05CherubChildState CapturePR05Child(FakePR05CherubChild child)
        {
            if (child == null || !child.Alive)
                return new PR05CherubChildState();

            return new PR05CherubChildState
            {
                Owner = child,
                BaseDamage = child.BaseDamage,
            };
        }

        private void WritePR05ChildDamage(
            FakePR05CherubSystem fake,
            int childIndex,
            PR05CherubChildState state)
        {
            if (!IsPR05CherubChildAlive(fake, childIndex, state.Owner))
            {
                throw new InvalidOperationException(
                    "The fake PR05 cherub-child binding must not write a missing or replaced child.");
            }

            ((FakePR05CherubChild)state.Owner).BaseDamage = state.BaseDamage;
        }

        public PR201PlacementState ReadPR201PlacementState(object prayerTarget)
        {
            FakeItemTarget fake = ExpectLivePR201Target(prayerTarget);
            PR201PlacementReadCount++;
            _routeCalls.Add(
                "read-pr201-placement:" + Format(fake.VerticalOffset) + ":" +
                Format(fake.HorizontalOffset));
            return new PR201PlacementState
            {
                VerticalOffset = fake.VerticalOffset,
                HorizontalOffset = fake.HorizontalOffset,
            };
        }

        public void WritePR201PlacementState(
            object prayerTarget,
            PR201PlacementState state,
            PR201PlacementFields fields)
        {
            FakeItemTarget fake = ExpectLivePR201Target(prayerTarget);
            _pr201PlacementWriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr201-placement:" + fields + ":" +
                Format(state.VerticalOffset) + ":" + Format(state.HorizontalOffset));
            if ((fields & PR201PlacementFields.VerticalOffset) != 0)
                fake.VerticalOffset = state.VerticalOffset;
            if ((fields & PR201PlacementFields.HorizontalOffset) != 0)
                fake.HorizontalOffset = state.HorizontalOffset;
        }

        public void RestorePR201PlacementState(
            object prayerTarget,
            PR201PlacementState original,
            PR201PlacementFields fields)
        {
            FakeItemTarget fake = ExpectLivePR201Target(prayerTarget);
            _pr201PlacementRestoreMasks.Add(fields);
            _routeCalls.Add(
                "restore-pr201-placement:" + fields + ":" +
                Format(original.VerticalOffset) + ":" + Format(original.HorizontalOffset));
            if ((fields & PR201PlacementFields.VerticalOffset) != 0)
                fake.VerticalOffset = original.VerticalOffset;
            if ((fields & PR201PlacementFields.HorizontalOffset) != 0)
                fake.HorizontalOffset = original.HorizontalOffset;
        }

        public bool IsPR201PortalAlive(object generatedOwner)
        {
            return generatedOwner is FakePR201Portal portal && portal.Alive;
        }

        public PR201PortalState ReadPR201PortalState(object generatedOwner)
        {
            FakePR201Portal fake = ExpectLivePR201Portal(generatedOwner);
            PR201PortalReadCount++;
            _routeCalls.Add(
                "read-pr201-portal:" + Format(fake.BaseStrength) + ":" +
                Format(fake.DamageFactor) + ":" + fake.AreaCount + ":" +
                Format(fake.AreaDuration) + ":" + Format(fake.AreaSpacing));
            return new PR201PortalState
            {
                BaseStrength = fake.BaseStrength,
                DamageFactor = fake.DamageFactor,
                AreaCount = fake.AreaCount,
                AreaDuration = fake.AreaDuration,
                AreaSpacing = fake.AreaSpacing,
            };
        }

        public void WritePR201PortalState(
            object generatedOwner,
            PR201PortalState state,
            PR201PortalFields fields)
        {
            FakePR201Portal fake = ExpectLivePR201Portal(generatedOwner);
            _pr201PortalWriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr201-portal:" + fields + ":" + Format(state.BaseStrength) + ":" +
                Format(state.DamageFactor) + ":" + state.AreaCount + ":" +
                Format(state.AreaDuration) + ":" + Format(state.AreaSpacing));
            if ((fields & PR201PortalFields.BaseStrength) != 0)
                fake.BaseStrength = state.BaseStrength;
            if ((fields & PR201PortalFields.AreaCount) != 0)
                fake.AreaCount = state.AreaCount;
            if ((fields & PR201PortalFields.AreaDuration) != 0)
                fake.AreaDuration = state.AreaDuration;
            if ((fields & PR201PortalFields.AreaSpacing) != 0)
                fake.AreaSpacing = state.AreaSpacing;
            // DamageFactor is a hit-construction input, never a stored portal field.
        }

        public void RestorePR201PortalState(
            object generatedOwner,
            PR201PortalState original,
            PR201PortalFields fields)
        {
            FakePR201Portal fake = ExpectLivePR201Portal(generatedOwner);
            _pr201PortalRestoreMasks.Add(fields);
            _routeCalls.Add(
                "restore-pr201-portal:" + fields + ":" + Format(original.BaseStrength) + ":" +
                Format(original.DamageFactor) + ":" + original.AreaCount + ":" +
                Format(original.AreaDuration) + ":" + Format(original.AreaSpacing));
            if ((fields & PR201PortalFields.BaseStrength) != 0)
                fake.BaseStrength = original.BaseStrength;
            if ((fields & PR201PortalFields.AreaCount) != 0)
                fake.AreaCount = original.AreaCount;
            if ((fields & PR201PortalFields.AreaDuration) != 0)
                fake.AreaDuration = original.AreaDuration;
            if ((fields & PR201PortalFields.AreaSpacing) != 0)
                fake.AreaSpacing = original.AreaSpacing;
        }

        public bool IsPR15ToxicCloudEffectAlive(object effect)
        {
            return effect is FakePR15ToxicCloudEffect fake
                && fake.Alive;
        }

        public bool IsPR15ToxicCloudEffectOwnedBy(object effect, object itemTarget)
        {
            return effect is FakePR15ToxicCloudEffect fake
                && fake.Alive
                && itemTarget is FakeItemTarget target
                && target.Alive
                && ReferenceEquals(fake.Owner, target);
        }

        public bool TryReadPR15ToxicCloudEffectState(
            object effect,
            out PR15ToxicCloudEffectState state,
            out string diagnostic)
        {
            state = null!;
            diagnostic = null!;
            if (!IsPR15ToxicCloudEffectAlive(effect))
            {
                diagnostic = "fake PR15 toxic-cloud effect is stale";
                return false;
            }

            FakePR15ToxicCloudEffect fake = (FakePR15ToxicCloudEffect)effect;
            if (fake.InvalidEffectStructure)
            {
                diagnostic = "fake PR15 toxic-cloud effect is structurally invalid";
                return false;
            }

            PR15EffectReadCount++;
            _routeCalls.Add(
                "read-pr15-effect:" + Format(fake.DamageAmount) + ":" +
                Format(fake.InstantiateLapse) + ":" + Format(fake.OffsetX) + ":" +
                Format(fake.OffsetY));
            state = new PR15ToxicCloudEffectState
            {
                DamageAmount = fake.DamageAmount,
                InstantiationLapse = fake.InstantiateLapse,
                OffsetX = fake.OffsetX,
                OffsetY = fake.OffsetY,
            };
            return true;
        }

        public void WritePR15ToxicCloudEffectState(
            object effect,
            PR15ToxicCloudEffectState state,
            PR15ToxicCloudEffectFields fields)
        {
            FakePR15ToxicCloudEffect fake = ExpectLivePR15Effect(effect);
            _pr15EffectWriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr15-effect:" + fields + ":" + Format(state.DamageAmount) + ":" +
                Format(state.InstantiationLapse) + ":" + Format(state.OffsetX) + ":" +
                Format(state.OffsetY));
            if ((fields & PR15ToxicCloudEffectFields.EffectDamage) != 0)
                fake.DamageAmount = state.DamageAmount;
            if ((fields & PR15ToxicCloudEffectFields.InstantiationInterval) != 0)
                fake.InstantiateLapse = state.InstantiationLapse;
            if ((fields & PR15ToxicCloudEffectFields.SpawnOffsetX) != 0)
                fake.OffsetX = state.OffsetX;
            if ((fields & PR15ToxicCloudEffectFields.SpawnOffsetY) != 0)
                fake.OffsetY = state.OffsetY;
        }

        public void RestorePR15ToxicCloudEffectState(
            object effect,
            PR15ToxicCloudEffectState original,
            PR15ToxicCloudEffectFields fields)
        {
            FakePR15ToxicCloudEffect fake = ExpectLivePR15Effect(effect);
            _pr15EffectRestoreMasks.Add(fields);
            _routeCalls.Add(
                "restore-pr15-effect:" + fields + ":" + Format(original.DamageAmount) + ":" +
                Format(original.InstantiationLapse) + ":" + Format(original.OffsetX) + ":" +
                Format(original.OffsetY));
            if ((fields & PR15ToxicCloudEffectFields.EffectDamage) != 0)
                fake.DamageAmount = original.DamageAmount;
            if ((fields & PR15ToxicCloudEffectFields.InstantiationInterval) != 0)
                fake.InstantiateLapse = original.InstantiationLapse;
            if ((fields & PR15ToxicCloudEffectFields.SpawnOffsetX) != 0)
                fake.OffsetX = original.OffsetX;
            if ((fields & PR15ToxicCloudEffectFields.SpawnOffsetY) != 0)
                fake.OffsetY = original.OffsetY;
        }

        public bool TryResolvePR15GeneratedCloud(
            object effect,
            out object cloud,
            out string diagnostic)
        {
            cloud = null!;
            diagnostic = null!;
            if (!IsPR15ToxicCloudEffectAlive(effect))
            {
                diagnostic = "fake PR15 toxic-cloud effect is stale";
                return false;
            }

            FakePR15ToxicCloudEffect fake = (FakePR15ToxicCloudEffect)effect;
            if (fake.InvalidGeneratedCloudStructure)
            {
                diagnostic = "fake PR15 generated-cloud property is structurally invalid";
                return false;
            }

            cloud = fake.GeneratedCloud!;
            return true;
        }

        public bool IsPR15GeneratedCloudAlive(object generatedOwner)
        {
            return generatedOwner is FakePR15PoisonAreaEffect fake
                && fake.Alive;
        }

        public bool TryReadPR15GeneratedCloudState(
            object generatedOwner,
            out PR15GeneratedCloudState state,
            out string diagnostic)
        {
            state = null!;
            diagnostic = null!;
            if (!IsPR15GeneratedCloudAlive(generatedOwner))
            {
                diagnostic = "fake PR15 generated toxic cloud is stale";
                return false;
            }

            FakePR15PoisonAreaEffect fake = (FakePR15PoisonAreaEffect)generatedOwner;
            if (fake.InvalidCloudStructure)
            {
                diagnostic = "fake PR15 generated toxic cloud is structurally invalid";
                return false;
            }

            PR15CloudReadCount++;
            _routeCalls.Add("read-pr15-cloud:" + Format(fake.EffectLapse));
            state = new PR15GeneratedCloudState { EffectLapse = fake.EffectLapse };
            return true;
        }

        public void WritePR15GeneratedCloudState(
            object generatedOwner,
            PR15GeneratedCloudState state,
            PR15GeneratedCloudFields fields)
        {
            FakePR15PoisonAreaEffect fake = ExpectLivePR15Cloud(generatedOwner);
            _pr15CloudWriteMasks.Add(fields);
            _routeCalls.Add("write-pr15-cloud:" + fields + ":" + Format(state.EffectLapse));
            if ((fields & PR15GeneratedCloudFields.TickLapse) != 0)
                fake.EffectLapse = state.EffectLapse;
        }

        public void RestorePR15GeneratedCloudState(
            object generatedOwner,
            PR15GeneratedCloudState original,
            PR15GeneratedCloudFields fields)
        {
            FakePR15PoisonAreaEffect fake = ExpectLivePR15Cloud(generatedOwner);
            _pr15CloudRestoreMasks.Add(fields);
            _routeCalls.Add("restore-pr15-cloud:" + fields + ":" + Format(original.EffectLapse));
            if ((fields & PR15GeneratedCloudFields.TickLapse) != 0)
                fake.EffectLapse = original.EffectLapse;
        }

        public bool IsPR203TrapLoopAlive(object loopOwner)
        {
            return loopOwner is FakePR203TrapLoop loop
                && loop.Alive;
        }

        public bool IsPR203TrapLoopOwnedBy(object loopOwner, object itemTarget)
        {
            return loopOwner is FakePR203TrapLoop loop
                && loop.Alive
                && itemTarget is FakeItemTarget target
                && target.IsPrayer
                && target.Alive
                && ReferenceEquals(loop.Owner, target);
        }

        public PR203TrapLoopState ReadPR203TrapLoopState(object loopOwner)
        {
            FakePR203TrapLoop fake = ExpectLivePR203(loopOwner);
            PR203ReadCount++;
            _routeCalls.Add(
                "read-pr203:" + fake.NumPulses.ToString(CultureInfo.InvariantCulture) + ":" +
                Format(fake.WaitTimeToShowEachTrap) + ":" +
                Format(fake.LightningChargeLapse) + ":" +
                Format(fake.WaitTimeBetweenPulses) + ":" +
                Format(fake.WaitTimeToHideEachTrap) + ":" +
                fake.BaseLightningDamage.ToString(CultureInfo.InvariantCulture) + ":" +
                Format(fake.EffectTimeToPulsesRatio));
            return new PR203TrapLoopState
            {
                NumPulses = fake.NumPulses,
                WaitTimeToShowEachTrap = fake.WaitTimeToShowEachTrap,
                LightningChargeLapse = fake.LightningChargeLapse,
                WaitTimeBetweenPulses = fake.WaitTimeBetweenPulses,
                WaitTimeToHideEachTrap = fake.WaitTimeToHideEachTrap,
                BaseLightningDamage = fake.BaseLightningDamage,
                EffectTimeToPulsesRatio = fake.EffectTimeToPulsesRatio,
            };
        }

        public void WritePR203TrapLoopState(
            object loopOwner,
            PR203TrapLoopState state,
            PR203TrapLoopFields fields)
        {
            FakePR203TrapLoop fake = ExpectLivePR203(loopOwner);
            _pr203WriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr203:" + fields + ":" +
                state.NumPulses.ToString(CultureInfo.InvariantCulture) + ":" +
                Format(state.WaitTimeToShowEachTrap) + ":" +
                Format(state.LightningChargeLapse) + ":" +
                Format(state.WaitTimeBetweenPulses) + ":" +
                Format(state.WaitTimeToHideEachTrap) + ":" +
                state.BaseLightningDamage.ToString(CultureInfo.InvariantCulture) + ":" +
                Format(state.EffectTimeToPulsesRatio));

            if ((fields & PR203TrapLoopFields.NumPulses) != 0)
                fake.NumPulses = state.NumPulses;
            if ((fields & PR203TrapLoopFields.WaitTimeToShowEachTrap) != 0)
                fake.WaitTimeToShowEachTrap = state.WaitTimeToShowEachTrap;
            if ((fields & PR203TrapLoopFields.LightningChargeLapse) != 0)
                fake.LightningChargeLapse = state.LightningChargeLapse;
            if ((fields & PR203TrapLoopFields.WaitTimeBetweenPulses) != 0)
                fake.WaitTimeBetweenPulses = state.WaitTimeBetweenPulses;
            if ((fields & PR203TrapLoopFields.WaitTimeToHideEachTrap) != 0)
                fake.WaitTimeToHideEachTrap = state.WaitTimeToHideEachTrap;
            if ((fields & PR203TrapLoopFields.BaseLightningDamage) != 0)
                fake.BaseLightningDamage = state.BaseLightningDamage;
            if ((fields & PR203TrapLoopFields.EffectTimeToPulsesRatio) != 0)
                fake.EffectTimeToPulsesRatio = state.EffectTimeToPulsesRatio;
        }

        public void RestorePR203TrapLoopState(
            object loopOwner,
            PR203TrapLoopState original,
            PR203TrapLoopFields fields)
        {
            FakePR203TrapLoop fake = ExpectLivePR203(loopOwner);
            _pr203RestoreMasks.Add(fields);
            _routeCalls.Add(
                "restore-pr203:" + fields + ":" +
                original.NumPulses.ToString(CultureInfo.InvariantCulture) + ":" +
                Format(original.WaitTimeToShowEachTrap) + ":" +
                Format(original.LightningChargeLapse) + ":" +
                Format(original.WaitTimeBetweenPulses) + ":" +
                Format(original.WaitTimeToHideEachTrap) + ":" +
                original.BaseLightningDamage.ToString(CultureInfo.InvariantCulture) + ":" +
                Format(original.EffectTimeToPulsesRatio));

            if ((fields & PR203TrapLoopFields.NumPulses) != 0)
                fake.NumPulses = original.NumPulses;
            if ((fields & PR203TrapLoopFields.WaitTimeToShowEachTrap) != 0)
                fake.WaitTimeToShowEachTrap = original.WaitTimeToShowEachTrap;
            if ((fields & PR203TrapLoopFields.LightningChargeLapse) != 0)
                fake.LightningChargeLapse = original.LightningChargeLapse;
            if ((fields & PR203TrapLoopFields.WaitTimeBetweenPulses) != 0)
                fake.WaitTimeBetweenPulses = original.WaitTimeBetweenPulses;
            if ((fields & PR203TrapLoopFields.WaitTimeToHideEachTrap) != 0)
                fake.WaitTimeToHideEachTrap = original.WaitTimeToHideEachTrap;
            if ((fields & PR203TrapLoopFields.BaseLightningDamage) != 0)
                fake.BaseLightningDamage = original.BaseLightningDamage;
            if ((fields & PR203TrapLoopFields.EffectTimeToPulsesRatio) != 0)
                fake.EffectTimeToPulsesRatio = original.EffectTimeToPulsesRatio;
        }

        public bool IsPR03BeamAreaAlive(object generatedOwner)
        {
            return generatedOwner is FakePR03BeamArea beamArea
                && beamArea.Alive;
        }

        public PR03BeamAreaState ReadPR03BeamAreaState(object generatedOwner)
        {
            FakePR03BeamArea fake = ExpectLivePR03(generatedOwner);
            PR03ReadCount++;
            _routeCalls.Add(
                "read-pr03:" + Format(fake.TimeBetweenTicks) + ":" + Format(fake.LoopSeconds) + ":" +
                (fake.Unavoidable ? "true" : "false") + ":" + Format(fake.GroundDetectionRange));
            return new PR03BeamAreaState
            {
                TimeBetweenTicks = fake.TimeBetweenTicks,
                LoopSeconds = fake.LoopSeconds,
                Unavoidable = fake.Unavoidable,
                GroundDetectionRange = fake.GroundDetectionRange,
            };
        }

        public void WritePR03BeamAreaState(
            object generatedOwner,
            PR03BeamAreaState state,
            PR03BeamAreaFields fields)
        {
            FakePR03BeamArea fake = ExpectLivePR03(generatedOwner);
            _pr03WriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr03:" + fields + ":" +
                Format(state.TimeBetweenTicks) + ":" + Format(state.LoopSeconds) + ":" +
                (state.Unavoidable ? "true" : "false") + ":" + Format(state.GroundDetectionRange));

            if ((fields & PR03BeamAreaFields.TimeBetweenTicks) != 0)
                fake.TimeBetweenTicks = state.TimeBetweenTicks;
            if ((fields & PR03BeamAreaFields.LoopSeconds) != 0)
                fake.LoopSeconds = state.LoopSeconds;
            if ((fields & PR03BeamAreaFields.Unavoidable) != 0)
                fake.Unavoidable = state.Unavoidable;
            if ((fields & PR03BeamAreaFields.GroundDetectionRange) != 0)
                fake.GroundDetectionRange = state.GroundDetectionRange;
        }

        public void RestorePR03BeamAreaState(
            object generatedOwner,
            PR03BeamAreaState original,
            PR03BeamAreaFields fields)
        {
            FakePR03BeamArea fake = ExpectLivePR03(generatedOwner);
            _pr03RestoreMasks.Add(fields);
            _routeCalls.Add(
                "restore-pr03:" + fields + ":" +
                Format(original.TimeBetweenTicks) + ":" + Format(original.LoopSeconds) + ":" +
                (original.Unavoidable ? "true" : "false") + ":" + Format(original.GroundDetectionRange));

            if ((fields & PR03BeamAreaFields.TimeBetweenTicks) != 0)
                fake.TimeBetweenTicks = original.TimeBetweenTicks;
            if ((fields & PR03BeamAreaFields.LoopSeconds) != 0)
                fake.LoopSeconds = original.LoopSeconds;
            if ((fields & PR03BeamAreaFields.Unavoidable) != 0)
                fake.Unavoidable = original.Unavoidable;
            if ((fields & PR03BeamAreaFields.GroundDetectionRange) != 0)
                fake.GroundDetectionRange = original.GroundDetectionRange;
        }

        public bool IsPR14ProjectileAlive(object generatedOwner)
        {
            return generatedOwner is FakePR14Projectile projectile
                && projectile.Alive;
        }

        public PR14ProjectileState ReadPR14ProjectileState(object generatedOwner)
        {
            FakePR14Projectile fake = ExpectLivePR14(generatedOwner);
            PR14ReadCount++;
            return new PR14ProjectileState
            {
                MultiHit = fake.MultiHit,
                HitCount = fake.HitCount,
                Lifetime = fake.Lifetime,
                Unavoidable = fake.Unavoidable,
                AccelerationX = fake.AccelerationX,
                AccelerationY = fake.AccelerationY,
            };
        }

        public float ReadPR14ProjectileSpeed(object generatedOwner)
        {
            FakePR14Projectile fake = ExpectLivePR14(generatedOwner);
            PR14SpeedReadCount++;
            return fake.ProjectileSpeed;
        }

        public void ReadPR14ProjectileDirection(
            object generatedOwner,
            out float directionX,
            out float directionY)
        {
            FakePR14Projectile fake = ExpectLivePR14(generatedOwner);
            if (fake.VelocityDirectionX == 0f && fake.VelocityDirectionY == 0f)
            {
                directionX = 1f;
                directionY = 0f;
                return;
            }

            double length = Math.Sqrt(
                fake.VelocityDirectionX * fake.VelocityDirectionX
                + fake.VelocityDirectionY * fake.VelocityDirectionY);
            directionX = (float)(fake.VelocityDirectionX / length);
            directionY = (float)(fake.VelocityDirectionY / length);
        }

        public void WritePR14ProjectileState(
            object generatedOwner,
            PR14ProjectileState state,
            PR14ProjectileFields fields)
        {
            FakePR14Projectile fake = ExpectLivePR14(generatedOwner);
            _pr14WriteMasks.Add(fields);
            _routeCalls.Add(
                "write-pr14:" + fields + ":" +
                Format(state.ProjectileSpeed) + ":" +
                (state.MultiHit ? "true" : "false") + ":" +
                state.HitCount.ToString(CultureInfo.InvariantCulture) + ":" +
                Format(state.Lifetime) + ":" +
                (state.Unavoidable ? "true" : "false") + ":" +
                Format(state.AccelerationX) + ":" + Format(state.AccelerationY));

            if ((fields & PR14ProjectileFields.ProjectileSpeed) != 0)
            {
                fake.ProjectileSpeed = state.ProjectileSpeed;
                if (state.ProjectileSpeed == 0f)
                {
                    fake.VelocityDirectionX = 0f;
                    fake.VelocityDirectionY = 0f;
                }
                else
                {
                    double length = Math.Sqrt(
                        state.DirectionX * state.DirectionX
                        + state.DirectionY * state.DirectionY);
                    fake.VelocityDirectionX = length > 0d
                        ? (float)(state.DirectionX / length)
                        : 1f;
                    fake.VelocityDirectionY = length > 0d
                        ? (float)(state.DirectionY / length)
                        : 0f;
                }
            }
            if ((fields & PR14ProjectileFields.MultiHit) != 0)
                fake.MultiHit = state.MultiHit;
            if ((fields & PR14ProjectileFields.HitCount) != 0)
                fake.HitCount = state.HitCount;
            if ((fields & PR14ProjectileFields.Lifetime) != 0)
                fake.Lifetime = state.Lifetime;
            if ((fields & PR14ProjectileFields.Unavoidable) != 0)
                fake.Unavoidable = state.Unavoidable;
            if ((fields & PR14ProjectileFields.AccelerationX) != 0)
                fake.AccelerationX = state.AccelerationX;
            if ((fields & PR14ProjectileFields.AccelerationY) != 0)
                fake.AccelerationY = state.AccelerationY;
        }

        public void RestorePR14ProjectileState(
            object generatedOwner,
            PR14ProjectileState original,
            PR14ProjectileFields fields)
        {
            FakePR14Projectile fake = ExpectLivePR14(generatedOwner);
            _pr14RestoreMasks.Add(fields);
            _routeCalls.Add("restore-pr14:" + fields);
            if ((fields & PR14ProjectileFields.ProjectileSpeed) != 0)
            {
                fake.ProjectileSpeed = original.ProjectileSpeed;
                fake.VelocityDirectionX = original.ProjectileSpeed == 0f
                    ? 0f
                    : original.DirectionX;
                fake.VelocityDirectionY = original.ProjectileSpeed == 0f
                    ? 0f
                    : original.DirectionY;
            }
            if ((fields & PR14ProjectileFields.MultiHit) != 0)
                fake.MultiHit = original.MultiHit;
            if ((fields & PR14ProjectileFields.HitCount) != 0)
                fake.HitCount = original.HitCount;
            if ((fields & PR14ProjectileFields.Lifetime) != 0)
                fake.Lifetime = original.Lifetime;
            if ((fields & PR14ProjectileFields.Unavoidable) != 0)
                fake.Unavoidable = original.Unavoidable;
            if ((fields & PR14ProjectileFields.AccelerationX) != 0)
                fake.AccelerationX = original.AccelerationX;
            if ((fields & PR14ProjectileFields.AccelerationY) != 0)
                fake.AccelerationY = original.AccelerationY;
        }

        public void ReportDiagnostic(string message)
        {
            if (!string.IsNullOrEmpty(message))
                _diagnostics.Add(message);
        }

        private FakeSwordController ExpectLive(object controller)
        {
            if (!IsControllerAlive(controller))
                throw new InvalidOperationException("The fake equipped-sword controller is stale.");
            return (FakeSwordController)controller;
        }

        private FakePR07MultishotController ExpectLivePR07(object controller)
        {
            if (!IsPR07MultishotControllerAlive(controller))
                throw new InvalidOperationException("The fake PR07 multishot controller is stale.");
            return (FakePR07MultishotController)controller;
        }

        private FakePR09StormController ExpectLivePR09(object controller)
        {
            if (!IsPR09StormControllerAlive(controller))
                throw new InvalidOperationException("The fake PR09 storm controller is stale.");
            return (FakePR09StormController)controller;
        }

        private FakePR09GeneratedArea ExpectLivePR09Area(object generatedOwner)
        {
            if (!IsPR09GeneratedAreaAlive(generatedOwner))
                throw new InvalidOperationException("The fake PR09 generated area is stale.");
            return (FakePR09GeneratedArea)generatedOwner;
        }

        private FakePR08ShieldSystem ExpectLivePR08(object generatedOwner)
        {
            if (!IsPR08ShieldSystemAlive(generatedOwner))
                throw new InvalidOperationException("The fake PR08 shield system is stale.");
            return (FakePR08ShieldSystem)generatedOwner;
        }

        private FakePR203TrapLoop ExpectLivePR203(object loopOwner)
        {
            if (!IsPR203TrapLoopAlive(loopOwner))
                throw new InvalidOperationException("The fake PR203 trap loop is stale.");
            return (FakePR203TrapLoop)loopOwner;
        }

        private FakePR101Guardian ExpectLivePR101(object generatedOwner)
        {
            if (!IsPR101GuardianAlive(generatedOwner))
                throw new InvalidOperationException("The fake PR101 guardian is stale.");
            return (FakePR101Guardian)generatedOwner;
        }

        private FakePR05CherubSystem ExpectLivePR05(object generatedOwner)
        {
            if (!IsPR05CherubSystemAlive(generatedOwner))
                throw new InvalidOperationException("The fake PR05 cherub system is stale.");
            return (FakePR05CherubSystem)generatedOwner;
        }

        private FakeItemTarget ExpectLivePR201Target(object target)
        {
            if (!(target is FakeItemTarget fake)
                || !fake.IsPrayer
                || !fake.Alive
                || fake.ItemId != PrayerRuntimeGates.PR201Id)
            {
                throw new InvalidOperationException("The fake PR201 Prayer target is stale or not PR201.");
            }
            return fake;
        }

        private FakePR201Portal ExpectLivePR201Portal(object generatedOwner)
        {
            if (!IsPR201PortalAlive(generatedOwner))
                throw new InvalidOperationException("The fake PR201 portal is stale.");
            return (FakePR201Portal)generatedOwner;
        }

        private FakePR15ToxicCloudEffect ExpectLivePR15Effect(object effect)
        {
            if (!IsPR15ToxicCloudEffectAlive(effect))
                throw new InvalidOperationException("The fake PR15 toxic-cloud effect is stale.");
            FakePR15ToxicCloudEffect fake = (FakePR15ToxicCloudEffect)effect;
            if (fake.InvalidEffectStructure)
                throw new InvalidOperationException("The fake PR15 toxic-cloud effect is structurally invalid.");
            return fake;
        }

        private FakePR15PoisonAreaEffect ExpectLivePR15Cloud(object generatedOwner)
        {
            if (!IsPR15GeneratedCloudAlive(generatedOwner))
                throw new InvalidOperationException("The fake PR15 generated toxic cloud is stale.");
            FakePR15PoisonAreaEffect fake = (FakePR15PoisonAreaEffect)generatedOwner;
            if (fake.InvalidCloudStructure)
                throw new InvalidOperationException("The fake PR15 generated toxic cloud is structurally invalid.");
            return fake;
        }

        private FakePR03BeamArea ExpectLivePR03(object generatedOwner)
        {
            if (!IsPR03BeamAreaAlive(generatedOwner))
                throw new InvalidOperationException("The fake PR03 beam area is stale.");
            return (FakePR03BeamArea)generatedOwner;
        }

        private FakePR14Projectile ExpectLivePR14(object generatedOwner)
        {
            if (!IsPR14ProjectileAlive(generatedOwner))
                throw new InvalidOperationException("The fake PR14 projectile is stale.");
            return (FakePR14Projectile)generatedOwner;
        }

        private static string Format(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }
    }

    internal sealed class FakeSwordController
    {
        internal FakeSwordController(float lifeDrainedByPrayerUse)
        {
            LifeDrainedByPrayerUse = lifeDrainedByPrayerUse;
        }

        internal float LifeDrainedByPrayerUse { get; set; }
        internal bool Alive { get; set; } = true;
    }

    internal sealed class FakePR07MultishotController
    {
        internal FakePR07MultishotController(
            float slowTimeDuration,
            string shotSound,
            float damageStrength,
            object hit,
            float areaWidth,
            float maxRange,
            bool canBeParried)
        {
            SlowTimeDuration = slowTimeDuration;
            ShotSound = shotSound;
            DamageStrength = damageStrength;
            Hit = hit;
            AreaWidth = areaWidth;
            MaxRange = maxRange;
            CanBeParried = canBeParried;
        }

        internal float SlowTimeDuration { get; set; }
        internal string ShotSound { get; set; }
        internal float DamageStrength { get; set; }
        internal object Hit { get; set; }
        internal float AreaWidth { get; set; }
        internal float MaxRange { get; set; }
        internal bool CanBeParried { get; set; }
        internal bool Alive { get; set; } = true;
    }

    internal sealed class FakePR09StormController
    {
        internal FakePR09StormController(
            float seconds,
            float offset,
            int totalAreas,
            float distanceBetweenAreas,
            int poolSize)
        {
            Seconds = seconds;
            Offset = offset;
            TotalAreas = totalAreas;
            DistanceBetweenAreas = distanceBetweenAreas;
            PoolSize = poolSize;
        }

        internal float Seconds { get; set; }
        internal float Offset { get; set; }
        internal int TotalAreas { get; set; }
        internal float DistanceBetweenAreas { get; set; }
        internal int PoolSize { get; }
        internal bool Alive { get; set; } = true;
    }

    internal sealed class FakePR08ShieldSystem
    {
        internal FakePR08ShieldSystem(
            float radius,
            float frequency,
            float followSpeed,
            float deployTime,
            float firstShieldStrength,
            float secondShieldStrength)
        {
            Radius = radius;
            Frequency = frequency;
            FollowSpeed = followSpeed;
            DeployTime = deployTime;
            FirstShield = new FakePR08ShieldChild(this, firstShieldStrength);
            SecondShield = new FakePR08ShieldChild(this, secondShieldStrength);
        }

        internal float Radius { get; set; }
        internal float Frequency { get; set; }
        internal float FollowSpeed { get; set; }
        internal float DeployTime { get; set; }
        internal FakePR08ShieldChild FirstShield { get; private set; }
        internal FakePR08ShieldChild SecondShield { get; private set; }
        internal bool Alive { get; set; } = true;

        internal FakePR08ShieldChild ReplaceShield(int childIndex, float strength = 18f)
        {
            var replacement = new FakePR08ShieldChild(this, strength);
            if (childIndex == 0)
            {
                FirstShield.Alive = false;
                FirstShield = replacement;
            }
            else if (childIndex == 1)
            {
                SecondShield.Alive = false;
                SecondShield = replacement;
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(childIndex));
            }
            return replacement;
        }

        internal void RemoveShield(int childIndex)
        {
            if (childIndex == 0)
            {
                FirstShield.Alive = false;
                FirstShield = null!;
            }
            else if (childIndex == 1)
            {
                SecondShield.Alive = false;
                SecondShield = null!;
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(childIndex));
            }
        }

        internal void DestroyShield(int childIndex)
        {
            if (childIndex == 0)
            {
                FirstShield.Alive = false;
            }
            else if (childIndex == 1)
            {
                SecondShield.Alive = false;
            }
            else
            {
                throw new ArgumentOutOfRangeException(nameof(childIndex));
            }
        }
    }

    internal sealed class FakePR08ShieldChild
    {
        internal FakePR08ShieldChild(FakePR08ShieldSystem ownerSystem, float strength)
        {
            OwnerSystem = ownerSystem;
            Strength = strength;
        }

        internal FakePR08ShieldSystem OwnerSystem { get; }
        internal float Strength { get; set; }
        internal bool Alive { get; set; } = true;
    }

    /// <summary>
    /// Plain-data stand-in for one generated PR101 <c>GuardianPrayer</c>. The owner target
    /// models the <c>PrayerGhostGuardian</c> effect reference: only the PR101 Prayer target that
    /// spawned it owns it. <see cref="EmitNativeAttack"/> mirrors the native
    /// <c>CreateHit</c> formula (<c>Stats.Strength.Final * Penitent.Stats.DamageMultiplier.Final</c>)
    /// with no bonuses on the base strength, and counts emitted hits.
    /// </summary>
    internal sealed class FakePR101Guardian
    {
        internal FakePR101Guardian(
            object ownerTarget,
            float baseStrength,
            float actionCooldown,
            float attackDistance,
            float followDistanceMin,
            float followDistanceMax)
        {
            OwnerTarget = ownerTarget;
            BaseStrength = baseStrength;
            ActionCooldown = actionCooldown;
            AttackDistance = attackDistance;
            FollowDistanceMin = followDistanceMin;
            FollowDistanceMax = followDistanceMax;
        }

        internal object OwnerTarget { get; set; }
        internal float BaseStrength { get; set; }
        internal float ActionCooldown { get; set; }
        internal float AttackDistance { get; set; }
        internal float FollowDistanceMin { get; set; }
        internal float FollowDistanceMax { get; set; }
        internal bool Alive { get; set; } = true;
        internal int AttacksEmitted { get; private set; }
        internal float LastHitDamage { get; private set; }

        /// <summary>
        /// Native guardian hit construction: raw guardian base strength (no bonus attributes in
        /// the fake) times the shared Penitent DamageMultiplier.Final.
        /// </summary>
        internal float EmitNativeAttack(float sharedPenitentDamageMultiplier)
        {
            LastHitDamage = BaseStrength * sharedPenitentDamageMultiplier;
            AttacksEmitted++;
            return LastHitDamage;
        }

        /// <summary>
        /// Native action gate: <c>_currentActionCooldown &gt;= ActionCooldown</c>.
        /// </summary>
        internal bool CanConsumeActionCooldown(float currentActionCooldown)
        {
            return currentActionCooldown >= ActionCooldown;
        }

        /// <summary>
        /// Native attack-state displacement: <c>Clamp(AttackDistance, 0, maxDisplacement)</c>.
        /// </summary>
        internal float GetActionDisplacement(float maxDisplacement)
        {
            return Math.Max(0f, Math.Min(AttackDistance, maxDisplacement));
        }

        /// <summary>
        /// Native follow-speed factor: <c>Clamp01((masterDistance - FollowDistance.x) /
        /// (FollowDistance.y - FollowDistance.x))</c>.
        /// </summary>
        internal float GetFollowSpeedFactor(float masterDistance)
        {
            float value = (masterDistance - FollowDistanceMin) / (FollowDistanceMax - FollowDistanceMin);
            return Math.Max(0f, Math.Min(1f, value));
        }
    }

    /// <summary>Reference-identified generated portal with vanilla numeric inputs.</summary>
    internal sealed class FakePR201Portal
    {
        internal FakePR201Portal(
            float baseStrength,
            int areaCount,
            float areaDuration,
            float areaSpacing)
        {
            BaseStrength = baseStrength;
            AreaCount = areaCount;
            AreaDuration = areaDuration;
            AreaSpacing = areaSpacing;
        }

        internal float BaseStrength { get; set; }
        internal float DamageFactor { get; } = PrayerRuntimeGates.PR201NativeDamageFactor;
        internal int AreaCount { get; set; }
        internal float AreaDuration { get; set; }
        internal float AreaSpacing { get; set; }
        internal bool Alive { get; set; } = true;
    }

    internal sealed class FakePR15ToxicCloudEffect
    {
        internal FakePR15ToxicCloudEffect(
            FakeItemTarget owner,
            float damageAmount = 1f,
            float instantiateLapse = 2f,
            float offsetX = 0.25f,
            float offsetY = -0.5f)
        {
            Owner = owner;
            DamageAmount = damageAmount;
            InstantiateLapse = instantiateLapse;
            OffsetX = offsetX;
            OffsetY = offsetY;
        }

        internal FakeItemTarget Owner { get; }
        internal float DamageAmount { get; set; }
        internal float InstantiateLapse { get; set; }
        internal float OffsetX { get; set; }
        internal float OffsetY { get; set; }
        internal FakePR15PoisonAreaEffect GeneratedCloud { get; set; } = null!;
        internal bool InvalidEffectStructure { get; set; }
        internal bool InvalidGeneratedCloudStructure { get; set; }
        internal bool Alive { get; set; } = true;
    }

    internal sealed class FakePR15PoisonAreaEffect
    {
        internal FakePR15PoisonAreaEffect(float effectLapse = 0.5f)
        {
            EffectLapse = effectLapse;
        }

        internal float EffectLapse { get; set; }
        internal float DamageAmount { get; set; }
        internal float CurrentEffectLapse { get; set; }
        internal int ToxicHitCount { get; set; }
        internal float LastToxicHitDamage { get; set; }
        internal bool InvalidCloudStructure { get; set; }
        internal bool Alive { get; set; } = true;
    }

    internal sealed class FakePR05CherubSystem
    {
        internal FakePR05CherubSystem(
            float minDistanceAttack,
            float checkEnemyLapse,
            float[]? cherubBaseDamages)
        {
            MinDistanceAttack = minDistanceAttack;
            CheckEnemyLapse = checkEnemyLapse;
            Slots = new FakePR05CherubChild[PrayerRuntimeGates.PR05CherubSlotCount];
            for (int i = 0; i < Slots.Length; i++)
            {
                float damage = cherubBaseDamages != null && i < cherubBaseDamages.Length
                    ? cherubBaseDamages[i]
                    : 40f;
                Slots[i] = new FakePR05CherubChild(this, i, damage);
            }
        }

        internal float MinDistanceAttack { get; set; }
        internal float CheckEnemyLapse { get; set; }
        internal FakePR05CherubChild[] Slots { get; }
        internal bool Alive { get; set; } = true;

        internal FakePR05CherubChild ReplaceCherub(int childIndex, float baseDamage = 40f)
        {
            FakePR05CherubChild replacement = new FakePR05CherubChild(this, childIndex, baseDamage);
            Slots[childIndex].Alive = false;
            Slots[childIndex] = replacement;
            return replacement;
        }

        internal void RemoveCherub(int childIndex)
        {
            Slots[childIndex].Alive = false;
            Slots[childIndex] = null!;
        }

        internal void DestroyCherub(int childIndex)
        {
            Slots[childIndex].Alive = false;
        }

        internal FakePR05CherubChild SpawnCherub(int childIndex, float baseDamage = 40f)
        {
            var child = new FakePR05CherubChild(this, childIndex, baseDamage);
            Slots[childIndex] = child;
            return child;
        }
    }

    internal sealed class FakePR05CherubChild
    {
        internal FakePR05CherubChild(
            FakePR05CherubSystem ownerSystem,
            int slotIndex,
            float baseDamage)
        {
            OwnerSystem = ownerSystem;
            SlotIndex = slotIndex;
            BaseDamage = baseDamage;
        }

        internal FakePR05CherubSystem OwnerSystem { get; }
        internal int SlotIndex { get; }
        internal float BaseDamage { get; set; }
        internal bool Alive { get; set; } = true;
    }

    /// <summary>
    /// Plain-data model of the native PR203 trap loop. It mirrors the native control flow of
    /// <c>PR203ElmFireLoopEffect.OnApplyEffect</c> and its coroutine: the cast reads the loop's
    /// own serialized inputs plus the Prayer's native strength and duration attributes, and the
    /// trap visuals' show/hide phases are represented by scheduled waits rather than Unity
    /// coroutines. Acquiring or releasing runtime tuning never calls <see cref="Cast"/>; only an
    /// explicit native apply does.
    /// </summary>
    internal sealed class FakePR203TrapLoop
    {
        internal const int FixedTrapCount = 7;

        private readonly FakePrayerRuntimeHost _host;
        private readonly List<FakePR203Trap> _traps = [];

        internal FakePR203TrapLoop(
            FakePrayerRuntimeHost host,
            object owner,
            int numPulses,
            float waitTimeToShowEachTrap,
            float lightningChargeLapse,
            float waitTimeBetweenPulses,
            float waitTimeToHideEachTrap,
            int baseLightningDamage,
            float effectTimeToPulsesRatio)
        {
            _host = host;
            Owner = owner;
            NumPulses = numPulses;
            WaitTimeToShowEachTrap = waitTimeToShowEachTrap;
            LightningChargeLapse = lightningChargeLapse;
            WaitTimeBetweenPulses = waitTimeBetweenPulses;
            WaitTimeToHideEachTrap = waitTimeToHideEachTrap;
            BaseLightningDamage = baseLightningDamage;
            EffectTimeToPulsesRatio = effectTimeToPulsesRatio;
            for (int i = 0; i < FixedTrapCount; i++)
                _traps.Add(new FakePR203Trap());
        }

        internal object Owner { get; }
        internal int NumPulses { get; set; }
        internal float WaitTimeToShowEachTrap { get; set; }
        internal float LightningChargeLapse { get; set; }
        internal float WaitTimeBetweenPulses { get; set; }
        internal float WaitTimeToHideEachTrap { get; set; }
        internal int BaseLightningDamage { get; set; }
        internal float EffectTimeToPulsesRatio { get; set; }
        internal bool Alive { get; set; } = true;

        /// <summary>
        /// The native readonly trap count. It has no setter and is never part of the runtime
        /// tuning data.
        /// </summary>
        internal int NumTraps => FixedTrapCount;

        internal IReadOnlyList<FakePR203Trap> Traps => _traps;
        internal int CastCount { get; private set; }
        internal FakePR203Cast LastCast { get; private set; } = null!;

        /// <summary>
        /// Models one native <c>PR203ElmFireLoopEffect.OnApplyEffect</c> read and the schedule of
        /// the native coroutine that follows it. The returned snapshot is the work that has
        /// already started; later writes to the loop's fields or to the Prayer's attributes do
        /// not alter it or replay it.
        /// </summary>
        internal FakePR203Cast Cast()
        {
            if (!Alive)
                throw new InvalidOperationException("The fake PR203 trap loop is stale.");

            CastCount++;
            float strength = _host.PrayerStrengthMultiplier;
            float scaledDamage = (float)BaseLightningDamage * strength;
            foreach (FakePR203Trap trap in _traps)
                trap.Damage = scaledDamage;

            float addition = _host.PrayerDurationAddition;
            int realNumPulses = NumPulses;
            if (addition > 0f)
                realNumPulses += (int)(EffectTimeToPulsesRatio * addition);

            var chargeWaits = new List<float>();
            var betweenPulseWaits = new List<float>();
            float elapsed = 0f;
            float showWait = WaitTimeToShowEachTrap * NumTraps;
            elapsed += showWait;
            for (int i = 0; i < realNumPulses; i++)
            {
                float chargeWait = LightningChargeLapse * NumTraps;
                chargeWaits.Add(chargeWait);
                elapsed += chargeWait;
                if (i < realNumPulses - 1)
                {
                    betweenPulseWaits.Add(WaitTimeBetweenPulses);
                    elapsed += WaitTimeBetweenPulses;
                }
            }
            float hideWait = WaitTimeToHideEachTrap * NumTraps;
            elapsed += hideWait;

            var cast = new FakePR203Cast
            {
                BaseLightningDamage = BaseLightningDamage,
                PrayerStrengthMultiplier = strength,
                ScaledDamage = scaledDamage,
                DamagePerTrap = CopyTrapDamage(),
                NumPulses = NumPulses,
                PrayerDurationAddition = addition,
                EffectTimeToPulsesRatio = EffectTimeToPulsesRatio,
                RealNumPulses = realNumPulses,
                NumTraps = NumTraps,
                ShowEachTrapWait = WaitTimeToShowEachTrap,
                LightningChargeLapse = LightningChargeLapse,
                BetweenPulsesWait = WaitTimeBetweenPulses,
                HideEachTrapWait = WaitTimeToHideEachTrap,
                ShowPhaseWait = showWait,
                ChargeWaits = chargeWaits,
                BetweenPulseWaits = betweenPulseWaits,
                HidePhaseWait = hideWait,
                TotalWaitSeconds = elapsed,
            };
            LastCast = cast;
            return cast;
        }

        private float[] CopyTrapDamage()
        {
            var damage = new float[_traps.Count];
            for (int i = 0; i < _traps.Count; i++)
                damage[i] = _traps[i].Damage;
            return damage;
        }
    }

    internal sealed class FakePR203Trap
    {
        internal float Damage { get; set; }
    }

    /// <summary>
    /// Snapshot of one native-equivalent PR203 cast: the Prayer-strength-scaled damage written to
    /// every trap and the waits the native coroutine schedules with the fixed trap count.
    /// </summary>
    internal sealed class FakePR203Cast
    {
        internal int BaseLightningDamage { get; set; }
        internal float PrayerStrengthMultiplier { get; set; }
        internal float ScaledDamage { get; set; }
        internal float[] DamagePerTrap { get; set; } = [];
        internal int NumPulses { get; set; }
        internal float PrayerDurationAddition { get; set; }
        internal float EffectTimeToPulsesRatio { get; set; }
        internal int RealNumPulses { get; set; }
        internal int NumTraps { get; set; }
        internal float ShowEachTrapWait { get; set; }
        internal float LightningChargeLapse { get; set; }
        internal float BetweenPulsesWait { get; set; }
        internal float HideEachTrapWait { get; set; }
        internal float ShowPhaseWait { get; set; }
        internal IReadOnlyList<float> ChargeWaits { get; set; } = [];
        internal IReadOnlyList<float> BetweenPulseWaits { get; set; } = [];
        internal float HidePhaseWait { get; set; }
        internal float TotalWaitSeconds { get; set; }
    }

    internal sealed class FakePR03BeamArea
    {
        internal FakePR03BeamArea(
            float timeBetweenTicks,
            float loopSeconds,
            bool unavoidable,
            float groundDetectionRange)
        {
            TimeBetweenTicks = timeBetweenTicks;
            LoopSeconds = loopSeconds;
            Unavoidable = unavoidable;
            GroundDetectionRange = groundDetectionRange;
        }

        internal float TimeBetweenTicks { get; set; }
        internal float LoopSeconds { get; set; }
        internal bool Unavoidable { get; set; }
        internal float GroundDetectionRange { get; set; }
        internal bool Alive { get; set; } = true;
    }

    internal sealed class FakePR14Projectile
    {
        internal FakePR14Projectile(
            float projectileSpeed,
            bool multiHit,
            int hitCount,
            float lifetime,
            bool unavoidable,
            float accelerationX,
            float accelerationY,
            int directionX)
        {
            ProjectileSpeed = projectileSpeed;
            MultiHit = multiHit;
            HitCount = hitCount;
            Lifetime = lifetime;
            Unavoidable = unavoidable;
            AccelerationX = accelerationX;
            AccelerationY = accelerationY;
            DirectionX = directionX;
            VelocityDirectionX = directionX;
        }

        internal void ResetNativeVelocity(float speed)
        {
            ProjectileSpeed = speed;
            VelocityDirectionX = speed == 0f ? 0f : DirectionX;
            VelocityDirectionY = 0f;
        }

        internal float ProjectileSpeed { get; set; }
        internal bool MultiHit { get; set; }
        internal int HitCount { get; set; }
        internal float Lifetime { get; set; }
        internal bool Unavoidable { get; set; }
        internal float AccelerationX { get; set; }
        internal float AccelerationY { get; set; }
        internal int DirectionX { get; }
        internal float VelocityDirectionX { get; set; }
        internal float VelocityDirectionY { get; set; }
        internal bool Alive { get; set; } = true;
    }

    internal sealed class FakePR09GeneratedArea
    {
        internal FakePR09GeneratedArea(
            float damage,
            float timeBetweenTicks,
            float loopSeconds,
            bool unavoidable)
        {
            Damage = damage;
            TimeBetweenTicks = timeBetweenTicks;
            LoopSeconds = loopSeconds;
            Unavoidable = unavoidable;
        }

        internal float Damage { get; set; }
        internal float TimeBetweenTicks { get; set; }
        internal float LoopSeconds { get; set; }
        internal bool Unavoidable { get; set; }
        internal bool Alive { get; set; } = true;
    }
}
