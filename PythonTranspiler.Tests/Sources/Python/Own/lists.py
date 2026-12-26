items = [1, 2, 3]
print(items[-1], items[-3], items[len(items) - 1])
items[-1] = 30
items.append(4)
items.insert(0, 0)
items.insert(100, 5)
items.insert(-1, 45)
items.insert(-100, -1)
for item in items: print(item)
print(items.pop(), items.pop(0), items.pop(-2), len(items))
index = -2
items[index] += 100
print(items[index], items[0])

# Both names mean the same list.
other = items
other.append(9)
print(len(items))
copy = items[:]
copy.append(10)
print(len(items), len(copy))

zeros = [0] * 3
zeros[1] = 5
print(len(zeros), zeros[0], zeros[1], len([1] * -1))
rows = [[1, 2], [3, 4]]
rows[1][0] = 33
rows[0].append(5)
print(rows[1][0], len(rows[0]), rows[0][-1])

a, b = 1, 2
a, b = b, a
print(a, b)
items[0], items[1] = items[1], items[0]
print(items[0], items[1])
c = d = 7
print(c, d)


def next_index():
    print("index")
    return 0


items[next_index()] += 1
print(items[0])

# A loop also sees what it adds.
grow = [1]
for value in grow:
    if value < 4:
        grow.append(value + 1)
print(len(grow))
