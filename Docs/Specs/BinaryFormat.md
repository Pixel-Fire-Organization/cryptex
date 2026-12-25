# Binary format

The bytes of a script file. Design section 8.1. Binary is the only format in which scripts are distributed.

## Layout [Built]

| Offset | Size | Content |
|---:|---:|---|
| 0 | 4 | The letters `CRXB`: `43 52 58 42` |
| 4 | rest | One [MessagePack](https://msgpack.org) object, the envelope |

There is no length field, no checksum and no format version.

### Envelope

All objects are MessagePack **maps with property names as keys**.

| Object | Keys |
|---|---|
| Envelope | `Script`, `Constants` |
| Script | `VMVersion` (int), `ScriptName` (string), `EntryPointName` (string), `Chunks` (array) |
| Chunk | `Instructions` (array), `ChunkName` (string) |
| Instruction | `Code` (int, the [opcode number](../OpCodes/OpCodes.md)), `Args` (array) |
| Operand | `Value` (int), `Type` (int, see [Script model](ScriptModel.md)) |
| Constant | `Kind` (int, see [Values](Values.md)), `Value` (string) |

A constant is stored as text whatever its kind: `"5"`, `"1.50"`, `"x"`. Numbers use the invariant culture. They are parsed once, while loading. Storing floats as text keeps their scale.

### Example

A script named `demo` with one instruction, `load $0, 5`, and three constants takes 198 bytes. After the `CRXB` header the content, shown as JSON, is:

```json
{
  "Script": {
    "VMVersion": 1,
    "ScriptName": "demo",
    "EntryPointName": "main",
    "Chunks": [
      {
        "Instructions": [
          { "Code": 42, "Args": [ { "Value": 0, "Type": 2 }, { "Value": 0, "Type": 1 } ] }
        ],
        "ChunkName": "main"
      }
    ]
  },
  "Constants": [
    { "Kind": 1, "Value": "5" },
    { "Kind": 2, "Value": "1.50" },
    { "Kind": 3, "Value": "x" }
  ]
}
```

## Numbers that must stay stable

Opcode numbers, operand types and value kinds are written as plain numbers. Changing one silently changes the meaning of every saved script. [Proposed]: every opcode gets an explicit number, and within a major version new ones are added only at the end. Today the opcode numbers are just positions in an enum.

## Header additions [Proposed]

| Field | Purpose |
|---|---|
| Format version | Lets the loader refuse a layout it does not know |
| VM version, major and minor | Lets the loader reject a script before it parses it. See [Compatibility Mode](../VM/Compatibility%20Mode.md). |
| Build type | Debug or release. See [Builds and signing](Builds.md). |
| Signature | Proves that a release file was not changed |

[Suggested]: the signature covers the other header fields as well as the content. If it did not, someone could change a release file's build type without breaking the signature.

Field sizes, order and byte order are open questions, and so is a limit on file size.

## Current implementation

As of `d52e7f4`:

- Data without `CRXB` is read as an older form: a bare Script object without constants. Such a script fails validation as soon as an instruction uses a constant.
- Bytes after the envelope are ignored ([G13](ImplementationGaps.md)).
- A constant with an unknown kind loads as `Undefined` without an error ([G12](ImplementationGaps.md)).
- MessagePack 3.1.4 has known vulnerabilities according to the build warnings, and it reads untrusted files here. The design proposes a patched version.
- `JsonScriptSerializer` still exists. It loses all constants on save. The design removes it [Planned].
