for i in range(2, 5): print(i)
for i in range(10, 0, -4): print(i)
for i in range(5, 5): print("never")
step = -2
for i in range(3, -3, step):
    if i < 0:
        continue
    print(i)
end = 3
for i in range(end):
    end = 1
    print(i, end)
