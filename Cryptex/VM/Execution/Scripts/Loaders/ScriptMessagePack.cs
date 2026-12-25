using System.Buffers;
using System.Globalization;
using System.Numerics;
using Cryptex.VM.Execution.OperationCodes;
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

    internal static byte[] Write(Script script)
    {
        var buffer = new ArrayBufferWriter<byte>();
        var writer = new MessagePackWriter(buffer);

        writer.WriteMapHeader(2);
        writer.WriteString("Script"u8);
        WriteScript(ref writer, script);
        writer.WriteString("Constants"u8);
        WriteConstants(ref writer, script.ConstantsBlock);

        writer.Flush();
        return buffer.WrittenSpan.ToArray();
    }

    /// <returns><c>null</c> when the data holds no script.</returns>
    /// <exception cref="MessagePackSerializationException">The data is damaged.</exception>
    internal static Script? Read(ReadOnlyMemory<byte> data)
    {
        var reader = new MessagePackReader(data);
        Script? script = null;
        VMValue[] constants = [];

        if (!reader.TryReadNil())
        {
            for (var left = reader.ReadMapHeader(); left > 0; left--)
            {
                var key = CodeGenHelpers.ReadStringSpan(ref reader);
                if (key.SequenceEqual("Script"u8))
                    script = ReadScript(ref reader);
                else if (key.SequenceEqual("Constants"u8))
                    constants = ReadConstants(ref reader);
                else
                    reader.Skip();
            }
        }

        CheckEnd(reader, data);
        return script is null
            ? null
            : new Script(script.ScriptName, script.VMVersion, script.EntryPointName, script.Chunks, constants);
    }

    /// <summary>Reads the form from before the <c>CRXB</c> header, which has no constants.</summary>
    internal static Script? ReadOldForm(ReadOnlyMemory<byte> data)
    {
        var reader = new MessagePackReader(data);
        var script = ReadScript(ref reader);
        CheckEnd(reader, data);
        return script;
    }

    private static void CheckEnd(in MessagePackReader reader, ReadOnlyMemory<byte> data)
    {
        if (reader.Consumed != data.Length)
            throw Damaged($"{data.Length - reader.Consumed} unexpected byte(s) follow the script.");
    }

    private static void WriteScript(ref MessagePackWriter writer, Script script)
    {
        writer.WriteMapHeader(4);
        writer.WriteString("VMVersion"u8);
        writer.Write(script.VMVersion);
        writer.WriteString("ScriptName"u8);
        writer.Write(script.ScriptName);
        writer.WriteString("EntryPointName"u8);
        writer.Write(script.EntryPointName);
        writer.WriteString("Chunks"u8);
        writer.WriteArrayHeader(script.Chunks.Length);
        foreach (var chunk in script.Chunks)
        {
            writer.WriteMapHeader(2);
            writer.WriteString("Instructions"u8);
            writer.WriteArrayHeader(chunk.Instructions.Length);
            foreach (var instruction in chunk.Instructions)
                WriteInstruction(ref writer, instruction);
            writer.WriteString("ChunkName"u8);
            writer.Write(chunk.ChunkName);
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

    private static Script? ReadScript(ref MessagePackReader reader)
    {
        if (reader.TryReadNil())
            return null;

        var version = 0;
        string? name = null;
        string? entryPoint = null;
        ScriptChunk?[]? chunks = null;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("VMVersion"u8))
                version = reader.ReadInt32();
            else if (key.SequenceEqual("ScriptName"u8))
                name = reader.ReadString();
            else if (key.SequenceEqual("EntryPointName"u8))
                entryPoint = reader.ReadString();
            else if (key.SequenceEqual("Chunks"u8))
                chunks = ReadArray(ref reader, ReadChunk);
            else
                reader.Skip();
        }

        return chunks is null
            ? throw Damaged("The script has no list of chunks.")
            : new Script(name!, version, entryPoint!, chunks!, []);
    }

    private static ScriptChunk? ReadChunk(ref MessagePackReader reader)
    {
        if (reader.TryReadNil())
            return null;

        string? name = null;
        ScriptInstruction[]? instructions = null;
        for (var left = reader.ReadMapHeader(); left > 0; left--)
        {
            var key = CodeGenHelpers.ReadStringSpan(ref reader);
            if (key.SequenceEqual("Instructions"u8))
                instructions = ReadArray(ref reader, ReadInstruction);
            else if (key.SequenceEqual("ChunkName"u8))
                name = reader.ReadString();
            else
                reader.Skip();
        }

        return instructions is null
            ? throw Damaged($"The chunk '{name}' has no list of instructions.")
            : new ScriptChunk(name!, instructions);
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

    private static VMValue[] ReadConstants(ref MessagePackReader reader)
    {
        if (reader.TryReadNil())
            return [];

        var constants = new VMValue[reader.ReadArrayHeader()];
        for (var i = 0; i < constants.Length; i++)
            constants[i] = ReadConstant(ref reader, i);
        return constants;
    }

    private static VMValue ReadConstant(ref MessagePackReader reader, int index)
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
}
