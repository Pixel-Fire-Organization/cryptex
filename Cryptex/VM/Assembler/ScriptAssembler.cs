using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Cryptex.Exceptions;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.Instructions.StringInstructions;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;
using Cryptex.VM.Execution.Scripts.Validation;
using Cryptex.VM.Hooks;

namespace Cryptex.VM.Assembler;

/// <summary>Turns text assembly into a script.</summary>
public sealed class ScriptAssembler
{
    private static readonly Dictionary<string, OpCodes> s_mnemonics = Enum.GetValues<OpCodes>()
        .Where(code => OpCodeInfo.IsKnownOpCode(code))
        .ToDictionary(code => code.ToString(), StringComparer.OrdinalIgnoreCase);

    private readonly ExecutorLimits m_limits;
    private readonly ScriptComposer m_composer;
    private readonly List<AssemblyError> m_errors = [];
    private readonly List<SourceChunk> m_chunks = [];
    private readonly Dictionary<string, SourceChunk> m_chunksByName = [];
    private readonly Dictionary<string, int> m_hooks = [];

    // By kind and text: 1.5 and 1.50 are equal numbers, but different constants.
    private readonly Dictionary<(VMValueKind, string), int> m_constants = [];
    private readonly List<OpenName> m_openNames = [];
    private (Token Name, int Line)? m_entry;
    private int m_line;

    private ScriptAssembler(string scriptName, ExecutorLimits limits)
    {
        m_limits = limits;
        m_composer = ScriptComposer.Create(scriptName);
    }

    /// <summary>Assembles a script and validates it, so it can run at once.</summary>
    /// <param name="source">The text.</param>
    /// <param name="script"><c>null</c> if there is an error.</param>
    /// <param name="errors">Every error, in the order of the text.</param>
    /// <param name="scriptName">A name for messages.</param>
    /// <param name="limits">The limits of the executor that will run the script. The default ones if <c>null</c>.</param>
    public static bool TryAssemble(string source, [NotNullWhen(true)] out Script? script, out IReadOnlyList<AssemblyError> errors,
        string scriptName = "script", ExecutorLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var assembler = new ScriptAssembler(scriptName, limits ?? ExecutorLimits.Default);
        script = assembler.Assemble(source);
        errors = [.. assembler.m_errors.OrderBy(e => e.Line).ThenBy(e => e.Column)];
        return script is not null;
    }

    private Script? Assemble(string source)
    {
        using (var lines = new StringReader(source))
        {
            while (lines.ReadLine() is { } line)
            {
                m_line++;
                ReadLine(new LineReader(line).Start());
            }
        }

        ResolveNames();
        foreach (var chunk in m_chunks)
        {
            foreach (var (name, (instruction, line, column)) in chunk.Labels)
                if (instruction == chunk.Instructions.Count)
                    Report(line, column, $"No instruction follows the label '{name}'.");
        }

        // An incomplete script would only give errors that follow from the first ones.
        if (m_errors.Count > 0)
            return null;

        var script = Build();
        var result = ScriptValidator.Validate(script, m_limits);
        foreach (var error in result.Errors)
            Report(error);
        return result.IsValid ? script : null;
    }

    private void ReadLine(LineReader line)
    {
        while (IsLabel(line, out var label))
        {
            if (m_chunks.Count == 0)
                Report(label, "A label must be inside a chunk.");
            else if (!m_chunks[^1].Labels.TryAdd(label.Text, (m_chunks[^1].Instructions.Count, m_line, label.Column)))
                Report(label, $"The chunk already has the label '{label.Text}'.");
        }

        var first = line.Next;
        var done = first.Kind switch
        {
            TokenKind.End => true,
            TokenKind.Directive => ReadDirective(line),
            TokenKind.Name => ReadInstruction(line),
            _ => Unexpected(first, "an instruction")
        };
        if (done && line.Next.Kind is not TokenKind.End)
            Unexpected(line.Next, "the end of the line");
    }

    private static bool IsLabel(LineReader line, out Token label)
    {
        label = line.Next;
        if (label.Kind is not (TokenKind.Name or TokenKind.Text) || !line.IsBeforeColon())
            return false;

        line.Take();
        line.Take();
        return true;
    }

    private bool ReadDirective(LineReader line)
    {
        var directive = line.Take();
        switch (directive.Text)
        {
            case "chunk":
                if (!ReadName(line, "the name of a chunk", out var name))
                    return false;

                var chunk = new SourceChunk(name.Text, m_chunks.Count);
                // Its lines are read even so, to find the errors in them.
                m_chunks.Add(chunk);
                if (!m_chunksByName.TryAdd(name.Text, chunk))
                    Report(name, $"There is already a chunk '{name.Text}'.");
                return true;

            case "entry":
                if (!ReadName(line, "the name of a chunk", out var entry))
                    return false;

                if (m_entry is not null)
                    Report(directive, "The entry point is already set.");
                m_entry ??= (entry, m_line);
                return true;

            case "hook":
                var text = line.TakeRest();
                if (!HookSignature.TryParse(text.Text, out var signature))
                    Report(text, "Expected the signature of a hook, such as Player::Heal(int) -> int.");
                else if (!m_hooks.TryAdd(signature.Name, m_hooks.Count))
                    Report(text, $"The hook {signature.Name} is already declared.");
                else
                    m_composer.DeclareHook(signature);
                return true;

            default:
                Report(directive, $"{directive} is not one of .chunk, .entry and .hook.");
                return false;
        }
    }

    private bool ReadName(LineReader line, string expected, out Token name)
    {
        name = line.Next;
        if (name.Kind is not (TokenKind.Name or TokenKind.Text))
            return Unexpected(name, expected);

        line.Take();
        return true;
    }

    private bool ReadInstruction(LineReader line)
    {
        var mnemonic = line.Take();
        if (!s_mnemonics.TryGetValue(mnemonic.Text, out var code))
        {
            Report(mnemonic, $"There is no instruction '{mnemonic.Text}'.");
            return false;
        }

        if (m_chunks.Count == 0)
        {
            Report(mnemonic, "An instruction must be inside a chunk. Start one with .chunk main.");
            return false;
        }

        List<ScriptInstructionArgument> operands = [];
        if (line.Next.Kind is not TokenKind.End)
        {
            do
            {
                if (ReadOperand(line.Next, code, operands.Count) is not { } operand)
                    return false;

                operands.Add(operand);
                line.Take();
            } while (line.Next.Kind is TokenKind.Comma && line.Take().Kind is TokenKind.Comma);
        }

        m_chunks[^1].Instructions.Add(new SourceInstruction(code, [.. operands], m_line, mnemonic.Column));
        return true;
    }

    /// <returns><c>null</c> after an error.</returns>
    private ScriptInstructionArgument? ReadOperand(Token token, OpCodes code, int position)
    {
        var allowed = OpCodeInfo.Table[(byte)code].ArgAllowedTypes.ElementAtOrDefault(position);
        switch (token.Kind)
        {
            case TokenKind.Slot:
                if (int.TryParse(token.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var slot))
                    return new ScriptInstructionArgument(slot, InstructionArgumentType.MemoryAddress);

                Report(token, $"The slot {token} is too large.");
                return null;

            case TokenKind.Number:
                return ReadNumber(token) is { } number ? Constant(number) : null;

            case TokenKind.Name or TokenKind.Text when allowed.HasFlag(AllowedArgTypes.Label):
                m_openNames.Add(new OpenName(m_chunks[^1], m_chunks[^1].Instructions.Count, position, token.Text, m_line, token.Column));
                return new ScriptInstructionArgument(-1, InstructionArgumentType.Label);

            case TokenKind.Text:
                return Constant(VMValue.FromString(token.Text));

            case TokenKind.Name when allowed.HasFlag(AllowedArgTypes.External):
                if (m_hooks.TryGetValue(token.Text, out var hook))
                    return new ScriptInstructionArgument(hook, InstructionArgumentType.External);

                Report(token, $"The hook '{token.Text}' is not declared. Declare it with .hook before it is used.");
                return null;

            case TokenKind.Name when token.Text == AssemblyText.EMPTY:
                return Constant(VMValue.Undefined);

            default:
                Unexpected(token, "an operand");
                return null;
        }
    }

    private VMValue? ReadNumber(Token token)
    {
        try
        {
            // A point at the end makes a float without decimal places. `strnum` does not accept it.
            var isWholeFloat = token.Text.EndsWith('.');
            var number = NumberText.Parse(isWholeFloat ? token.Text.AsSpan()[..^1] : token.Text, m_limits);
            if (isWholeFloat && number.IsInteger && NumberText.TryConvert(number.AsInteger(), out var whole))
                return VMValue.FromFloat(whole);
            if (!isWholeFloat && !number.IsUndefined)
                return number;

            Report(token, $"{token} is not a number, or too large for a float.");
        }
        catch (VMRuntimeException)
        {
            Report(token, "The integer is larger than the limit of the host.");
        }

        return null;
    }

    private ScriptInstructionArgument Constant(VMValue value)
    {
        var key = (value.Kind, value.ToString());
        if (!m_constants.TryGetValue(key, out var index))
            m_constants[key] = index = m_composer.AddConstant(value);
        return new ScriptInstructionArgument(index, InstructionArgumentType.Constant);
    }

    private void ResolveNames()
    {
        foreach (var open in m_openNames)
        {
            // The rest of the line had an error.
            if (open.Instruction >= open.Chunk.Instructions.Count)
                continue;

            var instruction = open.Chunk.Instructions[open.Instruction];
            if (open.Line != instruction.Line)
                continue;

            var isCall = instruction.Code is OpCodes.Call;
            int? target = isCall
                ? m_chunksByName.GetValueOrDefault(open.Name)?.Index
                : open.Chunk.Labels.TryGetValue(open.Name, out var label) ? label.Instruction : null;
            if (target is { } index)
                instruction.Operands[open.Operand] = new ScriptInstructionArgument(index, InstructionArgumentType.Label);
            else
                Report(open.Line, open.Column, $"There is no {(isCall ? "chunk" : "label")} '{open.Name}'{(isCall ? "" : " in this chunk")}.");
        }

        if (m_entry is var (name, line) && !m_chunksByName.ContainsKey(name.Text))
            Report(line, name.Column, $"There is no chunk '{name.Text}'.");
        else if (m_entry is null && !m_chunksByName.ContainsKey("main"))
            Report(0, 0, "There is no chunk 'main'. Add one, or name another start with .entry.");
    }

    private Script Build()
    {
        foreach (var chunk in m_chunks)
            m_composer.AddChunk(chunk.Name, composer =>
            {
                var labels = chunk.Labels.OrderBy(label => label.Value.Instruction).ToArray();
                var next = 0;
                foreach (var instruction in chunk.Instructions)
                {
                    for (; next < labels.Length && labels[next].Value.Instruction == composer.Count; next++)
                        composer.NameLabel(labels[next].Key);
                    composer.MarkSource(instruction.Line, instruction.Column).Emit(instruction.Code, instruction.Operands);
                }
            });

        return m_composer.WithEntryPoint(m_entry?.Name.Text ?? "main").Build();
    }

    private bool Unexpected(Token token, string expected)
    {
        Report(token, token.Kind is TokenKind.Error ? token.Text : $"Expected {expected}, not {token}.");
        return false;
    }

    private void Report(Token token, string message) => Report(m_line, token.Column, message);

    private void Report(int line, int column, string message) => m_errors.Add(new AssemblyError(line, column, message));

    private void Report(ScriptValidationError error)
    {
        var instructions = error.ChunkIndex >= 0 ? m_chunks[error.ChunkIndex].Instructions : [];
        // An error of a whole chunk, such as a missing return, belongs to its end.
        var index = error.InstructionIndex >= 0 ? error.InstructionIndex : instructions.Count - 1;
        if (index >= 0 && index < instructions.Count)
            Report(instructions[index].Line, instructions[index].Column, error.Message);
        else
            Report(0, 0, error.Message);
    }
}
