namespace TBS.DataModel.Tests;

/// <summary>
/// Result&lt;T&gt; is the solution's explicit success/failure type, used to keep
/// expected failures (feed parse errors, filter rejections, correlation
/// misses) out of exception-driven control flow.
///
/// Note: the legacy solution also carried a second, unrelated Result&lt;T&gt; in
/// BHCommon with a Success/Failure API. It had zero call sites and was not
/// ported; this is the only Result type in the solution. See
/// docs/audit-findings.md.
/// </summary>
public class ResultTests
{
    [Fact]
    public void Ok_carries_the_value_and_reports_success()
    {
        var result = Result<int>.Ok(42);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
        result.Error.ShouldBeNull();
    }

    [Fact]
    public void Fail_carries_the_error_and_reports_failure()
    {
        var result = Result<int>.Fail("boom");

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldBe("boom");
        result.Value.ShouldBe(default);
    }

    [Fact]
    public void Map_projects_the_value_of_a_successful_result()
    {
        var mapped = Result<int>.Ok(21).Map(x => x * 2);

        mapped.IsSuccess.ShouldBeTrue();
        mapped.Value.ShouldBe(42);
    }

    [Fact]
    public void Map_can_change_the_result_type()
    {
        var mapped = Result<int>.Ok(7).Map(x => $"value:{x}");

        mapped.Value.ShouldBe("value:7");
    }

    [Fact]
    public void Map_propagates_the_error_and_does_not_invoke_the_mapper()
    {
        var mapperCalled = false;

        var mapped = Result<int>.Fail("boom").Map(x => { mapperCalled = true; return x * 2; });

        mapped.IsSuccess.ShouldBeFalse();
        mapped.Error.ShouldBe("boom");
        mapperCalled.ShouldBeFalse();
    }

    [Fact]
    public void Map_is_chainable()
    {
        var mapped = Result<int>.Ok(2).Map(x => x + 3).Map(x => x * 10);

        mapped.Value.ShouldBe(50);
    }

    [Fact]
    public void ToString_distinguishes_success_from_failure()
    {
        Result<int>.Ok(42).ToString().ShouldBe("Ok(42)");
        Result<int>.Fail("boom").ToString().ShouldBe("Fail(boom)");
    }

    /// <summary>
    /// Reference types may legitimately carry a null value on the success path
    /// (for example "parsed successfully, nothing matched"), so Ok(null) must
    /// not be conflated with failure.
    /// </summary>
    [Fact]
    public void Ok_permits_a_null_value_for_reference_types()
    {
        var result = Result<string?>.Ok(null);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeNull();
        result.Error.ShouldBeNull();
    }
}
