import sys

x = (1 +
2
    + 3)  # brackets go on
y = 1 + \
    2
items = [
    1,
    2,  # a comment
]
if x == 6:
	print("tab")

	# an empty line and comments do not matter
# at all
	if y == 3: print("one"); print("line")
	else: print("wrong")
elif x: pass
else:
        print("wide")
if (x and
        y): print(len(items));

def f(a,
      b,
      ): return (a
        - b)
print(f(5,
  3)) ;print("end")
sys.exit(3)
