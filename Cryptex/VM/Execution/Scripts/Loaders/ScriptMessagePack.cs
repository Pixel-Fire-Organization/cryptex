using System.Buffers;
using System.Globalization;
using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Hooks;
using MessagePack;
using MessagePack.Internal;

namespace Cryptex.VM.Execution.Scripts.Loaders;

/// <summary>
///     The MessagePack part of the binary format. Every field is read and written here, because
///     <c>MessagePackSerializer</c> and its formatters need code that Native AOT cannot compile without warnings.
///     Nothing read here can be trusted; what is <c>null</c> without making the script unreadable is left to the validator.
/// </summary>
internal static class ScriptMessagePack
{
    private delegate T ItemReader<out T>(ref MessagePackReader reader);

    internal static byte[] Write(Script script, ScriptBuildType buildType)
    {
        var buffer = new ArrayBufferWriter<byte>();
        var writer = new MessagePackWriter(buffer);

        var isDebug = buildType is ScriptBuildType.Debug;
        writer.WriteMapHeader(isDebug ? 3 : 2);
        writer.WriteString("Script"u8);
        WriteScript(ref writer, script);
        writer.WriteString("Constants"u8);
        WriteConstants(ref writer, script.ConstantsBlock);
        if (isDebug)
        {
            writer.WriteString("Debug"u8);
            WriteDebugData(ref writer, script);
        }

        writer.Flush();
        return buffer.WrittenSpan.ToArray();
    }

    /// <returns><c>null</c> when the data holds no script.</returns>
    /// <exception cref="MessagePackSerializationException">The data is damaged.</exception>
    internal static Script? Read(ReadOnlyMemory<byte> data, ScriptHeader header, ExecutorLimits limits)
    {
        var reader = new MessagePackReader(data);
        (int EntryPoint, ScriptChunk?[] Chunks, HookSignature[] Hooks)? script = null;
        VMValue[] constants = [];
        var debugData = new DebugData(null, []);

        if (!reader.TryReadNil())
        {
            for (var left = reader.ReadMapHeader(); left > 0; left--)
            {
                var key = CodeGenHelpers.ReadStringSpan(ref reader);
                if (key.SequenceEqual("Script"u8))
                    script = ReadScript(ref reader);
                else if (key.SequenceEqual("Constants"u8))
                    constants = ReadConstants(ref reader, limits);
                else if (key.SequenceEqual("Debug"u8))
                    debugData = ReadDebugData(ref reader);
                else
                    reader.Skip();
            }
        }

        CheckEnd(reader, data);
        if (script is not var (entryPoint, chunks, hooks))
            return null;

        ApplyDebugData(debugData.Chunks, chunks);
        return new Script(debugData.ScriptName, header.VMVersion, entryPoint, chunks!, constants)
        {
            BuildType = header.BuildType,
            Hooks = hooks
        };
    }

    private static void ApplyDebugData(NamedChunk[] named, ScriptChunk?[] chunks)
    {
        var done = new HashSet<int>();
        foreach (var (index, name, data) in named)
        {
            if ((uint)index >= (uint)chunks.Length)
                throw Damaged($"There are names for chunk {index}, which does not exist.");
            if (!done.Add(index))
                throw Damaged($"There are names for chunk {index} twice.");
            if (chunks[index] is not { } chunk)
                continue;

            chunk.ChunkName = name;
            chunk.DebugData = data;
        }
    }

    private static void CheckEnd(in MessagePackReader reader, ReadOnlyMemory<byte> data)
    {
        if (reader.Consumed != data.Length)
            throw Damaged($"{data.Length - reader.Consumed} unexpected byte(s) follow the script.");
    }

    private static void WriteScript(ref MessagePackWriter writer, Script script)
    {
        writer.WriteMapHeader(script.Hooks.Count == 0 ? 2 : 3);
        writer.WriteString("EntryPoint"u8);
        writer.Write(script.EntryPoint);
        if (script.Hooks.Count > 0)
        {
            writer.WriteString("Hooks"u8);
            writer.WriteArrayHeader(script.Hooks.Count);
            foreach (var hook in script.Hooks)
                writer.Write(hook.ToString());
        }

        writer.WriteString("Chunks"u8);
        writer.WriteArrayHeader(script.Chunks.Length);
        foreach (var chunk in script.Chunks)
        {
            writer.WriteMapHeader(1);
            writer.WriteString("Instructions"u8);
            writer.WriteArrayHeader(chunk.Instructions.Length);
            foreach (var instruction in chunk.Instructions)
                WriteInstruction(ref writer, instruction);
        }
    }

    // Everything that running a script does not need. Release files do not contain it.
    private static void WriteDebugData(ref MessagePackWriter writer, Script script)
    {
        writer.WriteMapHeader(2);
        writer.WriteString("ScriptName"u8);
        writer.Write(script.ScriptName);
        writer.WriteString("Chunks"u8);
        writer.WriteArrayHeader(script.Chunks.Count(HasDebugData));
        for (var i = 0; i < script.Chunks.Length; i++)
        {
            var chunk = script.Chunks[i];
            if (!HasDebugData(chunk))
                continue;

            var data = chunk.DebugData ?? new ChunkDebugData();
            writer.WriteMapHeader(5);
            writer.WriteString("Index"u8);
            writer.Write(i);
            writer.WriteString("Name"u8);
            writer.Write(chunk.ChunkName);
            writer.WriteString("Positions"u8);
            writer.WriteArrayHeader(data.Positions.Count);
            foreach (var position in data.Positions)
            {
                writer.WriteMapHeader(3);
                writer.WriteString("Instruction"u8);
                writer.Write(position.Instruction);
                writer.WriteString("Line"u8);
                writer.Write(position.Line);
                writer.WriteString("Column"u8);
                writer.Write(position.Column);
            }

            writer.WriteString("Labels"u8);
            WriteNames(ref writer, data.Labels);
            writer.WriteString("Variables"u8);
            WriteNames(ref writer, data.Variables);
        }
    }

    private static bool HasDebugData(ScriptChunk chunk) => chunk.ChunkName is not null || chunk.DebugData is not null;

    private static void WriteNames(ref MessagePackWriter writer, IReadOnlyList<DebugName> names)
    {
        writer.WriteArrayHeader(names.Count);
        foreach (var (number, name) in names)
        {
            writer.WriteMapHeader(2);
            writer.WriteString("Number"u8);
            writer.Write(number);
            writer.WriteString("Name"u8);
            writer.Write(name);
        }
    }

    private static void WriteInstruction(ref MessagePackWriter writer, ScriptInstruction instruction)
    {
        writer.WriteMapHeader(2);
        writer.WriteString("Code"u8);
        writer.Write((byte)instruction.Code);
        writer.WriteString("Args"u8);
        writer.WriteArrayHeader(instruction.Args.Length);
        foreach (var arg in instruction.Args)
        {
            writer.WriteMapHeader(2);
            writer.WriteString("Value"u8);
            writer.Write(arg.Value);
            writer.WriteString("Type"u8);
            writer.Write((int)arg.Type);
        }
    }

    private static void WriteConstants(ref MessagePackWriter writer, ConstantsBlock constants)
    {
        writer.WriteArrayHeader(constants.Count);
        for (var i = 0; i < constants.Count; i++)
        {
            var value = constants.Get(i);
            writer.WriteMapHeader(2);
            writer.WriteString("Kind"u8);
            writer.Write((byte)value.Kind);
            writer.WriteString("Value"u8);
            writer.Write(value.ToString());
        }
    }

    private static (int EntryPoint, ScriptChunk?[] Chunks, HookSignature[] Hooks)? ReadScript(ref MessagePackReader reader)
    {
        if (reader.TryReadNil())
            return null;

        int? entryPoint = null;
        ScriptChunk?[]? chunks = null;
        HookSignature[]? hooks = null;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("EntryPoint"u8))
                entryPoint = reader.ReadInt32();
            else if (key.SequenceEqual("Chunks"u8))
                chunks = ReadArray(ref reader, ReadChunk);
            else if (key.SequenceEqual("Hooks"u8))
                hooks = ReadArray(ref reader, ReadHook);
            else
                reader.Skip();
        }

        return (entryPoint ?? throw Damaged("The script has no entry point."),
            chunks ?? throw Damaged("The script has no list of chunks."), hooks ?? []);
    }

    private static HookSignature ReadHook(ref MessagePackReader reader)
        => HookSignature.TryParse(reader.ReadString(), out var hook)
            ? hook
            : throw Damaged("The declaration of a hook is not a signature.");

    private static ScriptChunk? ReadChunk(ref MessagePackReader reader)
    {
        if (reader.TryReadNil())
            return null;

        ScriptInstruction[]? instructions = null;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("Instructions"u8))
                instructions = ReadArray(ref reader, ReadInstruction);
            else
                reader.Skip();
        }

        return new ScriptChunk(null, instructions ?? throw Damaged("A chunk has no list of instructions."));
    }

    private static DebugData ReadDebugData(ref MessagePackReader reader)
    {
        string? scriptName = null;
        NamedChunk[]? chunks = null;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("ScriptName"u8))
                scriptName = reader.ReadString();
            else if (key.SequenceEqual("Chunks"u8))
                chunks = ReadArray(ref reader, ReadNamedChunk);
            else
                reader.Skip();
        }

        return new DebugData(scriptName, chunks ?? []);
    }

    private static NamedChunk ReadNamedChunk(ref MessagePackReader reader)
    {
        int? index = null;
        string? name = null;
        var data = new ChunkDebugData();
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("Index"u8))
                index = reader.ReadInt32();
            else if (key.SequenceEqual("Name"u8))
                name = reader.ReadString();
            else if (key.SequenceEqual("Positions"u8))
                data = data with { Positions = ReadArray(ref reader, ReadPosition) ?? [] };
            else if (key.SequenceEqual("Labels"u8))
                data = data with { Labels = ReadArray(ref reader, ReadName) ?? [] };
            else if (key.SequenceEqual("Variables"u8))
                data = data with { Variables = ReadArray(ref reader, ReadName) ?? [] };
            else
                reader.Skip();
        }

        return new NamedChunk(index ?? throw Damaged("The names of a chunk have no index."), name,
            data.Positions.Count + data.Labels.Count + data.Variables.Count == 0 ? null : data);
    }

    private static SourcePosition ReadPosition(ref MessagePackReader reader)
    {
        int instruction = 0, line = 0, column = 0;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("Instruction"u8))
                instruction = reader.ReadInt32();
            else if (key.SequenceEqual("Line"u8))
                line = reader.ReadInt32();
            else if (key.SequenceEqual("Column"u8))
                column = reader.ReadInt32();
            else
                reader.Skip();
        }

        return new SourcePosition(instruction, line, column);
    }

    private static DebugName ReadName(ref MessagePackReader reader)
    {
        var number = 0;
        string? name = null;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("Number"u8))
                number = reader.ReadInt32();
            else if (key.SequenceEqual("Name"u8))
                name = reader.ReadString();
            else
                reader.Skip();
        }

        return new DebugName(number, name ?? throw Damaged("A label or variable has no name."));
    }

    private static ScriptInstruction ReadInstruction(ref MessagePackReader reader)
    {
        OpCodes? code = null;
        ScriptInstructionArgument?[]? args = null;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("Code"u8))
                code = (OpCodes)reader.ReadByte();
            else if (key.SequenceEqual("Args"u8))
                args = ReadArray(ref reader, ReadArgument);
            else
                reader.Skip();
        }

        return new ScriptInstruction(code ?? throw Damaged("An instruction has no opcode."), args!);
    }

    private static ScriptInstructionArgument? ReadArgument(ref MessagePackReader reader)
    {
        if (reader.TryReadNil())
            return null;

        int? value = null;
        var type = InstructionArgumentType.Empty;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("Value"u8))
                value = reader.ReadInt32();
            else if (key.SequenceEqual("Type"u8))
                type = (InstructionArgumentType)reader.ReadInt32();
            else
                reader.Skip();
        }

        return new ScriptInstructionArgument(value ?? throw Damaged("An operand has no value."), type);
    }

    private static VMValue[] ReadConstants(ref MessagePackReader reader, ExecutorLimits limits)
    {
        if (reader.TryReadNil())
            return [];

        var constants = new VMValue[reader.ReadArrayHeader()];
        for (var i = 0; i < constants.Length; i++)
            constants[i] = ReadConstant(ref reader, i, limits);
        return constants;
    }

    private static VMValue ReadConstant(ref MessagePackReader reader, int index, ExecutorLimits limits)
    {
        if (reader.TryReadNil())
            throw Damaged($"Constant {index} is null.");

        byte? kind = null;
        string? value = null;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("Kind"u8))
                kind = reader.ReadByte();
            else if (key.SequenceEqual("Value"u8))
                value = reader.ReadString();
            else
                reader.Skip();
        }

        if (value is null)
            throw Damaged($"Constant {index} has no value.");

        return (VMValueKind?)kind switch
        {
            VMValueKind.Integer when value.Length > limits.MaxIntegerTextLength =>
                throw Damaged($"Constant {index} is an integer with {value.Length} characters, which is above the limit of the host."),
            VMValueKind.Integer => VMValue.FromInteger(BigInteger.Parse(value, CultureInfo.InvariantCulture)),
            VMValueKind.Float => VMValue.FromFloat(decimal.Parse(value, CultureInfo.InvariantCulture)),
            VMValueKind.String => VMValue.FromString(value),
            VMValueKind.Undefined => VMValue.Undefined,
            null => throw Damaged($"Constant {index} has no kind."),
            _ => throw Damaged($"Constant {index} has the unknown kind {kind}.")
        };
    }

    // The header is checked against the bytes that are left, so a false count cannot allocate more than the file allows.
    private static T[]? ReadArray<T>(ref MessagePackReader reader, ItemReader<T> readItem)
    {
        if (reader.TryReadNil())
            return null;

        var items = new T[reader.ReadArrayHeader()];
        for (var i = 0; i < items.Length; i++)
            items[i] = readItem(ref reader);
        return items;
    }

    private static MessagePackSerializationException Damaged(string message) => new(message);

    private readonly record struct DebugData(string? ScriptName, NamedChunk[] Chunks);

    private readonly record struct NamedChunk(int Index, string? Name, ChunkDebugData? Data);
}
