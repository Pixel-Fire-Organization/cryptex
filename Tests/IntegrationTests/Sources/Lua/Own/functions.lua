-- Fewer arguments than parameters, functions as local variables, and changing several variables at once.
local LIMIT <const> = 3

local clamp = function(n)
  if n > LIMIT then return LIMIT end
  return n
end

local function count(list, wanted)
  local found = 0
  for _, value in ipairs(list) do
    if value == wanted then found = found + 1 end
  end
  return found
end

function isEven(n)
  if n == 0 then return true end
  return isOdd(n - 1)
end

function isOdd(n)
  if n == 0 then return false end
  return isEven(n - 1)
end

function label(n, name) return (name or "nobody") .. " " .. n end

print(clamp(2), clamp(9), count({1, 2, 1}, 1), isEven(10), isEven(7))
print(label(1), label(2, "somebody"))

local a, b = 1, 2
a, b = b, a
print(a, b)
local a = a + 10
print(a)

repeat
  local last = b
  b = b + 1
until last == 3
print(b)
do return end
