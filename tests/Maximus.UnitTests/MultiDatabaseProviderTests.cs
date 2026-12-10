using System.Data.Common;
using Maximus.Configuration;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Infrastructure.Sql.Factory;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Maximus.UnitTests;

public sealed class MultiDatabaseProviderTests
{
    [Theory]
    [InlineData("SqlServer", "Server=localhost;Database=CCS_Test;Trusted_Connection=True;", "SqlServer")]
    [InlineData("PostgreSql", "Host=localhost;Port=5432;Database=ccs_test;Username=ccs;Password=secret", "Npgsql")]
    [InlineData("Sqlite", "Data Source=ccs_test.db", "Sqlite")]
    [InlineData("Oracle", "Data Source=localhost:1521/FREEPDB1;User Id=ccs;Password=secret;", "Oracle")]
    public void CcsDbContextFactory_ConfiguresExpectedProvider(string provider, string connStr, string expectedExtFragment)
    {
        var builder = new DbContextOptionsBuilder<CcsDbContext>();
        CcsDbContextFactory.Configure(builder, new DatabaseOptions
        {
            Provider = provider,
            ConnectionString = connStr,
            CommandTimeoutSeconds = 30
        });

        var extNames = builder.Options.Extensions.Select(e => e.GetType().FullName ?? "").ToList();
        Assert.Contains(extNames, n => n.Contains(expectedExtFragment, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CcsDbContextFactory_RejectsUnknownProvider()
    {
        var builder = new DbContextOptionsBuilder<CcsDbContext>();
        var ex = Assert.Throws<NotSupportedException>(() =>
            CcsDbContextFactory.Configure(builder, new DatabaseOptions
            {
                Provider = "UnknownDb",
                ConnectionString = "Data Source=test"
            }));

        Assert.Contains("Oracle", ex.Message);
    }

    [Theory]
    [InlineData("Server=192.168.1.10;Database=CCS_Data;User Id=sa;Password=x;", "192.168.1.10", "CCS_Data")]
    [InlineData("Host=pg.plant.local;Port=5432;Database=ccs_prod;Username=ccs;Password=x", "pg.plant.local", "ccs_prod")]
    [InlineData("Server=mysql.plant.local;Port=3306;Database=ccs_prod;Uid=ccs;Pwd=x;", "mysql.plant.local", "ccs_prod")]
    [InlineData("Data Source=ora.plant.local:1521/FREEPDB1;User Id=ccs_user;Password=x;", "ora.plant.local:1521/FREEPDB1", "ccs_user")]
    public void DbConnectionStringBuilder_ExtractsTargetAcrossAllProviders(string connStr, string expectedSource, string expectedCatalog)
    {
        var csb = new DbConnectionStringBuilder { ConnectionString = connStr };
        string GetCsb(params string[] keys) => keys
            .Select(k => csb.TryGetValue(k, out var v) ? v?.ToString() : null)
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";

        var ds = GetCsb("Data Source", "Server", "Host");
        var cat = GetCsb("Initial Catalog", "Database", "Service Name", "User ID");

        Assert.Equal(expectedSource, ds);
        Assert.Equal(expectedCatalog, cat);
    }
}
