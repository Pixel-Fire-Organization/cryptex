local x = 1

local function add(a, b)
  return a + b
end

function square(n) return n * n end

function greet() print("hello") end

local function change()
  local x = 5
  x = x + 1
end

print(add(2, 3))
print(square(square(3)))
greet()
change()
print(x)
