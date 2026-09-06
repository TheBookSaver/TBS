using TBS.Common.BarcodeUtils;

namespace TBS.Common.Tests.BarcodeUtils;

/// <summary>
/// EAN-13 / ISBN-13 checksum is mod 10 with alternating weights 1 and 3.
/// Every fixture below was checksum-verified by hand rather than copied, so a
/// regression in the weighting cannot be masked by a wrong expectation.
/// </summary>
public class Barcode13Tests
{
    [Theory]
    [InlineData("9780306406157")] // ISBN-13, Bookland 978, digit sum 100
    [InlineData("9781861972712")] // ISBN-13, Bookland 978, digit sum 120
    [InlineData("9791234567896")] // ISBN-13, Bookland 979, digit sum 140
    [InlineData("4006381333931")] // EAN-13, non-book prefix, digit sum 90
    public void IsValid_returns_true_for_correct_checksum(string barcode) =>
        Barcode13.IsValid(barcode).ShouldBeTrue();

    [Theory]
    [InlineData("9780306406158")] // last digit off by one
    [InlineData("9780306406147")] // interior digit altered
    public void IsValid_returns_false_when_checksum_fails(string barcode) =>
        Barcode13.IsValid(barcode).ShouldBeFalse();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("978030640615")]   // 12 digits
    [InlineData("97803064061570")] // 14 digits
    [InlineData("97803064O6157")]  // letter O substituted for zero
    [InlineData("978-0306406157")] // separators are not stripped
    public void IsValid_returns_false_for_malformed_input(string? barcode) =>
        Barcode13.IsValid(barcode).ShouldBeFalse();

    [Fact]
    public void IsValid_tolerates_surrounding_whitespace() =>
        Barcode13.IsValid("  9780306406157  ").ShouldBeTrue();

    [Theory]
    [InlineData("9780306406157")] // 978
    [InlineData("9791234567896")] // 979
    public void IsBook_returns_true_for_bookland_prefixes(string barcode) =>
        Barcode13.IsBook(barcode).ShouldBeTrue();

    [Theory]
    [InlineData("4006381333931")] // 400, a German EAN prefix
    [InlineData("9771234567003")] // 977 is ISSN (periodicals), not ISBN
    public void IsBook_returns_false_for_non_bookland_prefixes(string barcode) =>
        Barcode13.IsBook(barcode).ShouldBeFalse();

    /// <summary>
    /// Characterisation test, not an endorsement. IsBook inspects only the GS1
    /// prefix and deliberately does not verify the checksum, so a structurally
    /// well-formed but checksum-invalid value still reports as a book.
    ///
    /// Callers must therefore pair IsBook with IsValid. Both current call sites
    /// do. This test exists so that if the behaviour is ever tightened, the
    /// change is visible and intentional rather than silent.
    /// </summary>
    [Fact]
    public void IsBook_does_not_validate_the_checksum()
    {
        const string booklandPrefixBadChecksum = "9780306406158";

        Barcode13.IsValid(booklandPrefixBadChecksum).ShouldBeFalse();
        Barcode13.IsBook(booklandPrefixBadChecksum).ShouldBeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("97803064061")]   // wrong length
    [InlineData("97803064O6157")] // non-digit
    public void IsBook_returns_false_for_malformed_input(string? barcode) =>
        Barcode13.IsBook(barcode).ShouldBeFalse();
}
