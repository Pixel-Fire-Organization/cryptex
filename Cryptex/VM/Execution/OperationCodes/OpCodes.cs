namespace Cryptex.VM.Execution.OperationCodes;

/// <summary>
///     The numbers are stored in saved scripts. Within a major version none of them may change, and new ones go at the end.
/// </summary>
public enum OpCodes : byte
{
    //VM opcodes.
    Term = 0,
    Nop = 1,
    Exit = 2,
    Crash = 3,
    GetError = 4,

    //Math opcodes.
    Inc = 5,
    Add = 6,
    Sub = 7,
    Dec = 8,
    Mul = 9,
    Div = 10,
    IncF = 11,
    AddF = 12,
    SubF = 13,
    DecF = 14,
    MulF = 15,
    DivF = 16,
    Mod = 17,
    AddImm = 18,
    SubImm = 19,
    MulImm = 20,
    DivImm = 21,
    ModImm = 22,

    //Function opcodes.
    Arg = 23,
    Exec = 24,
    Call = 25,
    Ret = 26,
    Res = 27,

    //Logic opcodes.
    Cmp = 28,
    Jmp = 29,
    Jeq = 30,
    Jnq = 31,
    Jls = 32,
    Jgr = 33,
    Jge = 34,
    Jle = 35,

    //Bitwise opcodes.
    Shl = 36,
    Shr = 37,
    And = 38,
    Or = 39,
    Xor = 40,
    Not = 41,

    //Memory opcodes.
    Load = 42,
    Free = 43,
    // 44 and 45 were planned for `reg` and `unreg`. Each call has its own slots instead.

    //Array opcodes.
    ArrAccess = 46,
    ArrCreate = 47,
    ArrFree = 48,
    ArrLen = 49,
    ArrSet = 50,

    //String opcodes.
    StrCreate = 51,
    StrSub = 52,
    StrAppend = 53,
    StrFree = 54,
    StrNum = 55,
    StrChar = 56,

    //Integrated functions.
    Print = 57,
    Read = 58,
    ReadLine = 59,
    Random = 60,
    RandomF = 61,

    //Added later.
    ShlMem = 62,
    ShrMem = 63,
    NumStr = 64,
    StrLen = 65,
    StrCmp = 66,
    StrFind = 67,
    IToF = 68,
    FToI = 69,
    Pow = 70,
    Neg = 71,
    Abs = 72,
    Min = 73,
    Max = 74,
    Swap = 75,
    Type = 76,
    JErr = 77,

    /// <summary>
    /// This is the last member of this enum. Used to count it.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    ///     <item>
    ///         This is not a real instruction, don't use it in this context.
    ///     </item>
    ///     <item>
    ///         This should always be the last member of this enum.
    ///     </item>
    /// </list>
    /// </remarks>
    __LAST
}