# Command line

A tool for working with scripts without writing an application. Design section 14.4. [Planned]

Only `inspect` depends on the build type. It replaces an earlier graphical inspector, which was removed.

| Command | Does | Status |
|---|---|---|
| `compile` | Turns a source file into a script file, debug or release | [Planned] |
| `check` | Loads and validates a script, prints all errors and warnings | [Planned] |
| `run` | Validates and runs a script | [Planned] |
| `inspect` | Prints a **debug** script as [text assembly](Assembly.md) | [Planned] |

## Requirements

The design decides that `inspect` and changes are refused for release scripts, that release builds are signed, and that everything works under AOT. The other points are [Suggested].

- `compile` chooses the front end: JavaScript, text assembly, later others. It refuses to write a script that does not pass validation.
- A release build needs the private key. See [Builds and signing](Builds.md).
- `inspect` refuses release scripts. So does every command that changes a script.
- `check` runs nothing, so it is safe for untrusted files.
- `run` offers no hooks, because hooks come from an application. A script that declares hooks does not attach.
- Console access is on for `run`, because the user started it on purpose. This is a consequence of "only if the app enables it", with the tool as the application.
- Errors go to the error output, one per line, with their position. Expected errors never show a stack trace.
- The tool works under Native AOT, like everything Cryptex distributes.

## Today

`JavaScriptTranspiler` compiles and runs a `.js` file in one step:

```bash
dotnet run --project JavaScriptTranspiler -- script.js
```

| Exit code | Meaning |
|---:|---|
| Value of `return` in the script | The script ended in a regular way |
| 1 | Wrong arguments |
| 2 | The file cannot be read |
| 3 | Compile error |
| 4 | Runtime error |
| 5 | The value of `return` does not fit in 32 bits |

Each failure writes one line to the error output, for errors in the script in the form `file.js(line,column): message`. A script that returns 1 to 5 has the same exit code as a failure, but writes nothing there. Linux and macOS keep only the lowest 8 bits of an exit code.

## Open questions

- The name of the tool and the file extension for compiled scripts.
- Options of `run` for limits, such as memory and instruction budget.
