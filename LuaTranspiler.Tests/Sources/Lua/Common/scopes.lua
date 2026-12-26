local x = 1
do
  local x = 2
  print(x)
  do
    local y = x + 1
    print(y)
  end
end
print(x)
