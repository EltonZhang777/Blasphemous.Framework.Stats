using Blasphemous.Framework.Items;
using Blasphemous.Framework.Stats.ItemExtensions;
using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Verification;
using Blasphemous.ModdingAPI;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Xml.Linq;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

public class TestModBMetadataAndArchiveTests
{
    private const string NamespaceB = "Blasphemous.Framework.Stats.TestModB";
    private static readonly Assembly TestModBAssembly = typeof(CoexistenceInspector).Assembly;
    private static readonly Assembly TestModAAssembly = typeof(EffectProbe).Assembly;
    private static readonly Assembly ProductionAssembly = typeof(VanillaItemEffectExtensions).Assembly;
    private static readonly OpCode[] SingleByteOpCodes = new OpCode[256];
    private static readonly OpCode[] MultiByteOpCodes = new OpCode[256];

    static TestModBMetadataAndArchiveTests()
    {
        foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            OpCode code = (OpCode)field.GetValue(null)!;
            ushort value = unchecked((ushort)code.Value);
            if (code.Size == 1)
            {
                SingleByteOpCodes[value] = code;
            }
            else
            {
                MultiByteOpCodes[value & 0xff] = code;
            }
        }
    }

    [Fact]
    public void Assembly_IsSeparateNet35PluginWithOwnIdentityAuthorConventionAndDependencies()
    {
        AssemblyName identity = TestModBAssembly.GetName();
        Assert.Equal("Blasphemous.Framework.Stats.TestModB", identity.Name);
        Assert.NotEqual(TestModAAssembly.GetName().Name, identity.Name);
        Assert.Equal(new Version(0, 1, 0, 0), identity.Version);
        Assert.Equal("v2.0.50727", TestModBAssembly.ImageRuntimeVersion);

        string[] references = TestModBAssembly.GetReferencedAssemblies().Select(name => name.Name!).ToArray();
        Assert.Contains("Blasphemous.Framework.Stats.TestMod", references);
        Assert.Contains("StatsFramework", references);
        Assert.Contains("ItemFramework", references);
        Assert.Contains("ModdingAPI", references);
        Assert.DoesNotContain("Blasphemous.ModdingAPI", references);
        Assert.Contains("BepInEx", references);
        Assert.DoesNotContain(references, name => name.StartsWith("xunit", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.NET.Test.Sdk", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(TestModBAssembly.GetTypes(), type =>
            type.GetCustomAttributesData().Any(attribute => attribute.AttributeType.Name == "InternalsVisibleToAttribute"));

        Type modInfo = TestModBAssembly.GetType(NamespaceB + ".ModInfo", false)!;
        Assert.NotNull(modInfo);
        Assert.Equal("Blasphemous.Framework.Stats.TestModB", Constant(modInfo, "ModId"));
        Assert.Equal("Stats Framework Test Mod B", Constant(modInfo, "ModName"));
        Assert.Equal("NewbieElton", Constant(modInfo, "ModAuthor"));
        Assert.Equal("0.1.0", Constant(modInfo, "ModVersion"));
        Assert.Equal("Blasphemous.Framework.Stats.TestMod", Constant(modInfo, "DependencyAModId"));
        Assert.Equal("0.1.0", Constant(modInfo, "DependencyAVersion"));

        Type main = TestModBAssembly.GetType(NamespaceB + ".Main", false)!;
        Assert.NotNull(main);
        Assert.True(main.IsNotPublic);
        Assert.True(main.IsSealed);
        Assert.Equal("BaseUnityPlugin", main.BaseType!.Name);
        Assert.Equal("BepInEx", main.BaseType.Assembly.GetName().Name);
        CustomAttributeData plugin = Assert.Single(main.GetCustomAttributesData()
            .Where(attribute => attribute.AttributeType.Name == "BepInPlugin"));
        Assert.Equal("Blasphemous.Framework.Stats.TestModB", plugin.ConstructorArguments[0].Value);
        Assert.Equal("Stats Framework Test Mod B", plugin.ConstructorArguments[1].Value);
        Assert.Equal("0.1.0", plugin.ConstructorArguments[2].Value);

        CustomAttributeData[] dependencies = main.GetCustomAttributesData()
            .Where(attribute => attribute.AttributeType.Name == "BepInDependency").ToArray();
        Assert.Equal(2, dependencies.Length);
        Assert.All(dependencies, dependency =>
        {
            Assert.Equal(new[] { typeof(string), typeof(string) }, dependency.Constructor.GetParameters().Select(p => p.ParameterType).ToArray());
            Assert.Empty(dependency.NamedArguments);
        });
        CustomAttributeData moddingApi = Assert.Single(dependencies,
            dependency => (string?)dependency.ConstructorArguments[0].Value == "Blasphemous.ModdingAPI");
        Assert.Equal("3.0.1", moddingApi.ConstructorArguments[1].Value);
        CustomAttributeData testModA = Assert.Single(dependencies,
            dependency => (string?)dependency.ConstructorArguments[0].Value == "Blasphemous.Framework.Stats.TestMod");
        Assert.Equal("0.1.0", testModA.ConstructorArguments[1].Value);

        Type mod = TestModBAssembly.GetType(NamespaceB + ".TestModB", false)!;
        Assert.NotNull(mod);
        Assert.True(mod.IsNotPublic);
        Assert.True(mod.IsSealed);
        Assert.Equal("BlasMod", mod.BaseType!.Name);
        Assert.Equal(typeof(BlasMod), mod.BaseType);
        Assert.Equal("ModdingAPI", mod.BaseType.Assembly.GetName().Name);
        string[] modConstructorStrings = ReadStringLiterals(mod.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single()).ToArray();
        Assert.Contains("Stats Framework Test Mod B", modConstructorStrings);
        Assert.Contains("NewbieElton", modConstructorStrings);
        Assert.Contains("0.1.0", modConstructorStrings);

        MethodInfo start = main.GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)!;
        Assert.NotNull(start);
        List<string> startupStrings = ReadStringLiterals(start);
        Assert.Contains("[" + NamespaceB + "] STARTUP_READY", startupStrings);
        Assert.Contains(ReadInstructions(start).Select(instruction => instruction.Operand).OfType<ConstructorInfo>(),
            constructor => constructor.DeclaringType == mod);

        Type command = TestModBAssembly.GetType(NamespaceB + ".Commands.TestModBCommand", false)!;
        Assert.NotNull(command);
        Assert.Equal("AutoModCommand", command.BaseType!.Name);
        Assert.Equal("Blasphemous.NewbieEltonLibs", command.BaseType.Assembly.GetName().Name);
        PropertyInfo commandName = command.GetProperty("CommandName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)!;
        Assert.NotNull(commandName);
        Assert.Equal("statstestb", ReadConstantGetter(command, "CommandName"));
        string[] subcommands = command.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .SelectMany(method => method.GetCustomAttributesData())
            .Where(attribute => attribute.AttributeType.Name == "ModSubCommandAttribute")
            .Select(attribute => (string)attribute.ConstructorArguments[0].Value!)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(new[] { "additive", "checks", "conflict", "registrations", "status" }, subcommands);
    }

    [Fact]
    public void PublicSurface_ExportsOnlyDocumentedReadOnlyCoexistenceHelpers()
    {
        Type[] exported = TestModBAssembly.GetExportedTypes().OrderBy(type => type.Name, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "CoexistenceInspector", "CoexistencePairObservation", "ConflictCoexistenceObservation" },
            exported.Select(type => type.Name).ToArray());
        Assert.All(exported, type =>
        {
            Assert.Equal("Blasphemous.Framework.Stats.TestModB.Verification", type.Namespace);
            Assert.False(typeof(ModItemEffect).IsAssignableFrom(type));
        });
        Assert.True(typeof(CoexistenceInspector).IsAbstract && typeof(CoexistenceInspector).IsSealed);
        Assert.Empty(typeof(CoexistenceInspector).GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
        Assert.Equal(new[]
        {
            "BothApplyMarkersStatus", "ConflictDiscardedAcceptedOnceStatus"
        }, typeof(CoexistenceInspector).GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(field => field.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.Equal("BOTH_MODS_APPLY_MARKERS_OBSERVED", CoexistenceInspector.BothApplyMarkersStatus);
        Assert.Equal("B_FACTORY_ONLY_DISCARD_SIGNAL_AND_A_ONCE_INITIALIZED", CoexistenceInspector.ConflictDiscardedAcceptedOnceStatus);
        Assert.Equal(new[] { "InspectAdditive", "InspectConflict" },
            typeof(CoexistenceInspector).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Select(method => method.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());

        AssertReadOnlyObservation(typeof(CoexistencePairObservation), new[]
        {
            "AApplies", "ADisposes", "AInitializes", "AInstances", "BApplies", "BDisposes", "BInitializes",
            "BInstances", "BothApplyMarkersObserved", "ItemId", "OwnerA", "OwnerB", "ProbeA", "ProbeB", "Status", "Trigger"
        });
        AssertReadOnlyObservation(typeof(ConflictCoexistenceObservation), new[]
        {
            "AcceptedApplies", "AcceptedDisposes", "AcceptedInitializes", "AcceptedInstances", "AcceptedOnceIntactObserved",
            "AcceptedProbe", "CompetitorApplies", "CompetitorDisposes", "CompetitorInitializes", "CompetitorInstances",
            "CompetitorOnlyFactoryDiscarded", "CompetitorProbe", "CompetitorRemoves", "CompetitorUpdates",
            "ItemId", "OwnerA", "OwnerB", "Status", "Trigger"
        });
    }

    [Fact]
    public void ConcreteEffects_AreFourIndependentInternalEffectsOnPublicItemsBases()
    {
        Type[] concrete = TestModBAssembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && typeof(ModItemEffect).IsAssignableFrom(type))
            .OrderBy(type => type.Name, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[]
        {
            "AdditiveAcquireRB01PersistentEffect", "AdditiveEquipPR01Effect",
            "AdditiveEquipRB01Effect", "CompetingAcquireRB01OnceEffect"
        }, concrete.Select(type => type.Name).ToArray());
        Type[] allowedBases = { typeof(ModItemEffectOnEquip), typeof(ModItemEffectOnAcquire) };
        Assert.All(allowedBases, baseType =>
        {
            Assert.True(baseType.IsPublic);
            Assert.Equal("ItemFramework", baseType.Assembly.GetName().Name);
        });
        Assert.All(concrete, type =>
        {
            Assert.True(type.IsNotPublic);
            Assert.True(type.IsSealed);
            Assert.Equal("Blasphemous.Framework.Stats.TestModB.Effects", type.Namespace);
            Assert.Contains(type.BaseType!, allowedBases);
            Assert.Equal(typeof(ModItemEffect), type.BaseType!.BaseType);
            Assert.Equal("ItemFramework", type.BaseType.Assembly.GetName().Name);
            ConstructorInfo constructor = Assert.Single(type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));
            Assert.Equal(new[] { typeof(BlasMod) }, constructor.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
            Assert.Contains(ReadInstructions(constructor).Select(instruction => instruction.Operand).OfType<MethodBase>(),
                method => method.DeclaringType == typeof(EffectProbe) && method.IsConstructor);
        });
        Assert.Equal(new[] { "AdditiveEquipPR01Effect", "AdditiveEquipRB01Effect" },
            concrete.Where(type => type.BaseType == typeof(ModItemEffectOnEquip)).Select(type => type.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.Equal(new[] { "AdditiveAcquireRB01PersistentEffect", "CompetingAcquireRB01OnceEffect" },
            concrete.Where(type => type.BaseType == typeof(ModItemEffectOnAcquire)).Select(type => type.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());

        Assert.False(Convert.ToBoolean(ReadConstantGetter(Effect("AdditiveAcquireRB01PersistentEffect"), "ActivateOnce")));
        Assert.True(Convert.ToBoolean(ReadConstantGetter(Effect("CompetingAcquireRB01OnceEffect"), "ActivateOnce")));
        AssertEffectPlan("AdditiveEquipRB01Effect", "RB01", "OnEquip", "B.Additive.Equip.RB01", "A.Equip.RB01");
        AssertEffectPlan("AdditiveEquipPR01Effect", "PR01", "OnEquip", "B.Additive.Equip.PR01", "A.Equip.PR01");
        AssertEffectPlan("AdditiveAcquireRB01PersistentEffect", "RB01", "OnAcquire", "B.Additive.Acquire.RB01.Persistent", "A.Acquire.RB01.Persistent");
        AssertEffectPlan("CompetingAcquireRB01OnceEffect", "RB01", "OnAcquire", "B.Conflict.Acquire.RB01.Once", "A.Acquire.RB01.Once");
    }

    [Fact]
    public void ExpectedConflictDiagnostic_MatchesCompiledTypeIdentitiesAndRegistryText()
    {
        Type expectedDiagnostic = TestModBAssembly.GetType(NamespaceB + ".Verification.TestModBExpectedDiagnostic", false)!;
        Assert.NotNull(expectedDiagnostic);
        MethodInfo build = expectedDiagnostic.GetMethod("BuildOnceOnlyConflict", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
        string actual = (string)build.Invoke(null, null)!;
        Type rejectedB = Effect("CompetingAcquireRB01OnceEffect");
        Type acceptedA = TestModAAssembly.GetType("Blasphemous.Framework.Stats.TestMod.Effects.AcquireRB01OnceEffect", false)!;
        Assert.NotNull(acceptedA);
        string expected = "[Stats][VanillaItemEffect] Rejected: owner='Blasphemous.Framework.Stats.TestModB', "
            + "itemId='RB01', declaredType='" + rejectedB.AssemblyQualifiedName + "', trigger='OnAcquire', "
            + "reason=once-only acquire conflict: itemId='RB01' is already reserved for the process lifetime by existing claimant owner='"
            + "Blasphemous.Framework.Stats.TestMod', declaredType='" + acceptedA.AssemblyQualifiedName
            + "' (trigger='OnAcquire', ActivateOnce=true); this later registration was rejected and its factory instance was discarded. "
            + "Other triggers and ActivateOnce=false remain additive.";
        Assert.Equal(expected, actual);
        Assert.Contains("Rejected: owner='Blasphemous.Framework.Stats.TestModB'", actual);
        Assert.Contains("existing claimant owner='Blasphemous.Framework.Stats.TestMod'", actual);

        // The registrations command must print the carried record text, not a separately hard-coded paraphrase.
        Type command = TestModBAssembly.GetType(NamespaceB + ".Commands.TestModBCommand", false)!;
        MethodInfo reportRegistrations = command.GetMethod("ReportRegistrations",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;
        Assert.NotNull(reportRegistrations);
        Assert.Contains(ReadInstructions(reportRegistrations).Select(instruction => instruction.Operand).OfType<MethodBase>(),
            method => method.Name == "get_ExpectedDiagnostic");
        Assert.Contains(ReadInstructions(reportRegistrations).Select(instruction => instruction.Operand).OfType<MethodBase>(),
            method => method.Name == "WriteLine");
    }

    [Fact]
    public void CompiledAssembly_UsesOnlyPublicStatsRegistrationAndAProbingHelpersNotInternalsOrReflection()
    {
        HashSet<Type> usedTypes = new HashSet<Type>();
        HashSet<MemberInfo> usedMembers = new HashSet<MemberInfo>();
        foreach (Type type in TestModBAssembly.GetTypes())
        {
            CollectTypeMetadata(type, usedTypes, usedMembers);
            foreach (MethodBase method in AllMethods(type))
            {
                CollectMethodMetadata(method, usedTypes, usedMembers);
                CollectCustomAttributeTypes(method, usedTypes, usedMembers);
                if (method.GetMethodBody() == null) continue;
                foreach (IlInstruction instruction in ReadInstructions(method))
                {
                    if (instruction.Operand is Type operandType)
                    {
                        AddUsedType(operandType, usedTypes);
                    }
                    else if (instruction.Operand is MemberInfo member)
                    {
                        CollectMemberReference(member, usedTypes, usedMembers);
                    }
                }
            }
        }

        Type[] fromA = usedTypes.Where(type => type.Assembly == TestModAAssembly).Distinct().ToArray();
        Assert.NotEmpty(fromA);
        Assert.All(fromA, type =>
        {
            Assert.Equal("Blasphemous.Framework.Stats.TestMod.Probing", type.Namespace);
            Assert.True(type.IsPublic || type.IsNestedPublic);
        });
        Assert.Contains(typeof(EffectProbe), fromA);
        Assert.Contains(typeof(ProbeLedger), fromA);
        Assert.Contains(typeof(ProbeJournal), fromA);
        Assert.Contains(typeof(ProbeInspector), fromA);
        Assert.Contains(typeof(ProbeInstanceSnapshot), fromA);
        Assert.Contains(typeof(ProbeEvent), fromA);

        MemberInfo[] fromAMembers = usedMembers.Where(member => member.DeclaringType != null && member.DeclaringType.Assembly == TestModAAssembly).Distinct().ToArray();
        HashSet<string> allowedAMembers = new HashSet<string>(StringComparer.Ordinal)
        {
            "EffectProbe..ctor", "EffectProbe.Initialize", "EffectProbe.ApplyEffect", "EffectProbe.RemoveEffect",
            "EffectProbe.Update", "EffectProbe.Dispose", "ProbeLedger.ReadInstances", "ProbeJournal.get_Shared",
            "ProbeInspector.InstancesFor", "ProbeInspector.EventsFor",
            "ProbeInstanceSnapshot.get_Owner", "ProbeInstanceSnapshot.get_Probe",
            "ProbeInstanceSnapshot.get_ItemId", "ProbeInstanceSnapshot.get_Trigger", "ProbeInstanceSnapshot.get_InitializeCount",
            "ProbeInstanceSnapshot.get_ApplyCount", "ProbeInstanceSnapshot.get_RemoveCount", "ProbeInstanceSnapshot.get_UpdateCount",
            "ProbeInstanceSnapshot.get_DisposeCount", "ProbeEvent.get_InstanceId", "ProbeEvent.get_ItemId",
            "ProbeEvent.get_Trigger", "ProbeEvent.get_Stage"
        };
        foreach (MemberInfo member in fromAMembers)
        {
            Assert.Contains(member.DeclaringType!.Name + "." + member.Name, allowedAMembers);
        }
        Assert.DoesNotContain(fromAMembers, member => member.Name == "ReadEvents");

        MemberInfo[] fromStats = usedMembers.Where(member => member.DeclaringType != null && member.DeclaringType.Assembly == ProductionAssembly).ToArray();
        Assert.NotEmpty(fromStats);
        Assert.All(fromStats, member =>
        {
            Assert.Equal(typeof(VanillaItemEffectExtensions), member.DeclaringType);
            Assert.Equal("RegisterVanillaItemEffect", member.Name);
            MethodInfo method = Assert.IsAssignableFrom<MethodInfo>(member);
            Assert.True(member.DeclaringType!.IsPublic && method.IsPublic);
        });
        // Reflection may hand back distinct constructed MethodInfo objects for the same generic method token.
        Assert.Single(fromStats.Select(member => member.Module.ScopeName + ":" + member.MetadataToken).Distinct());

        Type[] itemsTypes = usedTypes.Where(type => type.Assembly.GetName().Name == "ItemFramework").Distinct().ToArray();
        Assert.NotEmpty(itemsTypes);
        Assert.All(itemsTypes, type => Assert.True(type.IsPublic, "TestMod B must use public Items types only: " + type.FullName));
        Assert.Equal(new[] { typeof(ModItemEffectOnAcquire), typeof(ModItemEffectOnEquip) },
            itemsTypes.OrderBy(type => type.Name, StringComparer.Ordinal).ToArray());

        Assert.DoesNotContain(TestModBAssembly.GetReferencedAssemblies(), name =>
            name.Name == "System.Reflection" || name.Name!.StartsWith("xunit", StringComparison.OrdinalIgnoreCase));
        MemberInfo[] reflectionMembers = usedMembers.Where(member =>
            (member.DeclaringType?.Namespace ?? string.Empty).StartsWith("System.Reflection", StringComparison.Ordinal)).ToArray();
        // C# compiles typeof(T).Name to the inherited System.Reflection.MemberInfo.get_Name accessor.
        MemberInfo[] inheritedTypeNameGetters = reflectionMembers.Where(member =>
            member.DeclaringType == typeof(MemberInfo) && member.Name == "get_Name").ToArray();
        Assert.NotEmpty(inheritedTypeNameGetters);
        Assert.Empty(reflectionMembers.Except(inheritedTypeNameGetters));
        MemberInfo[] typeObjectMembers = usedMembers.Where(member => member.DeclaringType == typeof(Type)).Distinct().ToArray();
        Assert.All(typeObjectMembers, member => Assert.Contains(member.Name, new[]
        {
            "GetTypeFromHandle", "op_Equality", "get_FullName", "get_Name", "get_AssemblyQualifiedName", "ToString"
        }));
        Assert.DoesNotContain(typeObjectMembers, member => member.Name.Contains("GetMethod") || member.Name.Contains("GetProperty")
            || member.Name.Contains("GetField") || member.Name.Contains("GetConstructor") || member.Name.Contains("InvokeMember"));
    }

    [Fact]
    public void ProjectAndSolution_EncodeSeparateNet35CompileOnlyBWithBuildOrderAndPackaging()
    {
        string root = FindRepoRoot();
        XDocument project = XDocument.Load(Path.Combine(root, "Blasphemous.Framework.Stats.TestModB", "Blasphemous.Framework.Stats.TestModB.csproj"));
        XNamespace ns = project.Root!.Name.Namespace;
        string Property(string name) => project.Descendants(ns + name).Single().Value;
        Assert.Equal("net35", Property("TargetFramework"));
        Assert.Equal("false", Property("IsPackable"));
        Assert.Equal("false", Property("GeneratePackageOnBuild"));
        Assert.Equal("false", Property("GenerateDocumentationFile"));
        Assert.Equal("Blasphemous.Framework.Stats.TestModB", Property("TargetName"));
        Assert.Empty(project.Descendants(ns + "EmbeddedResource"));
        XElement[] packages = project.Descendants(ns + "PackageReference").ToArray();
        XElement items = Assert.Single(packages, element => (string?)element.Attribute("Include") == "Blasphemous.Framework.Items");
        Assert.Equal("0.2.0", (string?)items.Attribute("Version"));
        Assert.Equal("all", (string?)items.Attribute("PrivateAssets"));
        Assert.Equal("runtime", (string?)items.Attribute("ExcludeAssets"));
        Assert.Equal("3.0.1", (string?)Assert.Single(packages, element => (string?)element.Attribute("Include") == "Blasphemous.ModdingAPI").Attribute("Version"));
        Assert.Equal("0.4.0", (string?)Assert.Single(packages, element => (string?)element.Attribute("Include") == "Blasphemous.NewbieEltonLibs").Attribute("Version"));
        Assert.DoesNotContain(packages, element => ((string?)element.Attribute("Include"))?.StartsWith("xunit", StringComparison.OrdinalIgnoreCase) == true);

        string[] projectRefs = project.Descendants(ns + "ProjectReference")
            .Select(element => ((string)element.Attribute("Include")!).Replace('\\', '/')).ToArray();
        Assert.Equal(new[]
        {
            "../Blasphemous.Framework.Stats.TestMod/Blasphemous.Framework.Stats.TestMod.csproj",
            "../Blasphemous.Framework.Stats/Blasphemous.Framework.Stats.csproj"
        }, projectRefs);
        Assert.Contains(project.Descendants(ns + "Import"),
            element => ((string?)element.Attribute("Project"))?.IndexOf("TargetProjectReference.props", StringComparison.Ordinal) >= 0);
        Assert.Contains(project.Descendants(ns + "Target"), element => (string?)element.Attribute("Name") == "PackageVerificationModB");

        XDocument testsProject = XDocument.Load(Path.Combine(root, "Blasphemous.Framework.Stats.Tests", "Blasphemous.Framework.Stats.Tests.csproj"));
        XNamespace testsNs = testsProject.Root!.Name.Namespace;
        Assert.Contains(testsProject.Descendants(testsNs + "ProjectReference"),
            element => ((string?)element.Attribute("Include"))?.Replace('\\', '/').EndsWith("Blasphemous.Framework.Stats.TestModB/Blasphemous.Framework.Stats.TestModB.csproj", StringComparison.Ordinal) == true);

        string solution = File.ReadAllText(Path.Combine(root, "Blasphemous.Framework.Stats.sln"));
        Assert.Contains("\"Blasphemous.Framework.Stats.TestModB\", \"Blasphemous.Framework.Stats.TestModB\\Blasphemous.Framework.Stats.TestModB.csproj\", \"{7C6B58E4-2D19-4F61-9A0E-6E3D47A1B8F2}\"", solution);
        Assert.Contains("{7C6B58E4-2D19-4F61-9A0E-6E3D47A1B8F2}.Release|Any CPU.ActiveCfg = Release|Any CPU", solution);
        Assert.Contains("{7C6B58E4-2D19-4F61-9A0E-6E3D47A1B8F2}.Release|Any CPU.Build.0 = Release|Any CPU", solution);
    }

    [Fact]
    public void JointBArchive_HasExactFourSameBuildEntries_AndLeavesAAndProductionArchivesIntact()
    {
        string root = FindRepoRoot();
        string productionZip = Path.Combine(root, "publish", "StatsFramework.zip");
        string aZip = Path.Combine(root, "Blasphemous.Framework.Stats.TestMod", "publish", "Blasphemous.Framework.Stats.TestMod.zip");
        string bZip = Path.Combine(root, "Blasphemous.Framework.Stats.TestModB", "publish", "Blasphemous.Framework.Stats.TestModB.zip");
        string statsBuilt = Path.Combine(root, "Blasphemous.Framework.Stats", "bin", "Release", "StatsFramework.dll");
        string aBuilt = Path.Combine(root, "Blasphemous.Framework.Stats.TestMod", "bin", "Release", "Blasphemous.Framework.Stats.TestMod.dll");
        string bBuilt = Path.Combine(root, "Blasphemous.Framework.Stats.TestModB", "bin", "Release", "Blasphemous.Framework.Stats.TestModB.dll");
        string resolvedNewbie = Path.Combine(root, "Blasphemous.Framework.Stats.TestModB", "bin", "Release", "Blasphemous.NewbieEltonLibs.dll");
        foreach (string path in new[] { statsBuilt, aBuilt, bBuilt, resolvedNewbie })
        {
            Assert.True(File.Exists(path), "Release build output is required for archive parity: " + path);
        }

        Dictionary<string, byte[]> joint = ReadZip(bZip);
        Assert.Equal(new[]
        {
            "plugins/Blasphemous.Framework.Stats.TestMod.dll",
            "plugins/Blasphemous.Framework.Stats.TestModB.dll",
            "plugins/Blasphemous.NewbieEltonLibs.dll",
            "plugins/StatsFramework.dll"
        }, joint.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.All(joint.Values, bytes => Assert.NotEmpty(bytes));
        Assert.Equal(File.ReadAllBytes(bBuilt), joint["plugins/Blasphemous.Framework.Stats.TestModB.dll"]);
        Assert.Equal(File.ReadAllBytes(aBuilt), joint["plugins/Blasphemous.Framework.Stats.TestMod.dll"]);
        Assert.Equal(File.ReadAllBytes(statsBuilt), joint["plugins/StatsFramework.dll"]);
        Assert.Equal(File.ReadAllBytes(resolvedNewbie), joint["plugins/Blasphemous.NewbieEltonLibs.dll"]);
        Assert.DoesNotContain(joint.Keys, name =>
            name.IndexOf("Items", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("GameLibs", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("ModdingAPI", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("CheatConsole", StringComparison.OrdinalIgnoreCase) >= 0
            || name.StartsWith("data/", StringComparison.OrdinalIgnoreCase));

        Dictionary<string, byte[]> singleA = ReadZip(aZip);
        Assert.Equal(new[]
        {
            "plugins/Blasphemous.Framework.Stats.TestMod.dll",
            "plugins/Blasphemous.NewbieEltonLibs.dll",
            "plugins/StatsFramework.dll"
        }, singleA.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.Equal(joint["plugins/Blasphemous.Framework.Stats.TestMod.dll"], singleA["plugins/Blasphemous.Framework.Stats.TestMod.dll"]);
        Assert.Equal(joint["plugins/StatsFramework.dll"], singleA["plugins/StatsFramework.dll"]);
        Assert.Equal(joint["plugins/Blasphemous.NewbieEltonLibs.dll"], singleA["plugins/Blasphemous.NewbieEltonLibs.dll"]);
        Assert.DoesNotContain(singleA.Keys, name => name.IndexOf("TestModB", StringComparison.OrdinalIgnoreCase) >= 0);
        Assert.DoesNotContain("Blasphemous.Framework.Stats.TestModB", Encoding.UTF8.GetString(singleA["plugins/Blasphemous.Framework.Stats.TestMod.dll"]));

        Dictionary<string, byte[]> production = ReadZip(productionZip);
        Assert.Equal(new[]
        {
            "data/Stats Framework/test_patch_enemy.json", "data/Stats Framework/test_patch_items.json",
            "data/Stats Framework/test_patch_penitent.json", "data/Stats Framework/test_patch_prayer.json",
            "plugins/Blasphemous.NewbieEltonLibs.dll", "plugins/StatsFramework.dll"
        }, production.Keys.OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.Equal(joint["plugins/StatsFramework.dll"], production["plugins/StatsFramework.dll"]);
        Assert.Equal(joint["plugins/Blasphemous.NewbieEltonLibs.dll"], production["plugins/Blasphemous.NewbieEltonLibs.dll"]);
        Assert.DoesNotContain(production.Keys, name => name.IndexOf("TestMod", StringComparison.OrdinalIgnoreCase) >= 0);
        string productionBytes = Encoding.UTF8.GetString(production["plugins/StatsFramework.dll"]);
        Assert.DoesNotContain("Blasphemous.Framework.Stats.TestMod", productionBytes);
        Assert.DoesNotContain("Blasphemous.Framework.Stats.TestModB", productionBytes);
        Assert.DoesNotContain("Stats.TestMod", productionBytes);
        Assert.DoesNotContain(TestModBAssembly.GetManifestResourceNames(), name => name.IndexOf("json", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static void AssertReadOnlyObservation(Type type, string[] expectedProperties)
    {
        Assert.True(type.IsPublic);
        Assert.True(type.IsSealed);
        Assert.Empty(type.GetConstructors(BindingFlags.Public | BindingFlags.Instance));
        PropertyInfo[] properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.Equal(expectedProperties, properties.Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.All(properties, property =>
        {
            Assert.True(property.GetMethod!.IsPublic);
            Assert.Null(property.SetMethod);
        });
        MethodInfo log = Assert.Single(type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
            method => method.Name == "ToLogLine");
        Assert.Equal(typeof(string), log.ReturnType);
        Assert.Empty(log.GetParameters());
        Assert.Empty(type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.Name != "ToLogLine" && !method.IsSpecialName));
    }

    private static Type Effect(string className)
    {
        Type? type = TestModBAssembly.GetType(NamespaceB + ".Effects." + className, false);
        Assert.NotNull(type);
        return type!;
    }

    private static void AssertEffectPlan(string className, string itemId, string trigger, string probe, string peerProbe)
    {
        ConstructorInfo constructor = Effect(className).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single();
        string[] literals = ReadStringLiterals(constructor).ToArray();
        Assert.Contains(itemId, literals);
        Assert.Contains(trigger, literals);
        Assert.Contains(probe, literals);
        Assert.Contains(className, literals);
        Assert.Contains(literals, value => value.IndexOf("peerProbe=" + peerProbe, StringComparison.Ordinal) >= 0);
    }

    private static string Constant(Type type, string name)
    {
        FieldInfo field = type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!;
        Assert.NotNull(field);
        Assert.True(field.IsLiteral);
        return Assert.IsType<string>(field.GetRawConstantValue());
    }

    private static void CollectTypeMetadata(Type type, HashSet<Type> usedTypes, HashSet<MemberInfo> usedMembers)
    {
        AddUsedType(type.BaseType, usedTypes);
        foreach (Type implemented in type.GetInterfaces()) AddUsedType(implemented, usedTypes);
        CollectCustomAttributeTypes(type, usedTypes, usedMembers);
        foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            usedMembers.Add(field);
            AddUsedType(field.FieldType, usedTypes);
            CollectCustomAttributeTypes(field, usedTypes, usedMembers);
        }
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            usedMembers.Add(property);
            AddUsedType(property.PropertyType, usedTypes);
            foreach (ParameterInfo parameter in property.GetIndexParameters()) AddUsedType(parameter.ParameterType, usedTypes);
            CollectCustomAttributeTypes(property, usedTypes, usedMembers);
        }
        foreach (EventInfo @event in type.GetEvents(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            usedMembers.Add(@event);
            AddUsedType(@event.EventHandlerType, usedTypes);
        }
    }

    private static IEnumerable<MethodBase> AllMethods(Type type)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        List<MethodBase> methods = new List<MethodBase>();
        methods.AddRange(type.GetMethods(flags));
        methods.AddRange(type.GetConstructors(flags));
        if (type.TypeInitializer != null) methods.Add(type.TypeInitializer);
        return methods;
    }

    private static void CollectMethodMetadata(MethodBase method, HashSet<Type> usedTypes, HashSet<MemberInfo> usedMembers)
    {
        usedMembers.Add(method);
        AddUsedType(method.DeclaringType, usedTypes);
        if (method is MethodInfo methodInfo && methodInfo.ReturnType != typeof(void)) AddUsedType(methodInfo.ReturnType, usedTypes);
        foreach (ParameterInfo parameter in method.GetParameters()) AddUsedType(parameter.ParameterType, usedTypes);
        if (method.IsGenericMethod)
        {
            foreach (Type argument in method.GetGenericArguments())
            {
                usedTypes.Add(argument);
                foreach (Type constraint in argument.GetGenericParameterConstraints()) AddUsedType(constraint, usedTypes);
            }
        }
        MethodBody? body = method.GetMethodBody();
        if (body == null) return;
        foreach (LocalVariableInfo local in body.LocalVariables) AddUsedType(local.LocalType, usedTypes);
        foreach (ExceptionHandlingClause clause in body.ExceptionHandlingClauses)
        {
            if (clause.Flags == ExceptionHandlingClauseOptions.Clause) AddUsedType(clause.CatchType, usedTypes);
        }
    }

    private static void CollectCustomAttributeTypes(MemberInfo provider, HashSet<Type> usedTypes, HashSet<MemberInfo> usedMembers)
    {
        foreach (CustomAttributeData attribute in provider.GetCustomAttributesData())
        {
            AddUsedType(attribute.AttributeType, usedTypes);
            CollectMemberReference(attribute.Constructor, usedTypes, usedMembers);
            foreach (CustomAttributeTypedArgument argument in attribute.ConstructorArguments)
            {
                AddAttributeArgument(argument, usedTypes);
            }
        }
    }

    private static void AddAttributeArgument(CustomAttributeTypedArgument argument, HashSet<Type> usedTypes)
    {
        AddUsedType(argument.ArgumentType, usedTypes);
        if (argument.Value is Type type) AddUsedType(type, usedTypes);
        if (argument.Value is IEnumerable<CustomAttributeTypedArgument> values)
        {
            foreach (CustomAttributeTypedArgument value in values) AddAttributeArgument(value, usedTypes);
        }
    }

    private static void CollectMemberReference(MemberInfo member, HashSet<Type> usedTypes, HashSet<MemberInfo> usedMembers)
    {
        usedMembers.Add(member);
        if (member is Type type)
        {
            AddUsedType(type, usedTypes);
            return;
        }
        AddUsedType(member.DeclaringType, usedTypes);
        if (member is FieldInfo field)
        {
            AddUsedType(field.FieldType, usedTypes);
        }
        else if (member is MethodBase method)
        {
            if (method is MethodInfo methodInfo) AddUsedType(methodInfo.ReturnType, usedTypes);
            foreach (ParameterInfo parameter in method.GetParameters()) AddUsedType(parameter.ParameterType, usedTypes);
            if (method.IsGenericMethod) foreach (Type argument in method.GetGenericArguments()) usedTypes.Add(argument);
        }
        else if (member is PropertyInfo property)
        {
            AddUsedType(property.PropertyType, usedTypes);
        }
    }

    private static void AddUsedType(Type? type, HashSet<Type> usedTypes)
    {
        if (type == null || type.IsGenericParameter) return;
        if (type.HasElementType)
        {
            AddUsedType(type.GetElementType(), usedTypes);
            return;
        }
        usedTypes.Add(type);
        if (type.IsGenericType)
        {
            foreach (Type argument in type.GetGenericArguments()) AddUsedType(argument, usedTypes);
        }
        if (type.IsNested && type.DeclaringType != null) AddUsedType(type.DeclaringType, usedTypes);
    }

    private static List<string> ReadStringLiterals(MethodBase method)
    {
        return ReadInstructions(method).Select(instruction => instruction.Operand).OfType<string>().ToList();
    }

    private static List<IlInstruction> ReadInstructions(MethodBase method)
    {
        MethodBody body = method.GetMethodBody()!;
        byte[] il = body.GetILAsByteArray()!;
        Module module = method.Module;
        Type[]? typeArguments = method.DeclaringType != null && method.DeclaringType.IsGenericType
            ? method.DeclaringType.GetGenericArguments() : null;
        Type[]? methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        List<IlInstruction> instructions = new List<IlInstruction>();
        int offset = 0;
        while (offset < il.Length)
        {
            OpCode code = il[offset] == 0xFE ? MultiByteOpCodes[il[offset + 1]] : SingleByteOpCodes[il[offset]];
            Assert.True(code.Size > 0, "Unknown IL opcode while inspecting " + method.DeclaringType + "." + method.Name);
            offset += code.Size;
            object? operand = null;
            switch (code.OperandType)
            {
                case OperandType.InlineNone:
                    break;
                case OperandType.ShortInlineBrTarget:
                case OperandType.ShortInlineI:
                case OperandType.ShortInlineVar:
                    offset += 1;
                    break;
                case OperandType.InlineVar:
                    offset += 2;
                    break;
                case OperandType.InlineBrTarget:
                case OperandType.InlineI:
                case OperandType.InlineSig:
                case OperandType.ShortInlineR:
                    offset += 4;
                    break;
                case OperandType.InlineI8:
                case OperandType.InlineR:
                    offset += 8;
                    break;
                case OperandType.InlineSwitch:
                    int count = BitConverter.ToInt32(il, offset);
                    offset += 4 + (count * 4);
                    break;
                case OperandType.InlineString:
                    int stringToken = BitConverter.ToInt32(il, offset);
                    offset += 4;
                    operand = module.ResolveString(stringToken);
                    break;
                case OperandType.InlineField:
                    int memberToken = BitConverter.ToInt32(il, offset);
                    offset += 4;
                    operand = module.ResolveField(memberToken, typeArguments, methodArguments);
                    break;
                case OperandType.InlineMethod:
                    int methodToken = BitConverter.ToInt32(il, offset);
                    offset += 4;
                    operand = module.ResolveMethod(methodToken, typeArguments, methodArguments);
                    break;
                case OperandType.InlineType:
                    int typeToken = BitConverter.ToInt32(il, offset);
                    offset += 4;
                    operand = module.ResolveType(typeToken, typeArguments, methodArguments);
                    break;
                case OperandType.InlineTok:
                    int token = BitConverter.ToInt32(il, offset);
                    offset += 4;
                    operand = module.ResolveMember(token, typeArguments, methodArguments);
                    break;
                default:
                    throw new InvalidOperationException("Unsupported IL operand type " + code.OperandType + " in " + method.DeclaringType + "." + method.Name);
            }
            instructions.Add(new IlInstruction(code, operand));
        }
        return instructions;
    }

    private static object? ReadConstantGetter(Type type, string propertyName)
    {
        PropertyInfo property = type.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)!;
        Assert.NotNull(property);
        MethodInfo getter = property.GetMethod!;
        Assert.Equal(type, getter.DeclaringType);
        byte[] il = getter.GetMethodBody()!.GetILAsByteArray()!;
        int offset = 0;
        while (il[offset] == OpCodes.Nop.Value) offset++;
        if (il[offset] == 0xFE)
        {
            short value = BitConverter.ToInt16(il, offset + 1);
            OpCode opCode = MultiByteOpCodes[value & 0xff];
            int token = BitConverter.ToInt32(il, offset + 2);
            if (opCode == OpCodes.Ldstr) return getter.Module.ResolveString(token);
            throw new InvalidOperationException("Unexpected two-byte opcode in constant getter: " + opCode);
        }
        byte single = il[offset];
        if (single == 0x72) return getter.Module.ResolveString(BitConverter.ToInt32(il, offset + 1));
        if (single == 0x22) return BitConverter.ToSingle(il, offset + 1);
        if (single == 0x23) return BitConverter.ToDouble(il, offset + 1);
        if (single >= 0x16 && single <= 0x1E) return single - 0x16;
        if (single == 0x15) return -1;
        if (single == 0x1F) return (int)(sbyte)il[offset + 1];
        if (single == 0x20) return BitConverter.ToInt32(il, offset + 1);
        throw new InvalidOperationException("Unexpected opcode in constant getter: " + il[offset].ToString("X2"));
    }

    private sealed class IlInstruction
    {
        internal IlInstruction(OpCode code, object? operand)
        {
            Code = code;
            Operand = operand;
        }

        internal OpCode Code { get; }
        internal object? Operand { get; }
    }

    private static Dictionary<string, byte[]> ReadZip(string path)
    {
        Assert.True(File.Exists(path), "Expected generated archive at " + path);
        Dictionary<string, byte[]> entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using FileStream file = File.OpenRead(path);
        using ZipArchive archive = new ZipArchive(file, ZipArchiveMode.Read);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            Assert.DoesNotContain("\\", entry.FullName);
            Assert.True(entry.Length > 0, "Unexpected directory or empty entry " + entry.FullName);
            using Stream input = entry.Open();
            using MemoryStream output = new MemoryStream();
            input.CopyTo(output);
            Assert.Equal(entry.Length, output.Length);
            Assert.False(entries.ContainsKey(entry.FullName), "Duplicate zip entry " + entry.FullName);
            entries.Add(entry.FullName, output.ToArray());
        }
        return entries;
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Blasphemous.Framework.Stats.sln")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new InvalidOperationException("Could not find repository root from " + AppContext.BaseDirectory);
    }
}
