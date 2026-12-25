using Acornima.Ast;
using JavaScriptTranspiler.Exceptions;

namespace JavaScriptTranspiler.Tests;

[Trait("Category", "Stress")]
public class TranspilerStressTests
{
    [Theory]
    [InlineData("Files/allEcma2022.js")]
    [InlineData("Files/functionEcma2022.js")]
    public void Transpile_ValidScripts_ReturnsPopulatedProgramNode(string fileName)
    {
        string fileContents = File.ReadAllText(fileName);
        
        var program = Transpiler.Parse(fileContents);
        
        Assert.Equal(NodeType.Program, program.Type);
        Assert.NotEmpty(program.Body);
    }

    [Fact]
    public void Transpile_AllScript_ContainsSpecificNodes()
    {
        string fileContents = File.ReadAllText("Files/allEcma2022.js");
        var program = Transpiler.Parse(fileContents);
        
        var hasClass = program.Body.Any(n => n is ClassDeclaration);
        Assert.True(hasClass, "The transpiler failed to identify the ClassDeclaration in the stress test.");
        
        var hasTry = program.Body.Any(n => n is TryStatement);
        Assert.True(hasTry, "The transpiler failed to identify the TryStatement.");
    }

    [Fact]
    public void Transpile_FunctionScript_VerifyComplexParameters()
    {
        string fileContents = File.ReadAllText("Files/functionEcma2022.js");
        var program = Transpiler.Parse(fileContents);
        
        var returnStmt = program.Body.OfType<ReturnStatement>().FirstOrDefault();
        Assert.NotNull(returnStmt);
        
        var funcExpr = returnStmt.Argument as FunctionExpression;
        Assert.NotNull(funcExpr);
        Assert.Equal("masterFunction", funcExpr.Id?.Name);
        
        Assert.IsType<ObjectPattern>(funcExpr.Params[0]);
    }

    [Fact]
    public void Transpile_InvalidSyntax_ThrowsException()
    {
        var error = Assert.Throws<JavaScriptASTParseException>(() => Transpiler.Parse("let b = 1;\nvar a = ;"));

        Assert.Equal((2, 9), (error.Line, error.Column));
        Assert.StartsWith("(2,9): ", error.Message);
    }

    [Theory]
    [InlineData('(')]
    [InlineData('{')]
    [InlineData('[')]
    public void DeeplyNestedCode_IsRefusedWithAPosition(char open)
    {
        var error = Assert.Throws<JavaScriptASTParseException>(() => Transpiler.Parse(new string(open, 500_000)));

        Assert.Equal(1, error.Line);
        Assert.True(error.Column > 1);
    }
}
