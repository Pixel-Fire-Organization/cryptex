# VM Flags

The executor holds two flags. Instructions use them to pass information to later instructions. Both are cleared at the start of each run.

## Compare

Carries the result of a comparison to a conditional jump.

### Set condition

[`cmp`](../OpCodes/Logic/Cmp.md) sets the flag from the values of its two operands. [`strcmp`](../OpCodes/String/StrCmp.md) does the same for strings.

### Clear condition

- Every conditional [jump](../OpCodes/Logic/JumpInstructions.md) reads the flag and sets it back to `None`, whether or not it jumps.
- `jmp` neither reads nor clears it.
- [`call`](../OpCodes/Function/Call.md) and [`ret`](../OpCodes/Function/Ret.md) clear it.
- No other instruction clears it.

A conditional jump must directly follow its `cmp`. The validator checks this.

### Values

| Name | Meaning |
|---|---|
| `None` | Default. No comparison is waiting, so no conditional jump is taken. |
| `Equals` | The values are equal |
| `Greater` | The left value is greater than the right |
| `Less` | The left value is less than the right |

`cmp` always knows the exact order of two numbers, so it needs only three results. The jumps combine them: `jge`, for example, accepts `Greater` and `Equals`.

## Error

Says that a recoverable error happened, and holds its [code](../ErrorCodes.md).

### Set condition

An instruction sets the flag when it meets an error that the script can deal with. The script continues at the next instruction.

| Instruction | Code | Status |
|---|---:|---|
| [`read`](../OpCodes/IntegratedFunctions/Read.md) and [`readline`](../OpCodes/IntegratedFunctions/ReadLine.md) without input | 2037 | [Built] |
| [`strnum`](../OpCodes/String/StrNum.md) with text that is not a number | 2032 | [Built] |
| [`strchar`](../OpCodes/String/StrChar.md) and [`strsub`](../OpCodes/String/StrSub.md) outside the string | 2031 | [Built] |
| [`itof`](../OpCodes/Math/IToF.md) with an integer outside the range of a float | 2040 | [Built] |

All other errors stop the script and never reach the flag. See [Errors](../Specs/Errors.md).

### Clear condition

[`geterror`](../OpCodes/VM/GetError.md) stores the code in a slot and clears the flag. Nothing else clears it. [`jerr`](../OpCodes/Logic/Jump/JErr.md) jumps if it is set.

If a second error happens before `geterror`, its code replaces the first.

A script that ends with the flag set still counts as successful. The host sees the code in `Executor.PendingError`.

### Values

| Name | Meaning |
|---|---|
| `True` | An error is pending |
| `False` | Default. No error is pending. |
