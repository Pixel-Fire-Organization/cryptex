# Transpiler

Front ends turn source languages into Cryptex scripts. Design section 13.

JavaScript is the pilot and supports a subset today. C#, Lua, Python and others are [Planned]. Each language gets its own front end, and all of them produce scripts through the [composer](Composer.md).

## Using the JavaScript front end [Built]

```csharp
Script script = ScriptCompiler.Compile("let x = 2; console.log(x * 21);", "answer");
new Executor(script).ExecuteScript();
```

Or for a file: `dotnet run --project JavaScriptTranspiler -- script.js`. The process ends with the script's exit code, 1 after a runtime error and 2 for wrong arguments.

`Compile` returns a validated script or throws:

| Exception | Cause |
|---|---|
| `JavaScriptASTParseException` | The source is not valid JavaScript |
| `ScriptCompileException` | Valid, but outside the subset. Has `Line` and `Column`, both starting at 1. |
| `InvalidOperationException` | Syntax the C# tree does not know, such as `?.` or `import()`. No position. Also used for an invalid result, which would be a bug in the compiler. |

## Pipeline

```mermaid
flowchart LR
    S["Source text"] --> A["acorn.js in Jint"]
    A --> J["Syntax tree as JSON"]
    J --> T["C# syntax tree"]
    T --> G["CodeGenerator"]
    G --> C["Composer"]
    C --> V["Validator"]
```

`acorn` parses ECMAScript 2022, with `return` allowed at the top level. `CodeGenerator` walks the tree once and writes one chunk, `main`.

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

For `let i = 0; while (i < 3) { i++; } console.log(i);`:

```asm
    load $0, 0           ; the literal
    load $1, $0          ; i
top:
    load $2, $1          ; copy of i
    load $3, 3
    cmp $2, $3
    jge end              ; the opposite of <
    load $4, $1          ; value of i++, not used
    inc $1
    jmp top
end:
    load $5, $1
    print $5
    exit 0
```

- Every literal and every use of a variable gets a **new slot**, and operators write into the slot of their left operand. Variables are copied before use, so `i + i++` reads the old value.
- Slots are never reused inside the compiler. A long script uses many slots, but a loop does not use more with each round. A script that needs more slots than the limit is refused; `Compile` takes other limits as an argument.
- A condition jumps over the body with the opposite jump, right after its `cmp`.
- `&&` and `||` skip their right side when the left decides.
- Jumps are written without a target first and filled in at the end.
- Equal constants share one entry.
- The final `exit 0` gives jumps past the last statement a target.

## Current implementation

As of `d52e7f4`:

- The front end crashes in an AOT build, because it reads JSON by reflection (A4).
- `for (const x of ...)` is refused with a message about `ForInStatement` ([G15](ImplementationGaps.md)).
- The console app does not catch compile errors, so the user sees a .NET stack trace ([G15](ImplementationGaps.md)).
- If `acorn.js` is missing next to the program, a line on the console says so and `Compile` throws `InvalidOperationException`.

## Next steps [Proposed]

- **Functions, arrays, strings and hooks**, as the VM gains them. A call on a declared application object, `Player.heal(25)`, becomes a [hook](Hooks.md) call.
- **A shared intermediate form** before the second language, so that code generation is written once. The code generator already separates its work into kinds, labels and slots; those parts can move there.
- **Separate packages** for front ends, so that the runtime stays small.
- **[Acornima](https://github.com/adams85/acornima)** in place of `acorn.js` and Jint. It is written in C#, and a small test ran under AOT. This would fix A4 and also remove the JSON step.

## Requirements for a front end

Points 1 and 5 come from the design. The others are [Suggested] and describe what the JavaScript front end aims for.

1. Produce scripts through the composer, and validate them.
2. Reject what it cannot translate faithfully. A clear error is better than a script that behaves differently from its source.
3. Report errors with line and column.
4. Document each difference from the source language.
5. Work under Native AOT.
