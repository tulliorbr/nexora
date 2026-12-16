using Nexora.BuildingBlocks.Results;

namespace Nexora.UnitTests.BuildingBlocks;

public sealed class ResultTests
{
    [Fact]
    public void Success_carries_value()
    {
        Result<int> result = 42;

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
    }

    [Fact]
    public void Failure_carries_error_and_value_access_throws()
    {
        Result<int> result = Error.NotFound();

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("resource.not_found");
        Should.Throw<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Validation_error_exposes_field_errors()
    {
        var error = Error.Validation(new Dictionary<string, string[]> { ["email"] = ["Formato inválido."] });

        error.Code.ShouldBe("validation.failed");
        error.Kind.ShouldBe(ErrorKind.Validation);
        error.FieldErrors!["email"].ShouldContain("Formato inválido.");
    }
}
