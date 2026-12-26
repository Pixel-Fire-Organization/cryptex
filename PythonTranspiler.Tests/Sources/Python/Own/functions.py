"""A script can start with a description."""
LIMIT = 10
NAME = "limit"


def describe(value, unit="m", factor=2):
    """So can a function."""
    return str(value * factor) + unit


def is_even(n):
    if n == 0:
        return True
    return is_odd(n - 1)


def is_odd(n):
    if n == 0: return False
    return is_even(n - 1)


def clamp(n: int, low: int = 0) -> int:
    return max(low, min(n, LIMIT))


def total(items: list[int]) -> int:
    result = 0
    for item in items: result += item
    return result


def label() -> str: return NAME


def find(n: int | None) -> None | int:
    return n


def main():
    print(describe(5), describe(5, "km"), describe(1, "s", 3))
    print(is_even(10), is_odd(10))
    print(clamp(50), clamp(-5), clamp(5), clamp(-5, -10))
    print(total([1, 2, 3]), total([]), label(), find(None), find(3))


if __name__ == "__main__":
    main()
