using System.Collections;
using System.Reflection;
using System.Text;

namespace TheUniversim.Archipelago.Core.Tests.Catalog;

public sealed class CatalogLoaderTests
{
    private const string ExpectedSha256 =
        "4545E86A8F57BE05D7BD436C76418FAEA156C2BBEC89DC3367A69467F8119706";
    private const string LoaderTypeName =
        "TheUniversim.Archipelago.Core.Catalog.CatalogLoader";

    [Fact]
    public void Loads_the_canonical_catalog_and_excludes_generation_events_from_mappings()
    {
        string json = ReadCatalog();

        object document = Load(json, ExpectedSha256);

        Assert.Equal("The Universim", Read<string>(document, "Game"));
        Assert.Equal(1, Read<int>(document, "CatalogVersion"));
        Assert.Equal(ExpectedSha256, Read<string>(document, "CanonicalSha256"));
        var items = Assert.IsAssignableFrom<IReadOnlyDictionary<string, long>>(
            ReadObject(document, "AddressableItemIds"));
        var locations = Assert.IsAssignableFrom<IReadOnlyDictionary<string, long>>(
            ReadObject(document, "AddressableLocationIds"));
        Assert.Equal(
            new Dictionary<string, long> { ["Recreation Knowledge"] = 35_272_001 },
            items);
        Assert.Equal(
            new Dictionary<string, long> { ["Primitive Tools"] = 35_273_001 },
            locations);

        var allItems = Assert.IsAssignableFrom<IEnumerable>(ReadObject(document, "Items"));
        var allLocations = Assert.IsAssignableFrom<IEnumerable>(ReadObject(document, "Locations"));
        Assert.Equal(2, allItems.Cast<object>().Count());
        Assert.Equal(2, allLocations.Cast<object>().Count());
    }

    [Fact]
    public void Rejects_a_checksum_mismatch()
    {
        InvalidDataException error = AssertLoadFails<InvalidDataException>(
            ReadCatalog(),
            new string('0', 64));

        Assert.Contains("checksum", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_a_different_game_or_unsupported_catalog_version()
    {
        string json = ReadCatalog();
        InvalidDataException wrongGame = AssertLoadFails<InvalidDataException>(
            ReplaceFirst(json, "\"game\": \"The Universim\"", "\"game\": \"Other Game\""),
            expectedSha256: null);
        InvalidDataException wrongVersion = AssertLoadFails<InvalidDataException>(
            ReplaceFirst(json, "\"catalog_version\": 1", "\"catalog_version\": 99"),
            expectedSha256: null);

        Assert.Contains("game", wrongGame.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("version", wrongVersion.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_duplicate_ids_and_unknown_enum_values()
    {
        string json = ReadCatalog();
        InvalidDataException duplicate = AssertLoadFails<InvalidDataException>(
            ReplaceFirst(json, "35273001", "35272001"),
            expectedSha256: null);
        InvalidDataException unknownClassification = AssertLoadFails<InvalidDataException>(
            ReplaceFirst(
                json,
                "\"classification\": \"progression\"",
                "\"classification\": \"mystery\""),
            expectedSha256: null);

        Assert.Contains("duplicate", duplicate.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            "classification",
            unknownClassification.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Loads_the_embedded_catalog_with_its_pinned_checksum()
    {
        Type loaderType = RequireCoreType(LoaderTypeName);
        MethodInfo? loadEmbedded = loaderType.GetMethod(
            "LoadEmbedded",
            BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(loadEmbedded);

        object? document = loadEmbedded!.Invoke(null, null);

        Assert.NotNull(document);
        Assert.Equal(ExpectedSha256, Read<string>(document!, "CanonicalSha256"));
    }

    private static TException AssertLoadFails<TException>(
        string json,
        string? expectedSha256)
        where TException : Exception
    {
        TargetInvocationException wrapper = Assert.Throws<TargetInvocationException>(
            () => Load(json, expectedSha256));
        return Assert.IsType<TException>(wrapper.InnerException);
    }

    private static object Load(string json, string? expectedSha256)
    {
        Type loaderType = RequireCoreType(LoaderTypeName);
        ConstructorInfo? constructor = loaderType.GetConstructor(
            new[] { typeof(string), typeof(int), typeof(string) });
        Assert.NotNull(constructor);
        object loader = constructor!.Invoke(
            new object?[] { "The Universim", 1, expectedSha256 });
        MethodInfo? load = loaderType.GetMethod("Load", new[] { typeof(Stream) });
        Assert.NotNull(load);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        object? document = load!.Invoke(loader, new object[] { stream });
        Assert.NotNull(document);
        return document!;
    }

    private static T Read<T>(object instance, string propertyName) =>
        Assert.IsType<T>(ReadObject(instance, propertyName));

    private static object? ReadObject(object instance, string propertyName)
    {
        PropertyInfo? property = instance.GetType().GetProperty(propertyName);
        Assert.NotNull(property);
        return property!.GetValue(instance);
    }

    private static Type RequireCoreType(string fullName)
    {
        Assembly coreAssembly = Assembly.Load("TheUniversim.Archipelago.Core");
        Type? type = coreAssembly.GetType(fullName, throwOnError: false);
        Assert.NotNull(type);
        return type!;
    }

    private static string ReadCatalog()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null)
        {
            string candidate = Path.Combine(
                directory,
                "world",
                "the_universim",
                "data",
                "catalog.json");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new FileNotFoundException("Could not find the canonical catalog.json.");
    }

    private static string ReplaceFirst(string value, string oldValue, string newValue)
    {
        int index = value.IndexOf(oldValue, StringComparison.Ordinal);
        Assert.True(index >= 0, $"Fixture did not contain '{oldValue}'.");
        return value.Substring(0, index)
            + newValue
            + value.Substring(index + oldValue.Length);
    }
}
