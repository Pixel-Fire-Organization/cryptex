let x = 1;
{
    let x = 2;
    console.log(x);
    {
        let y = x + 1;
        console.log(y);
    }
}
console.log(x);
