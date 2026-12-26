// Numbers with a fixed size behave as in C#.
using System.Numerics;

int i = int.MaxValue;
i++;
Console.WriteLine(i);
i = int.MinValue;
Console.WriteLine(-i);
Console.WriteLine(i - 1);
int factor = 65536;
Console.WriteLine(factor * factor);
Console.WriteLine(factor * 65535);
Console.WriteLine((long)factor * factor);

long l = long.MaxValue;
Console.WriteLine(l + 1);
Console.WriteLine((int)l);
Console.WriteLine((int)(l - 5));

// Only the lowest bits of the count are used.
int count = 33;
Console.WriteLine(1 << count);
Console.WriteLine(-8 >> count);
Console.WriteLine(1L << count);
Console.WriteLine(1 << -1);

BigInteger big = long.MaxValue;
big *= big;
Console.WriteLine(big);
Console.WriteLine(big >> count);
Console.WriteLine((BigInteger)1 << 70);

int[] values = [int.MaxValue];
values[0] += 2;
Console.WriteLine(values[0]);
