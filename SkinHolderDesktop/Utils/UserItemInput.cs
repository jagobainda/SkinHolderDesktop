using SkinHolderDesktop.Services;
using System.Globalization;

namespace SkinHolderDesktop.Utils;

public static class UserItemInput
{
    public const int MaxCantidad = 1_000_000;

    public static bool TryParseCantidad(string? text, CultureInfo culture, out int cantidad)
    {
        cantidad = 0;
        var trimmed = text.AsSpan().Trim();
        return IsAsciiDigits(trimmed) && int.TryParse(trimmed, NumberStyles.None, culture, out cantidad) && cantidad is >= 1 and <= MaxCantidad;
    }

    public static bool TryParsePrecioMedioCompra(string? text, CultureInfo culture, out decimal? precioMedioCompra)
    {
        precioMedioCompra = null;
        var trimmed = text.AsSpan().Trim();
        if (trimmed.IsEmpty) return true;

        var separator = culture.NumberFormat.NumberDecimalSeparator.AsSpan();
        var separatorIndex = trimmed.IndexOf(separator, StringComparison.Ordinal);
        if (separatorIndex < 0)
        {
            if (!IsAsciiDigits(trimmed)) return false;
        }
        else
        {
            var fraction = trimmed[(separatorIndex + separator.Length)..];
            if ((separatorIndex > 0 && !IsAsciiDigits(trimmed[..separatorIndex])) || fraction.Length > 2 || !IsAsciiDigits(fraction)) return false;
        }

        if (!decimal.TryParse(trimmed, NumberStyles.AllowDecimalPoint, culture, out var precio) || precio > MarketPrices.MaxPrice) return false;

        precioMedioCompra = precio;
        return true;
    }

    private static bool IsAsciiDigits(ReadOnlySpan<char> text) => !text.IsEmpty && !text.ContainsAnyExceptInRange('0', '9');

    public static string? Validate(string? cantidadText, string? precioMedioCompraText, out int cantidad, out decimal? precioMedioCompra)
    {
        precioMedioCompra = null;

        if (!TryParseCantidad(cantidadText, CultureInfo.CurrentCulture, out cantidad))
            return $"Introduce una cantidad entera entre 1 y {MaxCantidad.ToString("N0", CultureInfo.CurrentCulture)}.";

        if (!TryParsePrecioMedioCompra(precioMedioCompraText, CultureInfo.CurrentCulture, out precioMedioCompra))
            return $"El precio medio de compra debe estar vacío o ser un importe entre 0 y {MarketPrices.MaxPrice.ToString("N2", CultureInfo.CurrentCulture)} con 2 decimales como máximo.";

        return null;
    }

    public static string FormatPrecioMedioCompra(decimal? precioMedioCompra) => precioMedioCompra?.ToString(CultureInfo.CurrentCulture) ?? string.Empty;
}
