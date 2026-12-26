int x = 1;
Console.WriteLine(Add(2, 3));
Console.WriteLine(Square(Square(3)));
Greet();
Change();
Console.WriteLine(x);

int Add(int a, int b)
{
    return a + b;
}

static int Square(int n) => n * n;

void Greet() => Console.WriteLine("hello");

static void Change()
{
    int x = 5;
    x++;
}
