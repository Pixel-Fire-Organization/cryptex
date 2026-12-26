// An array grows past its room, and every variable that holds it sees that.
const a = [];
const same = a;
for (let i = 0; i < 40; i++) a.push(i * i);
console.log(same.length);
console.log(same[39]);
console.log(a.push(7));
console.log(same.pop());
console.log(a.length);

// Elements that are added in the loop are visited too.
const queue = [3];
let visited = "";
for (const n of queue) {
    visited += n + ",";
    if (n > 0) queue.push(n - 1);
}
console.log(visited);

fill(same, 2);
console.log(a.length);

function fill(target, count) {
    while (count-- > 0) target.push(count);
}
