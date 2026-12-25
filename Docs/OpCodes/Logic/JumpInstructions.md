# Jump instructions

A jump continues at another instruction of the same chunk. Conditional jumps read the `Compare` flag that [`cmp`](Cmp.md) sets.

| Instruction | Jumps when | Flag values that jump | Reads and clears the flag | Since (VM version) |
|---|:---:|---|:---:|:---:|
| [`jmp L`](Jump/Jmp.md) | always | any | no | 1 |
| [`jeq L`](Jump/Jeq.md) | = | `Equals` | yes | 1 |
| [`jnq L`](Jump/Jnq.md) | ≠ | `Greater`, `Less` | yes | 1 |
| [`jls L`](Jump/Jls.md) | < | `Less` | yes | 1 |
| [`jgr L`](Jump/Jgr.md) | > | `Greater` | yes | 1 |
| [`jge L`](Jump/Jge.md) | ≥ | `Greater`, `Equals` | yes | 1 |
| [`jle L`](Jump/Jle.md) | ≤ | `Less`, `Equals` | yes | 1 |
| [`jerr L`](Jump/JErr.md) | the `Error` flag is set | does not use `Compare` | no | planned |

## Rules

- Each conditional jump needs its own `cmp`, because the jump clears the flag even when it is not taken.
- Without a `cmp` the flag is `None` and no conditional jump is taken.
- `L` is the zero-based index of an instruction in the current chunk. To run another chunk, use [`call`](../Function/Call.md), which is planned.
- A target outside the chunk fails with `VM2012` when the jump is taken. The [validator](../../Specs/Validation.md) does not check targets yet.
- The position just after the last instruction is outside the chunk. End the chunk with `exit 0` if a jump needs to reach its end.

## Patterns

An `if` jumps over its body with the **opposite** condition:

```asm
    load $0, 5
    load $1, 10
    cmp $0, $1
    jge end_if           ; skip the body unless $0 < $1
    load $2, 1           ; $2 = 1
end_if:
    exit 0
```

A counting loop:

```asm
    load $0, 0           ; counter
    load $1, 3           ; limit
loop:
    inc $0
    cmp $0, $1
    jls loop
    load $2, $0          ; $2 = 3
```
