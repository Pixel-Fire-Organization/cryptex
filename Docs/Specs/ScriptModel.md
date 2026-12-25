# Script model

A script as data: what it contains and which rules it must meet. Design section 8. [Built]

```mermaid
classDiagram
    class Script {
        string ScriptName
        VMVersion VMVersion
        int EntryPoint
        ScriptBuildType BuildType
    }
    class ScriptChunk {
        string ChunkName
        ChunkDebugData DebugData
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
| `ScriptName` | A name for messages. It need not be unique. `null` in a release script. | `DEFAULT_SCRIPT` |
| `VMVersion` | The VM version the script was made for. See [Versions](../VM/Versions.md). | The current version |
| `EntryPoint` | The index of the chunk where the script starts. A constructor also takes its name. | The chunk `main` |
| `BuildType` | The kind of [file](Builds.md) the script came from | `Debug` |
| `Chunks` | The code | Empty |
| `Hooks` | The [hooks](Hooks.md) that the script may call. `exec` names one by its index here. | Empty |
| Constants block | See [Constants Block](../VM/Constants%20Block.md) | Empty |

## ScriptChunk

A list of instructions, and the unit that [`call`](../OpCodes/Function/Call.md) runs. Instructions are numbered from 0. A label is such a number, and it is valid only inside its own chunk.

Execution starts at instruction 0. The last instruction has to be [`ret`](../OpCodes/Function/Ret.md), which marks the end of the chunk.

Chunks are found by their **index** in `Chunks`. Names are optional: scripts from release files have none. `FindChunk(name)` returns the index of a name, or -1. Names are case-sensitive, and the validator refuses a script in which two chunks have the same one.

`DebugData` holds what the front end knows about the source: positions, label names and variable names. The VM does not use it, nothing checks it, and only debug files contain it.

## ScriptInstruction

An [opcode](../OpCodes/OpCodes.md) and its operands. `new ScriptInstruction()` gives `Crash` without operands, which fails the operand check. `default(ScriptInstruction)`, such as an unset array entry, is `Term` with a null operand list, so it stops the script, and the validator reports `MissingData`.

## ScriptInstructionArgument

| Type | Number | `Value` is |
|---|---:|---|
| `Empty` | 0 | Ignored. No instruction accepts it. |
| `Constant` | 1 | An index into the constants block |
| `MemoryAddress` | 2 | A slot number |
| `Label` | 3 | The index of an instruction in the same chunk. In `call` the index of a chunk. |
| `External` | 4 | The index of a hook in `Script.Hooks` |

`Value` is a 32-bit integer. The numbers are stored in script files, so they must not change.

## Changing a script

The setters of `Script`, `ScriptChunk` and `ScriptInstruction` are public. Do not use them on a script that is running. Use the [composer](Composer.md) to make a changed copy, and validate the result.

`Script` and `ScriptChunk` copy the arrays they get. The chunks themselves are shared, and so is the operand array of an instruction, which `ScriptInstruction` stores without a copy.
