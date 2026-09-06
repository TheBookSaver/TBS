namespace TBS.Common.Tests;

public class GuardTests
{
    public class NotNullOrWhiteSpace
    {
        [Fact]
        public void returns_the_original_value_when_valid() =>
            Guard.NotNullOrWhiteSpace("abc", "p").ShouldBe("abc");

        /// <summary>
        /// The guard validates but does not normalise: surrounding whitespace is
        /// returned untouched. Callers needing a trimmed value must trim it.
        /// </summary>
        [Fact]
        public void does_not_trim_the_returned_value() =>
            Guard.NotNullOrWhiteSpace("  abc  ", "p").ShouldBe("  abc  ");

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\t\n")]
        public void throws_for_null_empty_or_whitespace(string? value) =>
            Should.Throw<ArgumentException>(() => Guard.NotNullOrWhiteSpace(value, "p"))
                  .ParamName.ShouldBe("p");
    }

    public class NotNull
    {
        [Fact]
        public void returns_the_same_instance_when_not_null()
        {
            var instance = new object();

            Guard.NotNull(instance, "p").ShouldBeSameAs(instance);
        }

        [Fact]
        public void throws_ArgumentNullException_when_null() =>
            Should.Throw<ArgumentNullException>(() => Guard.NotNull<object>(null, "p"))
                  .ParamName.ShouldBe("p");
    }

    public class Positive
    {
        [Theory]
        [InlineData(1)]
        [InlineData(int.MaxValue)]
        public void returns_the_value_when_greater_than_zero(int value) =>
            Guard.Positive(value, "p").ShouldBe(value);

        /// <summary>Zero is rejected: the contract is strictly greater than zero.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        public void throws_for_zero_or_negative(int value) =>
            Should.Throw<ArgumentOutOfRangeException>(() => Guard.Positive(value, "p"))
                  .ParamName.ShouldBe("p");
    }
}
