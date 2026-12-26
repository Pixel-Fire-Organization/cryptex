# Loading

`ScriptLoader` reads and saves scripts. Design sections 4 and 8. [Built]

## Reading

| Method | Returns `null` when | Tells why |
|---|---|:---:|
| `Load(byte[])`, `Load(string path)` | The data cannot be read, or validation fails | no |
| `LoadAndValidate(byte[], out result)`, `LoadAndValidate(string path, out result)` | Same | yes |

Use `LoadAndValidate`. `Load` gives no reason for a failure. All four take `ScriptLoadOptions` as an optional last argument:

| Option | Meaning | Default |
|---|---|---|
| `PublicKeys` | A signed file is accepted if one of these keys fits | None |
| `AllowDebugScripts` | Also accept debug files, which may be unsigned | `false` |
| `Limits` | The `ExecutorLimits` of the executor that will run the script | The default limits |

**Without options nothing loads**, because the loader knows no key. See [Builds and signing](Builds.md).

Steps:

1. A missing file or an empty path gives `null` and the code `CouldNotLoad`.
2. More bytes than `ExecutorLimits.MaxFileSize` (16 MiB by default) give `FileTooLarge`. A file is not read at all then.
3. The header of the [binary format](BinaryFormat.md) is checked. An incompatible version gives `IncompatibleVersion`.
4. A debug file gives `DebugNotAllowed` unless the host allows it. A missing or wrong signature gives `InvalidSignature`.
5. Only then the content is read. Damaged data gives `CouldNotLoad`, and the message says why.
6. The [validator](Validation.md) checks the script. Any error gives `null` and the list of errors.

A loaded script has therefore always passed validation.

```csharp
Script? script = ScriptLoader.LoadAndValidate("game.script", out var result, options);
if (script is null)
    foreach (var error in result.Errors)
        Console.Error.WriteLine($"{error.Code} in '{error.ChunkName}' at {error.InstructionIndex}: {error.Message}");
```

## Saving

| Method | Effect |
|---|---|
| `Save(script)` | Returns the bytes of a debug file in the [binary format](BinaryFormat.md) |
| `SaveRelease(script, privateKey)` | Returns the bytes of a signed release file without names |
| `Save(script, path)`, `SaveRelease(script, path, privateKey)` | Write them to a file, replacing an existing one |

`Save` takes a private key too, because debug files may be signed.

Saving does not validate. File errors, such as a missing folder, reach the caller as .NET exceptions.

## Untrusted files

A script file may come from anyone, so the loader is the first gate of the [sandbox](Sandbox.md).

- Whatever the bytes are, the loader returns `null` and a result. It never throws because of the file's **content**. [Built], and tested with random bytes, truncated files and changed bytes.
- It verifies the signature before it reads the content. [Built]
- It refuses an unknown format version and an incompatible VM version from the header alone. [Built]

## Current implementation

As of `d52e7f4`:

- When reading fails, the .NET exception also goes to `PrintingDelegates.WriteException`.
