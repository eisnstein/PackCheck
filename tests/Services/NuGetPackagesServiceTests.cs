using PackCheck.Data;
using PackCheck.Services;
using PackCheck.Tests.Factories;
using PackCheck.Tests.Fakes;
using Spectre.Console;
using Spectre.Console.Testing;

namespace PackCheck.Tests.Services;

public class NuGetPackagesServiceTests
{
    [Test]
    [Arguments(1)]
    [Arguments(3)]
    // 12 * (100.0 / 12) is 99.99999999999999 when added up step by step
    [Arguments(12)]
    [Arguments(36)]
    public async Task ProgressEndsAt100Percent(int packageCount)
    {
        var output = await RunWithProgressAsync(packageCount);

        await Assert.That(output).Contains("100%");
    }

    [Test]
    public async Task ShowsNoProgress_When_ThereAreNoPackages()
    {
        var output = await RunWithProgressAsync(0);

        await Assert.That(output).IsEmpty();
    }

    private static async Task<string> RunWithProgressAsync(int packageCount)
    {
        List<Package> packages = Enumerable.Range(0, packageCount)
            .Select(_ => PackageFactory.Create("NuGet.Protocol", "6.2.1", "7.6.0"))
            .ToList();

        // The progress bar is written to the static console
        var originalConsole = AnsiConsole.Console;
        using var console = new TestConsole().Interactive();
        console.Profile.Capabilities.Ansi = true;
        AnsiConsole.Console = console;

        try
        {
            await new NuGetPackagesService(new FakeNuGetApiService()).GetPackagesDataFromNugetRepositoryAsync(packages);
        }
        finally
        {
            AnsiConsole.Console = originalConsole;
        }

        return console.Output;
    }
}
