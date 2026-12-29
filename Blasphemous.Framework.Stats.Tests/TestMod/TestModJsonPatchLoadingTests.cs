using Blasphemous.Framework.Stats.StatsPatching.ItemStats;
using Blasphemous.Framework.Stats.TestMod.Probing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

public class TestModJsonPatchLoadingTests
{
    private const string PatchTypeName = "Blasphemous.Framework.Stats.TestMod.Verification.TestModJsonPatch";
    private const string ResourceName = "Blasphemous.Framework.Stats.TestMod.Verification.testmod_a_rb01_patch.json";
    private static readonly Assembly TestModAssembly = typeof(EffectProbe).Assembly;
    private static readonly BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Fact]
    public void Register_ReadsTheMaterializedFileInTheGivenContentFolderAndPublishesOnlyAfterCallbackReturns()
    {
        string root = Path.Combine(Path.GetTempPath(), "stats-testmod-json-" + Guid.NewGuid().ToString("N"));
        try
        {
            Type patchType = GetPatchType();
            object patch = ConstructDefault(patchType);
            InventoryItemStatsPatch? loadedPatch = null;
            bool returnedDuringCallback = true;
            Action<InventoryItemStatsPatch> registerPatch = (InventoryItemStatsPatch loaded) =>
            {
                loadedPatch = loaded;
                returnedDuringCallback = ReadFlag(patch, "RegistrationCallReturned");
            };
            List<string> info = new List<string>();
            List<string> warnings = new List<string>();

            RegisterFourArgument(patchType, patch, Path.Combine(root, "nested", "Content"), registerPatch, info.Add, warnings.Add);

            Assert.NotNull(loadedPatch);
            Assert.Equal("testmod_a_rb01_patch", loadedPatch!.name);
            Assert.False(returnedDuringCallback);
            Assert.True(ReadFlag(patch, "RegistrationCallReturned"));
            Assert.Null(ReadProperty(patch, "FailureReason"));
            Assert.Empty(warnings);
            string expectedPath = Path.Combine(root, "nested", "Content", "testmod_a_rb01_patch.json");
            Assert.Equal(expectedPath, ReadProperty(patch, "MaterializedPath"));
            byte[] materialized = File.ReadAllBytes(expectedPath);
            Assert.False(materialized.Length >= 3 && materialized[0] == 0xEF && materialized[1] == 0xBB && materialized[2] == 0xBF);
            Assert.Equal(ReadEmbeddedJson(), new UTF8Encoding(false, true).GetString(materialized));
            string log = Assert.Single(info);
            Assert.Contains("scenario=jsonpatch action=startup-registration status=PREPARED", log);
            Assert.Contains("registrationCallReturned=true", log);
            Assert.Contains("acceptanceProof=unavailable-from-public-void-api", log);
            Assert.Contains("classification=test-only-patch-not-gameplay-pass", log);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Register_UnreadableMaterializedFile_RemainsPendingAndDoesNotCallRegistration()
    {
        string root = Path.Combine(Path.GetTempPath(), "stats-testmod-json-" + Guid.NewGuid().ToString("N"));
        try
        {
            Type patchType = GetPatchType();
            string? requestedPath = null;
            Func<string, InventoryItemStatsPatch> loadMaterialized = path =>
            {
                requestedPath = path;
                throw new IOException("simulated unreadable materialized file");
            };
            ConstructorInfo constructor = patchType.GetConstructor(InstanceNonPublic, null,
                new[] { typeof(Func<string, InventoryItemStatsPatch>) }, null)!;
            Assert.NotNull(constructor);
            object patch = constructor.Invoke(new object[] { loadMaterialized });
            int registerCalls = 0;
            List<string> info = new List<string>();
            List<string> warnings = new List<string>();

            RegisterFourArgument(patchType, patch, Path.Combine(root, "Content"),
                _ => registerCalls++, info.Add, warnings.Add);

            string expectedPath = Path.Combine(root, "Content", "testmod_a_rb01_patch.json");
            Assert.Equal(expectedPath, requestedPath);
            Assert.True(File.Exists(expectedPath));
            Assert.Equal(0, registerCalls);
            Assert.False(ReadFlag(patch, "RegistrationCallReturned"));
            Assert.Equal("IOException: simulated unreadable materialized file", ReadProperty(patch, "FailureReason"));
            Assert.Empty(info);
            string warning = Assert.Single(warnings);
            Assert.Contains("scenario=jsonpatch action=startup-registration status=PENDING", warning);
            Assert.Contains("patch=\"testmod_a_rb01_patch\"", warning);
            Assert.Contains("reason=\"IOException: simulated unreadable materialized file\"", warning);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Register_LaterRegistrationThrows_ClearsEarlierReturnedStateAndReportsPending()
    {
        string root = Path.Combine(Path.GetTempPath(), "stats-testmod-json-" + Guid.NewGuid().ToString("N"));
        try
        {
            Type patchType = GetPatchType();
            object patch = ConstructDefault(patchType);
            List<string> info = new List<string>();
            List<string> warnings = new List<string>();
            string contentFolder = Path.Combine(root, "Content");

            RegisterFourArgument(patchType, patch, contentFolder, _ => { }, info.Add, warnings.Add);
            Assert.True(ReadFlag(patch, "RegistrationCallReturned"));
            Assert.Null(ReadProperty(patch, "FailureReason"));
            Assert.Single(info);
            Assert.Empty(warnings);
            info.Clear();

            RegisterFourArgument(patchType, patch, contentFolder,
                _ => throw new InvalidOperationException("simulated public registration failure"), info.Add, warnings.Add);

            Assert.False(ReadFlag(patch, "RegistrationCallReturned"));
            Assert.Equal("InvalidOperationException: simulated public registration failure", ReadProperty(patch, "FailureReason"));
            Assert.Empty(info);
            string warning = Assert.Single(warnings);
            Assert.Contains("status=PENDING", warning);
            Assert.Contains("reason=\"InvalidOperationException: simulated public registration failure\"", warning);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void LoadMaterializedPatch_ReadsItsArgumentAndMissingFileFails()
    {
        Type patchType = GetPatchType();
        MethodInfo loader = patchType.GetMethod("LoadMaterializedPatch",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!;
        Assert.NotNull(loader);
        string missing = Path.Combine(Path.GetTempPath(), "stats-testmod-missing-" + Guid.NewGuid().ToString("N") + ".json");

        TargetInvocationException error = Assert.Throws<TargetInvocationException>(() => loader.Invoke(null, new object[] { missing }));

        Assert.IsType<FileNotFoundException>(error.InnerException);
    }

    [Fact]
    public void ProductionRegister_DelegatesToMaterializedPathFlowInsteadOfFileHandlerLoadDataAsJson()
    {
        Type patchType = GetPatchType();
        MethodInfo register = patchType.GetMethods(InstanceNonPublic | BindingFlags.DeclaredOnly)
            .Single(method => method.Name == "Register" && method.GetParameters().Length == 2);
        List<MethodBase> calls = ReadInstructions(register).Select(instruction => instruction.Operand)
            .OfType<MethodBase>().ToList();

        Assert.DoesNotContain(calls, method => method.Name == "LoadDataAsJson");
        Assert.Contains(calls, method => method.Name == "Register" && method.DeclaringType == patchType
            && method.GetParameters().Length == 4);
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

    private static void RegisterFourArgument(
        Type patchType, object patch, string contentFolder, Action<InventoryItemStatsPatch> register,
        Action<string> info, Action<string> warning)
    {
        MethodInfo? method = patchType.GetMethod("Register", InstanceNonPublic, null, new[]
        {
            typeof(string), typeof(Action<InventoryItemStatsPatch>), typeof(Action<string>), typeof(Action<string>)
        }, null);
        Assert.NotNull(method);
        method!.Invoke(patch, new object[] { contentFolder, register, info, warning });
    }

    private static string ReadEmbeddedJson()
    {
        using Stream stream = TestModAssembly.GetManifestResourceStream(ResourceName)!;
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8, true);
        return reader.ReadToEnd();
    }

    private static List<IlInstruction> ReadInstructions(MethodBase method)
    {
        MethodBody body = method.GetMethodBody()!;
        byte[] il = body.GetILAsByteArray()!;
        Module module = method.Module;
        List<IlInstruction> instructions = new List<IlInstruction>();
        int offset = 0;
        while (offset < il.Length)
        {
            OpCode code = il[offset] == 0xFE ? MultiByteOpCodes[il[offset + 1]] : SingleByteOpCodes[il[offset]];
            Assert.True(code.Size > 0, "Unknown IL opcode in " + method.DeclaringType + "." + method.Name);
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
                    offset += 4;
                    break;
                case OperandType.InlineField:
                case OperandType.InlineType:
                    offset += 4;
                    break;
                case OperandType.InlineMethod:
                case OperandType.InlineTok:
                    operand = module.ResolveMember(BitConverter.ToInt32(il, offset));
                    offset += 4;
                    break;
                default:
                    throw new InvalidOperationException("Unsupported IL operand type " + code.OperandType);
            }
            instructions.Add(new IlInstruction(code, operand));
        }
        return instructions;
    }

    private static readonly OpCode[] SingleByteOpCodes = new OpCode[256];
    private static readonly OpCode[] MultiByteOpCodes = new OpCode[256];

    static TestModJsonPatchLoadingTests()
    {
        foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            OpCode code = (OpCode)field.GetValue(null)!;
            ushort value = unchecked((ushort)code.Value);
            if (code.Size == 1) SingleByteOpCodes[value] = code;
            else MultiByteOpCodes[value & 0xff] = code;
        }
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
}
