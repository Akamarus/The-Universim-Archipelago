using System.Reflection;
using System.Text;

namespace TheUniversim.Archipelago.Core.Tests;

public sealed class LifecycleInfrastructureTests
{
    [Fact]
    public void Unload_and_reload_discards_late_callbacks_from_the_old_epoch()
    {
        object epoch = Create("TheUniversim.Archipelago.Core.Threading.WorldEpoch");
        object dispatcher = Create(
            "TheUniversim.Archipelago.Core.Threading.UnityMainThreadDispatcher");
        long firstEpoch = Invoke<long>(epoch, "BeginWorld");
        var applied = new List<string>();
        Invoke(dispatcher, "Enqueue", firstEpoch, (Action)(() => applied.Add("old")));

        Invoke(epoch, "CancelWorld");
        long secondEpoch = Invoke<long>(epoch, "BeginWorld");
        Invoke(dispatcher, "Enqueue", secondEpoch, (Action)(() => applied.Add("new")));

        int executed = Invoke<int>(dispatcher, "Drain", secondEpoch);

        Assert.Equal(1, executed);
        Assert.Equal(new[] { "new" }, applied);
        Assert.Equal(0, Read<int>(dispatcher, "PendingCount"));
        Assert.True(secondEpoch > firstEpoch);
    }

    [Fact]
    public async Task Serialized_writer_preserves_enqueue_order_for_one_file()
    {
        string directory = CreateTemporaryDirectory();
        string path = Path.Combine(directory, "state.json");
        try
        {
            object writer = Create(
                "TheUniversim.Archipelago.Core.Persistence.SerializedFileWriter");
            Task<bool> first = Invoke<Task<bool>>(
                writer,
                "Enqueue",
                7L,
                path,
                Encoding.UTF8.GetBytes("first"));
            Task<bool> second = Invoke<Task<bool>>(
                writer,
                "Enqueue",
                7L,
                path,
                Encoding.UTF8.GetBytes("second"));

            int written = await Invoke<Task<int>>(
                writer,
                "FlushAsync",
                7L,
                CancellationToken.None);

            Assert.Equal(2, written);
            Assert.True(await first);
            Assert.True(await second);
            Assert.Equal("second", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Serialized_writer_discards_a_pending_write_after_world_replacement()
    {
        string directory = CreateTemporaryDirectory();
        string path = Path.Combine(directory, "state.json");
        try
        {
            object writer = Create(
                "TheUniversim.Archipelago.Core.Persistence.SerializedFileWriter");
            Task<bool> stale = Invoke<Task<bool>>(
                writer,
                "Enqueue",
                3L,
                path,
                Encoding.UTF8.GetBytes("stale"));

            int written = await Invoke<Task<int>>(
                writer,
                "FlushAsync",
                5L,
                CancellationToken.None);

            Assert.Equal(0, written);
            Assert.False(await stale);
            Assert.False(File.Exists(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static object Create(string typeName)
    {
        Type type = RequireCoreType(typeName);
        object? instance = Activator.CreateInstance(type);
        Assert.NotNull(instance);
        return instance!;
    }

    private static void Invoke(object instance, string methodName, params object[] arguments)
    {
        MethodInfo method = RequireMethod(instance, methodName, arguments);
        method.Invoke(instance, arguments);
    }

    private static T Invoke<T>(object instance, string methodName, params object[] arguments)
    {
        MethodInfo method = RequireMethod(instance, methodName, arguments);
        object? result = method.Invoke(instance, arguments);
        return Assert.IsType<T>(result);
    }

    private static T Read<T>(object instance, string propertyName)
    {
        PropertyInfo? property = instance.GetType().GetProperty(propertyName);
        Assert.NotNull(property);
        return Assert.IsType<T>(property!.GetValue(instance));
    }

    private static MethodInfo RequireMethod(
        object instance,
        string methodName,
        IReadOnlyList<object> arguments)
    {
        MethodInfo? method = instance.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .SingleOrDefault(candidate =>
                candidate.Name == methodName
                && candidate.GetParameters().Length == arguments.Count);
        Assert.NotNull(method);
        return method!;
    }

    private static Type RequireCoreType(string fullName)
    {
        Assembly coreAssembly = Assembly.Load("TheUniversim.Archipelago.Core");
        Type? type = coreAssembly.GetType(fullName, throwOnError: false);
        Assert.NotNull(type);
        return type!;
    }

    private static string CreateTemporaryDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
