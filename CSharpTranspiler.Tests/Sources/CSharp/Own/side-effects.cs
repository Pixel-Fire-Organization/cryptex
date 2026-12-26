// Everything is evaluated once, from left to right.
int x = 3;
int y = x++ + x++ * --x;
Console.WriteLine(y);
x = x++;
Console.WriteLine(x);
int i = 0;
int[] a = [10, 20, 30];
a[i++] += 5;
Console.WriteLine(a[0] + " " + i);
Console.WriteLine(a[1]++ + " " + a[1]);
a[i] = a[i + 1] = 9;
Console.WriteLine($"{a[0]} {a[1]} {a[2]}");
Console.WriteLine(Log("a", false) & Log("b", true));
Console.WriteLine(Log("c", true) || Log("d", true));
Console.WriteLine(Subtract(Subtract(10, Subtract(5, 1)), Subtract(2, Subtract(1, 7))));

static bool Log(string text, bool result)
{
    Console.WriteLine(text);
    return result;
}

static int Subtract(int a, int b) => a - b;
