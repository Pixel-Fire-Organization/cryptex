let x = 1;
console.log(add(2, 3));
console.log(square(square(3)));
greet();
change();
console.log(x);

function add(a, b) {
    return a + b;
}

function square(n) {
    return n * n;
}

function greet() {
    console.log("hello");
}

function change() {
    let x = 5;
    x++;
}
