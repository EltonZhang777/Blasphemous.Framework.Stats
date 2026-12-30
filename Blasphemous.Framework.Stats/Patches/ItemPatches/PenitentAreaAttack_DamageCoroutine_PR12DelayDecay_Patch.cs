using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.NewbieEltonLibs.Extensions.GameLibs;
using Blasphemous.NewbieEltonLibs.Extensions.ModdingAPI;
using HarmonyLib;
using System;
using System.Collections;
using System.Runtime.Serialization;
using Tools.Items;
using UnityEngine;

namespace Blasphemous.Framework.Stats.Patches.ItemPatches;

/// <summary>
/// Projects the wait between accepted targets in PR12's native damage coroutine onto the published
/// per-target delay-decay coefficient. Without a published override the native iterator is returned
/// untouched. The global slow-time system and all non-wait yields are outside this patch.
/// </summary>
[HarmonyPatch(typeof(PenitentAreaAttack), "DamageCoroutine")]
internal static class PenitentAreaAttack_DamageCoroutine_PR12DelayDecay_Patch
{
    [HarmonyPostfix]
    internal static IEnumerator Postfix(IEnumerator __result)
    {
        if (__result == null)
            return null;
        if (!PrayerRuntimeStatePort.Instance.TryResolvePR12DelayDecayOverride(out float coefficient))
            return __result;
        return new PR12DelayDecayEnumerator(__result, coefficient);
    }
}

/// <summary>
/// Iterator wrapper local to one native PR12 cast. Native waits already carry the hard-coded
/// <c>0.8</c> progression (t, .8t, .64t, ...). Re-projecting each successive wait replaces only
/// the decay factor with the supplied coefficient: t, ct, c^2t, ... . The first accepted target
/// still waits the serialized initial delay, and other yielded values pass through unchanged.
/// </summary>
internal sealed class PR12DelayDecayEnumerator : IEnumerator, IDisposable
{
    private readonly IEnumerator _inner;
    private readonly float _coefficient;
    private object _current;
    private float _projectionScale = 1f;
    private bool _sawNativeDecayWait;

    internal PR12DelayDecayEnumerator(IEnumerator inner, float coefficient)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _coefficient = coefficient;
    }

    public object Current => _current;

    public bool MoveNext()
    {
        if (!_inner.MoveNext())
            return false;

        object current = _inner.Current;
        if (!(current is WaitForSeconds wait))
        {
            _current = current;
            return true;
        }

        float nativeSeconds = TraverseUtils.GetValue<float>(
            wait, "m_Seconds", TraverseUtils.TraverseAccessType.Field);
        if (_sawNativeDecayWait)
            _projectionScale *= _coefficient / PrayerRuntimeGates.PR12NativeDelayDecayCoefficient;
        _sawNativeDecayWait = true;
        float adjustedSeconds = nativeSeconds * _projectionScale;
        if (adjustedSeconds == nativeSeconds)
        {
            _current = wait;
            return true;
        }

        WaitForSeconds adjusted;
        try
        {
            adjusted = new WaitForSeconds(adjustedSeconds);
        }
        catch (Exception)
        {
            // Reference-only game assemblies expose a throwing constructor stub. The synthetic
            // harness uses the same field shape through an uninitialized instance; the running
            // game takes the ordinary constructor path above.
            adjusted = (WaitForSeconds)FormatterServices.GetUninitializedObject(typeof(WaitForSeconds));
        }
        TraverseUtils.SetValue(
            ref adjusted, "m_Seconds", adjustedSeconds, TraverseUtils.TraverseAccessType.Field);
        _current = adjusted;
        return true;
    }

    public void Reset()
    {
        _inner.Reset();
        _current = null;
        _projectionScale = 1f;
        _sawNativeDecayWait = false;
    }

    public void Dispose()
    {
        (_inner as IDisposable)?.Dispose();
    }

}
