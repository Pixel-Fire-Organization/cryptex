# Functions

How a chunk calls another chunk. Design section 6.7. [Built], except for hooks.

A function is a [chunk](ScriptModel.md). There is no separate kind of definition.

## Instructions

| Instruction | Role |
|---|---|
| [`arg $A`](../OpCodes/Function/Arg.md) | Adds a value to the arguments of the next call |
| [`call $A, L`](../OpCodes/Function/Call.md) | Runs chunk `L`, stores its result in `$A` |
| [`res $A`](../OpCodes/Function/Res.md) | Sets the result of the current chunk |
| [`ret`](../OpCodes/Function/Ret.md) | Returns to the caller and clears the chunk's slots |
| [`exec $A, E`](../OpCodes/Function/Exec.md) | The same for a [hook](Hooks.md) [Planned] |

## Example

```asm
.chunk main
    load $0, 20
    load $1, 22
    arg $0
    arg $1
    call $2, sum     ; $2 = 42
    print $2
    ret

.chunk sum           ; the arguments are in $0 and $1
    add $0, $1
    res $0
    ret
```

## Sequence

```mermaid
sequenceDiagram
    participant A as Calling chunk
    participant VM as Executor
    participant B as Called chunk
    A->>VM: arg $0
    A->>VM: call $2, sum
    VM->>VM: Check depth, create frame
    VM->>B: Arguments in the first slots, start at instruction 0
    B->>VM: res $0
    B->>VM: ret
    VM->>VM: Clear the chunk's slots, remove frame
    VM->>A: Result in $2, continue after call
```

## Rules

- **Each call has its own slots**, numbered from 0 and empty except for the arguments. A called chunk can neither see nor change the slots of its caller, so a chunk can call itself.
- **Arguments** are copies. They are in `$0`, `$1` and so on, in the order of their `arg` instructions. They belong to the next `call` only. A chunk that returns drops those that it did not use.
- **The result** is a copy too. If `res` never ran, the caller gets an empty slot. If it ran twice, the last value counts.
- **Every chunk ends with `ret`.** It marks where the chunk ends, so it has to be the last instruction, even behind an `exit` or a jump. A chunk may have more of them. The [validator](Validation.md) refuses other scripts.
- **`ret` in the chunk where the run started** ends the script with exit code 0. `res` is an error there (`VM2029`), because nobody gets the result.
- **`exit` and `crash`** end the whole script from any depth.
- **Flags:** a call and a return clear the `Compare` flag. The `Error` flag stays, so a caller sees an error of the chunk that it called.
- A chunk is named by its **index** in a `Label` operand, in debug and in release files. In jumps the same type names an instruction.

## Limits

| Limit | Default | Error |
|---|---:|---|
| `ExecutorLimits.MaxCallDepth`, the calls that are open at the same time | 1,000 | `VM2027` |
| `ExecutorLimits.MaxCallArguments`, the arguments of one call | 255 | `VM2028` |

Open calls, waiting arguments and results also count against the [memory limit](Memory.md).

## How it works

The VM keeps the open calls in a list of its own, `CallStack`, and runs all chunks in one loop. If it used a .NET method call for each `call`, endless recursion would overflow the stack of .NET, and that ends the whole application.

A frame remembers what the caller needs later: its chunk, the next instruction, the slot for the result, its slots, and the result that it has set itself so far.

The slots of a call start directly behind those that its caller has used, in the same pages. A call therefore needs no new pages, unless it uses more slots than there are.
