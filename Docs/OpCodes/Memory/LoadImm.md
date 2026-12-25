# LoadImm

`loadimm` is not an instruction. Loading a constant is the second form of [`load`](Load.md):

```asm
load $0, 1       ; $0 = 1
```

Earlier versions of this documentation listed `loadImm $A, X` as a separate opcode. The `OpCodes` enum has no such member. This page stays so that old links keep working.
