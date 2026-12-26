namespace Cryptex.VM.Execution.Scripts;

/// <summary>The numbers are stored in saved scripts and must not change.</summary>
public enum InstructionArgumentType
{
    /// <summary>No argument / placeholder. Ignored by instructions.</summary>
    Empty = 0,

    /// <summary>A constant (<c>N</c>). Value is an index into the Constants Block.</summary>
    Constant = 1,

    /// <summary>A memory-slot reference (<c>$N</c>). Value is the slot index.</summary>
    MemoryAddress = 2,

    /// <summary>A jump target. Value is the index of an instruction in the same chunk, or in <c>call</c> of a chunk.</summary>
    Label = 3,

    /// <summary>A hook. Value is the index of a declaration in <see cref="Script.Hooks" />.</summary>
    External = 4
}