namespace Cryptex.Native.Tests;

public sealed class HostTest
{
    private const string ENDLESS = ".chunk main\nstart:\njmp start\nret";

    [Fact]
    public void AnotherThread_CanOnlyCancelARun()
    {
        using var host = new NativeHost();
        host.Load(ENDLESS);
        Assert.Equal(Status.NotRunning, host.Cancel());

        var result = Status.Ok;
        var thread = new Thread(() =>
        {
            // The calls below can get in between.
            while ((result = host.Run()) is Status.Busy)
                Thread.Yield();
        });
        thread.Start();
        while (host.Attach() is not Status.Busy)
            Thread.Yield();
        while (host.Cancel() is not Status.Ok)
            Thread.Yield();
        thread.Join();

        Assert.Equal(Status.RunFailed, result);
        Assert.Equal(2026, host.Error().Code);
        Assert.Equal(Status.NotRunning, host.Cancel());
    }

    [Fact]
    public void HostThatWorks_RefusesEverythingElse()
    {
        using var host = new NativeHost();
        var answers = new Status[3];
        host.Hook("A::B()", _ =>
        {
            var thread = new Thread(() => answers = [host.Run(), host.Attach(), host.Destroy()]);
            thread.Start();
            thread.Join();
            return 0;
        });
        host.Load(".hook A::B()\n.chunk main\nexec $0, A::B\nret");

        Assert.Equal(Status.Ok, host.Run());
        Assert.All(answers, answer => Assert.Equal(Status.Busy, answer));
        Assert.Equal(Status.Ok, host.Run());
    }

    [Fact]
    public void Cancelling_DoesNotReachTheNextRun()
    {
        using var host = new NativeHost();
        host.Hook("A::Stop()", _ => (int)host.Cancel());
        host.Load(".hook A::Stop()\n.chunk main\nexec $0, A::Stop\nret");
        Assert.Equal(Status.RunFailed, host.Run());

        host.Load(".chunk main\nexit 3\nret");
        Assert.Equal(Status.Ok, host.Run());
        Assert.Equal(3, host.ExitCode());
    }

    [Fact]
    public async Task ManyThreadsAtOnce_GetOnlyExpectedAnswers()
    {
        for (var round = 0; round < 200; round++)
        {
            var host = new NativeHost();
            host.Load(".chunk main\nload $0, 3\nret");
            using var start = new Barrier(4);
            var tasks = Enumerable.Range(0, 4).Select(number => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait();
                return Enumerable.Range(0, 20)
                    .Select(i => number == 0 && i == 10 ? host.Destroy() : number == 1 ? host.Cancel() : host.Run())
                    .ToArray();
            }, TaskCreationOptions.LongRunning)).ToArray();

            Assert.All((await Task.WhenAll(tasks)).SelectMany(x => x), status => Assert.True(
                status is Status.Ok or Status.Busy or Status.InvalidHandle or Status.NotRunning or Status.RunFailed));
            host.Dispose();
            Assert.Equal(Status.InvalidHandle, host.Run());
        }
    }

    [Fact]
    public void Hook_CanUseAnotherHost()
    {
        using var inner = new NativeHost();
        inner.Load(".chunk main\nexit 3\nret");
        using var outer = new NativeHost();
        outer.Hook("A::B() -> int", call => (int)inner.Run() + (int)CallFunctions.SetInteger(call, inner.ExitCode()));
        outer.KeepResult();
        outer.Load(".hook A::B() -> int\n.hook Test::Result(int)\n.chunk main\nexec $0, A::B\narg $0\nexec $1, Test::Result\nret");

        Assert.Equal(Status.Ok, outer.Run());
        Assert.Equal(3, outer.Result);
    }

    [Fact]
    public void FunctionsAndHeader_Agree()
    {
        var header = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "cryptex.h"));
        var declared = System.Text.RegularExpressions.Regex.Matches(header, @"CRYPTEX_CALL (cryptex_\w+)\(").Select(m => m.Groups[1].Value);
        var exported = typeof(Exports).GetMethods()
            .Select(method => method.GetCustomAttributesData()
                .FirstOrDefault(data => data.AttributeType == typeof(System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute))
                ?.NamedArguments.First(argument => argument.MemberName == "EntryPoint").TypedValue.Value)
            .OfType<string>();
        Assert.Equal(declared.Order(), exported.Order());

        foreach (var status in Enum.GetValues<Status>())
        {
            var name = System.Text.RegularExpressions.Regex.Replace(status.ToString(), "(?<=[a-z])[A-Z]", "_$0").ToUpperInvariant();
            Assert.Matches($@"CRYPTEX_{name} = {(int)status}\b", header);
        }
    }
}
