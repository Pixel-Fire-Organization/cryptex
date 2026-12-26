Console.WriteLine(Factorial(20));
Console.WriteLine(Fibonacci(15));

long Factorial(int n)
{
    if (n <= 1) return 1;
    return n * Factorial(n - 1);
}

int Fibonacci(int n) => n < 2 ? n : Fibonacci(n - 1) + Fibonacci(n - 2);
