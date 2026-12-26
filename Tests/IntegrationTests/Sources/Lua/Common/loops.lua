local total = 0
for i = 0, 9 do
  if i == 6 then break end
  if i ~= 2 then total = total + i end
end
print(total)

local n = 1
while n < 100 do n = n * 2 end
print(n)

local pairs = 0
local row = 0
repeat
  for column = 1, 4 do pairs = pairs + 1 end
  row = row + 1
until row == 3
print(pairs)
