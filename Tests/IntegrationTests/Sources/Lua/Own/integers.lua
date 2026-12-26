-- 64 bits that wrap around, rounding down, and shifts that fill with zeros.
local most = math.maxinteger
print(most + 1 == math.mininteger, most * 2, -math.mininteger)
print(7 // 2, -7 // 2, 7 // -2, -7 // -2, 6 // -2, 0 // -5)
print(7 % 3, -7 % 3, 7 % -3, -7 % -3, 6 % -3)
local d = -3
print(7 // d, 7 % d, -7 // d, -7 % d, math.mininteger // (d + 2))
print(1 << 62, 1 << 63, 1 << 64, -1 >> 1, -1 >> 63, -1 << 1, 1 << -1, 256 >> 4, 8 >> -1)
print(6 & 3, 6 | 3, 6 ~ 3, ~6, 0xff, 0xffffffffffffffff)
for i = most - 1, most do print(i) end
for i = 3, 1 do print("never", i) end
for i = 10, 1, -4 do print(i) end
local step = 2
for i = 1, 5, step do i = i * 10 print(i) end
print(math.floor(7), math.floor(-7.5), math.floor(7.5))
