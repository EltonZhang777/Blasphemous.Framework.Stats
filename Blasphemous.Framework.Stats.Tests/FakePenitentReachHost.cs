using Blasphemous.Framework.Stats.StatsPatching.PenitentReach;
using Gameplay.GameControllers.Entities;
using System;
using System.Collections.Generic;

namespace Blasphemous.Framework.Stats.Tests
{
    /// <summary>
    /// Plain-data Penitent target standing in for the live Unity Penitent. NativeCriticalChance is
    /// the value read by the real actor calculation; no framework code can write it through the port.
    /// </summary>
    internal sealed class FakePenitentTarget
    {
        internal FakePenitentTarget(string name, float nativeCriticalChance)
        {
            Name = name;
            NativeCriticalChance = nativeCriticalChance;
        }

        internal string Name { get; }
        internal bool Alive { get; set; } = true;
        internal float NativeCriticalChance { get; set; }
    }

    /// <summary>
    /// Records every narrow-port interaction so tests can assert both effective values and the
    /// absence of host reads when no owned override owns the field.
    /// </summary>
    internal sealed class FakePenitentReachHost : IPenitentReachHost
    {
        private readonly List<string> _diagnostics = [];
        private readonly List<EntityStats.StatsTypes> _readAttributes = [];

        internal FakePenitentReachHost()
        {
            ConsumerTargetResolver = _ => CurrentTarget;
        }

        internal FakePenitentTarget? CurrentTarget { get; set; }
        internal Func<object?, object?> ConsumerTargetResolver { get; set; }
        internal IReadOnlyList<string> Diagnostics => _diagnostics;
        internal IReadOnlyList<EntityStats.StatsTypes> ReadAttributes => _readAttributes;
        internal int ResolveCurrentCalls { get; private set; }
        internal int ResolveConsumerCalls { get; private set; }
        internal int IsAliveCalls { get; private set; }
        internal int ReadNativeCalls { get; private set; }
        internal int TotalCalls => ResolveCurrentCalls + ResolveConsumerCalls + IsAliveCalls + ReadNativeCalls;

        internal void UseConsumerTarget(FakePenitentTarget? target)
        {
            ConsumerTargetResolver = _ => target;
        }

        public object ResolveCurrentTarget()
        {
            ResolveCurrentCalls++;
            return CurrentTarget!;
        }

        public object ResolveConsumerTarget(object consumerContext)
        {
            ResolveConsumerCalls++;
            return ConsumerTargetResolver(consumerContext)!;
        }

        public bool IsTargetAlive(object target)
        {
            IsAliveCalls++;
            return target is FakePenitentTarget fake && fake.Alive;
        }

        public float ReadNativeAttributeValue(object target, EntityStats.StatsTypes attribute)
        {
            ReadNativeCalls++;
            _readAttributes.Add(attribute);
            if (attribute != EntityStats.StatsTypes.CriticalChance)
                throw new InvalidOperationException($"Unexpected native attribute read: {attribute}");

            FakePenitentTarget fake = (FakePenitentTarget)target;
            if (!fake.Alive)
                throw new InvalidOperationException("The fake native target was read after it became unavailable.");

            return fake.NativeCriticalChance;
        }

        public void ReportDiagnostic(string message)
        {
            _diagnostics.Add(message);
        }
    }
}
