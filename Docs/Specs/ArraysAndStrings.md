# Arrays and strings

Values that consist of parts. Design sections 6.8, 6.9, 6.10 and 12.

| | Value kind | Instructions |
|---|---|---|
| Strings | [Built] | [Built] |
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

A string is a value like a number: it can be loaded, copied, printed and read. It never changes in place. An instruction that changes a string stores a new one, so copies are safe.

| Instruction | Effect |
|---|---|
| [`strcreate $A, X`](../OpCodes/String/StrCreate.md) | `X` spaces |
| [`strappend $A, $B`](../OpCodes/String/StrAppend.md) | `$A = [$A] + [$B]` |
| [`strsub $A, $B, X, Y`](../OpCodes/String/StrSub.md) | The part from `X` up to, but not including, `Y` |
| [`strchar $A, $B, X`](../OpCodes/String/StrChar.md) | The code of one character |
| [`strlen $A, $B`](../OpCodes/String/StrLen.md) | Length |
| [`strfind $A, $B, $C`](../OpCodes/String/StrFind.md) | Position of `$C` in `$B`, or -1 |
| [`strcmp $A, $B`](../OpCodes/String/StrCmp.md) | Compare, sets the flag |
| [`strnum $A, $B`](../OpCodes/String/StrNum.md) | Text to number |
| [`numstr $A, $B`](../OpCodes/String/NumStr.md) | Number to text |
| [`strfree $A`](../OpCodes/String/StrFree.md) | Empty `$A`, which must hold a string |

- **A character is a UTF-16 unit**, as in C# and JavaScript. An emoji has the length 2. This holds for all lengths and positions.
- **Positions start at 0** and come from a constant or a slot, so a loop can walk a string.
- **A wrong position sets the `Error` flag** (`VM2031`), and so does a text that is not a number (`VM2032`). The target keeps its value.
- **Comparing and finding use character codes**, not the rules of a language. The result is the same on every system.
- **The memory limit is checked before a string is created.** Repeated `strappend $0, $0` doubles a string each time.
- **`strfind` stays fast for every input.** The normal search of .NET can take time that grows with the product of both lengths, which a script could use to block its thread. For long texts Cryptex uses the algorithm of Knuth, Morris and Pratt.

There is no instruction that makes a string from a character code.
