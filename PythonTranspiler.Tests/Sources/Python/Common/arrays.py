items = [3, 1, 2]
print(len(items))
print(items[1])
items[1] = 5
total = 0
for item in items:
    total += item
print(total)
other = items
other[0] = 4
print(items[0])
