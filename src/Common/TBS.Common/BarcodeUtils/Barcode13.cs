namespace TBS.Common.BarcodeUtils;

/// <summary>Utility helpers for working with 13-digit barcodes (e.g. ISBN-13/EAN-13).</summary>
public static class Barcode13
{
    private const int Length = 13;

    /// <summary>The GS1 "Bookland" prefixes reserved for ISBNs encoded as EAN-13.</summary>
    private static readonly string[] BooklandPrefixes = ["978", "979"];

    /// <summary>
    /// Determines whether the given barcode is a valid 13-digit barcode.
    /// Validates length, that all characters are digits, and the EAN-13/ISBN-13 checksum (mod 10).
    /// </summary>
    public static bool IsValid(string? barcode)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return false;
        }

        var value = barcode.Trim();
        if (value.Length != Length)
        {
            return false;
        }

        var sum = 0;
        for (var i = 0; i < Length; i++)
        {
            var c = value[i];
            if (!char.IsDigit(c))
            {
                return false;
            }

            var digit = c - '0';
            sum += (i % 2 == 0) ? digit : digit * 3;
        }

        return sum % 10 == 0;
    }

    /// <summary>
    /// Returns the 3-digit GS1 prefix of the barcode (the first 3 digits), or null
    /// if the barcode is not a well-formed 13-digit value.
    /// </summary>
    private static string? GetGs1Prefix(string? barcode)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return null;
        }

        var value = barcode.Trim();
        if (value.Length != Length || !value.All(char.IsDigit))
        {
            return null;
        }

        return value[..3];
    }

    /// <summary>
    /// Determines whether the barcode falls in the Bookland (978/979) range, which
    /// identifies it as an ISBN (book). Note: EAN-13/UPC barcodes only encode an
    /// issuing-organization prefix plus a manufacturer/product code, so no other
    /// product category (e.g. "electronics") or specific publisher/brand can be
    /// reliably determined from the digits alone.
    /// </summary>
    public static bool IsBook(string? barcode)
    {
        var prefix = GetGs1Prefix(barcode);
        return prefix is not null && BooklandPrefixes.Contains(prefix);
    }
}
