// C# does not allow the same name in a block inside of another one, so the blocks are side by side.
{
    int x = 2;
    Console.WriteLine(x);
    {
        int y = x + 1;
        Console.WriteLine(y);
    }
}
{
    int x = 1;
    Console.WriteLine(x);
}
