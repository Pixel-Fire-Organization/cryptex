total = 0
for i in range(10):
    if i == 6:
        break
    if i == 2:
        continue
    total += i
print(total)

n = 1
while n < 100:
    n *= 2
print(n)

pairs = 0
for row in range(3):
    for column in range(4):
        pairs += 1
print(pairs)
