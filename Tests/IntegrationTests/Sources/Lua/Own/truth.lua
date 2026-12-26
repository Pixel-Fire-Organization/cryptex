-- Only nil and false are false. "and" and "or" give one of their sides.
if 0 then print("0 is true") end
if "" then print("an empty text is true") end
if not nil then print("nil is false") end
local missing
local n = missing or 7
print(n, n and "yes" or "no", missing and "yes" or "no")
print(n > 5 and n or 0, n > 9 and n or 0, n > 5 and n < 9, n > 9 or n == 7)
print(false or nil, nil and 1, missing and n > 3, false and true)
local flag
print(flag, not flag, flag == false)
flag = false
print(flag, not flag, flag == false, flag or true)
while not flag do flag = true end
print(flag)

function show(text) print(text) return true end
local both = show("a") and show("b")
local one = show("c") or show("d")
if (n and flag or missing) and not missing then print("mixed") end
