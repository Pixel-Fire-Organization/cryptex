const word = "heLLo";
let count = 0;
let reversed = "";
for (let i = word.length - 1; i >= 0; i--) {
    reversed += word[i];
    if (word.charCodeAt(i) >= 97) count++;
}
console.log(reversed);
console.log(count);
console.log(`${word} has ${word.length} letters`);
console.log("a" + 1 + 2);
console.log(1 + 2 + "a");
if ("Z" < "a" && "" === "") console.log("order");
function main() { return "main"; }
console.log(main());
