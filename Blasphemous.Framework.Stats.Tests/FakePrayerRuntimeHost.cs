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

        internal IReadOnlyList<string> Calls => _calls;
        internal IReadOnlyList<string> RouteCalls => _routeCalls;
        internal IReadOnlyList<string> Diagnostics => _diagnostics;
        internal FakeSwordController Controller => _controller;
        internal FakePR07MultishotController PR07Controller => _pr07Controller;
        internal FakePR09StormController PR09Controller => _pr09Controller;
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
            object hit = null!)
        {
            _pr07Controller = new FakePR07MultishotController(
                slowTimeDuration,
                shotSound,
                damageStrength,
                hit ?? "native-hit");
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
            fake.DamageStrength = 1f;
            if (overrides.HitData != null)
                fake.Hit = "modded-hit";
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
            object hit)
        {
            SlowTimeDuration = slowTimeDuration;
            ShotSound = shotSound;
            DamageStrength = damageStrength;
            Hit = hit;
        }

        internal float SlowTimeDuration { get; set; }
        internal string ShotSound { get; set; }
        internal float DamageStrength { get; set; }
        internal object Hit { get; set; }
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
}
