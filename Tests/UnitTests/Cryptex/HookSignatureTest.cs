using Cryptex.VM.Hooks;

namespace Cryptex.Test;

public sealed class HookSignatureTest
{
    [Theory]
    [InlineData("Player::Heal(int) -> int", "Player::Heal(int) -> int")]
    [InlineData("  Log::Write ( string )  ", "Log::Write(string)")]
    [InlineData("A::B()->float", "A::B() -> float")]
    [InlineData("_a1::b_2(int,float , string) -> string", "_a1::b_2(int, float, string) -> string")]
    public void Text_IsNormalized(string text, string expected)
    {
        var signature = HookSignature.Parse(text);

        Assert.Equal(expected, signature.ToString());
        Assert.Equal(signature, HookSignature.Parse(expected));
        Assert.Equal(signature.GetHashCode(), HookSignature.Parse(expected).GetHashCode());
        Assert.Equal(signature, new HookSignature(signature.Name, signature.Parameters, signature.Result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Player::Heal")]
    [InlineData("Heal(int)")]
    [InlineData("::Heal(int)")]
    [InlineData("Player::(int)")]
    [InlineData("A::B::C(int)")]
    [InlineData("1a::b()")]
    [InlineData("a b::c()")]
    [InlineData("a::b)(")]
    [InlineData("a::b(int")]
    [InlineData("a::b(int,)")]
    [InlineData("a::b(,)")]
    [InlineData("a::b(Int)")]
    [InlineData("a::b(object)")]
    [InlineData("a::b() ->")]
    [InlineData("a::b() -> void")]
    [InlineData("a::b(int[])")]
    [InlineData("a::b() int")]
    [InlineData("a::b() -> int -> int")]
    [InlineData("a::b(int)(int)")]
    public void OtherText_IsRefused(string? text)
    {
        Assert.False(HookSignature.TryParse(text, out _));
        Assert.Throws<FormatException>(() => HookSignature.Parse(text!));
    }

    [Theory]
    [InlineData("A::b(int)")]
    [InlineData("a::B(int)")]
    [InlineData("a::b(float)")]
    [InlineData("a::b(int, int)")]
    [InlineData("a::b()")]
    [InlineData("a::b(int) -> int")]
    public void EveryPart_Matters(string other) => Assert.NotEqual(HookSignature.Parse("a::b(int)"), HookSignature.Parse(other));

    [Fact]
    public void Constructor_RefusesWhatHasNoText()
    {
        Assert.Throws<ArgumentException>(() => new HookSignature("a", []));
        Assert.Throws<ArgumentException>(() => new HookSignature("a::b", [VMValueKind.Undefined]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HookSignature("a::b", [], (VMValueKind)200));
    }
}
