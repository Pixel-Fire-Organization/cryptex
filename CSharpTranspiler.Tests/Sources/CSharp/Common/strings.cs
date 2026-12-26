string text = "ab" + "cd";
Console.WriteLine(text);
Console.WriteLine(text.Length);
Console.WriteLine(text[1]);
if (string.CompareOrdinal("abc", "abd") < 0) Console.WriteLine("less");
if (text[0] == 'a') Console.WriteLine("equal");
