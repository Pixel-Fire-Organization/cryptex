local function factorial(n)
  if n < 2 then return 1 end
  return n * factorial(n - 1)
end

local function fibonacci(n)
  if n < 2 then return n end
  return fibonacci(n - 1) + fibonacci(n - 2)
end

print(factorial(20))
print(fibonacci(15))
