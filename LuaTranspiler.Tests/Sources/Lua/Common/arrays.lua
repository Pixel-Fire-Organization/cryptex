local list = {3, 1, 2}
print(#list)
print(list[2])
list[2] = 5
local sum = 0
for _, value in ipairs(list) do sum = sum + value end
print(sum)
local other = list
other[1] = 4
print(list[1])
