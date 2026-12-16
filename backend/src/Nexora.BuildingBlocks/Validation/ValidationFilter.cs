using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.Results;

namespace Nexora.BuildingBlocks.Validation;

public static class ValidationRegistration
{
    /// <summary>Registers FluentValidation validators of an assembly; error keys use the JSON (camelCase) names.</summary>
    public static IServiceCollection AddNexoraValidators(this IServiceCollection services, System.Reflection.Assembly assembly)
    {
        ValidatorOptions.Global.PropertyNameResolver = (_, member, _) =>
            member is null ? null : JsonNamingPolicy.CamelCase.ConvertName(member.Name);
        services.AddValidatorsFromAssembly(assembly, ServiceLifetime.Singleton, includeInternalTypes: true);
        return services;
    }

    /// <summary>
    /// Validates the <typeparamref name="T"/> argument before the handler (step 14 of specs/04-architecture §8);
    /// failures return <c>400 validation.failed</c> with errors per field (specs/12-api-contracts).
    /// </summary>
    public static RouteHandlerBuilder WithValidation<T>(this RouteHandlerBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddEndpointFilter(async (context, next) =>
        {
            var argument = context.Arguments.OfType<T>().FirstOrDefault();
            if (argument is null)
            {
                return Error.Validation(new Dictionary<string, string[]> { ["body"] = ["Corpo da requisição ausente."] }).ToProblem();
            }

            var validator = context.HttpContext.RequestServices.GetRequiredService<IValidator<T>>();
            var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
            if (!result.IsValid)
            {
                return Error.Validation(result.ToDictionary().AsReadOnly()).ToProblem();
            }

            return await next(context);
        });
        return builder;
    }
}
