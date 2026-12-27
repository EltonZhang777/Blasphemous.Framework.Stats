using Blasphemous.Framework.Stats.TestMod.Probing;
using Blasphemous.Framework.Stats.TestModB.Verification;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Xunit;

namespace Blasphemous.Framework.Stats.Tests.TestMod;

public class TestModCommandOutputTests
{
    private const int ConsoleCharacterLimit = 240;
    private static readonly BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    public void CommandOutput_BoundsConsoleTextWhilePreservingFullLogEntries(string mod)
    {
        CommandOutputDriver output = CommandOutputDriver.Create(mod);
        output.Begin();
        string detail = "[StatsCheck] detail\r\nsecond line\t" + new string('d', 2000) + " end";
        string fullSignal = "[StatsCheck] scenario=large status=LONG " + new string('s', 1800);
        output.Detail(detail);
        output.Signal(fullSignal);
        output.Signal("[StatsCheck] one", new string('x', 1000));
        output.Signal("[StatsCheck] two", "status=TWO");

        string first = output.Complete();

        Assert.True(first.Length <= ConsoleCharacterLimit, "Console response exceeded " + ConsoleCharacterLimit + ": " + first.Length);
        Assert.StartsWith("[StatsCheck] scenario=large status=LONG ", first);
        Assert.EndsWith("...", first);
        Assert.DoesNotContain("\r", first);
        Assert.DoesNotContain("\n", first);
        Assert.Equal(new[] { detail, fullSignal, "[StatsCheck] one", "[StatsCheck] two" }, output.Logged);
        Assert.DoesNotContain("status=detail", first);

        output.Begin();
        string shortDetail = "[StatsCheck] second turn detail " + new string('z', 1000);
        output.Detail(shortDetail);
        output.Signal("[StatsCheck] fresh", "fresh status");

        string second = output.Complete();

        Assert.True(second.Length <= ConsoleCharacterLimit);
        Assert.Equal("fresh status", second);
        Assert.Equal(shortDetail, output.Logged[output.Logged.Count - 2]);
        Assert.Equal("[StatsCheck] fresh", output.Logged[output.Logged.Count - 1]);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    public void CommandOutput_ReservesSeparatorsAndNeverSplitsASurrogatePair(string mod)
    {
        CommandOutputDriver output = CommandOutputDriver.Create(mod);
        output.Begin();
        output.Signal("[StatsCheck] first", "alpha");
        output.Signal("[StatsCheck] second", new string('b', 229) + "\U0001F600tail");

        string text = output.Complete();

        Assert.True(text.Length <= ConsoleCharacterLimit, "Console response exceeded " + ConsoleCharacterLimit + ": " + text.Length);
        Assert.StartsWith("alpha" + Environment.NewLine, text);
        Assert.EndsWith("...", text);
        Assert.False(char.IsSurrogate(text[text.Length - 4]));
        Assert.Equal(2, output.Logged.Count);
        Assert.Equal("[StatsCheck] second", output.Logged[1]);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    public void CommandOutput_RejectsUnboundedOrDuplicateTextInLogSinkArguments(string mod)
    {
        CommandOutputDriver output = CommandOutputDriver.Create(mod);
        output.Begin();
        output.Signal("[StatsCheck] complete", "line one\r\nline two\tend");

        string text = output.Complete();

        Assert.Equal("line one line two end", text);
        Assert.Equal(new[] { "[StatsCheck] complete" }, output.Logged);
        Assert.DoesNotContain("\r", text);
        Assert.DoesNotContain("\n", text);
        Assert.DoesNotContain("\t", text);
    }

    [Fact]
    public void TestModCommand_RoutesAllOutputThroughOneBoundedConsoleFlush()
    {
        AssertCommandOutputWiring(
            typeof(EffectProbe).Assembly,
            "Blasphemous.Framework.Stats.TestMod.Commands.TestModCommand",
            "Blasphemous.Framework.Stats.TestMod.Commands.CommandOutput");
    }

    [Fact]
    public void TestModBCommand_RoutesAllOutputThroughOneBoundedConsoleFlush()
    {
        AssertCommandOutputWiring(
            typeof(CoexistenceInspector).Assembly,
            "Blasphemous.Framework.Stats.TestModB.Commands.TestModBCommand",
            "Blasphemous.Framework.Stats.TestModB.Commands.CommandOutput");
    }

    private static void AssertCommandOutputWiring(Assembly assembly, string commandTypeName, string outputTypeName)
    {
        Type? command = assembly.GetType(commandTypeName, false);
        Type? outputType = assembly.GetType(outputTypeName, false);
        Assert.NotNull(command);
        Assert.NotNull(outputType);
        Assert.True(outputType!.IsNotPublic);
        List<MethodBase> calls = AllTypes(command!).SelectMany(AllMethods)
            .Where(method => method.GetMethodBody() != null)
            .SelectMany(method => ReadInstructions(method))
            .Select(instruction => instruction.Operand)
            .OfType<MethodBase>()
            .ToList();

        Assert.Equal(1, calls.Count(method => method.DeclaringType!.FullName == "Blasphemous.CheatConsole.ModCommand"
            && method.Name == "Write"));
        Assert.DoesNotContain(calls, method => method.DeclaringType!.FullName == "Blasphemous.CheatConsole.ModCommand"
            && method.Name == "WriteLine");
        Assert.NotNull(command!.GetMethod("AddSubCommands", InstanceNonPublic | BindingFlags.DeclaredOnly));
        Assert.NotNull(command.GetMethod("AddCustomSubCommands", InstanceNonPublic | BindingFlags.DeclaredOnly));
        MethodInfo? emit = command.GetMethod("Emit", InstanceNonPublic | BindingFlags.DeclaredOnly);
        Assert.NotNull(emit);
        MethodBase? signal = ReadInstructions(emit!).Select(instruction => instruction.Operand)
            .OfType<MethodBase>().SingleOrDefault(method => method.DeclaringType == outputType && method.Name == "Signal");
        Assert.NotNull(signal);
    }

    private static IEnumerable<Type> AllTypes(Type root)
    {
        yield return root;
        foreach (Type nested in root.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
        {
            foreach (Type descendant in AllTypes(nested)) yield return descendant;
        }
    }

    private static IEnumerable<MethodBase> AllMethods(Type type)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        foreach (MethodInfo method in type.GetMethods(flags)) yield return method;
        foreach (ConstructorInfo constructor in type.GetConstructors(flags)) yield return constructor;
        if (type.TypeInitializer != null) yield return type.TypeInitializer;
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
                    operand = module.ResolveMethod(BitConverter.ToInt32(il, offset), typeArguments, methodArguments);
                    offset += 4;
                    break;
                case OperandType.InlineTok:
                    operand = module.ResolveMember(BitConverter.ToInt32(il, offset), typeArguments, methodArguments);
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

    static TestModCommandOutputTests()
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

    private sealed class CommandOutputDriver
    {
        private readonly MethodInfo _begin;
        private readonly MethodInfo _detail;
        private readonly MethodInfo _signalOne;
        private readonly MethodInfo _signalTwo;
        private readonly MethodInfo _complete;
        private readonly object _instance;

        private CommandOutputDriver(Type type)
        {
            ConstructorInfo? constructor = type.GetConstructor(InstanceNonPublic, null, new[] { typeof(Action<string>) }, null);
            Assert.NotNull(constructor);
            Logged = new List<string>();
            Action<string> log = line => Logged.Add(line);
            _instance = constructor!.Invoke(new object[] { log });
            BindingFlags flags = InstanceNonPublic | BindingFlags.DeclaredOnly;
            _begin = type.GetMethod("Begin", flags, null, Type.EmptyTypes, null)!;
            _detail = type.GetMethod("Detail", flags, null, new[] { typeof(string) }, null)!;
            _signalOne = type.GetMethod("Signal", flags, null, new[] { typeof(string) }, null)!;
            _signalTwo = type.GetMethod("Signal", flags, null, new[] { typeof(string), typeof(string) }, null)!;
            _complete = type.GetMethod("Complete", flags, null, Type.EmptyTypes, null)!;
            Assert.NotNull(_begin);
            Assert.NotNull(_detail);
            Assert.NotNull(_signalOne);
            Assert.NotNull(_signalTwo);
            Assert.NotNull(_complete);
        }

        internal List<string> Logged { get; }

        internal static CommandOutputDriver Create(string mod)
        {
            Assembly assembly = mod == "A" ? typeof(EffectProbe).Assembly : typeof(CoexistenceInspector).Assembly;
            string typeName = mod == "A"
                ? "Blasphemous.Framework.Stats.TestMod.Commands.CommandOutput"
                : "Blasphemous.Framework.Stats.TestModB.Commands.CommandOutput";
            Type? type = assembly.GetType(typeName, false);
            Assert.NotNull(type);
            return new CommandOutputDriver(type!);
        }

        internal void Begin() => _begin.Invoke(_instance, Array.Empty<object>());
        internal void Detail(string line) => _detail.Invoke(_instance, new object[] { line });
        internal void Signal(string fullLine) => _signalOne.Invoke(_instance, new object[] { fullLine });
        internal void Signal(string fullLine, string consoleLine) => _signalTwo.Invoke(_instance, new object[] { fullLine, consoleLine });
        internal string Complete() => Assert.IsType<string>(_complete.Invoke(_instance, Array.Empty<object>()));
    }
}
