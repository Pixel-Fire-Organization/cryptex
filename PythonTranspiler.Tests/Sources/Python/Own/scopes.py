# A variable belongs to the whole function, not to a block.
if True:
    inside = 1
print(inside)
for i in range(3):
    last = i * 2
print(i, last)
for i in range(3):
    print(i)
    i = 10
print(i)

# A comprehension has its own variable.
squares = [i * i for i in range(4)]
print(i, len(squares), squares[3])
x: int = 5
x = x + 1
name: str
name = "typed"
ratio: float = 0.5
maybe: int | None = None
print(x, name, ratio, maybe)
