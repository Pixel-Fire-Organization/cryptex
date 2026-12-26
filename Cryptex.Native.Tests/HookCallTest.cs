using static Cryptex.Native.Tests.CallFunctions;

namespace Cryptex.Native.Tests;

public sealed class HookCallTest : IDisposable
{
    private const int WHOLE = -1;

    private readonly NativeHost m_host = new();

    public void Dispose() => m_host.Dispose();

    /// <summary>Runs a hook with one argument, and returns the result that arrives in the script.</summary>
    private long Run(string signature, string load, NativeHost.HookBody body)
    {
        m_host.Hook(signature, body);
        m_host.KeepResult();
        m_host.Load($"""
            .hook {signature}
            .hook Test::Result(int)
            .chunk main
                {load}
                arg $0
                exec $1, A::B
                arg $1
                exec $2, Test::Result
                ret
            """);
        var status = m_host.Run();
        Assert.True(status is Status.Ok, m_host.Error().Text);
        return m_host.Result;
    }

    [Theory]
    [InlineData("int", "9223372036854775807", "9223372036854775807", 1, Status.Ok)]
    [InlineData("int", "9223372036854775808", "9223372036854775808", 1, Status.OutOfRange)]
    [InlineData("float", "-12.50", "-12.50", 2, Status.WrongKind)]
    [InlineData("float", "0.1234567890123456789012345678", "0.1234567890123456789012345678", 2, Status.WrongKind)]
    [InlineData("string", "\"gr\u00fcn \u4e2d\"", "gr\u00fcn \u4e2d", 3, Status.WrongKind)]
    [InlineData("string", "\"\"", "", 3, Status.WrongKind)]
    public void Argument_CrossesUnchanged(string type, string constant, string expected, int expectedKind, Status asInteger)
    {
        var result = Run($"A::B({type}) -> int", $"load $0, {constant}", call =>
        {
            Assert.Equal(Status.Ok, Kind(call, 0, WHOLE, out var kind));
            Assert.Equal(expectedKind, kind);
            Assert.Equal(Status.Ok, Text(call, 0, WHOLE, out var text));
            Assert.Equal(expected, text);
            Assert.Equal(asInteger, Integer(call, 0, WHOLE, out _));
            Assert.Equal(Status.WrongKind, Elements(call, 0, out _));
            Assert.Equal(Status.InvalidArgument, Text(call, -1, WHOLE, out _));
            Assert.Equal(Status.Ok, SetInteger(call, 5));
            return 0;
        });

        Assert.Equal(5, result);
    }

    [Fact]
    public void Array_IsReadByElement()
    {
        const string ARRAY = """
            arrcreate $0, 3
                load $2, 11
                arrset $2, $0, 0
                load $2, 33
                arrset $2, $0, 2
            """;
        Run("A::B(array) -> int", ARRAY, call =>
        {
            Assert.Equal(Status.Ok, Kind(call, 0, WHOLE, out var kind));
            Assert.Equal(4, kind);
            Assert.Equal(Status.Ok, Elements(call, 0, out var count));
            Assert.Equal(3, count);
            Assert.Equal(Status.Ok, Integer(call, 0, 0, out var first));
            Assert.Equal(Status.Ok, Text(call, 0, 2, out var last));
            Assert.Equal((11, "33"), (first, last));

            Assert.Equal(Status.Ok, Kind(call, 0, 1, out kind));
            Assert.Equal(0, kind);
            Assert.Equal(Status.WrongKind, Text(call, 0, 1, out _));
            Assert.Equal(Status.WrongKind, Text(call, 0, WHOLE, out _));
            Assert.Equal(Status.InvalidArgument, Integer(call, 0, 3, out _));
            Assert.Equal(Status.InvalidArgument, Integer(call, 0, -2, out _));
            Assert.Equal(Status.Ok, SetInteger(call, 0));
            return 0;
        });
    }

    [Fact]
    public void ArrayResult_ArrivesInTheScript()
    {
        m_host.Hook("A::B() -> array", call =>
        {
            Assert.Equal(Status.WrongKind, AddInteger(call, 1));
            Assert.Equal(Status.WrongKind, SetInteger(call, 1));
            Assert.Equal(Status.Ok, SetArray(call));
            Assert.Equal(Status.Ok, AddInteger(call, 4));
            Assert.Equal(Status.Ok, AddText(call, 1, "38"));
            Assert.Equal(Status.WrongKind, AddText(call, 3, "text"));
            Assert.Equal(Status.InvalidArgument, AddText(call, 1, "1.5"));
            Assert.Equal(Status.InvalidArgument, AddText(call, 4, ""));
            return 0;
        });
        m_host.KeepResult();
        m_host.Load("""
            .hook A::B() -> array
            .hook Test::Result(int)
            .chunk main
                exec $0, A::B
                arraccess $1, $0, 0
                arraccess $2, $0, 1
                add $1, $2
                arg $1
                exec $2, Test::Result
                ret
            """);

        Assert.Equal(Status.Ok, m_host.Run());
        Assert.Equal(42, m_host.Result);
    }

    [Theory]
    [InlineData("int", "123456789012345678901234567890", "123456789012345678901234567890")]
    [InlineData("float", "-1.50", "-1.50")]
    [InlineData("string", "a\0b \u00fc", "a\0b \u00fc")]
    public void TextResult_ArrivesInTheScript(string type, string result, string expected)
    {
        var seen = "";
        m_host.Hook($"A::B() -> {type}", call => (int)SetText(call, result));
        m_host.Hook($"A::C({type})", call => (int)Text(call, 0, WHOLE, out seen));
        m_host.Load($"""
            .hook A::B() -> {type}
            .hook A::C({type})
            .chunk main
                exec $0, A::B
                arg $0
                exec $1, A::C
                ret
            """);

        Assert.True(m_host.Run() is Status.Ok, m_host.Error().Text);
        Assert.Equal(expected, seen);
    }

    [Fact]
    public void WrongResult_IsRefusedAtOnce()
    {
        Run("A::B(int) -> int", "load $0, 1", call =>
        {
            Assert.Equal(Status.InvalidArgument, SetText(call, "1.5"));
            Assert.Equal(Status.InvalidArgument, SetText(call, ""));
            Assert.Equal(Status.InvalidArgument, SetText(call, [0xC3, 0x28]));
            Assert.Equal(Status.WrongKind, SetArray(call));
            Assert.Equal(Status.Ok, SetInteger(call, 1));
            return 0;
        });
    }

    [Fact]
    public void MissingResult_StopsTheScript()
    {
        m_host.Hook("A::B() -> int", _ => 0);
        m_host.Load(".hook A::B() -> int\n.chunk main\nexec $0, A::B\nret");

        Assert.Equal(Status.RunFailed, m_host.Run());
        Assert.Equal(2034, m_host.Error().Code);
    }

    [Fact]
    public void Call_IsOnlyForItsThreadAndItsTime()
    {
        ulong kept = 0;
        Run("A::B(int) -> int", "load $0, 1", call =>
        {
            kept = call;
            var other = Status.Ok;
            var thread = new Thread(() => other = SetInteger(call, 9));
            thread.Start();
            thread.Join();
            Assert.Equal(Status.Busy, other);
            Assert.Equal(Status.Ok, SetInteger(call, 1));
            return 0;
        });

        Assert.Equal(Status.InvalidHandle, SetInteger(kept, 1));
    }
}
