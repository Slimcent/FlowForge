using FlowForge.Data.Extensions;
using FlowForge.Models.Configurations;
using Microsoft.Data.SqlClient;
using Xunit;

namespace FlowForge.UnitTests.Data.Extensions;

public class DatabaseConnStringBuilderTests
{
    private const string WindowsConnection = "Server=local;Database=FlowForgeDb;Integrated Security=true;Connect Timeout=60;Encrypt=false;TrustServerCertificate=true;MultipleActiveResultSets=true";
    private const string SqlConnection = "Server=local;Database=FlowForgeDb;User ID=existing;Password=sample;Encrypt=false";

    [Fact]
    public void NullConfigurationPreservesWindowsAuthentication()
    {
        DatabaseConfig? configuration = null;
        SqlConnectionStringBuilder result = new(configuration.BuildConnectionString(WindowsConnection));

        Assert.True(result.IntegratedSecurity);
        Assert.Equal(SqlAuthenticationMethod.NotSpecified, result.Authentication);
        Assert.Equal("local", result.DataSource);
        Assert.Equal("FlowForgeDb", result.InitialCatalog);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankOverridesPreserveAllExistingSettings(string blank)
    {
        DatabaseConfig configuration = new() { Host = blank, Name = blank, Username = blank, Password = blank };

        Assert.Equal(new SqlConnectionStringBuilder(WindowsConnection).ConnectionString, configuration.BuildConnectionString(WindowsConnection));
        Assert.Equal(new SqlConnectionStringBuilder(SqlConnection).ConnectionString, configuration.BuildConnectionString(SqlConnection));
    }

    [Theory]
    [InlineData(" other ", null, "other", "FlowForgeDb")]
    [InlineData(null, " reports ", "local", "reports")]
    [InlineData(" other ", " reports ", "other", "reports")]
    public void HostAndNameOverridesOnlyChangeTheSpecifiedValues(string? host, string? name, string expectedHost, string expectedName)
    {
        DatabaseConfig configuration = new() { Host = host, Name = name };
        SqlConnectionStringBuilder result = new(configuration.BuildConnectionString(WindowsConnection));

        Assert.Equal(expectedHost, result.DataSource);
        Assert.Equal(expectedName, result.InitialCatalog);
        Assert.True(result.IntegratedSecurity);
        Assert.Equal(60, result.ConnectTimeout);
        Assert.True(result.MultipleActiveResultSets);
        Assert.True(result.TrustServerCertificate);
        Assert.Equal(SqlConnectionEncryptOption.Optional, result.Encrypt);
    }

    [Theory]
    [InlineData(SqlConnection, SqlAuthenticationMethod.NotSpecified)]
    [InlineData(SqlConnection + ";Authentication=Sql Password", SqlAuthenticationMethod.SqlPassword)]
    public void ExistingSqlCredentialsArePreservedWithoutAnOverride(string connection, SqlAuthenticationMethod authentication)
    {
        DatabaseConfig configuration = new() { Name = "reports" };
        SqlConnectionStringBuilder result = new(configuration.BuildConnectionString(connection));

        Assert.False(result.IntegratedSecurity);
        Assert.Equal(authentication, result.Authentication);
        Assert.Equal("existing", result.UserID);
        Assert.Equal("sample", result.Password);
        Assert.Equal("reports", result.InitialCatalog);
    }

    [Theory]
    [InlineData(WindowsConnection)]
    [InlineData(SqlConnection)]
    [InlineData(null)]
    public void PairedCredentialsSelectSqlPasswordAuthentication(string? connection)
    {
        DatabaseConfig configuration = new() { Host = "override", Name = "reports", Username = " user ", Password = "sample=one;two" };
        SqlConnectionStringBuilder result = new(configuration.BuildConnectionString(connection));

        Assert.Equal("override", result.DataSource);
        Assert.Equal("reports", result.InitialCatalog);
        Assert.False(result.IntegratedSecurity);
        Assert.Equal(SqlAuthenticationMethod.SqlPassword, result.Authentication);
        Assert.Equal("user", result.UserID);
        Assert.Equal("sample=one;two", result.Password);
    }

    [Theory]
    [InlineData(null, "private-sample")]
    [InlineData("private-sample", null)]
    [InlineData(" ", "private-sample")]
    [InlineData("private-sample", "")]
    public void PartialOverridesAreRejectedEvenWithExistingCredentials(string? username, string? password)
    {
        DatabaseConfig configuration = new() { Username = username, Password = password };
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => configuration.BuildConnectionString(SqlConnection));

        Assert.Contains("must be supplied together", error.Message);
        Assert.DoesNotContain("private-sample", error.ToString());
    }

    [Theory]
    [InlineData(null, "SQL Server host")]
    [InlineData("Database=private-sample;Integrated Security=true", "SQL Server host")]
    [InlineData("Server=private-sample;Integrated Security=true", "database name")]
    [InlineData("Server=local;Database=db;User ID=private-sample", "requires a username and password")]
    [InlineData("Server=local;Database=db;Password=private-sample", "requires a username and password")]
    [InlineData("Server=local;Database=private-sample", "requires a username and password")]
    [InlineData("Server=local;Database=db;Integrated Security=true;Authentication=Sql Password;User ID=u;Password=private-sample", "Integrated Security cannot be combined")]
    [InlineData("Server=local;Database=db;private-sample=bad", "not a valid SQL Server connection string")]
    [InlineData("Server=local;Database=db;Password='private-sample", "not a valid SQL Server connection string")]
    [InlineData("Server=local;Database=db;Connect Timeout=private-sample", "invalid SQL Server setting")]
    [InlineData("Server=local;Database=db;Connect Timeout=999999999999999;Password=private-sample", "invalid SQL Server setting")]
    public void InvalidConfigurationReportsTheProblemWithoutExposingValues(string? connection, string message)
    {
        DatabaseConfig? configuration = null;
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => configuration.BuildConnectionString(connection));

        Assert.Contains(message, error.Message);
        Assert.DoesNotContain("private-sample", error.ToString());
    }
}
