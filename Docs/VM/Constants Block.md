# Constants Block

The constants block is a read-only table of [values](../Specs/Values.md) that belongs to a script. Instructions refer to a constant by its zero-based index, so no text is parsed while the script runs. [Built]

## Contents

- Each entry is a `VMValue`: an integer, a float or a string.
- One block serves all chunks of the script.
- The same constant may be used by any number of instructions.
- The block cannot change while the script runs.

An operand of type `Constant` holds the index. `load $0, 42` is stored as opcode `Load` with the operands `MemoryAddress 0` and `Constant n`, where entry `n` is the integer 42.

There are no hex constants and no constants stored inside an instruction. Earlier versions had both.

## Integer or float

The kind of a constant is fixed when it is created and is stored with it. In text, a decimal point makes the difference: `10` is an integer and `10.0` is a float. The VM never converts between them, so `addf` with the constant `10` fails.

## Which instructions take a constant

| Instructions | Allowed kinds | Other limits |
|---|---|---|
| [`load`](../OpCodes/Memory/Load.md) | Any | |
| [`addimm`](../OpCodes/Math/AddImm.md), [`subimm`](../OpCodes/Math/SubImm.md), [`mulimm`](../OpCodes/Math/MulImm.md) | Integer | |
| [`divimm`](../OpCodes/Math/DivImm.md), [`modimm`](../OpCodes/Math/ModImm.md) | Integer | Not zero |
| [`shl`](../OpCodes/Bitwise/Shl.md), [`shr`](../OpCodes/Bitwise/Shr.md) | Integer | Not negative, at most 2^31 - 1 |
| [`nop`](../OpCodes/VM/Nop.md) | Integer | 0 to 2^31 - 1 |
| [`exit`](../OpCodes/VM/Exit.md) | Integer | |
| [`crash`](../OpCodes/VM/Crash.md) | Integer | A known error code |

[Planned]: the array and string instructions take sizes and positions as integer constants.

## Checks

| Check | When | Result |
|---|---|---|
| The index is inside the block | Validation | `ConstantsIndexOutOfRange` |
| The index is inside the block | Each use | `VM2006` |
| The kind fits the instruction | Each use | `VM2011` |
| The kind and the value fit the instruction | Validation | `InvalidConstantKind`, `InvalidConstantValue` |

## Creating constants

With the [composer](../Specs/Composer.md), `AddConstant` returns the index:

```csharp
var composer = ScriptComposer.Create("example");
int answer = composer.AddConstant(VMValue.FromInteger(42));

var script = composer
    .AddChunk("main", c => c.Emit(OpCodes.Load,
        new ScriptInstructionArgument(1, InstructionArgumentType.MemoryAddress),
        new ScriptInstructionArgument(answer, InstructionArgumentType.Constant)))
    .Build();
```

Or directly, as the last argument of the `Script` constructor:

```csharp
VMValue[] constants = [VMValue.FromInteger(42), VMValue.FromFloat(3.14m), VMValue.FromString("hi")];

var script = new Script("example",
[
    new ScriptChunk("main",
    [
        new ScriptInstruction(OpCodes.Load,
        [
            new ScriptInstructionArgument(1, InstructionArgumentType.MemoryAddress),
            new ScriptInstructionArgument(0, InstructionArgumentType.Constant)
        ])
    ])
], constants);
```

`ConstantsBlock` copies the array, so changing it later has no effect on the script.

## Reading constants

`Script.ConstantsBlock` is internal. A host reads the constants through a composer:

```csharp
var script = new Script("example", [new ScriptChunk("main", [])], [VMValue.FromInteger(42)]);

var composer = ScriptComposer.FromExisting(script);
for (var i = 0; i < composer.ConstantCount; i++)
    Console.WriteLine($"{i}: {composer.GetConstant(i)}");
```

## Current implementation

As of `d52e7f4`:

- `Script.ConstantsBlock` is marked `[IgnoreMember]`, so MessagePack skips it. The [binary format](../Specs/BinaryFormat.md) stores the constants next to the script. The JSON serializer does not, and loses them.
- An `Undefined` constant is accepted. Loading it empties the slot.
- The block is not checked for duplicates. The JavaScript compiler removes them itself.
