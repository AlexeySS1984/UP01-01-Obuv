using System;
using WSUniversalLib;

var cases = new (int category,int supplier,int count,float price,float discount,int expected)[] {
    (3,1,15,200,10,5552), (1,1,1,997,0,1150), (2,2,1,9988,0,14000),
    (1,2,2,10.5f,10,22), (1,1,1,1,100,0), (0,1,1,1,0,-1), (4,1,1,1,0,-1),
    (1,3,1,1,0,-1), (1,0,1,1,0,-1), (1,1,0,1,0,-1), (1,1,-1,1,0,-1),
    (1,1,1,0,0,-1), (1,1,1,-1,0,-1), (1,1,1,1,-1,-1), (1,1,1,1,101,-1),
    (1,1,1,float.NaN,0,-1), (1,1,1,1,float.PositiveInfinity,-1), (3,2,int.MaxValue,2,0,-1)
};
foreach (var t in cases)
{
    int actual = Calculation.GetQuantityForOrder(t.category,t.supplier,t.count,t.price,t.discount);
    if (actual != t.expected) throw new Exception($"{t}: {actual}");
    Console.WriteLine($"{t.category} {t.supplier} {t.count} {t.price} {t.discount} => {actual} OK");
}
Console.WriteLine($"PASS {cases.Length}");
