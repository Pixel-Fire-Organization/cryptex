using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using Perfolizer.Horology;

// CI measures everything twice, for two versions, so each benchmark gets less time there. It measures again whatever
// looks slower. See .github/scripts/compare-benchmarks.py.
var job = Environment.GetEnvironmentVariable("CI") == "true"
    ? Job.Default.WithIterationTime(TimeInterval.FromMilliseconds(100)).WithWarmupCount(3).WithIterationCount(10)
    : Job.Default.WithMaxRelativeError(0.10);

BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, ManualConfig.Create(DefaultConfig.Instance).AddJob(job));
