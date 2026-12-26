# Python

The Python front end compiles a subset of Python 3 into scripts. [Built] It is one of the [front ends](Transpiler.md).

```csharp
using PythonTranspiler.Compilation;

Script script = ScriptCompiler.Compile("x = 2\nprint(x * 21)", "answer");
new Executor(script).ExecuteScript();
```

Or for a file, with the [command line](CommandLine.md): `cryptex run script.py`.

```python
# hook Player::Heal(int) -> int

wounds = [5, 10, 25]
wounds.append(40)


def heal(amount: int) -> int | None:
    if amount > 30:
        return None
    return Player.Heal(amount)


large = [wound for wound in wounds if wound > 5]
for i in range(len(large)):
    print(f"{i}: {heal(large[i]) or 0}")
exit(7)
```

A `ScriptCompileException` tells the line and column, for wrong Python and for Python outside the subset.

## Supported language

| Area | Supported | Refused |
|---|---|---|
| Values | Integers, floats, strings, `True`, `False`, `None`, lists | Tuples, dicts, sets, classes, functions as values, complex numbers, bytes |
| Variables | `x = 5`, `x += 1`, `a, b = b, a`, type hints | `global`, `nonlocal`, `del`, `:=` |
| Numbers | `+ - * / // %`, `& \| ^ ~ << >>`, `**` | A negative exponent that is written in the source, an exponent of a float that is not |
| Comparison | Numbers with numbers, strings with strings, everything with `None`, `a < b < c`, `is None` | `in`, `is` with anything else, `==` between lists |
| Logic | `and`, `or`, `not`, `x if a else b`, with the values that Python gives | |
| Text | All forms of strings, f-strings, `+`, `s[i]`, `s[a:b]`, `len`, `str` | Formats in f-strings such as `{x:.2f}`, `{x!r}` and `{x=}`, all methods, `"a" * 3` |
| Lists | `[1, 2]`, `[0] * n`, `x[i]`, `x[-1]`, `x[a:b]`, `append`, `pop`, `insert`, `len`, `[a * 2 for a in x if a > 1]` | Steps such as `x[::2]`, assigning to a slice, `+`, other methods, printing a whole list |
| Control flow | `if`, `while`, `for` over `range`, a list or a string, `break`, `continue`, `pass` | `else` of a loop, `try`, `with`, `match`, `raise`, `assert` |
| Functions | `def`, recursion, default values that are written directly, `return` | Arguments with a name, `*args`, `lambda`, `yield`, `async`, decorators, functions in blocks and in functions |
| Others | `print` with `sep`, `int` and `float` of a number, `bool`, `abs`, `min`, `max`, `exit(7)`, and `sys.exit(7)` after `import sys` | All other modules and functions |

Functions of the application are [hooks](Hooks.md). A comment `# hook Player::Heal(int) -> int` declares one, and `Player.Heal(25)` calls it. A hook can also add what is missing above, for example `math::sqrt`.

## Kinds

Each variable, parameter, result and list has one [kind](Transpiler.md#kinds) that the compiler works out, or `None`. In Python, a variable can hold a number and later a text. Here that is refused.

**Integers and floats are different kinds.** They can be mixed in calculations and comparisons, but a variable has only one of them:

```python
total = 0
total = total + 0.5     # refused: total is an integer

total = 0.0
total = total + 1       # fine
```

`/` always gives a float, as in Python. So `x /= 2` is refused if `x` is an integer. `True` and `False` are no numbers here, so `True + 1` is refused.

**Type hints** are optional, but checked. Python itself ignores them.

| Hint | Meaning |
|---|---|
| `int`, `float`, `bool`, `str`, `list`, `list[int]`, `None` | As in Python. A `float` or `list[float]` does not take an integer: write `x: float = 0.0`. |
| `int \| None` | Can be `None`. Without it, `None` that is written directly is refused. |

## None

`None` is an empty slot. It can be compared, tested, stored and printed. Calculating with it stops the script with `VM2011`.

## Numbers

- **Integers have no limit**, as in Python. `//` and `%` round down.
- **A float is a `decimal`**, because that is the float of the VM. In Python it is binary. So:

| | Python | Cryptex |
|---|---|---|
| `0.1 + 0.2 == 0.3` | `False` | `True` |
| Largest float | About 1.8e308 | About 7.9e28. More stops the script. |
| Smallest float above 0 | About 5e-324 | 1e-28 |
| `-0.0` | Exists | Is `0.0` |
| Digits | About 16 | Up to 28. So sums and `%` of numbers with more than 16 digits differ. |
| `5 ** n` with a negative `n` | Gives a float | Stops the script with `VM2012` |

Floats print in the form of Python, but with up to 16 digits. Python writes up to 17, so `10 / 3` ends with one digit less.

## Variables and functions

- A variable belongs to the whole function, not to a block. A comprehension has its own variable. Both are as in Python.
- **A function sees a variable of the script only if it is a fixed value**: it gets a value once, that value is written directly, and it stands above the call. Every call has its own slots, so other values have to be passed as arguments.
- **A function must be declared above the first call that needs it.** Python only notices this when it runs.
- **A variable without a value** stops the script when it is used, as in Python. But if it can also be `None`, it counts as `None` until then.

## Other differences from Python

- **A string has UTF-16 characters**, so `len("😀")` is 2 and not 1. All characters up to U+FFFF count as 1.
- An integer of any size can become text. Python stops at 4300 digits.
- A whole number for `exit` has to be written in the source.
- Characters with a name, such as `"\N{BULLET}"`, are refused.
- An error ends the script. There is no `try`.
- A line cannot start with a `\` that only continues it.

## The parser

The source is read by [tree-sitter](https://github.com/tree-sitter/tree-sitter) with its [grammar for Python](https://github.com/tree-sitter/tree-sitter-python). Both are C code, and are stored in `Transpilers/PythonTranspiler/Native`, together with the few functions that C# calls. So **building the solution needs a C compiler**: clang on Windows, `cc` elsewhere. The library lies next to the program that uses the front end. A program with Native AOT contains it, if it imports `Transpilers/PythonTranspiler/Native.targets`.

tree-sitter is made for editors. It accepts code that is not Python, and it repairs wrong code. The front end adds what is missing:

| Step | Task |
|---|---|
| `SourceCleaner` | Replaces comments and line breaks in brackets with spaces. The grammar needs very long for some of them. |
| `cryptex_python.c` | Stops at the first mistake and tells its place. Limits the work for one source. |
| `LayoutCheck` | Checks lines and indentation. The grammar reads the two lines `x =` and `y = 2` as `x = y = 2`. Blocks can be nested 100 levels deep, as in Python. |
| `LiteralReader` | Checks numbers and strings. |
| `TreeBuilder` | Refuses every kind of code that it does not know. |
