# Text assembly

A readable form of Cryptex code, one instruction per line, in the style of 8086 assembly. For writing scripts by hand, for tests and for inspection. Design section 7. [Planned]: no assembler exists yet.

The syntax of instructions is the one used on the [opcode pages](../OpCodes/OpCodes.md). The `.chunk`, `.hook` and comment forms are [Proposed].

## Example

```asm
.hook Player::Heal(int) -> int

.chunk main
    load $0, 0          ; counter
    load $1, 3          ; limit
loop:
    call $2, heal_once
    inc $0
    cmp $0, $1
    jls loop
    exit 0

.chunk heal_once
    load $10, 25
    arg $10
    exec $11, Player::Heal
    res $11
    ret
```

## Elements

| Element | Form | Meaning |
|---|---|---|
| Instruction | `mnemonic operand, operand` | One per line. The first operand is usually the destination. |
| Slot | `$0`, `$15` | A slot number |
| Integer | `42`, `-7` | An integer constant |
| Float | `1.5`, `10.0` | A float constant. The decimal point makes it a float. |
| String | `"text"` | A string constant |
| Label | `name:` | Names the next instruction |
| Chunk | `.chunk name` | Starts a chunk, up to the next one |
| Hook | `.hook Group::Name(types) -> type` | Declares a [hook](Hooks.md) |
| Comment | `; text` | Up to the end of the line |

Mnemonics are written in lower case, as in the design.

## Translation

The assembler produces scripts through the [composer](Composer.md):

| In the text | In the script |
|---|---|
| Slot `$n` | Operand `MemoryAddress` with value `n` |
| Constant | An entry in the [constants block](../VM/Constants%20Block.md), and an operand `Constant` with its index |
| Label in a jump | Operand `Label` with the index of the instruction after `name:` |
| Hook name in `exec` | Operand of the planned external type |
| Chunk name in `call` | The index of the chunk. The operand type is open, see [Functions](Functions.md). |

The example's `loop:` stands before instruction 2, so `jls loop` becomes `Jls` with `Label 2`.

- Labels belong to their chunk. [Suggested]: two chunks may use the same label name.
- A label may be used before it is defined, so the assembler needs two passes, or has to fill in jumps later.
- A label after the last instruction has no target. The assembler should report it, or add `exit 0` in the entry chunk.
- Equal constants can share an entry.

## Errors

[Suggested]: the assembler reports all errors with line and column, and then runs the [validator](Validation.md) on the result.

## Disassembly

`inspect` in the [command line](CommandLine.md) prints a debug script in this syntax. [Suggested]: assembling the output gives an equal script. That needs label names, which only debug scripts contain; other output can use generated names.

## Open questions

- Which escapes do strings support? At least `\"`, `\\` and `\n` are needed.
- How is the entry point set, if it is not `main`?
- Are mnemonics case-sensitive?
- Which file extension do assembly files get?
