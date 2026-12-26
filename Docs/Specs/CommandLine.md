# Command line

The tool `cryptex` works with scripts without writing an application. Design section 14.4. [Built]

```bash
cryptex compile heal.casm          # writes heal.crx
cryptex check heal.crx
cryptex run heal.crx -p:MaxInstructions=1000000
cryptex inspect heal.crx
```

From the sources: `dotnet run --project CLI/Cryptex.Cli -- run heal.crx`. A native program is made with `dotnet publish CLI/Cryptex.Cli -c Release -r <rid>`.

## Commands

| Command | Does |
|---|---|
| `compile` | Turns a source file into a script file, debug or release |
| `check` | Checks a script or source file, prints all errors and warnings, runs nothing |
| `run` | Checks and runs a script or source file |
| `inspect` | Prints a **debug** script as [text assembly](Assembly.md) |

| Extension | File |
|---|---|
| `.casm` | [Text assembly](Assembly.md) |
| `.cs` | C#, see [C#](CSharp.md) |
| `.js` | JavaScript, see [Transpilers](Transpiler.md) |
| `.lua` | Lua 5.4, see [Lua](Lua.md) |
| `.py` | Python 3, see [Python](Python.md) |
| `.crx` | Compiled script. `check`, `run` and `inspect` treat every extension that is not a source extension this way. |

- `compile` never writes a script that does not pass [validation](Validation.md).
- `run` offers no [hooks](Hooks.md), because they come from an application. A script that declares hooks can be checked, but not run.
- `run` lets the script use the console, because the user started it on purpose.
- No command changes a script file.

## Options

| Option | Commands | Meaning |
|---|---|---|
| `-o <file>` | `compile`, `inspect` | Where to write. `compile` otherwise uses the name of the source file with `.crx`, `inspect` the console. |
| `--release` with `--key <file>` | `compile` | A release build, signed with this private key |
| `--public-key <file>` | `check`, `run`, `inspect` | A key that may have signed the script. Can be given several times. |
| `-p:<Name>=<value>` | all | Sets a limit. Can be given several times. |
| `--limits <file>` | all | Reads limits from a file. `-p` wins over it. |
| `--log <file>` | all | Also appends all errors to a file, except wrong arguments |

`cryptex --help` prints the options, `cryptex --version` the VM version.

### Keys

Keys are PEM files, see [Builds and signing](Builds.md). With OpenSSL:

```bash
openssl ecparam -name prime256v1 -genkey -noout -out private.pem
openssl ec -in private.pem -pubout -out public.pem
```

A private key with a password is not supported.

- Without `--public-key`, `check` and `run` accept debug scripts only.
- With `--public-key`, they accept signed release scripts only. Otherwise anyone could change a release script and pass it on as a debug script.
- `inspect` always refuses release scripts.

### Limits

The names are those of `ExecutorLimits`, in any case: `HighestSlot`, `MaxFileSize`, `MaxMemory`, `MaxIntegerSize`, `MaxCallDepth`, `MaxCallArguments`, `MaxInstructions` and `MaxWaitTime` in seconds. Sizes are in bytes. A limit that is not set has the default of the library, so `run` has no instruction limit. See [Sandbox](Sandbox.md).

A limits file has one setting on each line:

```text
# Lines that start with # are comments.
MaxInstructions=1000000
MaxWaitTime=0.5
```

## Errors and exit codes

Errors go to the error output, one per line, in the form `file(line,column): message`. The position is missing if there is none, as in release scripts.

| Exit code | Meaning |
|---:|---|
| Exit code of the script | `run`: the script ended in a regular way |
| 0 | The other commands: success |
| 1 | Wrong arguments |
| 2 | A file cannot be read or written |
| 3 | The source has errors, or the script was refused |
| 4 | Runtime error |
| 5 | The exit code of the script does not fit in 32 bits |

The exit code of a script is passed on unchanged. A script that returns 1 to 5 therefore has the same exit code as a failure, but the tool writes nothing to the error output or the log. Linux and macOS keep only the lowest 8 bits of an exit code.

`JavaScriptTranspiler` is a program too. It runs one `.js` file and uses the same exit codes.
