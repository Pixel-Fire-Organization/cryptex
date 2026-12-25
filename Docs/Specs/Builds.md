# Builds and signing

Debug scripts are for development, release scripts for distribution. Design section 8.2. [Built], except the parts of the [command line](CommandLine.md).

## The two builds

| | Debug | Release |
|---|---|---|
| Names and source positions | Included | Left out |
| `inspect` in the CLI [Planned] | Allowed | Refused |
| Changes with the CLI [Planned] | Allowed | Refused |
| Signature | Optional | Required |
| Accepted by the loader | Only if the host allows it | If a key of the host fits |

`Script.BuildType` tells which kind of file a script came from.

## Why a flag is not enough

Anyone can edit the bytes of a file, including the byte that says "release". The build type alone is therefore only a hint for honest tools. A signature makes a change **noticeable**: the host refuses the file.

A signature does not hide anything. The contents of a release script can still be read with other tools. Do not store secrets in scripts.

## Signing

The algorithm is ECDSA with the curve P-256 and SHA-256. Keys on another curve are refused.

1. The publisher creates a key pair and keeps the private key.
2. The release build signs the file with the private key.
3. The application ships with the public key.
4. The loader verifies the signature before it reads the contents. If it does not fit, nothing loads.

```csharp
// The publisher. Any ECDsa object works, also one whose key stays in a key store.
using var privateKey = ECDsa.Create();
privateKey.ImportFromPem(File.ReadAllText("private.pem"));
ScriptLoader.SaveRelease(script, "game.script", privateKey);
byte[] publicKey = privateKey.ExportSubjectPublicKeyInfo();

// The application.
var options = new ScriptLoadOptions { PublicKeys = [ScriptPublicKey.Import(publicKey)] };
Script? loaded = ScriptLoader.LoadAndValidate("game.script", out var result, options);
```

```mermaid
flowchart TD
    A["Load file"] --> B{"Header says release?"}
    B -- "yes" --> C{"Signature valid for one of the host's keys?"}
    C -- "yes" --> D["Read and validate"]
    C -- "no" --> X["Refused"]
    B -- "no" --> E{"Host accepts debug scripts?"}
    E -- "yes" --> F{"Signed?"}
    F -- "no" --> D
    F -- "yes" --> C
    E -- "no" --> X
```

### Debug files are refused by default

Signing would be weak without this. Debug scripts may be unsigned. If a host accepts both builds, an attacker changes a release file, marks it as debug and removes the signature. A host allows debug files with `ScriptLoadOptions.AllowDebugScripts`, which is meant for development. Scripts that are compiled in memory are not affected.

### Replacing a key

The host may give several public keys, and one that fits is enough. To replace a key, ship the application with the old and the new one until all scripts are signed with the new one. Then remove the old one.

A key that became known to others has to be removed at once, because it signs anything.

## What the signature covers

Everything except the signature itself: the whole header and the content. See [Binary format](BinaryFormat.md).

## What a release build leaves out

| Data | Where a debug file has it |
|---|---|
| Script name | Debug data |
| Chunk names | Debug data, a table of indexes and names |
| Source positions, label names, variable names | Debug data, for each chunk |

Names and signatures of [hooks](Hooks.md) will stay in both builds, because attaching compares them.

Chunks are found by their **index** in both builds, so the VM never needs a name. The table in a debug file only serves to restore the functions of the source. In a release script `ExecuteChunk("main")` returns `false`. Use `ExecuteChunk(index)`.
