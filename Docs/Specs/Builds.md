# Builds and signing

Debug scripts are for development, release scripts for distribution. Design section 8.2. [Planned]: nothing on this page is built.

## The two builds

| | Debug | Release |
|---|---|---|
| Names and source positions | Included | Left out |
| `inspect` in the CLI | Allowed | Refused |
| Changes with the CLI | Allowed | Refused |
| Signature | Optional | Required |

## Why a flag is not enough

Anyone can edit the bytes of a file, including the byte that says "release". The build type alone is therefore only a hint for honest tools. A signature makes a change **noticeable**: the host refuses the file.

A signature does not hide anything. The contents of a release script can still be read with other tools. Do not store secrets in scripts.

## Signing

1. The publisher creates a key pair and keeps the private key.
2. The release build signs the file with the private key.
3. The application ships with the public key.
4. The loader verifies the signature. If it does not fit, nothing loads. [Suggested]: it does this before it reads the contents.

The algorithm is [Proposed]: ECDSA, which is built into .NET.

```mermaid
flowchart TD
    A["Load file"] --> B{"Header says release?"}
    B -- "yes" --> C{"Signature valid for the host's key?"}
    C -- "yes" --> D["Read and validate"]
    C -- "no" --> X["Refused"]
    B -- "no" --> E{"Host accepts debug scripts?"}
    E -- "yes" --> D
    E -- "no" --> X
```

### The debug question

The second check in the diagram is **not in the design**, but signing is weak without it. Debug scripts may be unsigned. If a host accepts both builds, an attacker changes a release file, marks it as debug and removes the signature. [Suggested]: a host can refuse debug scripts, and does so by default.

## What the signature covers

[Suggested]: everything except the signature itself: format version, VM version, build type, code, constants and declared hooks. See [Binary format](BinaryFormat.md).

## What a release build leaves out

| Data | Needed at run time |
|---|---|
| Script name | No, but messages use it |
| Chunk names | Today yes: the entry point and `ExecuteChunk` find chunks by name |
| Label names, source positions, variable names | No |
| Names and signatures of hooks | Yes, attaching compares them |

Leaving out chunk names needs another way to refer to chunks, such as their index.

## Open questions

- Which curve and hash? How is the key passed to the loader?
- How does a publisher replace a key? A key number in the header would allow several.
- Does a host set "refuse debug scripts" itself, or is that the default?
