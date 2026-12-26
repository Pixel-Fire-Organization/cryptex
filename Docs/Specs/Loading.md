# Loading

`ScriptLoader` reads and saves scripts. Design sections 4 and 8. [Built]

## Reading

| Method | Returns `null` when | Tells why |
|---|---|:---:|
| `Load(byte[])`, `Load(string path)` | The data cannot be read, or validation fails | no |
| `LoadAndValidate(byte[], out result)`, `LoadAndValidate(string path, out result)` | Same | yes |

Use `LoadAndValidate`. `Load` gives no reason for a failure. All four take the `ExecutorLimits` of the executor as an optional last argument.

Steps:

1. A missing file or an empty path gives `null` and the code `CouldNotLoad`.
2. More bytes than `ExecutorLimits.MaxFileSize` (16 MiB by default) give `FileTooLarge`. A file is not read at all then.
3. The first serializer that recognises the data reads it.
4. If that fails, the result has the code `CouldNotLoad` and says why.
5. The [validator](Validation.md) checks the script. Any error gives `null` and the list of errors.

A loaded script has therefore always passed validation.

```csharp
Script? script = ScriptLoader.LoadAndValidate("game.script", out var result);
if (script is null)
    foreach (var error in result.Errors)
        Console.Error.WriteLine($"{error.Code} in '{error.ChunkName}' at {error.InstructionIndex}: {error.Message}");
```

## Saving

| Method | Effect |
|---|---|
| `Save(script)` | Returns the bytes in the [binary format](BinaryFormat.md) |
| `Save(script, path)` | Writes them to a file, replacing an existing one |

Saving does not validate. File errors, such as a missing folder, reach the caller as .NET exceptions.

## Untrusted files

A script file may come from anyone, so the loader is the first gate of the [sandbox](Sandbox.md).

- Whatever the bytes are, the loader returns `null` and a result. It never throws because of the file's **content**. [Built], and tested with random bytes, truncated files and changed bytes.
- [Planned]: it verifies the signature of a release file. [Suggested]: it does so before it reads the content.
- [Proposed]: it uses a patched MessagePack.
- [Suggested]: it rejects another major version from the header alone.

## Current implementation

As of `d52e7f4`:

- Two serializers exist, chosen by the first byte: `{` means JSON, everything else binary. JSON is to be removed [Planned], and with it the `ScriptFormat` parameter of `Save`.
- When reading fails, the .NET exception also goes to `PrintingDelegates.WriteException`.
