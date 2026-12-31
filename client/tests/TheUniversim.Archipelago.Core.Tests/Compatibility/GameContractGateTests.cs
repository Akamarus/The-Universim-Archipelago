using System.Reflection;

namespace TheUniversim.Archipelago.Core.Tests.Compatibility;

public sealed class GameContractGateTests
{
    private const string FingerprintTypeName =
        "TheUniversim.Archipelago.Core.Compatibility.GameBuildFingerprint";
    private const string CheckTypeName =
        "TheUniversim.Archipelago.Core.Compatibility.ContractCheckResult";
    private const string VerifierTypeName =
        "TheUniversim.Archipelago.Core.Compatibility.GameContractVerifier";
    private const string InspectorTypeName =
        "TheUniversim.Archipelago.Core.Compatibility.ReflectionContractInspector";
    private const string ActivatorTypeName =
        "TheUniversim.Archipelago.Core.Compatibility.GameIntegrationActivator";

    [Fact]
    public void Fingerprint_capture_hashes_files_with_uppercase_sha256()
    {
        string directory = CreateDirectoryWithFile("Assembly-CSharp.dll", "abc");
        try
        {
            object fingerprint = CaptureFingerprint(directory, "Assembly-CSharp.dll");
            var hashes = Assert.IsAssignableFrom<IReadOnlyDictionary<string, string>>(
                ReadProperty(fingerprint, "AssemblySha256"));

            Assert.Equal(
                "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD",
                hashes["Assembly-CSharp.dll"]);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Gate_rejects_exact_fingerprint_when_a_required_symbol_is_missing()
    {
        string directory = CreateDirectoryWithFile("Assembly-CSharp.dll", "abc");
        try
        {
            object fingerprint = CaptureFingerprint(directory, "Assembly-CSharp.dll");
            var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Assembly-CSharp.dll"] =
                    "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD",
            };
            Array checks = CreateChecks(
                ("Research completion", true, "resolved"),
                ("World teardown", false, "method missing"));

            object result = Verify(fingerprint, expected, checks);

            Assert.False(Assert.IsType<bool>(ReadProperty(result, "IsCompatible")));
            var failures = Assert.IsAssignableFrom<IReadOnlyList<string>>(
                ReadProperty(result, "Failures"));
            Assert.Contains("World teardown: method missing", failures);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Gate_accepts_only_an_exact_fingerprint_with_all_required_symbols()
    {
        string directory = CreateDirectoryWithFile("Assembly-CSharp.dll", "abc");
        try
        {
            object fingerprint = CaptureFingerprint(directory, "Assembly-CSharp.dll");
            var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Assembly-CSharp.dll"] =
                    "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD",
            };
            Array checks = CreateChecks(("Research completion", true, "resolved"));

            object result = Verify(fingerprint, expected, checks);

            Assert.True(Assert.IsType<bool>(ReadProperty(result, "IsCompatible")));
            var failures = Assert.IsAssignableFrom<IReadOnlyList<string>>(
                ReadProperty(result, "Failures"));
            Assert.Empty(failures);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Gate_rejects_a_changed_assembly_even_when_symbols_still_resolve()
    {
        string directory = CreateDirectoryWithFile("Assembly-CSharp.dll", "abc");
        try
        {
            object fingerprint = CaptureFingerprint(directory, "Assembly-CSharp.dll");
            var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Assembly-CSharp.dll"] = new string('0', 64),
            };
            Array checks = CreateChecks(("Research completion", true, "resolved"));

            object result = Verify(fingerprint, expected, checks);

            Assert.False(Assert.IsType<bool>(ReadProperty(result, "IsCompatible")));
            var failures = Assert.IsAssignableFrom<IReadOnlyList<string>>(
                ReadProperty(result, "Failures"));
            Assert.Contains(
                failures,
                failure => failure.StartsWith(
                    "Assembly-CSharp.dll: SHA-256 mismatch",
                    StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Reflection_inspector_requires_the_exact_method_signature_and_static_shape()
    {
        object exact = InspectMethod(
            "exact method",
            typeof(ReflectionFixture).FullName!,
            "ExactMethod",
            "System.Boolean",
            isStatic: false,
            "System.String",
            "System.Boolean");
        object wrongParameters = InspectMethod(
            "changed method",
            typeof(ReflectionFixture).FullName!,
            "ExactMethod",
            "System.Boolean",
            isStatic: false,
            "System.Int32");

        Assert.True(Assert.IsType<bool>(ReadProperty(exact, "Passed")));
        Assert.False(Assert.IsType<bool>(ReadProperty(wrongParameters, "Passed")));
    }

    [Fact]
    public void Reflection_inspector_resolves_nonpublic_fields_by_exact_type()
    {
        object exact = InspectField(
            "stable id",
            typeof(ReflectionFixture).FullName!,
            "StableId",
            "System.String",
            isStatic: false);
        object wrongType = InspectField(
            "changed stable id",
            typeof(ReflectionFixture).FullName!,
            "StableId",
            "System.Int32",
            isStatic: false);

        Assert.True(Assert.IsType<bool>(ReadProperty(exact, "Passed")));
        Assert.False(Assert.IsType<bool>(ReadProperty(wrongType, "Passed")));
    }

    [Fact]
    public void Reflection_inspector_normalizes_nested_generic_byref_signatures()
    {
        object result = InspectMethod(
            "save load seam",
            typeof(ReflectionFixture).FullName!,
            "GenericByRefMethod",
            "System.Void",
            isStatic: false,
            "TheUniversim.Archipelago.Core.Tests.Compatibility.GameContractGateTests/GenericContainer`1<System.String>",
            "TheUniversim.Archipelago.Core.Tests.Compatibility.GameContractGateTests/GenericContainer`1<System.Int32>&");

        Assert.True(Assert.IsType<bool>(ReadProperty(result, "Passed")));
    }

    [Fact]
    public void Failed_contract_never_invokes_integration_activation()
    {
        string directory = CreateDirectoryWithFile("Assembly-CSharp.dll", "abc");
        try
        {
            object fingerprint = CaptureFingerprint(directory, "Assembly-CSharp.dll");
            var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Assembly-CSharp.dll"] = new string('0', 64),
            };
            object rejected = Verify(
                fingerprint,
                expected,
                CreateChecks(("symbols", true, "resolved")));
            int activations = 0;

            bool activated = TryActivate(rejected, () => activations++);

            Assert.False(activated);
            Assert.Equal(0, activations);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Compatible_contract_invokes_integration_activation_once()
    {
        string directory = CreateDirectoryWithFile("Assembly-CSharp.dll", "abc");
        try
        {
            object fingerprint = CaptureFingerprint(directory, "Assembly-CSharp.dll");
            var expected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Assembly-CSharp.dll"] =
                    "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD",
            };
            object accepted = Verify(
                fingerprint,
                expected,
                CreateChecks(("symbols", true, "resolved")));
            int activations = 0;

            bool activated = TryActivate(accepted, () => activations++);

            Assert.True(activated);
            Assert.Equal(1, activations);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static object CaptureFingerprint(string directory, params string[] files)
    {
        Type fingerprintType = RequireCoreType(FingerprintTypeName);
        MethodInfo? capture = fingerprintType.GetMethod(
            "CaptureFromDirectory",
            BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(capture);
        object? fingerprint = capture!.Invoke(null, new object[] { directory, files });
        Assert.NotNull(fingerprint);
        return fingerprint!;
    }

    private static Array CreateChecks(params (string Name, bool Passed, string Detail)[] values)
    {
        Type checkType = RequireCoreType(CheckTypeName);
        Array checks = Array.CreateInstance(checkType, values.Length);
        for (int index = 0; index < values.Length; index++)
        {
            object? check = Activator.CreateInstance(
                checkType,
                values[index].Name,
                values[index].Passed,
                values[index].Detail);
            Assert.NotNull(check);
            checks.SetValue(check, index);
        }

        return checks;
    }

    private static object Verify(
        object fingerprint,
        IReadOnlyDictionary<string, string> expected,
        Array checks)
    {
        Type verifierType = RequireCoreType(VerifierTypeName);
        MethodInfo? verify = verifierType.GetMethod(
            "Verify",
            BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(verify);
        object? result = verify!.Invoke(null, new object[] { fingerprint, expected, checks });
        Assert.NotNull(result);
        return result!;
    }

    private static object InspectMethod(
        string checkName,
        string typeName,
        string methodName,
        string returnType,
        bool isStatic,
        params string[] parameterTypes)
    {
        Type inspectorType = RequireCoreType(InspectorTypeName);
        MethodInfo? inspect = inspectorType.GetMethod(
            "CheckMethod",
            BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(inspect);
        object? result = inspect!.Invoke(
            null,
            new object[]
            {
                typeof(GameContractGateTests).Assembly,
                checkName,
                typeName,
                methodName,
                returnType,
                isStatic,
                parameterTypes,
            });
        Assert.NotNull(result);
        return result!;
    }

    private static object InspectField(
        string checkName,
        string typeName,
        string fieldName,
        string fieldType,
        bool isStatic)
    {
        Type inspectorType = RequireCoreType(InspectorTypeName);
        MethodInfo? inspect = inspectorType.GetMethod(
            "CheckField",
            BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(inspect);
        object? result = inspect!.Invoke(
            null,
            new object[]
            {
                typeof(GameContractGateTests).Assembly,
                checkName,
                typeName,
                fieldName,
                fieldType,
                isStatic,
            });
        Assert.NotNull(result);
        return result!;
    }

    private static bool TryActivate(object verificationResult, Action activation)
    {
        Type activatorType = RequireCoreType(ActivatorTypeName);
        MethodInfo? method = activatorType.GetMethod(
            "TryActivate",
            BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(method);
        object? result = method!.Invoke(null, new object[] { verificationResult, activation });
        return Assert.IsType<bool>(result);
    }

    private static object? ReadProperty(object instance, string propertyName)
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

    private static string CreateDirectoryWithFile(string fileName, string contents)
    {
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, fileName), contents);
        return directory;
    }

    private sealed class ReflectionFixture
    {
#pragma warning disable CS0414
        private readonly string StableId = "fixture";
#pragma warning restore CS0414

        public bool ExactMethod(string value, bool enabled) => value.Length > 0 && enabled;

        private void GenericByRefMethod(
            GenericContainer<string> value,
            out GenericContainer<int> output)
        {
            output = new GenericContainer<int>();
        }
    }


    private sealed class GenericContainer<T>
    {
    }
}
