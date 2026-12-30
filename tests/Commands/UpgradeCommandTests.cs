using PackCheck.Commands;
using Spectre.Console.Cli;
using Spectre.Console.Cli.Testing;
using Spectre.Console.Testing;

namespace PackCheck.Tests.Commands;

public class UpgradeCommandTests
{
    [Before(Test)]
    public void Setup()
    {
        TestHelper.LoadTestCsProjFile();
    }

    [After(Test)]
    public void TearDown()
    {
        TestHelper.DeleteTestCsProjFile();
        TestHelper.DeleteConfig();
    }

    [Test]
    public async Task Upgrade_UsesCpmFileFromConfig_InsteadOfCsProjInCurrentDirectory()
    {
        // test.csproj is in the current directory, but the config points to a
        // CPM file with a non-default name, which is not auto-detected.
        var pathToCpmFile = Path.Combine(Directory.GetCurrentDirectory(), "custom.props");
        await File.WriteAllTextAsync(pathToCpmFile, """
            <Project>
              <ItemGroup>
                <PackageVersion Include="NuGet.Protocol" Version="6.2.1" />
              </ItemGroup>
            </Project>
            """);
        await File.WriteAllTextAsync(".packcheckrc.json", """{ "CpmFile": "custom.props" }""");
        var csProjBefore = await File.ReadAllTextAsync("test.csproj");

        try
        {
            var app = TestHelper.CreateCommandAppTester();
            app.Configure(config =>
            {
                config.PropagateExceptions();
                config.AddCommand<UpgradeCommand>("upgrade");
            });

            CommandAppResult result = app.Run(["upgrade"]);

            await Assert.That(result.ExitCode).IsEqualTo(0);
            await Assert.That(await File.ReadAllTextAsync(pathToCpmFile)).Contains("<PackageVersion Include=\"NuGet.Protocol\" Version=\"7.6.0\" />");
            await Assert.That(await File.ReadAllTextAsync("test.csproj")).IsEqualTo(csProjBefore);
        }
        finally
        {
            File.Delete(pathToCpmFile);
        }
    }

    [Test]
    public async Task Upgrade_MatchesPackageNameCaseInsensitive()
    {
        var app = TestHelper.CreateCommandAppTester();
        app.Configure(config =>
        {
            config.PropagateExceptions();
            config.AddCommand<UpgradeCommand>("upgrade");
        });

        CommandAppResult result = app.Run(["upgrade", "nuget.protocol"]);

        var fileContent = await File.ReadAllTextAsync("test.csproj");
        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(fileContent).Contains("<PackageReference Include=\"NuGet.Protocol\" Version=\"7.6.0\" />");
        await Assert.That(fileContent).Contains("<PackageReference Include=\"NuGet.Versioning\" Version=\"6.2.1\" />");
    }

    [Test]
    public async Task Interactive_SpaceOnAllPackages_UpgradesAll()
    {
        CommandAppResult result = RunInteractive(["upgrade", "-i"], ConsoleKey.Spacebar, ConsoleKey.Enter);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Output).Contains("All packages");
        await AssertVersions("7.6.0", "6.3.0", "0.44.1");
    }

    [Test]
    public async Task Interactive_SpaceTwiceOnAllPackages_UpgradesNothing()
    {
        var before = await File.ReadAllTextAsync("test.csproj");

        CommandAppResult result = RunInteractive(
            ["upgrade", "-i"], ConsoleKey.Spacebar, ConsoleKey.Spacebar, ConsoleKey.Enter);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Output).Contains("No packages selected to upgrade.");
        await Assert.That(await File.ReadAllTextAsync("test.csproj")).IsEqualTo(before);
    }

    [Test]
    public async Task Interactive_DeselectOnePackageAfterSelectingAll_UpgradesTheOthers()
    {
        // The first package below the "All packages" row is NuGet.Protocol
        CommandAppResult result = RunInteractive(
            ["upgrade", "-i"], ConsoleKey.Spacebar, ConsoleKey.DownArrow, ConsoleKey.Spacebar, ConsoleKey.Enter);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await AssertVersions("6.2.1", "6.3.0", "0.44.1");
    }

    [Test]
    public async Task Interactive_SelectOnePackage_UpgradesOnlyThatPackage()
    {
        CommandAppResult result = RunInteractive(
            ["upgrade", "-i"], ConsoleKey.DownArrow, ConsoleKey.Spacebar, ConsoleKey.Enter);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await AssertVersions("7.6.0", "6.2.1", "0.44.0");
    }

    [Test]
    public async Task Interactive_SinglePackage_HasNoAllPackagesRow()
    {
        CommandAppResult result = RunInteractive(
            ["upgrade", "NuGet.Protocol", "-i"], ConsoleKey.Spacebar, ConsoleKey.Enter);

        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Output).DoesNotContain("All packages");
        await AssertVersions("7.6.0", "6.2.1", "0.44.0");
    }

    private static CommandAppResult RunInteractive(string[] args, params ConsoleKey[] keys)
    {
        var app = TestHelper.CreateCommandAppTester();
        app.Configure(config =>
        {
            config.PropagateExceptions();
            config.AddCommand<UpgradeCommand>("upgrade");
        });

        // The prompt needs a console that is interactive and supports ANSI
        app.Console.Interactive();
        app.Console.Profile.Capabilities.Ansi = true;

        foreach (var key in keys)
        {
            app.Console.Input.PushKey(key);
        }

        return app.Run(args);
    }

    private static async Task AssertVersions(string nuGetProtocol, string nuGetVersioning, string spectreConsole)
    {
        var fileContent = await File.ReadAllTextAsync("test.csproj");
        await Assert.That(fileContent).Contains($"<PackageReference Include=\"NuGet.Protocol\" Version=\"{nuGetProtocol}\" />");
        await Assert.That(fileContent).Contains($"<PackageReference Include=\"NuGet.Versioning\" Version=\"{nuGetVersioning}\" />");
        await Assert.That(fileContent).Contains($"<PackageReference Include=\"Spectre.Console\" Version=\"{spectreConsole}\" />");
    }
}
