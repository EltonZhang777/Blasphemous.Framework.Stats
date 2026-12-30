using Blasphemous.Framework.Stats.Components;
using Blasphemous.Framework.Stats.StatsPatching.EntitiesStats.PenitentStats;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.NewbieEltonLibs.Serialization;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

public class TestModPenitentPatchTests
{
    private const string PatchTypeName = "Blasphemous.Framework.Stats.TestMod.Verification.TestModPenitentPatch";
    private const string ResourceName = "Blasphemous.Framework.Stats.TestMod.Verification.testmod_penitent_owned_critical.json";
    private const string PatchName = "testmod_penitent_owned_critical";

    private static readonly Assembly TestModAssembly = typeof(EffectProbe).Assembly;
    private static readonly BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void EmbeddedResource_ExistsAndDeserializesAsManualPenitentOwnedCriticalPatch()
    {
        Assert.Contains(ResourceName, TestModAssembly.GetManifestResourceNames());
        using Stream stream = TestModAssembly.GetManifestResourceStream(ResourceName);
        Assert.NotNull(stream);
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8, true);
        string json = reader.ReadToEnd();

        Assert.DoesNotContain("$type", json);
        PenitentStatsPatch patch = JsonConvert.DeserializeObject<PenitentStatsPatch>(
            json, JsonSerializerSettingsFactory.CreateStatsPatchSettings())!;

        Assert.Equal(PatchName, patch.name);
        Assert.Equal(BaseStatsPatch.ActiveType.Manually, patch.activeType);
        var data = Assert.Single(patch.statsPatches);
        Assert.NotNull(data.owned);
        Assert.NotNull(data.owned.attributes);
        float? criticalChance = data.owned.attributes.criticalChance;
        Assert.True(criticalChance.HasValue);
        Assert.Equal(1f, criticalChance.GetValueOrDefault());
    }

    [Fact]
    public void Register_InternalEntry_RegistersPenitentPatchAndLogsPreparedAfterCallback()
    {
        Type patchType = GetPatchType();
        object patch = ConstructDefault(patchType);
        PenitentStatsPatch? received = null;
        bool returnedDuringCallback = true;
        Action<PenitentStatsPatch> registerPatch = loaded =>
        {
            received = loaded;
            returnedDuringCallback = ReadFlag(patch, "RegistrationCallReturned");
        };
        List<string> info = new List<string>();
        List<string> warnings = new List<string>();

        RegisterThreeArgument(patchType, patch, registerPatch, info.Add, warnings.Add);

        Assert.NotNull(received);
        Assert.Equal(PatchName, received!.name);
        Assert.Equal(BaseStatsPatch.ActiveType.Manually, received.activeType);
        float? receivedCriticalChance = received.statsPatches[0].owned.attributes.criticalChance;
        Assert.True(receivedCriticalChance.HasValue);
        Assert.Equal(1f, receivedCriticalChance.GetValueOrDefault());
        Assert.False(returnedDuringCallback);
        Assert.True(ReadFlag(patch, "RegistrationCallReturned"));
        Assert.Null(ReadProperty(patch, "FailureReason"));
        Assert.Empty(warnings);
        string log = Assert.Single(info);
        Assert.Contains("[StatsCheck]", log);
        Assert.Contains("scenario=penitent-owned-critical", log);
        Assert.Contains("status=PREPARED", log);
        Assert.Contains("registrationCallReturned=true", log);
        Assert.Contains("classification=test-only-manual-penitent-patch-not-gameplay-pass", log);
    }

    [Fact]
    public void Register_WhenRegistrationCallbackThrows_LogsPendingAndFailureReason()
    {
        Type patchType = GetPatchType();
        object patch = ConstructDefault(patchType);
        int registerCalls = 0;
        Action<PenitentStatsPatch> registerPatch = _ =>
        {
            registerCalls++;
            throw new InvalidOperationException("simulated public registration failure");
        };
        List<string> info = new List<string>();
        List<string> warnings = new List<string>();

        RegisterThreeArgument(patchType, patch, registerPatch, info.Add, warnings.Add);

        Assert.Equal(1, registerCalls);
        Assert.False(ReadFlag(patch, "RegistrationCallReturned"));
        Assert.Equal("InvalidOperationException: simulated public registration failure", ReadProperty(patch, "FailureReason"));
        Assert.Empty(info);
        string warning = Assert.Single(warnings);
        Assert.Contains("[StatsCheck]", warning);
        Assert.Contains("status=PENDING", warning);
        Assert.Contains("patch=\"" + PatchName + "\"", warning);
        Assert.Contains("reason=\"InvalidOperationException: simulated public registration failure\"", warning);
    }

    private static Type GetPatchType()
    {
        Type? type = TestModAssembly.GetType(PatchTypeName, false);
        Assert.NotNull(type);
        return type!;
    }

    private static object ConstructDefault(Type patchType)
    {
        ConstructorInfo? constructor = patchType.GetConstructor(InstanceNonPublic, null, Type.EmptyTypes, null);
        Assert.NotNull(constructor);
        return constructor!.Invoke(Array.Empty<object>());
    }

    private static void RegisterThreeArgument(
        Type patchType,
        object patch,
        Action<PenitentStatsPatch> registerPatch,
        Action<string> logInfo,
        Action<string> logWarning)
    {
        MethodInfo? method = patchType.GetMethod("Register", InstanceNonPublic, null, new[]
        {
            typeof(Action<PenitentStatsPatch>),
            typeof(Action<string>),
            typeof(Action<string>)
        }, null);
        Assert.NotNull(method);
        method!.Invoke(patch, new object[] { registerPatch, logInfo, logWarning });
    }

    private static object? ReadProperty(object instance, string name)
    {
        PropertyInfo? property = instance.GetType().GetProperty(name, InstanceNonPublic);
        Assert.NotNull(property);
        return property!.GetValue(instance);
    }

    private static bool ReadFlag(object instance, string name)
    {
        return Assert.IsType<bool>(ReadProperty(instance, name));
    }
}
