# OpCodes

Every Cryptex instruction, with its number and status. The rules shared by all instructions are in [Execution](../Specs/Execution.md). The reasons behind the set are in [Design](../Specs/Design.md), section 6.

**Status:** ✔ is built, ✕ is planned. 46 of the 64 opcodes in the code are built. 14 more instructions are planned and have no number yet.

## Notation

| Notation | Argument type | Meaning |
|---|---|---|
| `$A`, `$B`, `$C` | MemoryAddress | A slot number. `[$A]` is the value in the slot. |
| `X`, `Y` | Constant | An index into the [constants block](../VM/Constants%20Block.md). Pages write the constant's value instead of the index. |
| `L` | Label | A target in the script. For a jump it is the zero-based index of an instruction in the current chunk. |
| `E` | External | A hook declared by the script. [Planned], not in the code yet. |

There is no separate jump block or external block: labels and hooks are operands of the instruction.

The examples use the [text assembly](../Specs/Assembly.md), which is planned. Until the assembler exists, write scripts with the [composer](../Specs/Composer.md):

```csharp
// add $0, $1
chunk.Emit(OpCodes.Add,
    new ScriptInstructionArgument(0, InstructionArgumentType.MemoryAddress),
    new ScriptInstructionArgument(1, InstructionArgumentType.MemoryAddress));
```

## Numbers

The number is the byte stored in a [binary script](../Specs/BinaryFormat.md). Today it is only the position in the `OpCodes` enum, so inserting or reordering a member breaks every saved script. [Proposed]: give each opcode an explicit number and add new ones only at the end within a major version.

## VM control

| Instruction | Effect | Number | Built | Since (VM version) |
|---|---|---:|:---:|:---:|
| [`term`](VM/Term.md) | Stops the VM. It is a fail-safe for corrupt data and is never written by authors. | 0 | ✔ | 1 |
| [`nop X`](VM/Nop.md) | Waits for `X` milliseconds and does nothing else. | 1 | ✔ | 1 |
| [`exit X`](VM/Exit.md) | Stops the script with exit code `X`. | 2 | ✔ | 1 |
| [`crash X`](VM/Crash.md) | Stops the script with error code `X`. | 3 | ✔ | 1 |
| [`geterror $A`](VM/GetError.md) | Stores the pending error code in `$A` and clears the `Error` flag. | 4 | ✔ | 1 |

## Math

| Instruction | Effect | Number | Built | Since (VM version) |
|---|---|---:|:---:|:---:|
| [`inc $A`](Math/Inc.md) | Adds 1 to the integer in `$A`. | 5 | ✔ | 1 |
| [`add $A, $B`](Math/Add.md) | Adds two integers. | 6 | ✔ | 1 |
| [`sub $A, $B`](Math/Sub.md) | Subtracts the integer in `$B` from the integer in `$A`. | 7 | ✔ | 1 |
| [`dec $A`](Math/Dec.md) | Subtracts 1 from the integer in `$A`. | 8 | ✔ | 1 |
| [`mul $A, $B`](Math/Mul.md) | Multiplies two integers. | 9 | ✔ | 1 |
| [`div $A, $B`](Math/Div.md) | Divides the integer in `$A` by the integer in `$B`. | 10 | ✔ | 1 |
| [`incf $A`](Math/IncF.md) | Adds 1 to the float in `$A`. | 11 | ✔ | 1 |
| [`addf $A, $B`](Math/AddF.md) | Adds two floats. | 12 | ✔ | 1 |
| [`subf $A, $B`](Math/SubF.md) | Subtracts the float in `$B` from the float in `$A`. | 13 | ✔ | 1 |
| [`decf $A`](Math/DecF.md) | Subtracts 1 from the float in `$A`. | 14 | ✔ | 1 |
| [`mulf $A, $B`](Math/MulF.md) | Multiplies two floats. | 15 | ✔ | 1 |
| [`divf $A, $B`](Math/DivF.md) | Divides the float in `$A` by the float in `$B`. | 16 | ✔ | 1 |
| [`mod $A, $B`](Math/Mod.md) | Stores the remainder of dividing the integer in `$A` by the integer in `$B`. | 17 | ✔ | 1 |
| [`addimm $A, X`](Math/AddImm.md) | Adds the constant `X` to the integer in `$A`. | 18 | ✔ | 1 |
| [`subimm $A, X`](Math/SubImm.md) | Subtracts the constant `X` from the integer in `$A`. | 19 | ✔ | 1 |
| [`mulimm $A, X`](Math/MulImm.md) | Multiplies the integer in `$A` by the constant `X`. | 20 | ✔ | 1 |
| [`divimm $A, X`](Math/DivImm.md) | Divides the integer in `$A` by the constant `X`. | 21 | ✔ | 1 |
| [`modimm $A, X`](Math/ModImm.md) | Stores the remainder of dividing the integer in `$A` by the constant `X`. | 22 | ✔ | 1 |
| [`itof $A`](Math/IToF.md) | Converts the integer in `$A` to a float. | - | ✕ | - |
| [`ftoi $A`](Math/FToI.md) | Converts the float in `$A` to an integer. | - | ✕ | - |
| [`pow $A, $B`](Math/Pow.md) | Raises the integer in `$A` to the power in `$B`. | - | ✕ | - |
| [`neg $A`](Math/Neg.md) | Changes the sign of the number in `$A`. | - | ✕ | - |
| [`abs $A`](Math/Abs.md) | Replaces the number in `$A` with its absolute value. | - | ✕ | - |
| [`min $A, $B`](Math/Min.md) | Keeps the smaller of the two numbers in `$A`. | - | ✕ | - |
| [`max $A, $B`](Math/Max.md) | Keeps the larger of the two numbers in `$A`. | - | ✕ | - |

## Functions

| Instruction | Effect | Number | Built | Since (VM version) |
|---|---|---:|:---:|:---:|
| [`arg $A`](Function/Arg.md) | Adds the value in `$A` to the arguments of the next `call` or `exec`. | 23 | ✕ | - |
| [`exec $A, E`](Function/Exec.md) | Calls the hook `E`, a function the host application registered, and stores its result in `$A`. | 24 | ✕ | - |
| [`call $A, L`](Function/Call.md) | Pauses the current chunk, runs the chunk `L`, and stores that chunk's result in `$A`. | 25 | ✕ | - |
| [`ret`](Function/Ret.md) | Ends the current chunk and returns to the chunk that called it. | 26 | ✕ | - |
| [`res $A`](Function/Res.md) | Sets the result of the current chunk to the value in `$A`. | 27 | ✕ | - |

## Comparison and jumps

See also the [jump overview](Logic/JumpInstructions.md).

| Instruction | Effect | Number | Built | Since (VM version) |
|---|---|---:|:---:|:---:|
| [`cmp $A, $B`](Logic/Cmp.md) | Compares two numbers and sets the `Compare` flag. It does not jump. | 28 | ✔ | 1 |
| [`jmp L`](Logic/Jump/Jmp.md) | Continues at label `L` always. | 29 | ✔ | 1 |
| [`jeq L`](Logic/Jump/Jeq.md) | Continues at label `L` if the compared values were equal. | 30 | ✔ | 1 |
| [`jnq L`](Logic/Jump/Jnq.md) | Continues at label `L` if the compared values were not equal. | 31 | ✔ | 1 |
| [`jls L`](Logic/Jump/Jls.md) | Continues at label `L` if the left value was less than the right. | 32 | ✔ | 1 |
| [`jgr L`](Logic/Jump/Jgr.md) | Continues at label `L` if the left value was greater than the right. | 33 | ✔ | 1 |
| [`jge L`](Logic/Jump/Jge.md) | Continues at label `L` if the left value was greater than or equal to the right. | 34 | ✔ | 1 |
| [`jle L`](Logic/Jump/Jle.md) | Continues at label `L` if the left value was less than or equal to the right. | 35 | ✔ | 1 |
| [`jerr L`](Logic/Jump/JErr.md) | Continues at label `L` if the `Error` flag is set. | - | ✕ | - |

## Bitwise

| Instruction | Effect | Number | Built | Since (VM version) |
|---|---|---:|:---:|:---:|
| [`shl $A, X`](Bitwise/Shl.md) | Shifts the integer in `$A` to the left by `X` bits. | 36 | ✔ | 1 |
| [`shr $A, X`](Bitwise/Shr.md) | Shifts the integer in `$A` to the right by `X` bits. | 37 | ✔ | 1 |
| [`shlmem $A, $B`](Bitwise/ShlMem.md) | Shifts the integer in `$A` to the left by the number of bits in `$B`. | 62 | ✔ | 1 |
| [`shrmem $A, $B`](Bitwise/ShrMem.md) | Shifts the integer in `$A` to the right by the number of bits in `$B`. | 63 | ✔ | 1 |
| [`and $A, $B`](Bitwise/And.md) | Combines two integers with bitwise AND. | 38 | ✔ | 1 |
| [`or $A, $B`](Bitwise/Or.md) | Combines two integers with bitwise OR. | 39 | ✔ | 1 |
| [`xor $A, $B`](Bitwise/Xor.md) | Combines two integers with bitwise XOR. | 40 | ✔ | 1 |
| [`not $A`](Bitwise/Not.md) | Inverts every bit of the integer in `$A`. | 41 | ✔ | 1 |

## Memory

| Instruction | Effect | Number | Built | Since (VM version) |
|---|---|---:|:---:|:---:|
| [`load $A, $B`](Memory/Load.md) | Sets `$A` to the value of the second operand. | 42 | ✔ | 1 |
| [`free $A`](Memory/Free.md) | Empties slot `$A`. | 43 | ✔ | 1 |
| [`reg $A, $B`](Memory/Reg.md) | Limits the current chunk to the slots from `[$A]` to `[$B]`. | 44 | ✕ | - |
| [`unreg`](Memory/UnReg.md) | Removes the region that the current chunk set with `reg`. | 45 | ✕ | - |
| [`swap $A, $B`](Memory/Swap.md) | Exchanges the values of two slots. | - | ✕ | - |
| [`type $A, $B`](Memory/Type.md) | Stores the kind of the value in `$B` in `$A`, so a script can check before it acts. | - | ✕ | - |

## Arrays

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| Instruction | Effect | Number | Built | Since (VM version) |
|---|---|---:|:---:|:---:|
| [`arraccess $A, $B, X`](Array/ArrAccess.md) | Copies element `X` of the array in `$B` into `$A`. | 46 | ✕ | - |
| [`arrcreate $A, X`](Array/ArrCreate.md) | Creates an array with `X` elements in `$A`. | 47 | ✕ | - |
| [`arrfree $A`](Array/ArrFree.md) | Deletes the array in `$A` and returns its memory to the memory unit. | 48 | ✕ | - |
| [`arrlen $A, $B`](Array/ArrLen.md) | Stores the number of elements of the array in `$B` in `$A`. | 49 | ✕ | - |
| [`arrset $A, $B, X`](Array/ArrSet.md) | Sets element `X` of the array in `$B` to the value in `$A`. | 50 | ✕ | - |

## Strings

> [!IMPORTANT]
> This API is still in the planning phase and may change in the future.

| Instruction | Effect | Number | Built | Since (VM version) |
|---|---|---:|:---:|:---:|
| [`strcreate $A, X`](String/StrCreate.md) | Creates a string with the size `X` in `$A`. | 51 | ✕ | - |
| [`strsub $A, $B, X, Y`](String/StrSub.md) | Copies the part of the string in `$B` from `X` to `Y` into `$A`. | 52 | ✕ | - |
| [`strappend $A, $B`](String/StrAppend.md) | Appends the string in `$B` to the end of the string in `$A`. | 53 | ✕ | - |
| [`strfree $A`](String/StrFree.md) | Deletes the string in `$A`. | 54 | ✕ | - |
| [`strnum $A, $B`](String/StrNum.md) | Parses the string in `$B` as a number and stores it in `$A`. | 55 | ✕ | - |
| [`strchar $A, $B, X`](String/StrChar.md) | Stores the character at position `X` of the string in `$B` in `$A`. | 56 | ✕ | - |
| [`numstr $A, $B`](String/NumStr.md) | Converts the number in `$B` to a string in `$A`. The reverse of `strnum`. | - | ✕ | - |
| [`strlen $A, $B`](String/StrLen.md) | Stores the length of the string in `$B` in `$A`. | - | ✕ | - |
| [`strcmp $A, $B`](String/StrCmp.md) | Compares two strings and sets the `Compare` flag. | - | ✕ | - |
| [`strfind $A, $B, $C`](String/StrFind.md) | Stores the position of the string in `$C` inside the string in `$B` in `$A`, or -1 if it does not occur. | - | ✕ | - |

## Integrated functions

| Instruction | Effect | Number | Built | Since (VM version) |
|---|---|---:|:---:|:---:|
| [`print $A`](IntegratedFunctions/Print.md) | Writes the value in `$A` as text. | 57 | ✔ | 1 |
| [`read $A`](IntegratedFunctions/Read.md) | Reads one character and stores it in `$A` as an integer. | 58 | ✔ | 1 |
| [`readline $A`](IntegratedFunctions/ReadLine.md) | Reads a line of text, up to the Enter key, and stores it in `$A` as a string. | 59 | ✔ | 1 |
| [`random $A`](IntegratedFunctions/Random.md) | Stores a random integer in `$A`. | 60 | ✔ | 1 |
| [`randomf $A`](IntegratedFunctions/RandomF.md) | Stores a random float from 0.0 to 1.0 in `$A`. | 61 | ✔ | 1 |
