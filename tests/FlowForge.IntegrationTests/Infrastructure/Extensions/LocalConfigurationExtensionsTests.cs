using FlowForge.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace FlowForge.IntegrationTests.Infrastructure.Extensions;

public class LocalConfigurationExtensionsTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("flowforge-config-");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BothHostsLoadDevelopmentSettingsFromTheirContentRoot(bool api)
    {
        File.WriteAllText(Path.Combine(_directory.FullName, ".env"), "  # Local settings\n\n  ConnectionStrings__FlowForge = Server=local;Database=db;Integrated Security=true\nDatabase__Host=local\nDatabase__Password=\n");
        IHostApplicationBuilder builder = CreateBuilder(api, Environments.Development);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Database:Host"] = "override" });

        builder.AddLocalEnvironment();

        Assert.Equal("Server=local;Database=db;Integrated Security=true", builder.Configuration.GetConnectionString("FlowForge"));
        Assert.Equal("override", builder.Configuration["Database:Host"]);
        Assert.Equal(string.Empty, builder.Configuration["Database:Password"]);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Testing")]
    public void NonDevelopmentHostsIgnoreEvenMalformedFiles(string environment)
    {
        File.WriteAllText(Path.Combine(_directory.FullName, ".env"), "FlowForge__Local=loaded\ninvalid");
        IHostApplicationBuilder builder = CreateBuilder(false, environment);

        builder.AddLocalEnvironment();

        Assert.Null(builder.Configuration["FlowForge:Local"]);
    }

    [Fact]
    public void MissingFileDoesNotAddAConfigurationSource()
    {
        IHostApplicationBuilder builder = CreateBuilder(true, Environments.Development);
        int count = builder.Configuration.Sources.Count;

        builder.AddLocalEnvironment();

        Assert.Equal(count, builder.Configuration.Sources.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n  \n  # ignored=value\n# ignored\n")]
    public void EmptyAndCommentOnlyFilesSupplyNoSettings(string content)
    {
        File.WriteAllText(Path.Combine(_directory.FullName, ".env"), content);
        IHostApplicationBuilder builder = CreateBuilder(false, Environments.Development);

        builder.AddLocalEnvironment();

        Assert.Empty(builder.Configuration.Sources[0].Build(builder.Configuration).GetChildKeys([], null));
    }

    [Fact]
    public void NestedKeysAndValuesWithEqualsSignsStayInConfigurationOnly()
    {
        string key = $"FlowForge__{Guid.NewGuid():N}__Token";
        File.WriteAllText(Path.Combine(_directory.FullName, ".env"), $"  {key} = value=a=b==  ");
        IHostApplicationBuilder builder = CreateBuilder(true, Environments.Development);

        builder.AddLocalEnvironment();

        Assert.Equal("value=a=b==", builder.Configuration[key.Replace("__", ":")]);
        Assert.Null(Environment.GetEnvironmentVariable(key));
    }

    [Theory]
    [InlineData("private-sample")]
    [InlineData("=private-sample")]
    [InlineData("  =private-sample")]
    public void MalformedEntriesReportOnlyTheLineNumber(string entry)
    {
        File.WriteAllText(Path.Combine(_directory.FullName, ".env"), $"# comment\n\n{entry}");
        IHostApplicationBuilder builder = CreateBuilder(false, Environments.Development);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => builder.AddLocalEnvironment());

        Assert.Equal("Invalid local environment setting on line 3 of .env.", error.Message);
        Assert.DoesNotContain("private-sample", error.ToString());
    }

    private IHostApplicationBuilder CreateBuilder(bool api, string environment)
    {
        if (api)
        {
            return WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = _directory.FullName, EnvironmentName = environment });
        }

        return Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = _directory.FullName, EnvironmentName = environment });
    }

    public void Dispose()
    {
        _directory.Delete(recursive: true);
    }
}
