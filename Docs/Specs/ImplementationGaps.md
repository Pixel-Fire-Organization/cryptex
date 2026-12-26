# Implementation gaps

Where the code at `d52e7f4` differs from the design, or has a problem the design does not mention. Found while these specs were written, by reading the code and running small scripts against it.

[Design](Design.md) lists known defects (appendix A) and the large planned changes (appendix B). They are not repeated here. The entries below are **G1 to G16**; fixed ones are removed, and the numbers are not reused.

When an entry is fixed, delete it here and remove the note from the page that links to it.

## Summary

| # | Gap | Effect |
|---|---|---|
| G16 | Release files cannot be used | Wrong name, no exports |

## Tools

### G16: release files

The publish workflow names the native libraries `MyLibrary-<platform>`. They export no functions.
