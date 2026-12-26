namespace Cryptex.Compiler;

/// <summary>How a language writes values as text.</summary>
/// <param name="Digits">The most digits of a float. The others are rounded away.</param>
/// <param name="ExponentFrom">Floats with more digits than this in front of the point get an exponent, such as <c>1e+15</c>.</param>
public sealed record TextStyle(string True, string False, string Nil, int Digits, int ExponentFrom);
