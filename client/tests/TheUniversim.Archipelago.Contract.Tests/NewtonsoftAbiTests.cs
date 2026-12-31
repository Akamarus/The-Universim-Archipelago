using Mono.Cecil;
using Mono.Cecil.Cil;
using TheUniversim.Archipelago.Core.Catalog;
using TheUniversim.Archipelago.Plugin;

namespace TheUniversim.Archipelago.Contract.Tests;

public sealed class NewtonsoftAbiTests
{
    [Fact]
    public void Every_emitted_newtonsoft_call_exists_in_the_games_json_assembly()
    {
        string managedDirectory = Environment.GetEnvironmentVariable(
            "UNIVERSIM_MANAGED_DIR")
            ?? throw new InvalidOperationException(
                "UNIVERSIM_MANAGED_DIR is required for contract tests.");
        string gameJsonPath = Path.Combine(
            managedDirectory,
            "Newtonsoft.Json.dll");
        using AssemblyDefinition gameJson = AssemblyDefinition.ReadAssembly(gameJsonPath);
        HashSet<string> available = AllTypes(gameJson.MainModule.Types)
            .SelectMany(type => type.Methods)
            .Select(method => MethodKey(method))
            .ToHashSet(StringComparer.Ordinal);
        string[] clientAssemblies =
        {
            typeof(CatalogLoader).Assembly.Location,
            typeof(UniversimPlugin).Assembly.Location,
        };
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string clientAssembly in clientAssemblies)
        {
            using AssemblyDefinition client = AssemblyDefinition.ReadAssembly(clientAssembly);
            foreach (MethodDefinition method in AllTypes(client.MainModule.Types)
                         .SelectMany(type => type.Methods)
                         .Where(method => method.HasBody))
            {
                foreach (Instruction instruction in method.Body.Instructions)
                {
                    if (instruction.Operand is MethodReference called
                        && IsNewtonsoftReference(called)
                        && !available.Contains(MethodKey(called)))
                    {
                        missing.Add(MethodKey(called));
                    }
                }
            }
        }

        Assert.True(
            missing.Count == 0,
            "Client calls missing from the game's Newtonsoft.Json ABI: "
            + string.Join("; ", missing));
    }

    private static bool IsNewtonsoftReference(MethodReference method) =>
        string.Equals(
            method.DeclaringType.Scope?.Name,
            "Newtonsoft.Json",
            StringComparison.Ordinal);

    private static string MethodKey(MethodReference method) =>
        MethodKey(method is GenericInstanceMethod generic
            ? generic.ElementMethod
            : method,
            method is GenericInstanceMethod instance
                ? instance.ElementMethod.GenericParameters.Count
                : method.GenericParameters.Count);

    private static string MethodKey(
        MethodReference method,
        int genericParameterCount) =>
        $"{TypeKey(method.ReturnType)} {method.DeclaringType.FullName}::{method.Name}`"
        + $"{genericParameterCount}("
        + string.Join(",", method.Parameters.Select(parameter => TypeKey(parameter.ParameterType)))
        + ")";

    private static string TypeKey(TypeReference type) =>
        type is GenericParameter parameter
            ? $"{(parameter.Type == GenericParameterType.Method ? "!!" : "!")}{parameter.Position}"
            : type.FullName;

    private static IEnumerable<TypeDefinition> AllTypes(
        IEnumerable<TypeDefinition> roots)
    {
        foreach (TypeDefinition type in roots)
        {
            yield return type;
            foreach (TypeDefinition nested in AllTypes(type.NestedTypes))
            {
                yield return nested;
            }
        }
    }
}
