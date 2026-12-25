# Arrays and strings

Values that consist of parts. Design sections 6.8, 6.9, 6.10 and 12.

| | Value kind | Instructions |
|---|---|---|
| Strings | [Built] | [Planned] |
| Arrays | [Proposed] | [Planned] |

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

## Arrays

| Instruction | Effect |
|---|---|
| [`arrcreate $A, X`](../OpCodes/Array/ArrCreate.md) | Create an array with `X` elements |
| [`arraccess $A, $B, X`](../OpCodes/Array/ArrAccess.md) | `$A` = element `X` of `$B` |
| [`arrset $A, $B, X`](../OpCodes/Array/ArrSet.md) | Element `X` of `$B` = `[$A]` |
| [`arrlen $A, $B`](../OpCodes/Array/ArrLen.md) | `$A` = length of `$B` |
| [`arrfree $A`](../OpCodes/Array/ArrFree.md) | Delete the array |

- An array is a value kind of its own, held in the [memory unit](Memory.md) [Proposed]. It takes one slot; its elements are charged to the limit.
- Indexes start at 0. An index outside the array is an error.
- No instruction changes the size of an array after it is created.
- [Proposed]: the index may come from a slot. With a constant index only, a loop cannot walk an array, so most uses of arrays depend on this.

### Open questions

1. **Does `load $1, $0` copy the array or share it?** All other values are copied. Copying is simple but costs time and memory; sharing means that a change through one slot shows in the other, and that `arrfree` can leave a slot pointing at nothing.
2. What do new elements hold? Empty would match slots.
3. May one array mix kinds? May it hold arrays?
4. Must a script call `arrfree`, or is emptying the slot enough?

## Strings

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
- The positions of `strsub` and `strchar` are constants. A loop over the characters of a string needs positions from a slot, as with arrays. The design proposes this for arrays only, so for strings it is [Suggested].

### Open questions

1. What is a character: a UTF-16 unit, as in .NET, or a whole character? `strlen`, `strchar`, `strsub` and `strfind` must agree.
2. Is the end position of `strsub` included?
3. Does `strchar` give a string or a number?
4. What are `strcreate` and `strfree` for, if strings do not change in place and `free` empties any slot? They may not be needed.
