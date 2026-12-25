// An integer literal becomes a float where one is needed, and integers have no highest bit.
let f = 1.5;
f += 1;
console.log(f);
console.log(0.1 + 0.2);
console.log(1 << 40);
console.log(-7 % 3);
