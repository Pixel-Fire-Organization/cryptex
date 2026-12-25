let total = 0;
for (let i = 0; i < 10; i++) {
    if (i === 2) continue;
    if (i === 6) break;
    total += i;
}
console.log(total);

let n = 1;
while (n < 100) n *= 2;
console.log(n);

let pairs = 0;
let i = 0;
do {
    for (let j = 0; j < 4; j++) pairs++;
    i++;
} while (i < 3);
console.log(pairs);
