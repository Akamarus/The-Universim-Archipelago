using System.Reflection;

namespace TheUniversim.Archipelago.Core.Compatibility;

public static class ReflectionContractInspector
{
    private const BindingFlags AllMembers =
        BindingFlags.Instance |
        BindingFlags.Static |
        BindingFlags.Public |
        BindingFlags.NonPublic;

    public static ContractCheckResult CheckMethod(
        Assembly assembly,
        string checkName,
        string typeName,
        string methodName,
        string returnTypeName,
        bool isStatic,
        params string[] parameterTypeNames)
    {
        Type? type = assembly.GetType(typeName, throwOnError: false);
        if (type is null)
        {
            return new ContractCheckResult(checkName, false, $"type missing: {typeName}");
        }

        MethodInfo? method = type
            .GetMethods(AllMembers)
            .SingleOrDefault(candidate =>
                candidate.Name == methodName
                && candidate.IsStatic == isStatic
                && FormatTypeName(candidate.ReturnType) == returnTypeName
                && candidate.GetParameters()
                    .Select(parameter => FormatTypeName(parameter.ParameterType))
                    .SequenceEqual(parameterTypeNames, StringComparer.Ordinal));

        return method is null
            ? new ContractCheckResult(checkName, false, $"exact method missing: {typeName}.{methodName}")
            : new ContractCheckResult(checkName, true, "resolved");
    }

    public static ContractCheckResult CheckField(
        Assembly assembly,
        string checkName,
        string typeName,
        string fieldName,
        string fieldTypeName,
        bool isStatic)
    {
        Type? type = assembly.GetType(typeName, throwOnError: false);
        if (type is null)
        {
            return new ContractCheckResult(checkName, false, $"type missing: {typeName}");
        }

        FieldInfo? field = type
            .GetFields(AllMembers)
            .SingleOrDefault(candidate =>
                candidate.Name == fieldName
                && candidate.IsStatic == isStatic
                && FormatTypeName(candidate.FieldType) == fieldTypeName);

        return field is null
            ? new ContractCheckResult(checkName, false, $"exact field missing: {typeName}.{fieldName}")
            : new ContractCheckResult(checkName, true, "resolved");
    }

    private static string FormatTypeName(Type type)
    {
        if (type.IsByRef)
        {
            return $"{FormatTypeName(type.GetElementType()!)}&";
        }

        if (type.IsGenericType)
        {
            string definition = type.GetGenericTypeDefinition().FullName!
                .Replace('+', '/');
            string arguments = string.Join(
                ",",
                type.GetGenericArguments().Select(FormatTypeName));
            return $"{definition}<{arguments}>";
        }

        return (type.FullName ?? type.Name).Replace('+', '/');
    }
}
