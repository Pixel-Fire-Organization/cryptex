# Testing

Tests, benchmarks and automation. Design section 14.4. [Built]

## Tests

| Project | Tests | Covers |
|---|---:|---|
| `Cryptex.Test` | 254 | Every built instruction except `term` (`mod` only in a stress test), memory, executor, loader, serializers, validator, stress |
| `JavaScriptTranspiler.Tests` | 65 | Expressions, conditions, loops, scope, rejected code, positions, stress |

All pass on `d52e7f4`.

```bash
dotnet test --configuration Release
dotnet test --configuration Release --filter "Category=Stress"
```

### What an instruction needs

The design requires point 2. The rest follows the contributor rules, except point 5, which is [Suggested]. One test class per instruction or family, with tests for:

1. The normal result.
2. **Each check that can fail**, one test per check. The design calls an instruction complete only with these.
3. Too few, too many and no operands, and wrong operand types.
4. The edges of its values: zero, negative, very large.
5. That a rejected instruction changed nothing.

Build test scripts with the helpers in `Args` (`Mem`, `Const`, `Label`, `Build`).

### Missing tests

Existing defects passed all tests, which shows what is not covered:

| Test | Would find |
|---|---|
| Run instruction tests through the validator too | `shl` and `shr` that only work without validation (A3) |
| An entry point that is not `main` | G4 |
| Float overflow, huge shifts | G2 |
| Random bytes and damaged files into the loader | G7 |
| The transpiler as an AOT build | A4 |

The numbers refer to [Design](Design.md), appendix A, and [Implementation gaps](ImplementationGaps.md).

### Stress tests

In `Cryptex.Test` they are marked with the category `Stress`. `TranspilerStressTests` has no such mark, so the filter above skips it. They use very large integers, loops with 10,000 rounds and extreme bit patterns.

## Benchmarks

`Cryptex.Benchmarks` uses BenchmarkDotNet and has a benchmark for each math, bitwise, comparison, jump and memory instruction, and for `nop` and `exit`. There is none for `geterror`, `crash`, `term` and the console and random instructions.

```bash
dotnet run --project Cryptex.Benchmarks --configuration Release -- --filter "*"
```

Each benchmark includes creating an executor and running a short script, so the numbers compare versions rather than give the cost of one instruction.

## Automation

| Workflow | Starts | Does |
|---|---|---|
| `dotnet-build.yml` | Every push | Restore, build, all tests |
| `inspect-code.yml` | Every push | ReSharper on the `Cryptex` project, results in GitHub's security tab |
| `stress-and-benchmark.yml` | Every push, or by hand | Stress tests, benchmarks, comparison with the stored baseline |
| `publish-cryptex-lib.yml` | By hand | See [AOT and distribution](Distribution.md) |

### The benchmark comparison does not guard anything yet

- `baseline.json` is empty, so the comparison is skipped. Start the workflow by hand with `update_baseline` to fill it.
- On CI the benchmarks run as a "dry" job, which measures each once. One measurement can vary by far more than the 10 % that the comparison allows, so with a filled baseline it would fail at random.
- The comparison also fails when a benchmark gets 10 % **faster**.

## Planned

- CI publishes an AOT build, **runs** it, and fails on AOT and trim warnings.
- Tests for the versioning rule, signatures, limits and hooks, together with those features.
