# Execution

How the executor runs a script, and the rules every instruction follows. Design sections 4, 6 and 9.2.

## The executor [Built]

One `Executor` runs one script. It owns the [memory](Memory.md), the [flags](../VM/VM%20Flags.md) and the exit code.

| Member | Behaviour |
|---|---|
| `new Executor(script)` | Creates empty memory and cleared flags. Runs nothing. |
| `ExecuteScript()` | Runs the script from its entry point |
| `ExecuteChunk(name = "main")` | Runs one chunk. Returns `false` if it does not exist. |
| `GetExitCode()` | The exit code, a `BigInteger` |
| `GetValueInMemory(slot)` | One slot, `Undefined` if it is empty |
| `DumpMemory()` | All filled slots as text |
| `IsInCompatibilityMode` | See [Compatibility Mode](../VM/Compatibility%20Mode.md) |
| `VM_VERSION` | The version of this VM, 1 |

### Results of `ExecuteScript`

| How the script ended | Return value | Exit code |
|---|:---:|---|
| Ran past the last instruction | `true` | 0 |
| `exit X` | `true` | `X` |
| Runtime error or `crash` | `false` | -1 |
| `term` | `false` | -2 |

A return value of `true` means that the script ended in a regular way, not that it succeeded. `exit -1` also gives exit code -1, so check the return value first.

## The run loop [Built]

```mermaid
flowchart TD
    A["Instruction pointer = 0"] --> B{"Past the last instruction, or exit called?"}
    B -- "yes" --> Z["Chunk ends"]
    B -- "no" --> C["Look up the opcode"]
    C -- "not built" --> X["Error 2008"]
    C --> D["Run the instruction"]
    D -- "check fails" --> Y["Script error"]
    D --> E{"Jump requested?"}
    E -- "no" --> F["Pointer + 1"]
    E -- "yes, inside the chunk" --> G["Pointer = target"]
    E -- "yes, outside" --> W["Error 2012"]
    F --> B
    G --> B
```

An instruction does not move the pointer itself. It asks for a jump, and the loop checks the target. An instruction that fails leaves the changes of earlier instructions in place; there is no rollback.

## Checks in every instruction [Planned, partly built]

Each instruction checks its inputs in this order before it changes anything:

| Step | Check | State today |
|---:|---|---|
| 1 | Operand count and types | [Built] |
| 2 | Slots in range and inside the region | Missing. Only writes to negative slots fail. |
| 3 | Kinds of the values | [Built] |
| 4 | Limits of the values: zero, index, shift, size | Zero and 32-bit range only |
| 5 | Memory limit and instruction budget | Missing |
| 6 | Execute | |

A failed check is a script error, not a .NET exception that reaches the host [Proposed].

## Limits on running [Proposed]

- **Instruction budget:** the loop counts instructions and stops the script at the limit.
- **Cancellation:** the host can stop a running script. The loop checks between instructions, and `nop` must end its wait early.

Without them, `jmp` to itself runs forever and the host cannot stop it. See [Sandbox](Sandbox.md).

## Adding an instruction

Steps 1, 4, 5 and 8 follow the contributor rules in `.github`. Steps 2, 3 and 6 follow the design. Step 7 is [Suggested].

1. Check that existing instructions cannot do the job. The set stays small on purpose.
2. Add it to [Design](Design.md) first. It is the place where core ideas change.
3. Add the opcode at the **end** of the list of real opcodes, so that no number changes.
4. Write a class that implements `IInstruction`, one class per opcode.
5. Add it to the table in `OpCodeInfo.Get`, with operand types that match the class.
6. Test the normal case and **each failing check**. An instruction without those tests is not complete.
7. Add a benchmark.
8. Add a reference page and a row in [OpCodes](../OpCodes/OpCodes.md).

Rules for the `Execute` method: check first, change last. No reflection or generated code, because of [AOT](Distribution.md). No memory allocation of its own beyond the result.

## Current implementation

As of `d52e7f4`:

- **`ExecuteScript` always runs the chunk `main`.** It ignores `EntryPointName`, although the validator checks it ([G4](ImplementationGaps.md)).
- .NET's `OverflowException` escapes from float instructions and from `shl` ([G2](ImplementationGaps.md)).
- `ExecuteChunk` does not catch `term`, and it does not set the exit code when it fails ([G3](ImplementationGaps.md)).
- After `exit`, the same executor runs nothing more, but still returns `true` ([G5](ImplementationGaps.md)).
- The table entry and the instruction object are created again for **every** instruction that runs, 56 bytes for `inc` ([G11](ImplementationGaps.md)).
