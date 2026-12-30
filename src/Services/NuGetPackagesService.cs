using NuGet.Versioning;
using PackCheck.Data;
using PackCheck.Exceptions;
using Spectre.Console;

namespace PackCheck.Services;

public class NuGetPackagesService(INuGetApiService nuGetApiService)
{
    private readonly object _lock = new();

    public async Task GetPackagesDataFromNugetRepositoryAsync(List<Package> packages, bool showProgress = true)
    {
        // E.g. the package to upgrade is not in the file
        if (packages.Count == 0)
        {
            return;
        }

        try
        {
            if (!showProgress)
            {
                await FetchPackagesDataAsync(null, packages);
                return;
            }

            await AnsiConsole.Progress()
                .Columns(new TaskDescriptionColumn(), new ProgressBarColumn(), new PercentageColumn())
                .StartAsync(async ctx =>
                {
                    // Count packages instead of percentages, as adding up fractions
                    // like 100.0 / 12 can end just below 100, which is shown as 99%
                    var task = ctx.AddTask(">", maxValue: packages.Count);

                    await FetchPackagesDataAsync(task, packages);

                    task.StopTask();
                });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // E.g. offline, behind a proxy or nuget.org is down. The message is
            // printed as markup by the commands, so the details are escaped.
            var baseMessage = ex.GetBaseException().Message;
            var details = ex.Message.Contains(baseMessage)
                ? ex.Message
                : $"{ex.Message} {baseMessage}";

            throw new NuGetFeedException(
                $"Could not fetch package versions from NuGet. {details.EscapeMarkup()}", ex);
        }
    }

    private async Task FetchPackagesDataAsync(ProgressTask? task, List<Package> packages)
    {
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = 4
        };

        await Parallel.ForEachAsync(packages, options, async (package, cancellationToken) =>
        {
            IEnumerable<NuGetVersion> result = await nuGetApiService.GetPackageVersions(package.PackageName, cancellationToken);
            List<NuGetVersion> versions = result.ToList();
            if (versions is { Count: > 0 })
            {
                package.LatestStableVersion = NuGetVersionService.GetLatestStableVersion(versions);
                package.LatestPrereleaseVersion = NuGetVersionService.GetLatestPrereleaseVersion(versions);
                package.LatestVersion = NuGetVersionService.GetLatestVersion(versions);
            }

            if (task is not null)
            {
                lock (_lock)
                {
                    task.Increment(1);
                }
            }
        });
    }
}
