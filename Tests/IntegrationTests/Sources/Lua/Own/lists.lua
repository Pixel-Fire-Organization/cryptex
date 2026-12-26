-- Lists start at 1, grow at their end, and end with their last element that is not nil.
local list = {}
for i = 1, 40 do list[#list + 1] = i * i end
print(#list, list[1], list[40], list[41])
table.insert(list, 5)
table.insert(list, 1, 7)
table.insert(list, 3, 8)
print(#list, list[1], list[2], list[3], list[4], list[43])
print(table.remove(list), table.remove(list, 1), table.remove(list, 2), #list)
list[#list] = nil
print(#list, list[#list])
list[100] = nil
table.remove(list, #list + 1)
print(#list)

local small = {1}
print(table.remove(small), table.remove(small), #small)
small[1] = 3
small[1], n = 4, small[1]
print(small[1], n)

local names = {"a", "b", "c"}
names[1], names[3] = names[3], names[1]
for i, name in ipairs(names) do print(i, name) end
for i in ipairs(names) do
  if i == 1 then table.insert(names, "d") end
  names[i] = names[i] .. i
end
print(#names, names[4])

local grid = {{1, 2}, {3, 4}}
grid[2][1] = 5
print(grid[2][1] + grid[1][2], #grid[1])
