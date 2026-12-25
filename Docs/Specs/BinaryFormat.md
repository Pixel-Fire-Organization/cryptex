# Binary format

The bytes of a script file. Design section 8.1. Binary is the only format in which scripts are distributed.

## Layout [Built]

| Offset | Size | Field | Content |
|---:|---:|---|---|
| 0 | 4 | Magic | The letters `CRXB`: `43 52 58 42` |
| 4 | 2 | Format version | 1 |
| 6 | 4 | VM version, major | 1 |
| 10 | 2 | VM version, minor | 0 |
| 12 | 1 | Build type | 0 debug, 1 release |
| 13 | 1 | Reserved | 0 |
| 14 | 4 | Signature length *n* | 64, or 0 in an unsigned debug file |
| 18 | *n* | Signature | Two numbers of 32 bytes, *r* and *s*, with the highest byte first |
| 18 + *n* | rest | Content | One [MessagePack](https://msgpack.org) object, the envelope |

All header numbers are little-endian. The first 18 bytes decide whether the file is read at all:

- A file without `CRXB` or with another format version is refused, whatever follows. This includes all files from before format version 1. They have to be compiled again.
- The format version changes when this layout or the envelope changes in a way that older loaders would misread.
- The build type and the signature decide next. See [Builds and signing](Builds.md).
- A reserved byte that is not 0 is refused, so that it can get a meaning later.

Bytes after the envelope and constants of an unknown kind make the file unreadable. A file may have at most 16 MiB, unless the host sets `ExecutorLimits.MaxFileSize`.

### Envelope

All objects are MessagePack **maps with property names as keys**. `ScriptMessagePack` writes and reads each field itself. Unknown keys are skipped.

| Object | Keys |
|---|---|
| Envelope | `Script`, `Constants`, `Debug` (only in debug files) |
| Script | `EntryPoint` (int, the index of a chunk), `Hooks` (array of [signatures](Hooks.md) as text, left out if there are none), `Chunks` (array) |
| Chunk | `Instructions` (array) |
| Instruction | `Code` (int, the [opcode number](../OpCodes/OpCodes.md)), `Args` (array) |
| Operand | `Value` (int), `Type` (int, see [Script model](ScriptModel.md)) |
| Constant | `Kind` (int, see [Values](Values.md)), `Value` (string) |
| Debug | `ScriptName` (string), `Chunks` (array of chunk names) |
| Chunk name | `Index` (int), `Name` (string), `Positions`, `Labels`, `Variables` (arrays) |
| Position | `Instruction`, `Line`, `Column` (int) |
| Label, variable | `Number` (int, an instruction index or a slot), `Name` (string) |

A constant is stored as text whatever its kind: `"5"`, `"1.50"`, `"x"`. Numbers use the invariant culture. They are parsed once, while loading. Storing floats as text keeps their scale.

### Example

A script named `demo` with one instruction, `load $0, 5`, and three constants takes 241 bytes as a debug file, and 226 as a release file, of which 64 are the signature. After the header the content of the debug file, shown as JSON, is:

```json
{
  "Script": {
    "EntryPoint": 0,
    "Chunks": [
      {
        "Instructions": [
          { "Code": 42, "Args": [ { "Value": 0, "Type": 2 }, { "Value": 0, "Type": 1 } ] }
        ]
      }
    ]
  },
  "Constants": [
    { "Kind": 1, "Value": "5" },
    { "Kind": 2, "Value": "1.50" },
    { "Kind": 3, "Value": "x" }
  ],
  "Debug": {
    "ScriptName": "demo",
    "Chunks": [ { "Index": 0, "Name": "main", "Positions": [], "Labels": [], "Variables": [] } ]
  }
}
```

## Numbers that must stay stable

Opcode numbers, operand types and value kinds are written as plain numbers. Changing one silently changes the meaning of every saved script, so each has an explicit number in the code and `StoredNumbersTest` fixes them all. Within a major version, new opcodes are added only at the end. [Built]

## Signature [Built]

The signature covers the 18 bytes of the header, with the signature length already set, followed directly by the content. If it did not, someone could change a release file's build type without breaking the signature.
