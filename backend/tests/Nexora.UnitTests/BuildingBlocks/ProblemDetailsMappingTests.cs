using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Results;

namespace Nexora.UnitTests.BuildingBlocks;

public sealed class ProblemDetailsMappingTests
{
    [Theory]
    [InlineData(ErrorKind.Validation, 400)]
    [InlineData(ErrorKind.Unauthorized, 401)]
    [InlineData(ErrorKind.Forbidden, 403)]
    [InlineData(ErrorKind.NotFound, 404)]
    [InlineData(ErrorKind.Conflict, 409)]
    [InlineData(ErrorKind.Gone, 410)]
    [InlineData(ErrorKind.PreconditionRequired, 428)]
    [InlineData(ErrorKind.TooManyRequests, 429)]
    public void Error_kinds_map_to_the_status_codes_of_the_api_contract(ErrorKind kind, int expected) =>
        kind.ToStatusCode().ShouldBe(expected);
}
