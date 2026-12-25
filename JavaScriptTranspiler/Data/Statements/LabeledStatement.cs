using System.Text.Json.Serialization;
using JavaScriptTranspiler.Data.Expressions;

namespace JavaScriptTranspiler.Data.Statements;

public class LabeledStatement : IStatement
{
    public string Type => "LabeledStatement";
    public int Start { get; set; }
    public int End { get; set; }

    [JsonPropertyName("label")]
    public Identifier Label { get; set; }

    [JsonPropertyName("body")]
    public IStatement Body { get; set; }
}