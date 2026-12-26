-- Variables without "local", also when a block sets them first.
total = 10
if total > 5 then
  size = "large"
end
print(total, size, #size)
for i = 1, 3 do total = total + i end
print(total)
do
  local total = 1
  total = total + 1
  print(total)
end
print(total)
return
