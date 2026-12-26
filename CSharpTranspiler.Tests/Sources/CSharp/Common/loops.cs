int total = 0;
for (int i = 0; i < 10; i++)
{
    if (i == 2) continue;
    if (i == 6) break;
    total += i;
}
Console.WriteLine(total);

int n = 1;
while (n < 100) n *= 2;
Console.WriteLine(n);

int pairs = 0;
int row = 0;
do
{
    for (int column = 0; column < 4; column++) pairs++;
    row++;
} while (row < 3);
Console.WriteLine(pairs);
