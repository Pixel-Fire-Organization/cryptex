# Text assembly

A readable form of Cryptex code, one instruction per line, in the style of 8086 assembly. For writing scripts by hand, for tests and for inspection. Design section 7. [Built] Source files have the extension `.casm`.

The syntax of instructions is the one used on the [opcode pages](../OpCodes/OpCodes.md).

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
    ret

.chunk heal_once
    load $0, 25
    arg $0
    exec $1, Player::Heal
    res $1
    ret
```

## Elements

| Element | Form | Meaning |
|---|---|---|
| Instruction | `mnemonic operand, operand` | One per line. The first operand is usually the destination. |
| Slot | `$0`, `$15` | A slot number |
| Integer | `42`, `-7` | An integer constant |
| Float | `1.5`, `10.0`, `5.` | A float constant. The decimal point makes it a float. `5.` has no decimal places and prints as `5`. |
| String | `"text"` | A string constant |
| Empty constant | `empty` | A constant that holds nothing |
| Label | `name:` | Names the next instruction, on the same line or a later one |
| Chunk | `.chunk name` | Starts a chunk, up to the next one |
| Entry point | `.entry name` | The chunk where the script starts. Without it that is `main`. |
| Hook | `.hook Group::Name(types) -> type` | Declares a [hook](Hooks.md). Must stand before its first use. |
| Comment | `; text` | Up to the end of the line |

- Mnemonics ignore case. The usual form is lower case.
- All other names are case-sensitive.
- The names of chunks and labels consist of ASCII letters, digits and `_`, and do not start with a digit. Any other name can be written as a string: `.chunk "heal once"`, `call $0, "heal once"`.

### Strings

| Escape | Character |
|---|---|
| `\"` | Quotation mark |
| `\\` | Backslash |
| `\n`, `\r`, `\t` | Line feed, carriage return, tab |
| `\0` | The character 0 |
| `\uXXXX` | A UTF-16 unit as four hexadecimal digits |

Any other backslash is an error. With `\uXXXX` every possible string can be written.

## Translation

The assembler produces scripts through the [composer](Composer.md):

| In the text | In the script |
|---|---|
| Slot `$n` | Operand `MemoryAddress` with value `n` |
| Constant | An entry in the [constants block](../VM/Constants%20Block.md), and an operand `Constant` with its index |
| Label in a jump | Operand `Label` with the index of the instruction after `name:` |
| Hook name in `exec` | Operand `External` with the index of the declaration |
| Chunk name in `call` | Operand `Label` with the index of the chunk |

The example's `loop:` stands before instruction 2, so `jls loop` becomes `Jls` with `Label 2`.

- Labels belong to their chunk. Two chunks may use the same label name.
- Labels and chunks may be used before they are defined.
- Every chunk ends with `ret`, so a label before it can always serve as the end. A label after the last instruction is an error. The assembler does not add a `ret`.
- Equal constants share an entry. `1.5` and `1.50` are two entries, because they print differently.
- Line, column and label names are kept as debug data, so a runtime error names its line.

## Use

```csharp
if (ScriptAssembler.TryAssemble(source, out var script, out var errors))
    new Executor(script).ExecuteScript();
else
    foreach (var error in errors)
        Console.Error.WriteLine(error); // (3,5): There is no instruction 'foo'.
```

The assembler reports all errors with line and column. If there are none, it runs the [validator](Validation.md) and gives its errors a place too. The resulting script is therefore already validated.

Both classes are part of the `Cryptex` library, in `Cryptex.VM.Assembler`.

## Disassembly

`ScriptDisassembler.Disassemble(script)` prints a script that passes the validator. Assembling the output gives a script that does the same:

- Constants that no instruction uses are not printed.
- Missing names are replaced by new ones, such as `chunk1` and `label5`. Release scripts have no names at all.
- Names of slots become comments: `; $0 is counter`.
- Characters that are invisible, or that change the order of the text around them, are printed as `\uXXXX`.

`inspect` in the [command line](CommandLine.md) will print a debug script this way.
