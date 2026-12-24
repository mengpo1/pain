using System.Text.RegularExpressions;

namespace TopDown.Tests;

/// <summary>
/// Anomaly #50: the simulation never calls a float function of the system's maths library. Their last bit changes from one
/// system to the next, and one bit is enough to change a fight: the double function rounded to float (Geo.ToAngle, Geo.Sin,
/// Geo.Cos, Geo.Asin, Geo.Exp) gives the same value everywhere. Square roots are exact and stay allowed.
/// </summary>
public class PortableSimulationTests
{
    private static readonly Regex Forbidden = new(
        @"\b(?:MathF|float|Single|Vector[234]?)\.(?:Sin|Cos|SinCos|Tan|Asin|Acos|Atan|Atan2|Sinh|Cosh|Tanh|Asinh|Acosh|Atanh|Exp\w*|Log\w*|Pow|Cbrt|RootN|Hypot|\w*Pi|\w*Estimate)\s*\(");

    private static string Source
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d is not null && !File.Exists(Path.Combine(d.FullName, "TopDown.slnx"))) d = d.Parent;
            return Path.Combine(d?.FullName ?? throw new InvalidOperationException("Repository root not found."), "src");
        }
    }

    [Fact]
    public void The_simulation_calls_no_function_that_depends_on_the_machine()
    {
        var found = new List<string>();
        int files = 0;
        foreach (string project in new[] { "TopDown.Core", "TopDown.Content" })
        {
            foreach (string file in Directory.GetFiles(Path.Combine(Source, project), "*.cs", SearchOption.AllDirectories))
            {
                string[] parts = Path.GetRelativePath(Source, file).Split(Path.DirectorySeparatorChar);
                // Presentation only draws (trembling, recoil): nothing of it comes back into the simulation.
                if (parts.Contains("obj") || parts.Contains("bin") || parts.Contains("Presentation")) continue;
                files++;
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                    if (Forbidden.IsMatch(lines[i])) found.Add($"{string.Join('/', parts)}:{i + 1}: {lines[i].Trim()}");
            }
        }

        Assert.True(files > 40, $"only {files} files read");
        Assert.True(found.Count == 0, "Use the portable functions of Geo (anomaly #50):\n" + string.Join("\n", found));
    }

    [Theory]
    [InlineData("MathF.Atan2(y, x)", true)]
    [InlineData("float.Sin(x)", true)]
    [InlineData("MathF.Pow(x, 2f)", true)]
    [InlineData("(float)Math.Atan2(y, x)", false)]
    [InlineData("MathF.Sqrt(x)", false)]
    [InlineData("Geo.Exp(-x)", false)]
    public void The_search_tells_them_apart(string code, bool forbidden) => Assert.Equal(forbidden, Forbidden.IsMatch(code));
}
