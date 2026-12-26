using System.Numerics;

namespace Scripts;

/// <summary>The classic form.</summary>
public static class Program
{
    private const int LIMIT = 3;
    private const string PREFIX = "n" + "=";
    private const int DOUBLE = LIMIT * 2;

    public static int Main()
    {
        Print(Sum(LIMIT));
        do
        {
            return DOUBLE;
        } while (true);
    }

    private static BigInteger Sum(int n) => n == 0 ? 0 : n + Sum(n - 1);

    private static void Print(BigInteger n)
    {
        Console.WriteLine(PREFIX + n);
    }

    // Never called, and still checked with the types that it declares.
    private static decimal Unused(List<decimal> values, long i)
    {
        while (true)
        {
            if (values.Count == 0) return i;
            return values[0];
        }
    }
}
