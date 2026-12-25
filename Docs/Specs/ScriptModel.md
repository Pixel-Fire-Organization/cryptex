# Script model

A script as data: what it contains and which rules it must meet. Design section 8. [Built]

```mermaid
classDiagram
    class Script {
        string ScriptName
        int VMVersion
        string EntryPointName
    }
    class ScriptChunk {
        string ChunkName
    }
    class ScriptInstruction {
        OpCodes Code
    }
    class ScriptInstructionArgument {
        int Value
        InstructionArgumentType Type
    }
    class ConstantsBlock {
        VMValue Get(index)
    }
    Script "1" --> "*" ScriptChunk
    Script "1" --> "1" ConstantsBlock
    ScriptChunk "1" --> "*" ScriptInstruction
    ScriptInstruction "1" --> "*" ScriptInstructionArgument
```

## Script

| Member | Meaning | Default |
|---|---|---|
| `ScriptName` | A name for messages. It need not be unique. | `DEFAULT_SCRIPT` |
| `VMVersion` | The VM version the script was made for. See [Compatibility Mode](../VM/Compatibility%20Mode.md). | The current version |
| `EntryPointName` | The chunk where the script starts | `main` |
| `Chunks` | The code | Empty |
| Constants block | See [Constants Block](../VM/Constants%20Block.md) | Empty |

[Planned]: a script also carries its major and minor version, its build type and its [declared hooks](Hooks.md).

## ScriptChunk

A named list of instructions, and the unit that [`call`](../OpCodes/Function/Call.md) will run. Instructions are numbered from 0. A label is such a number, and it is valid only inside its own chunk.

Execution starts at instruction 0 and ends after the last one. An empty chunk is valid and does nothing.

Chunk names are case-sensitive. They should be unique: `GetChunk` returns the first match, so a second chunk with the same name can never run. The validator does not report this ([G8](ImplementationGaps.md)).

## ScriptInstruction

An [opcode](../OpCodes/OpCodes.md) and its operands. `new ScriptInstruction()` gives `Crash` without operands, which fails the operand check. `default(ScriptInstruction)`, such as an unset array entry, is `Term` with a null operand list, so it stops the script but makes the validator throw ([G7](ImplementationGaps.md)).

## ScriptInstructionArgument

| Type | Number | `Value` is |
|---|---:|---|
| `Empty` | 0 | Ignored. No instruction accepts it. |
| `Constant` | 1 | An index into the constants block |
| `MemoryAddress` | 2 | A slot number |
| `Label` | 3 | The index of an instruction in the same chunk |
| External | - | A hook [Planned]. Not in the code yet. |

`Value` is a 32-bit integer. The numbers are stored in script files, so they must not change.

A comment in `InstructionArgumentType` says that a label is an index into a "Jump Block". No such block exists; the value is the instruction index itself.

## Changing a script

The setters of `Script`, `ScriptChunk` and `ScriptInstruction` are public. Do not use them on a script that is running. Use the [composer](Composer.md) to make a changed copy, and validate the result.

`Script` and `ScriptChunk` copy the arrays they get. The chunks themselves are shared, and so is the operand array of an instruction, which `ScriptInstruction` stores without a copy.
