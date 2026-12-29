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
    internal sealed class FakePrayerRuntimeHost : IPrayerRuntimeHost
    {
        private readonly List<string> _calls = [];
        private readonly List<string> _diagnostics = [];
        private FakeSwordController _controller = null!;

        internal IReadOnlyList<string> Calls => _calls;
        internal IReadOnlyList<string> Diagnostics => _diagnostics;
        internal FakeSwordController Controller => _controller;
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
}
