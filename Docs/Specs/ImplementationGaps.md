# Implementation gaps

Where the code at `d52e7f4` differs from the design, or has a problem the design does not mention. Found while these specs were written, by reading the code and running small scripts against it.

[Design](Design.md) lists known defects (appendix A) and the large planned changes (appendix B). They are not repeated here. The entries below are **G1 to G16**; fixed ones are removed, and the numbers are not reused.

When an entry is fixed, delete it here and remove the note from the page that links to it.

## Summary

| # | Gap | Effect |
|---|---|---|
| G1 | `read` parses a line, not a character | Differs from the design |
| G14 | The hook types do not fit the design | To be replaced |
| G16 | Release files cannot be used | Wrong name, no exports |

## Running

### G1: `read` parses a line

**Design:** `read` reads one character as an integer. **Code:** `ReadInstruction` calls `Console.ReadLine` and parses the line as an integer. The input `42` stores 42. The design has to say first whether the integer is the character's code or its digit value.

## Interfaces

### G14: hook types

`ExternalExecutor` drops results, ignores unknown names, and continues after an empty name. `ExternalRegister` is an empty static class, and the design rules out static registration. See [Hooks](Hooks.md).

## Tools

### G16: release files

The publish workflow names the native libraries `MyLibrary-<platform>`. They export no functions.
