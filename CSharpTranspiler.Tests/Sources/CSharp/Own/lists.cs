var numbers = new List<int>();
List<int> same = numbers;
for (int i = 0; i < 40; i++) numbers.Add(i * i);
Console.WriteLine(same.Count);
Console.WriteLine(same[39]);
numbers.RemoveAt(0);
numbers.RemoveAt(same.Count - 1);
Console.WriteLine(same.Count + " " + same[0] + " " + same[37]);

List<List<string>> table = [["a", "b"], [], new() { "c" }];
table[1].Add("x");
string text = "";
foreach (var row in table)
{
    foreach (string cell in row) text += cell;
    text += ";";
}
Console.WriteLine(text);

int[] zeros = new int[3];
zeros[1]++;
foreach (int zero in zeros) Console.WriteLine(zero);
bool[] flags = new bool[2];
Console.WriteLine(flags[1]);
decimal[][] nested = [[1, 2.5m], new decimal[1]];
Console.WriteLine(nested[0][0] + nested[0][1] + nested[1][0]);

// Leaving the loop right after a change is allowed.
foreach (int number in numbers)
{
    numbers.Add(number);
    break;
}
Console.WriteLine(numbers.Count);
