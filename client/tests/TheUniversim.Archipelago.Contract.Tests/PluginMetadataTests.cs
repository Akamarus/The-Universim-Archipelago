using Mono.Cecil;

namespace TheUniversim.Archipelago.Contract.Tests;

public sealed class PluginMetadataTests
{
    [Fact]
    public void Plugin_has_permanent_identity_and_Universim_process_filter()
    {
        string pluginAssemblyPath = Path.Combine(
            AppContext.BaseDirectory,
            "TheUniversim.Archipelago.dll");
        using AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(pluginAssemblyPath);

        TypeDefinition? plugin = assembly.MainModule.Types.SingleOrDefault(type =>
            type.FullName == "TheUniversim.Archipelago.Plugin.UniversimPlugin");

        Assert.NotNull(plugin);
        CustomAttribute identity = Assert.Single(
            plugin!.CustomAttributes,
            attribute => attribute.AttributeType.FullName == "BepInEx.BepInPlugin");
        Assert.Equal("com.akamarus.theuniversim.archipelago", identity.ConstructorArguments[0].Value);
        Assert.Equal("The Universim Archipelago", identity.ConstructorArguments[1].Value);

        Assert.Equal("0.5.4", identity.ConstructorArguments[2].Value);

        CustomAttribute process = Assert.Single(
            plugin.CustomAttributes,
            attribute => attribute.AttributeType.FullName == "BepInEx.BepInProcess");
        Assert.Equal("The Universim.exe", process.ConstructorArguments[0].Value);
    }
}
