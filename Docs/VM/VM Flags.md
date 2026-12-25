# VM Flags

The executor holds two flags. Instructions use them to pass information to later instructions. Both start cleared, and both keep their value when the host runs another chunk on the same executor.

## Compare

Carries the result of a comparison to a conditional jump.

### Set condition

[`cmp`](../OpCodes/Logic/Cmp.md) sets the flag from the values of its two operands. [`strcmp`](../OpCodes/String/StrCmp.md) will do the same for strings [Planned].

### Clear condition

- Every conditional [jump](../OpCodes/Logic/JumpInstructions.md) reads the flag and sets it back to `None`, whether or not it jumps.
- `jmp` neither reads nor clears it.
- No other instruction clears it.

A conditional jump should directly follow its `cmp`. The validator does not check this yet [Proposed].

### Values

| Name | Meaning | Set today |
|---|---|:---:|
| `None` | Default. No comparison is waiting, so no conditional jump is taken. | yes |
| `Equals` | The values are equal | yes |
| `Greater` | The left value is greater than the right | yes |
| `Less` | The left value is less than the right | yes |
| `NotEquals` | The values are not equal | never |
| `GreaterEquals` | The left value is greater than or equal to the right | never |
| `LessEquals` | The left value is less than or equal to the right | never |

`cmp` always knows the exact order of two numbers, so it needs only three results. The jumps combine them: `jge`, for example, accepts `Greater` and `Equals`. The last three values exist in the enum but nothing sets them, and `jge` and `jle` would not react to them.

## Error

Says that a recoverable error happened, and holds its [code](../ErrorCodes.md).

### Set condition

An instruction sets the flag when it meets an error that the script can deal with. The script continues at the next instruction.

| Instruction | Code | Status |
|---|---:|---|
| [`read`](../OpCodes/IntegratedFunctions/Read.md) with invalid input | 2014 | [Built] |
| [`strnum`](../OpCodes/String/StrNum.md) with text that is not a number | not assigned | [Planned] |
| [`strchar`](../OpCodes/String/StrChar.md) outside the string | not assigned | [Planned] |

All other errors stop the script and never reach the flag. Which errors should be recoverable is still being decided; see [Errors](../Specs/Errors.md).

### Clear condition

[`geterror`](../OpCodes/VM/GetError.md) stores the code in a slot and clears the flag. Nothing else clears it. [`jerr`](../OpCodes/Logic/Jump/JErr.md) will jump on it [Planned].

If a second error happens before `geterror`, its code replaces the first.

A script that ends with the flag set still counts as successful. The host cannot see the flag today.

### Values

| Name | Meaning |
|---|---|
| `True` | An error is pending |
| `False` | Default. No error is pending. |
