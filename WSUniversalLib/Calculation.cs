using System;

namespace WSUniversalLib;

public class Calculation
{
    public static int GetQuantityForOrder(int categoryId, int supplierId, int count, float price, float discount)
    {
        decimal factor = categoryId switch { 1 => 1.15m, 2 => 1.4m, 3 => 2.05m, _ => 0m };
        decimal yieldRate = supplierId switch { 1 => 0.997m, 2 => 0.9988m, _ => 0m };
        if (factor == 0 || yieldRate == 0 || count <= 0 || !float.IsFinite(price) || price <= 0 ||
            !float.IsFinite(discount) || discount < 0 || discount > 100)
            return -1;
        if (discount == 100) return 0;
        try
        {
            // Округление выполняется один раз после компенсации потерь.
            decimal net = (decimal)price * (1m - (decimal)discount / 100m);
            decimal volume = decimal.Ceiling(count * net * factor / yieldRate);
            return volume == 0 ? 1 : checked((int)volume);
        }
        catch (OverflowException)
        {
            return -1;
        }
    }
}
