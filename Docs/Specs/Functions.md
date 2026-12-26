# Functions

How a chunk calls another chunk. Design section 6.7. [Planned]: nothing on this page is built.

A function is a [chunk](ScriptModel.md). There is no separate kind of definition.

## Instructions

| Instruction | Role |
|---|---|
| [`arg $A`](../OpCodes/Function/Arg.md) | Adds a value to the arguments of the next call |
| [`call $A, L`](../OpCodes/Function/Call.md) | Runs chunk `L`, stores its result in `$A` |
| [`res $A`](../OpCodes/Function/Res.md) | Sets the result of the current chunk |
| [`ret`](../OpCodes/Function/Ret.md) | Returns to the caller and clears the chunk's slots |
| [`exec $A, E`](../OpCodes/Function/Exec.md) | The same for a [hook](Hooks.md) |

The operand of `arg` and the slot operand of `res` are [Proposed].

## Sequence

```mermaid
sequenceDiagram
    participant A as Calling chunk
    participant VM as Executor
    participant B as Called chunk
    A->>VM: arg $0
    A->>VM: call $2, heal_once
    VM->>VM: Check depth, create frame
    VM->>B: Start at instruction 0
    B->>VM: res $11
    B->>VM: ret
    VM->>VM: Clear the chunk's slots, remove frame
    VM->>A: Result in $2, continue after call
```

## Call frame

The [memory unit](Memory.md) owns call frames and charges them to the limit [Planned]. From the rules of the instructions, a frame has to remember:

| Item | Needed for |
|---|---|
| The calling chunk and the instruction after `call` | `ret` |
| The slot that receives the result | `ret` |
| The result, if set | `res` |
| The arguments | `arg` |
| The slots the chunk used | `ret` clears them |
| The chunk's region | `reg`, `unreg` |

[Suggested]: the call stack belongs to the VM and does not use the .NET stack. A script that calls itself without end would otherwise crash the whole application, because .NET cannot recover from a stack overflow. The depth limit [Proposed] stops it with a script error.

## Rules

- Every `ret` matches a `call`.
- The arguments collected by `arg` belong to the next `call` or `exec` only.
- [Suggested]: `exit` and `crash` end the whole script from any depth.
- [Suggested]: all chunks share the same slots, and a [region](Memory.md) keeps a chunk away from the slots of its caller.

## Open questions

1. **How does a chunk get its arguments?** Copied into its first slots, or read by a new instruction? This decides what calling code looks like, so it comes first.
2. **Which operand type does `call` use?** It names a chunk by its index in both builds. `Label` holds an instruction index today. It could hold the chunk index in `call`, or a new operand type could be added.
3. **What are "the slots the chunk used"?** If a called chunk writes to a slot of its caller, does `ret` clear it? Slots inside the chunk's region would be a clear definition.
4. **What does `ret` do in the entry chunk?** End the script, or fail?
5. **What if a called chunk ends without `ret`?** Treat it as `ret`, or fail?
6. **What does the caller get if `res` never ran?** An empty slot is the natural choice.
7. **Do flags survive a call?** A called chunk with its own `cmp` changes the caller's `Compare` flag.
