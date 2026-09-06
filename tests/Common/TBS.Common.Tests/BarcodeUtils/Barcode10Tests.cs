using TBS.Common.BarcodeUtils;

namespace TBS.Common.Tests.BarcodeUtils;

/// <summary>
/// ISBN-10 checksum is mod 11 with descending weights 10..1, where the final
/// character may be 'X' representing the value 10. Fixtures are hand-verified.
/// </summary>
public class Barcode10Tests
{
    [Theory]
    [InlineData("0306406152")] // weighted sum 132 = 11 * 12
    [InlineData("043942089X")] // trailing X check digit, weighted sum 209 = 11 * 19
    [InlineData("0198526636")] // weighted sum 253 = 11 * 23
    public void IsValid_returns_true_for_correct_checksum(string barcode) =>
        Barcode10.IsValid(barcode).ShouldBeTrue();

    [Theory]
    [InlineData("0306406153")] // check digit off by one
    [InlineData("0306406151")]
    [InlineData("0439420891")] // X replaced by a digit
    public void IsValid_returns_false_when_checksum_fails(string barcode) =>
        Barcode10.IsValid(barcode).ShouldBeFalse();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("030640615")]   // 9 characters
    [InlineData("03064061523")] // 11 characters
    [InlineData("03064O6152")]  // letter O substituted for zero
    [InlineData("0-306-40615-2")]
    public void IsValid_returns_false_for_malformed_input(string? barcode) =>
        Barcode10.IsValid(barcode).ShouldBeFalse();

    [Fact]
    public void IsValid_tolerates_surrounding_whitespace() =>
        Barcode10.IsValid("  0306406152  ").ShouldBeTrue();

    [Fact]
    public void IsValid_accepts_lowercase_x_check_digit() =>
        Barcode10.IsValid("043942089x").ShouldBeTrue();

    /// <summary>
    /// 'X' is only the check digit and is only legal in the final position.
    /// </summary>
    [Theory]
    [InlineData("X306406152")]
    [InlineData("03X6406152")]
    public void IsValid_rejects_X_outside_the_final_position(string barcode) =>
        Barcode10.IsValid(barcode).ShouldBeFalse();

    /// <summary>
    /// Unlike EAN-13, no non-book scheme uses the 10-digit format, so any valid
    /// 10-digit barcode is an ISBN-10 and therefore a book.
    /// </summary>
    [Theory]
    [InlineData("0306406152", true)]
    [InlineData("043942089X", true)]
    [InlineData("0306406153", false)] // invalid checksum, so not a book
    [InlineData(null, false)]
    public void IsBook_matches_IsValid(string? barcode, bool expected) =>
        Barcode10.IsBook(barcode).ShouldBe(expected);
}
