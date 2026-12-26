using Xunit;

namespace Cryptex.TranspilerTesting;

/// <summary>The tests that every source language has to pass. A test project derives an empty class from this one.</summary>
public abstract class FrontEndTest<TFrontEnd> where TFrontEnd : IFrontEnd
{
    public static TheoryData<string> CommonScenarios() => new(Scenarios.SupportedNames<TFrontEnd>());

    public static TheoryData<string, string> RejectedCases()
    {
        var data = new TheoryData<string, string>();
        foreach (var (error, source) in Scenarios.RejectedCases<TFrontEnd>())
            data.Add(error, source);
        return data;
    }

    [Fact]
    public void EveryCommonScenario_ExistsOrIsDeclaredUnsupported() => Assert.Empty(Scenarios.FindProblems<TFrontEnd>());

    [Theory]
    [MemberData(nameof(CommonScenarios))]
    public void CommonScenario_GivesTheSameResultInEveryLanguage(string name) => Assert.Empty(Scenarios.RunCommon<TFrontEnd>(name));

    // No theory, because xUnit fails one without data, and a language may have none.
    [Fact]
    public void OwnScenarios_GiveTheirResults()
        => Assert.All(Scenarios.OwnNames<TFrontEnd>(), name => Assert.Empty(Scenarios.RunOwn<TFrontEnd>(name)));

    [Theory]
    [MemberData(nameof(RejectedCases))]
    public void RejectedCode_NamesTheProblemAndItsPlace(string error, string source)
        => Assert.Equal(error, Assert.ThrowsAny<Exception>(() => TFrontEnd.Compile(source)).Message);
}
