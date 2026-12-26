def show(text):
    print(text)
    return True


for number in [0, 1, -1]:
    if number:
        print(number, "is true")
    else:
        print(number, "is false")
print(bool(0.0), bool(0.1), bool(""), bool("0"), bool([]), bool([0]), bool(None), bool(False))
print(0 or 5, 3 or 5, 0 and 5, 3 and 5, "" or "empty", "a" and "b")
print(1 and 2 or 3, 0 and 2 or 3, not 0, not "a")
items = []
print(len(items or [1, 2]))
print(True and False, True or show("never"), False or show("shown"))
print(1 < 2 < 3, 1 < 2 > 3, 3 > 2 >= 2 != 1)


def middle():
    print("once")
    return 5


print(1 < middle() < 10, 9 < middle() < middle())
print(1 if "" else 2, "yes" if 0.5 else "no")
count = 3
while count:
    count -= 1
print(count, True == True, True != False)
