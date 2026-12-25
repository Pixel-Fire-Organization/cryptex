# Values

Every slot and every constant holds one `VMValue`. Design sections 5.1 and 5.4.

## Kinds [Built]

| Kind | Number | Holds | Backed by |
|---|---:|---|---|
| `Undefined` | 0 | Nothing. The state of an empty slot. | - |
| `Integer` | 1 | A whole number of any size | `BigInteger` |
| `Float` | 2 | A decimal number | `decimal` |
| `String` | 3 | Text | .NET `string` (UTF-16) |

The number is stored in script files, so it must not change.

[Proposed]: add `Array`, and `Object`, an opaque handle to something the application owns. See [Arrays and strings](ArraysAndStrings.md) and [Hooks](Hooks.md).

There is no boolean kind. The JavaScript front end uses the integers 1 and 0.

## Rules

- **No hidden conversions.** An instruction that needs an integer fails on a float and the other way round, with `VM2011`. [`itof` and `ftoi`](../OpCodes/Math/IToF.md) will convert on request [Planned].
- **Values are copied.** `load $1, $0` gives `$1` its own value. A later change of `$0` does not affect it.
- **A slot can change kind.** Loading a string over an integer is allowed.
- **Equality** needs the same kind: the integer 1 and the float 1.0 are not equal as `VMValue`, and `cmp` refuses to compare them.

## Integers

Integers are unbounded on purpose, so that scripts can work beyond 64 bits.

- `div` cuts the result toward zero. `mod` takes the sign of the left operand.
- Bitwise instructions treat a negative number as two's complement with an endless sign.

### Two representations [Planned]

An integer is held as a 64-bit `long` while it fits and as a `BigInteger` when it does not. Scripts cannot see the difference.

```mermaid
stateDiagram-v2
    [*] --> Small
    Small --> Big: result does not fit in 64 bits
    Big --> Small: result fits in 64 bits again
    state "long" as Small
    state "BigInteger" as Big
```

| Instructions | Requirement |
|---|---|
| `add`, `sub`, `inc`, `dec`, `addimm`, `subimm` | Detect overflow and repeat the operation with `BigInteger` |
| `mul`, `mulimm`, `shl` | Detect overflow too. For `shl`, bits that are shifted out must be noticed. |
| `div`, `divimm`, `mod`, `modimm` | -2^63 with the divisor -1. In .NET both `/` and `%` throw `OverflowException` for these two `long` values, although the remainder is 0. |
| `div`, `mod`, `sub`, `shr`, bitwise and every other operation that can shrink a number | Go back to `long` when the result fits |
| `cmp` and equality | [Suggested]: a number has exactly one representation. Otherwise equal numbers could look different. |

If every result returns to `long` when it fits, it holds by itself.

[Suggested]: tests cover 2^63 - 1, 2^63, -2^63 and -2^63 - 1 for every instruction in the table.

### Size limit

Each script needs a limit on the size of one integer, enforced by the [memory unit](Memory.md). [Suggested]: the check comes **before** the work for `mul`, `shl` and `pow`, because those can ask for a huge result in one step. The limit's default is an open question.

### Further speed work [Proposed]

Only if benchmarks call for it: newer .NET runtimes with a faster `BigInteger`, then SIMD or a native library. The design gives the reasons and sources in section 5.4.

## Floats

Floats are .NET `decimal`, not binary floating point.

| Property | Value |
|---|---|
| Range | about ±7.9 × 10^28 |
| Precision | 28 to 29 significant digits |
| `0.1 + 0.2` | exactly `0.3` |
| Scale | Kept: `1.50 + 2.50` prints `4.00` |
| Infinity, NaN | Do not exist. Overflow and division by zero are errors. |

A result outside the range must be a script error. Today it escapes as a .NET exception, see [G2](ImplementationGaps.md).

## Strings

Strings can be loaded, copied, printed and read from the console. All other string instructions are [Planned]. Arithmetic and `cmp` refuse strings.

## The `VMValue` type

A read-only struct. Its default value is `Undefined`.

| Member | Behaviour |
|---|---|
| `FromInteger`, `FromFloat`, `FromString` | Create a value |
| `Kind`, `IsUndefined`, `IsInteger`, `IsFloat`, `IsString` | Tell the kind |
| `AsInteger`, `AsFloat`, `AsString` | Return the content, or fail with `VM2011` if the kind is different |
| `ToString` | Digits, digits with scale, the text itself, or an empty string for `Undefined`. Always with a dot as decimal separator. |
| `Equals`, `==`, `!=`, `GetHashCode` | Compare kind and content. Two `Undefined` values are equal. |

```csharp
VMValue value = VMValue.FromInteger(5);
if (value.IsInteger)
    Console.WriteLine(value.AsInteger() + 1);
```

A `VMValue` takes 48 bytes on a 64-bit system, because it has room for all kinds at once. The digits of large integers and the text of strings are stored outside it.
