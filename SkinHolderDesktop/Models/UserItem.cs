namespace SkinHolderDesktop.Models;

public class UserItem
{
    public long UserItemId { get; set; }

    public int ItemId { get; set; }

    public string MarketHashName { get; set; } = string.Empty;

    public int Cantidad { get; set; }

    public decimal? PrecioMedioCompra { get; set; }
}
