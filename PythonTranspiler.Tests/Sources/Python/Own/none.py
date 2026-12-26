x = None
print(x, x is None, x is not None, x == None, x != None)


def find(items, wanted):
    for i in range(len(items)):
        if items[i] == wanted:
            return i


def nothing():
    return


print(find([5, 6, 7], 6), find([5, 6, 7], 8))
position = find([1, 2], 3)
if position is None:
    print("missing")
print(nothing(), print("inner"))
y = 5 if x is None else None
print(y)
y = None
print(y, y or 3, y and 3, not y)
values = [1, None, 3]
values.append(None)
print(len(values), values[1], values[2], values[3])
print(None == None, position == 1, position != 1)
