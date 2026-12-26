def show(items):
    text = ""
    for item in items:
        text += f"{item} "
    print(len(items), text + "|")


factor = 3
show([x * factor for x in range(4)])
show([x for x in [1, 2, 3, 4] if x % 2 == 0])
show([x * y for x in range(1, 3) for y in range(1, 4) if x != y])
show([len(row) for row in [[y for y in range(x)] for x in range(3)]])
print(len([1 for _ in range(5)]) + len([2 for _ in range(6) if _ > 2]))
print([letter + "!" for letter in "ab"][1])
print("a" + [str(x) for x in range(3)][-1], 1 if [x for x in [0] if x] else 2)
