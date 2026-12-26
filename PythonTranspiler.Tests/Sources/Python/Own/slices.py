items = [0, 1, 2, 3, 4]


def show(part):
    text = ""
    for item in part:
        text += str(item)
    print("[" + text + "]")


show(items[1:3])
show(items[:2])
show(items[3:])
show(items[-2:])
show(items[:-1])
show(items[3:1])
show(items[-100:100])
show(items[10:20])
first = None
show(items[first:2])
text = "hello"
print(text[1:3], text[:2], text[3:], text[-3:-1], text[4:2] + "|", text[-1], text[:])
