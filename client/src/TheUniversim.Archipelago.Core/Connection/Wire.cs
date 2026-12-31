using System.Text;
namespace TheUniversim.Archipelago.Core.Connection;

// Each private pipe message occupies one ASCII line, even for Unicode player names.
public static class Wire
{
    public static string Pack(params object[] fields) =>
        string.Join("|",fields.Select(f=>Convert.ToBase64String(Encoding.UTF8.GetBytes(f.ToString()!))));
    public static string[] Read(string line) =>
        line.TrimStart('\uFEFF').Split('|').Select(s=>Encoding.UTF8.GetString(Convert.FromBase64String(s))).ToArray();
    public static string[] Rows(string data) => data.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
    public static long[] Ids(string data) => Rows(data).Select(long.Parse).ToArray();
}
