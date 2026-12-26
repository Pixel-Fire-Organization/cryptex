-- Parts of a text, with positions that count from the end if they are negative.
local text = "Cryptex"
print(text:sub(1, 3), text:sub(-3), text:sub(4), text:sub(-3, -2), text:sub(5, 100), text:sub(0))
print("[" .. text:sub(5, 3) .. "]", "[" .. text:sub(9) .. "]", string.sub(text, -100, 2), ("ab"):len())
print(#text, string.len("abc"), text .. 1 .. "x", tostring(12) .. "!", tostring(nil), tostring(true))
print("a" < "b", "a" < "B", "ab" > "a", "a" ~= "b", "1" == "1")
print('single "quotes"', "tab\tbs", "\65\x42\u{43}", #[[long
text]], [==[a]]b]==])
