# Composer

The composer builds scripts in code. Front ends and the [assembler](Assembly.md) use it too. The constructors of `Script` and `ScriptChunk` also work, and suit short fixed scripts. Design section 3. [Built]

## ScriptComposer

| Member | Effect |
|---|---|
| `Create(name = "script")` | Starts an empty script: entry point `main`, current VM version |
| `FromExisting(script)` | Starts from a copy of a script's name, entry point, version, chunks and constants |
| `WithName`, `WithEntryPoint`, `WithVmVersion` | Set a property |
| `AddConstant(value)` | Adds a constant and returns its **index** |
| `ConstantCount`, `GetConstant(index)` | Read the constants |
| `RemoveConstant(index)` | Removes a constant. See the warning below. |
| `DeclareHook(signature)` | Declares a [hook](Hooks.md), unless it is already declared, and returns its **index** |
| `HasChunk(name)` | Tells whether a chunk exists |
| `AddChunk(chunk)`, `AddChunk(name, configure)` | Adds a chunk at the end |
| `ReplaceChunk(name, configure)` | Edits the first chunk with that name, or adds it if there is none |
| `RemoveChunk(name)` | Removes the first chunk with that name, or does nothing |
| `Build()` | Returns a new `Script`. The composer can be used further. |

Methods without another result return the composer, so calls can be chained.

## ScriptChunkComposer

| Member | Effect |
|---|---|
| `Emit(code, operands...)`, `Emit(instruction)` | Adds an instruction at the end |
| `EmitCall(slot, chunkName)` | Adds a `call`. `ScriptComposer.Build` looks the chunk up, so it may be added later. The validator reports a name that does not exist. |
| `EmitExec(slot, hook)` | Adds an `exec`. The hook is an index from `DeclareHook`. |
| `InsertAt(index, instruction)`, `ReplaceAt(index, instruction)`, `RemoveAt(index)` | Edit by position |
| `MarkSource(line, column)`, `NameLabel(name)`, `NameVariable(slot, name)` | Add debug data for the next instruction or a slot. See [Script model](ScriptModel.md). |
| `Count` | Number of instructions, which is also the index of the **next** one |
| `this[index]` | Reads an instruction |
| `WithName(name)` | Renames the chunk |
| `Build()` | Returns a `ScriptChunk` |

## What the composer does not do

**It does not check anything.** `Build` returns whatever was put in. Pass the result to the [validator](Validation.md).

**It does not repair references.** These edits shift positions, and instructions that refer to them keep the old number:

| Edit | What goes wrong |
|---|---|
| `RemoveConstant(i)` | Every later constant moves down by one. Instructions silently use the wrong constant. |
| `InsertAt`, `RemoveAt` | Every later instruction moves. Jumps lead to the wrong place, and debug data names the wrong instructions. |
| `RemoveChunk` | Every later chunk moves down by one. The entry point and the calls are corrected. Calls to the removed chunk become invalid. |

The validator finds only the cases that end up out of range. Prefer `ReplaceAt`, which moves nothing.

**It does not reuse constants.** Adding 1 twice gives two entries.

## Example: a loop

`Count` gives the target for a jump back. For a jump forward, emit a placeholder and replace it later, as the JavaScript compiler does.

```csharp
static ScriptInstructionArgument Slot(int n) => new(n, InstructionArgumentType.MemoryAddress);
static ScriptInstructionArgument Const(int n) => new(n, InstructionArgumentType.Constant);
static ScriptInstructionArgument Label(int n) => new(n, InstructionArgumentType.Label);

var composer = ScriptComposer.Create("count");
var zero = composer.AddConstant(VMValue.FromInteger(0));
var limit = composer.AddConstant(VMValue.FromInteger(3));

var script = composer.AddChunk("main", c =>
{
    c.Emit(OpCodes.Load, Slot(0), Const(zero));
    c.Emit(OpCodes.Load, Slot(1), Const(limit));
    var top = c.Count;
    c.Emit(OpCodes.Inc, Slot(0));
    c.Emit(OpCodes.Cmp, Slot(0), Slot(1));
    c.Emit(OpCodes.Jls, Label(top));
    c.Emit(OpCodes.Ret);
}).Build();
```

## Example: editing a script

```csharp
var original = new Script("example", [new ScriptChunk("main", [new ScriptInstruction(OpCodes.Ret)])], [VMValue.FromInteger(7)]);

var changed = ScriptComposer.FromExisting(original)
    .WithName("example-2")
    .ReplaceChunk("main", c => c.InsertAt(0, new ScriptInstruction(OpCodes.Exit,
        [new ScriptInstructionArgument(0, InstructionArgumentType.Constant)])))
    .Build();
```
