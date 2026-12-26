# Arrays and strings

Values that consist of parts. Design sections 6.8, 6.9, 6.10 and 12.

| | Value kind | Instructions |
|---|---|---|
| Strings | [Built] | [Planned] |
| Arrays | [Built] | [Built] |

## Arrays

| Instruction | Effect |
|---|---|
| [`arrcreate $A, X`](../OpCodes/Array/ArrCreate.md) | Create an array with `X` empty elements |
| [`arraccess $A, $B, X`](../OpCodes/Array/ArrAccess.md) | `$A` = element `X` of `$B` |
| [`arrset $A, $B, X`](../OpCodes/Array/ArrSet.md) | Element `X` of `$B` = `[$A]` |
| [`arrlen $A, $B`](../OpCodes/Array/ArrLen.md) | `$A` = length of `$B` |
| [`arrfree $A`](../OpCodes/Array/ArrFree.md) | Empty `$A`, which must hold an array |

`X` is a constant or a slot, so a loop can walk an array.

- **Indexes start at 0.** An index outside the array stops the script (`VM2030`).
- **The length is fixed** when the array is created.
- **New elements are empty**, like unused slots. Storing an empty slot empties an element.
- **One array holds one kind.** The first value that is stored decides it, and later ones of another kind are refused (`VM2011`). Empty elements are always allowed. All integers are one kind, whatever their size.
- **Arrays may hold arrays.** This gives tables. Each inner array has its own kind and length.

### Sharing

`load`, `arg`, `res` and `arraccess` do not copy an array. Both slots then hold the **same** array, and a change through one shows in the other. This is different from all other values.

```asm
arrcreate $0, 2
load $1, $0      ; the same array
load $2, 5
arrset $2, $1, 0
arraccess $3, $0, 0   ; 5
```

A called chunk can therefore change an array of its caller.

### Memory

An array is charged once, however many slots hold it. The [memory unit](Memory.md) counts the holders. When the last one is gone, the array and its elements give their charge back.

Arrays that hold each other in a circle never lose their last holder. They stay charged until the run ends.

### As text

`print` and `VMValue.ToString` give `[1, 2, 3]`. An empty element is empty text. An array inside an array shows only its length, `[array(3), array(3)]`, because it could contain itself. `DumpMemory` shows only the length of every array.

### In the application

`VMValue.AsArray()` copies the elements, and `VMValue.FromArray(...)` creates an array. [Hooks](Hooks.md) can take and return arrays. They are copied both ways. A constant cannot be an array.

## Strings

> [!IMPORTANT]
> The string instructions are still in the planning phase and may change in the future.

A string is a value already: it can be loaded, copied, printed and read.

| Instruction | Effect | Listed in |
|---|---|---|
| [`strcreate $A, X`](../OpCodes/String/StrCreate.md) | Create a string of size `X` | 6.9 |
| [`strappend $A, $B`](../OpCodes/String/StrAppend.md) | `$A = [$A] + [$B]` | 6.9 |
| [`strsub $A, $B, X, Y`](../OpCodes/String/StrSub.md) | Part of a string | 6.9 |
| [`strchar $A, $B, X`](../OpCodes/String/StrChar.md) | One character | 6.9 |
| [`strnum $A, $B`](../OpCodes/String/StrNum.md) | Text to number | 6.9 |
| [`strfree $A`](../OpCodes/String/StrFree.md) | Delete the string | 6.9 |
| [`numstr $A, $B`](../OpCodes/String/NumStr.md) | Number to text | 6.10 |
| [`strlen $A, $B`](../OpCodes/String/StrLen.md) | Length | 6.10 |
| [`strcmp $A, $B`](../OpCodes/String/StrCmp.md) | Compare, sets the flag | 6.10 |
| [`strfind $A, $B, $C`](../OpCodes/String/StrFind.md) | Position of a text, or -1 | 6.10 |

- [Suggested]: strings never change in place. An instruction that changes a string stores a new one, so copies are safe.
- Results are checked against the memory limit [Planned], and before they are created [Suggested]. Repeated `strappend $0, $0` doubles a string each time and would otherwise fill the memory in a few dozen steps.
- The positions of `strsub` and `strchar` are constants. A loop over the characters of a string needs positions from a slot, as with arrays. [Suggested]

### Open questions

1. What is a character: a UTF-16 unit, as in .NET, or a whole character? `strlen`, `strchar`, `strsub` and `strfind` must agree.
2. Is the end position of `strsub` included?
3. Does `strchar` give a string or a number?
4. What are `strcreate` and `strfree` for, if strings do not change in place and `free` empties any slot? They may not be needed.
