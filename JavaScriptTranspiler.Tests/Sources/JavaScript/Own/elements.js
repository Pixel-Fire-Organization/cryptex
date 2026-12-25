// The array and the index of a compound assignment are evaluated once.
let calls = 0;
const a = [10, 20, 30];
let i = 0;
a[i++] += 5;
console.log(a[0] + " " + i);
console.log(a[1]++ + " " + a[1]);
console.log(++a[1] + " " + a[1]);
a[i] = a[i + 1] = 9;
console.log(`${a[0]} ${a[1]} ${a[2]}`);

const table = [[1, 2], [3], []];
table[2].push(4);
table[0][1] *= 10;
let text = "";
for (const row of table) {
    for (const cell of row) text += cell + ",";
    text += ";";
}
console.log(text);
const prices = [1, 2.5];
console.log(prices[0] + prices[1]);
const flags = [true, 1 > 2];
if (flags[0] && !flags[1]) console.log("flags");
