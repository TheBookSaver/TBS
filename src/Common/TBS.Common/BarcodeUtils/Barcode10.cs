namespace TBS.Common.BarcodeUtils;

/// <summary>
/// Utility helpers for working with 10-digit barcodes (e.g. ISBN-10).
/// Unlike EAN-13, a valid 10-digit barcode is always a book (ISBN-10), since no
/// other GS1/EAN scheme uses this 10-digit format.
/// </summary>
public static class Barcode10
{
    private const int Length = 10;

    /// <summary>
    /// Determines whether the given barcode is a valid 10-digit barcode.
    /// Validates length, allowed characters (digits, with an optional trailing 'X' check digit)
    /// and the ISBN-10 style checksum (mod 11).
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
            int digit;

            if (c is 'X' or 'x' && i == Length - 1)
            {
                digit = 10;
            }
            else if (char.IsDigit(c))
            {
                digit = c - '0';
            }
            else
            {
                return false;
            }

            sum += digit * (Length - i);
        }

        return sum % 11 == 0;
    }

    /// <summary>A valid 10-digit barcode is always an ISBN-10, and therefore always a book.</summary>
    public static bool IsBook(string? barcode) => IsValid(barcode);
}
