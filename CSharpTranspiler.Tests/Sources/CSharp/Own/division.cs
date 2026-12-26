// Whole numbers drop the remainder, and mixed types use the larger one.
int a = -7, b = 2;
Console.WriteLine(a / b);
Console.WriteLine(a % b);
Console.WriteLine(a / 2m);
Console.WriteLine(a / 2 * 2m);
long c = 10000000000;
Console.WriteLine(c / b);
Console.WriteLine('b' - 'a' + b);
decimal d = 1.50m;
Console.WriteLine(d * b);
Console.WriteLine(d / 0.5m);
