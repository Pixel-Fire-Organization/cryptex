-- A variable without a value, a missing argument, result or element is nil.
local x
print(x, x == nil, not x)
x = 5
print(x, x ~= nil, x == 5, x == 6)
x = nil
print(x, x == 5, x ~= 5)

local y
print(x == y)

function twice(n)
  if n then return n * 2 end
end
print(twice(4), twice(), twice(nil) == nil)

local list = {1, 2}
print(list[3], list[0], list[2] == 2, list[3] == nil)
print(later)
later = 1
print(later)

for i = 1, 2 do
  local fresh
  print(fresh)
  fresh = i
end

local a, b, c = 1, 2
print(a, b, c)
local text
print(text == "a", text or "none")
