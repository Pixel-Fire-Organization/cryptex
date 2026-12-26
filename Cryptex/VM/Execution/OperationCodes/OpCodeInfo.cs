using Cryptex.VM.Execution.Instructions;
using Cryptex.VM.Execution.Instructions.ArrayInstructions;
using Cryptex.VM.Execution.Instructions.BitwiseInstructions;
using Cryptex.VM.Execution.Instructions.FunctionInstructions;
using Cryptex.VM.Execution.Instructions.IntegratedFunctionInstructions;
using Cryptex.VM.Execution.Instructions.LogicInstructions;
using Cryptex.VM.Execution.Instructions.MathInstructions;
using Cryptex.VM.Execution.Instructions.MemoryInstructions;
using Cryptex.VM.Execution.Instructions.StringInstructions;
using Cryptex.VM.Execution.Instructions.VMControlInstructions;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.VM.Execution.OperationCodes;

/// <summary>
///     Combines opcode metadata (argument constraints, introduced version) with the
///     <see cref="IInstruction" /> implementation in a single value.
///     The zero-value default represents an unknown or unimplemented opcode.
/// </summary>
internal readonly struct OpCodeInfo
{
    private OpCodeInfo(VMVersion introducedInVersion, int minArgs, IInstruction instruction,
        params AllowedArgTypes[] argTypes)
    {
        IsSupported = true;
        IntroducedInVersion = introducedInVersion;
        MinArgCount = minArgs;
        ArgAllowedTypes = argTypes;
        Instruction = instruction;
    }

    internal bool IsSupported { get; }
    internal VMVersion IntroducedInVersion { get; }
    internal int MinArgCount { get; }

    /// <summary>Maximum number of arguments: derived from the length of <see cref="ArgAllowedTypes" />.</summary>
    internal int MaxArgCount => ArgAllowedTypes?.Length ?? 0;

    /// <summary>
    ///     Per-position allowed argument types. Index <c>i</c> describes what
    ///     <see cref="InstructionArgumentType" /> is accepted at argument position <c>i</c>.
    ///     For opcodes with a variable argument count <see cref="MinArgCount" /> may be less than
    ///     the array length; positions beyond the supplied argument count are never validated.
    /// </summary>
    internal AllowedArgTypes[] ArgAllowedTypes { get; }

    /// <summary>
    ///     The instruction implementation for the opcode.
    ///     <c>null</c> when <see cref="IsSupported" /> is <c>false</c>.
    /// </summary>
    internal IInstruction? Instruction { get; }

    /// <summary>
    ///     Returns <c>true</c> when <paramref name="code" /> is within the known
    ///     <see cref="OpCodes" /> range. A <c>true</c> result does not guarantee the
    ///     opcode is implemented; check <see cref="IsSupported" /> on the returned
    ///     <see cref="OpCodeInfo" /> for that.
    /// </summary>
    internal static bool IsKnownOpCode(OpCodes code) => code < OpCodes.__LAST;

    private static readonly VMVersion s_firstVersion = new(0, 1);

    // Instructions hold no state, so all executors can share one table. Creating them for each executed instruction
    // would allocate in the run loop.
    private static readonly OpCodeInfo[] s_table = CreateTable();

    /// <summary>
    ///     One entry for each value of a byte. A VM knows only the latest behaviour of an instruction. Otherwise a
    ///     script could ask for an old weakness by naming an old version.
    /// </summary>
    internal static OpCodeInfo[] Table => s_table;

    private static OpCodeInfo[] CreateTable()
    {
        var table = new OpCodeInfo[byte.MaxValue + 1];
        for (var code = 0; code < table.Length; code++)
            table[code] = Create((OpCodes)code);
        return table;
    }

    private static OpCodeInfo Create(OpCodes code) => code switch
    {
        OpCodes.Term => new OpCodeInfo(s_firstVersion, 0, new TermInstruction()),
        OpCodes.Nop => new OpCodeInfo(s_firstVersion, 1, new NopInstruction(), AllowedArgTypes.Constant),
        OpCodes.Exit => new OpCodeInfo(s_firstVersion, 1, new ExitInstruction(), AllowedArgTypes.Constant),
        OpCodes.Crash => new OpCodeInfo(s_firstVersion, 1, new CrashInstruction(), AllowedArgTypes.Constant),
        OpCodes.GetError => new OpCodeInfo(s_firstVersion, 1, new GetErrorInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Inc => new OpCodeInfo(s_firstVersion, 1, new IncInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Dec => new OpCodeInfo(s_firstVersion, 1, new DecInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.IncF => new OpCodeInfo(s_firstVersion, 1, new IncFInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.DecF => new OpCodeInfo(s_firstVersion, 1, new DecFInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Add => new OpCodeInfo(s_firstVersion, 2, new AddInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Sub => new OpCodeInfo(s_firstVersion, 2, new SubInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Mul => new OpCodeInfo(s_firstVersion, 2, new MulInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Div => new OpCodeInfo(s_firstVersion, 2, new DivInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.AddF => new OpCodeInfo(s_firstVersion, 2, new AddFInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.SubF => new OpCodeInfo(s_firstVersion, 2, new SubFInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.MulF => new OpCodeInfo(s_firstVersion, 2, new MulFInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.DivF => new OpCodeInfo(s_firstVersion, 2, new DivFInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Mod => new OpCodeInfo(s_firstVersion, 2, new ModInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.AddImm => new OpCodeInfo(s_firstVersion, 2, new AddImmInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.Constant),
        OpCodes.SubImm => new OpCodeInfo(s_firstVersion, 2, new SubImmInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.Constant),
        OpCodes.MulImm => new OpCodeInfo(s_firstVersion, 2, new MulImmInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.Constant),
        OpCodes.DivImm => new OpCodeInfo(s_firstVersion, 2, new DivImmInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.Constant),
        OpCodes.ModImm => new OpCodeInfo(s_firstVersion, 2, new ModImmInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.Constant),
        OpCodes.Load => new OpCodeInfo(s_firstVersion, 2, new LoadInstruction(), AllowedArgTypes.MemoryAddress,
            AllowedArgTypes.MemoryAddress | AllowedArgTypes.Constant),
        OpCodes.Free => new OpCodeInfo(s_firstVersion, 1, new FreeInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Cmp => new OpCodeInfo(s_firstVersion, 2, new CmpInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Jmp => new OpCodeInfo(s_firstVersion, 1, new JmpInstruction(), AllowedArgTypes.Label),
        OpCodes.Jeq => new OpCodeInfo(s_firstVersion, 1, new JeqInstruction(), AllowedArgTypes.Label),
        OpCodes.Jnq => new OpCodeInfo(s_firstVersion, 1, new JnqInstruction(), AllowedArgTypes.Label),
        OpCodes.Jls => new OpCodeInfo(s_firstVersion, 1, new JlsInstruction(), AllowedArgTypes.Label),
        OpCodes.Jgr => new OpCodeInfo(s_firstVersion, 1, new JgrInstruction(), AllowedArgTypes.Label),
        OpCodes.Jge => new OpCodeInfo(s_firstVersion, 1, new JgeInstruction(), AllowedArgTypes.Label),
        OpCodes.Jle => new OpCodeInfo(s_firstVersion, 1, new JleInstruction(), AllowedArgTypes.Label),
        OpCodes.Arg => new OpCodeInfo(s_firstVersion, 1, new ArgInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Exec => new OpCodeInfo(s_firstVersion, 2, new ExecInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.External),
        OpCodes.Call => new OpCodeInfo(s_firstVersion, 2, new CallInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.Label),
        OpCodes.Ret => new OpCodeInfo(s_firstVersion, 0, new RetInstruction()),
        OpCodes.Res => new OpCodeInfo(s_firstVersion, 1, new ResInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Shl => new OpCodeInfo(s_firstVersion, 2, new ShlInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.Constant),
        OpCodes.Shr => new OpCodeInfo(s_firstVersion, 2, new ShrInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.Constant),
        OpCodes.And => new OpCodeInfo(s_firstVersion, 2, new AndInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Or => new OpCodeInfo(s_firstVersion, 2, new OrInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Xor => new OpCodeInfo(s_firstVersion, 2, new XorInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Not => new OpCodeInfo(s_firstVersion, 1, new NotInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.ArrAccess => new OpCodeInfo(s_firstVersion, 3, new ArrAccessInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress | AllowedArgTypes.Constant),
        OpCodes.ArrCreate => new OpCodeInfo(s_firstVersion, 2, new ArrCreateInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress | AllowedArgTypes.Constant),
        OpCodes.ArrFree => new OpCodeInfo(s_firstVersion, 1, new ArrFreeInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.ArrLen => new OpCodeInfo(s_firstVersion, 2, new ArrLenInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.ArrSet => new OpCodeInfo(s_firstVersion, 3, new ArrSetInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress | AllowedArgTypes.Constant),
        OpCodes.StrCreate => new OpCodeInfo(s_firstVersion, 2, new StrCreateInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress | AllowedArgTypes.Constant),
        OpCodes.StrSub => new OpCodeInfo(s_firstVersion, 4, new StrSubInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress | AllowedArgTypes.Constant, AllowedArgTypes.MemoryAddress | AllowedArgTypes.Constant),
        OpCodes.StrAppend => new OpCodeInfo(s_firstVersion, 2, new StrAppendInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.StrFree => new OpCodeInfo(s_firstVersion, 1, new StrFreeInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.StrNum => new OpCodeInfo(s_firstVersion, 2, new StrNumInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.StrChar => new OpCodeInfo(s_firstVersion, 3, new StrCharInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress | AllowedArgTypes.Constant),
        OpCodes.NumStr => new OpCodeInfo(s_firstVersion, 2, new NumStrInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.StrLen => new OpCodeInfo(s_firstVersion, 2, new StrLenInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.StrCmp => new OpCodeInfo(s_firstVersion, 2, new StrCmpInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.StrFind => new OpCodeInfo(s_firstVersion, 3, new StrFindInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Print => new OpCodeInfo(s_firstVersion, 1, new PrintInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Read => new OpCodeInfo(s_firstVersion, 1, new ReadInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.ReadLine => new OpCodeInfo(s_firstVersion, 1, new ReadLineInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Random => new OpCodeInfo(s_firstVersion, 1, new RandomInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.RandomF => new OpCodeInfo(s_firstVersion, 1, new RandomFInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.ShlMem => new OpCodeInfo(s_firstVersion, 2, new ShlMemInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.ShrMem => new OpCodeInfo(s_firstVersion, 2, new ShrMemInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.IToF => new OpCodeInfo(s_firstVersion, 1, new IToFInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.FToI => new OpCodeInfo(s_firstVersion, 1, new FToIInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Pow => new OpCodeInfo(s_firstVersion, 2, new PowInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Neg => new OpCodeInfo(s_firstVersion, 1, new NegInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Abs => new OpCodeInfo(s_firstVersion, 1, new AbsInstruction(), AllowedArgTypes.MemoryAddress),
        OpCodes.Min => new OpCodeInfo(s_firstVersion, 2, new MinInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Max => new OpCodeInfo(s_firstVersion, 2, new MaxInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Swap => new OpCodeInfo(s_firstVersion, 2, new SwapInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.Type => new OpCodeInfo(s_firstVersion, 2, new TypeInstruction(), AllowedArgTypes.MemoryAddress, AllowedArgTypes.MemoryAddress),
        OpCodes.JErr => new OpCodeInfo(s_firstVersion, 1, new JErrInstruction(), AllowedArgTypes.Label),
        _ => default,
    };
}
