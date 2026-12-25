// Nested calls keep their arguments apart, and outer constants can be used.
const LIMIT = -3;
const NAME = "cryptex";
console.log(sub(sub(10, sub(5, 1)), sub(2, sub(1, 7))));
if (isEven(10) && !isEven(7)) console.log(describe(4));
console.log(clamp(-9));
console.log(half(3.0));

function sub(a, b) { return a - b; }
function isEven(n) { if (n === 0) return true; return isOdd(n - 1); }
function isOdd(n) { if (n === 0) return false; return isEven(n - 1); }
function describe(n) { return NAME + ":" + n; }
function clamp(n) { if (n < LIMIT) return LIMIT; else return n; }
function half(x) { return x / 2.0; }
