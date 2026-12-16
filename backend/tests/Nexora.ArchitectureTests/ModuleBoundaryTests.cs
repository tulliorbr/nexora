using System.Reflection;
using NetArchTest.Rules;
using Nexora.BuildingBlocks.Persistence;

namespace Nexora.ArchitectureTests;

/// <summary>Module boundaries of specs/04-architecture §5 (NFR-MNT-01).</summary>
public sealed class ModuleBoundaryTests
{
    private static readonly string[] Modules = ["Identity", "Organizations", "Teams", "Audit", "Billing", "Notifications"];

    public static TheoryData<string> ModuleNames() => [.. Modules];

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_does_not_depend_on_internals_of_other_modules(string module)
    {
        var forbidden = Modules
            .Where(m => m != module)
            .Select(m => $"Nexora.Modules.{m}")
            .ToArray();

        // Depending on "Nexora.Modules.X.Contracts" is allowed; anything else under "Nexora.Modules.X" is not.
        var offenders = Types.InAssembly(LoadModule(module))
            .That().ResideInNamespaceStartingWith($"Nexora.Modules.{module}")
            .GetTypes()
            .SelectMany(t => ReferencedNamespaces(t).Select(ns => (Type: t.FullName, Namespace: ns)))
            .Where(r => forbidden.Any(f => r.Namespace == f || (r.Namespace.StartsWith(f + ".", StringComparison.Ordinal)
                && !r.Namespace.StartsWith(f + ".Contracts", StringComparison.Ordinal))))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Domain_layer_does_not_depend_on_infrastructure_frameworks(string module)
    {
        var result = Types.InAssembly(LoadModule(module))
            .That().ResideInNamespaceStartingWith($"Nexora.Modules.{module}.Domain")
            .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Building_blocks_do_not_depend_on_modules()
    {
        var result = Types.InAssembly(typeof(InfraDbContext).Assembly)
            .ShouldNot().HaveDependencyOn("Nexora.Modules")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Contracts_assemblies_depend_only_on_building_blocks()
    {
        foreach (var module in Modules.Where(m => m != "Teams"))
        {
            var contracts = Assembly.Load($"Nexora.Modules.{module}.Contracts");
            var others = Modules.Select(m => $"Nexora.Modules.{m}").Where(ns => ns != $"Nexora.Modules.{module}").ToArray();
            var result = Types.InAssembly(contracts).ShouldNot().HaveDependencyOnAny(others).GetResult();
            result.IsSuccessful.ShouldBeTrue($"{module}.Contracts: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void System_database_role_is_only_used_by_workers_and_jobs()
    {
        // data-model §4.1: the nexora_system connection is restricted to workers, jobs and webhook processing.
        string[] allowed = ["Nexora.BuildingBlocks.Outbox", "Nexora.BuildingBlocks.Persistence", "Nexora.BuildingBlocks"];
        var assemblies = Modules.Select(LoadModule).Append(typeof(InfraDbContext).Assembly).Append(typeof(Program).Assembly);

        var offenders = Types.InAssemblies(assemblies)
            .That().HaveDependencyOn(typeof(SystemDbContextFactory).FullName)
            .GetTypes()
            .Where(t => !allowed.Contains(t.Namespace) && !t.Name.EndsWith("Job", StringComparison.Ordinal)
                && !t.Name.EndsWith("Worker", StringComparison.Ordinal) && !t.Name.Contains("Webhook", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    private static Assembly LoadModule(string module) => Assembly.Load($"Nexora.Modules.{module}");

    private static IEnumerable<string> ReferencedNamespaces(Type type)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        IEnumerable<Type> referenced = type.GetFields(all).Select(f => f.FieldType)
            .Concat(type.GetProperties(all).Select(p => p.PropertyType))
            .Concat(type.GetMethods(all).SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType)))
            .Concat(type.GetConstructors(all).SelectMany(c => c.GetParameters().Select(p => p.ParameterType)))
            .Concat(type.GetInterfaces())
            .Append(type.BaseType ?? typeof(object));
        return referenced.Select(t => t.Namespace ?? string.Empty).Distinct();
    }
}
