// Every use of a variable reads the value it has at that moment.
let i = 1;
console.log(i + i++);
console.log(i++ + ++i);

// && and || skip their right side.
let n = 0;
if (false && n++ > 0) {}
if (true || n++ > 0) {}
if (true && n++ > 0) {}
console.log(n);
