print("a" 'b' """c""")
print('it\'s "quoted"', "tab\tend", "back\\slash", r"raw\n", "\x41\u00e9\101")
print("unknown \\q stays", "one \
line")
long = """two
lines"""
print(len(long), len("""a\
b"""))
name = "world"
count = 3
print(f"hello {name}, {count + 1} {{braces}} {count / 2}{None}{True}")
print(f"{name}" + f"" + f"{'nested'}", f"{ count }", rf"\{count}", F"{f'{count}'}")
print("a", 1, 2.5, None, False)
print("a", "b", sep="-")
print(1, 2, sep="")
for letter in "abc":
    print(letter)
print("abc" < "abd", "a" != "b", "Z" < "a", str(5) + str(2.0) + str(True) + str("x"))
text = "x"
text += "y"
print(text, len(text))
