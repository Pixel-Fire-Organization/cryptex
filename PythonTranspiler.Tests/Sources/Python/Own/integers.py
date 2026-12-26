# Division rounds down, and the remainder has the sign of the right side.
for a in [7, -7]:
    for b in [2, -2]:
        print(a // b, a % b)
print(7 / 2, 6 / 2, -7 // 2.0, -7 % 2.5)

# There is no largest integer.
big = 2 ** 100
print(big, -big, big // 3, big % 1000)
print(big >> 90, 1 << 70, ~big)
n = 200
print(2 ** n == big * big)
print(0xFF, 0o17, 0b101, 1_000_000, 0XfF_ff)
print(6 & 3, 6 | 3, 6 ^ 3, -8 >> 1, -5 & 7)
print(-3 ** 2, (-3) ** 2, (-3) ** 3, 5 ** 0, 5 ** 1, 2 ** 10)
print(int(7.9), int(-7.9), abs(-4), abs(4), min(3, 1, 2), max(3, 1, 2))
x = 10
x += 5
x -= 3
x *= 4
x //= 5
x %= 7
x **= 3
x <<= 2
x >>= 1
x |= 1
x &= 13
x ^= 3
print(x)
