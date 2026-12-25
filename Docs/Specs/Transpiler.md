# Transpiler

Front ends turn source languages into Cryptex scripts. Design section 13.

JavaScript is the pilot and supports a subset today. C#, Lua, Python and others are [Planned]. Each language gets its own front end, and all of them produce scripts through the [composer](Composer.md).

## Using the JavaScript front end [Built]

```csharp
Script script = ScriptCompiler.Compile("let x = 2; console.log(x * 21);", "answer");
new Executor(script).ExecuteScript();
```

Or for a file, with the [command line](CommandLine.md): `cryptex run script.js`.

`Compile` returns a validated script or throws:

| Exception | Cause |
|---|---|
| `JavaScriptASTParseException` | The source is not valid JavaScript, or nested too deeply to read. Has `Line` and `Column`, both starting at 1. |
| `ScriptCompileException` | Valid, but outside the subset, or an expression that is too long to walk. Has `Line` and `Column`, both starting at 1. |
| `InvalidOperationException` | The generated script is invalid, which would be a bug in the compiler |

## Pipeline

```mermaid
flowchart LR
    S["Source text"] --> P["Parser"]
    P --> F["Front end"]
    F --> T["Shared form"]
    T --> K["Kinds"]
    K --> G["Code generator"]
    G --> V["Validator"]
```

| Step | Where | Does |
|---|---|---|
| Parser | Each language | For JavaScript that is [Acornima](https://github.com/adams85/acornima), written in C#. It reads ECMAScript 2022, with `return` allowed at the top level. |
| Front end | Each language | Resolves names and scopes, reads literals, refuses what the subset leaves out. `TreeBuilder` for JavaScript. |
| Kinds | `Cryptex.Compiler` | Works out whether each value is an integer, float, string or boolean |
| Code generator | `Cryptex.Compiler` | Slots, jumps, constants and debug data, through the [composer](Composer.md) |

The project `Cryptex.Compiler` contains the last steps once for all languages. The runtime does not refer to it.

## The shared form [Built]

A `Program` has functions, a function has statements, and statements have expressions. The classes are in `Cryptex.Compiler.Tree`, and `ProgramCompiler.Compile` turns a program into a validated script.

- **There are no names to look up.** A variable is an object, and the front end decides which one a name means. So block scope and function scope need nothing in the shared part.
- **Every node has a line and column**, for errors and debug data.
- **Operators say exactly what they do.** For example, `Divide` gives the exact result and does not take integers. A language with another division gets its own operator, so the shared part never asks which language it works for.

A program with several functions can be written already. Calls, parameters, arrays, string operations and hooks follow with issue 54.

### Kinds

The VM has separate instructions for integers and floats, so every kind must be known when compiling. In every language:

- A variable keeps the kind of the first value that it gets in the source. That can be further down than its first use, for example in a loop.
- An integer constant becomes a float where one is needed.
- Code whose kinds cannot be worked out, or do not fit, is refused with line and column.

### Slots

Every variable keeps its own slot, so debug names are unambiguous. The slots of intermediate results are used again after each statement. A variable never gets such a slot, so it is empty until its first value, and using it before that stops the script.

## Supported language

| Area | Supported | Rejected |
|---|---|---|
| Variables | `let`, `const` with a value, block scope, shadowing | `var`, no initial value, destructuring |
| Literals | `10`, `10n`, `1_000`, `1.5`, `1e3`, `'a'`, `"a"`, `true`, `false` | `0x10`, `010`, `null`, regular expressions, template strings |
| Integer operators | `+ - * %`, `& \| ^ ~`, `<< >>` | `/`, `**`, `>>>` |
| Float operators | `+ - * /` | `%`, bitwise |
| Comparison | `== === != !== < <= > >=` for numbers of one kind. Booleans only for equality. | Strings, mixed kinds |
| Logic | `&& \|\| !` | `??` |
| Assignment | `=`, compound forms of the supported operators, `++`, `--` | Properties |
| Control flow | `if`, `while`, `do`, `for`, `break`, `continue` | `switch`, `for of`, `for in`, labels, `?:`, `try`, `throw` |
| Output | `console.log` with one integer, float or string | Booleans, several arguments |
| End | `return`, `return 3` at the top level | Negative or computed values |
| Other | `"use strict"` is ignored | Functions, classes, arrays, objects, all other calls |

## Rules that differ from JavaScript

The VM has separate instructions for integers and floats, so the compiler must know the kind of every value.

- **A variable keeps the kind of its first value:** integer, float, string or boolean.
- **`10` is an integer, `10.0` a float.** `1e3` is a float too. JavaScript itself has only one kind of number here.
- **An integer literal becomes a float** where a float is needed: `1 + 2.5` and `f = 2` work. An integer **variable** is never converted.
- **Integers are unbounded** and floats are `decimal`, so `0.1 + 0.2` is `0.3`.
- **Bitwise operators and shifts are not cut to 32 bits.** `1 << 40` is 1099511627776, and the amount is not reduced to 0 to 31. A negative amount stops the script.
- **Integer division is refused**, because the VM would drop the remainder and JavaScript would not.
- **`&&` and `||` give booleans** and need booleans when their value is used. As a condition, `if (a && b)` accepts numbers.
- **`%` by zero and `/` by zero stop the script.** JavaScript would give `NaN` or `Infinity`.
- `==` works like `===`.

## Generated code

For `let i = 0; while (i < 3) { i++; } console.log(i);`, as `cryptex inspect` prints it:

```asm
.chunk main
    ; $1 is i
    load $0, 0
    load $1, $0
label2:
    load $0, $1
    load $2, 3
    cmp $0, $2
    jge label9          ; the opposite of <
    load $0, $1         ; value of i++, not used
    inc $1
    jmp label2
label9:
    load $0, $1
    print $0
    ret
```

- Operators write into the slot of their left operand. Variables are copied before use, so `i + i++` reads the old value.
- A script that needs more slots than the limit is refused at the statement where that happens. `Compile` takes other limits as an argument.
- A condition jumps over the body with the opposite jump, right after its `cmp`.
- `&&` and `||` skip their right side when the left decides.
- Equal constants share one entry.
- The final `ret` also gives jumps past the last statement a target.

## Next steps [Proposed]

- **Functions, arrays, strings and hooks**, as the VM gains them. A call on a declared application object, `Player.heal(25)`, becomes a [hook](Hooks.md) call.
- **Separate packages** for front ends, so that the runtime stays small.

## Requirements for a front end

Points 1 and 5 come from the design. The others are [Suggested] and describe what the JavaScript front end aims for.

1. Produce the shared form, and scripts only with `ProgramCompiler`, which uses the composer and the validator.
2. Reject what it cannot translate faithfully. A clear error is better than a script that behaves differently from its source.
3. Report errors with line and column.
4. Document each difference from the source language.
5. Work under Native AOT.
6. Pass the shared tests for source languages, see [Testing](Testing.md#source-languages).
