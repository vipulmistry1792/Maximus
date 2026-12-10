using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Maximus.Application.Audit;
using Maximus.Core.Abstractions;
using Maximus.Infrastructure.Sql.Repositories;
using Xunit;

namespace Maximus.UnitTests;

public class AuditServiceTests : IClassFixture<SqliteContextFixture>
{
    private readonly SqliteContextFixture _fx;

    public AuditServiceTests(SqliteContextFixture fx)
    {
        _fx = fx;
        using var ctx = _fx.CreateContext();
        ctx.AuditHistory.RemoveRange(ctx.AuditHistory);
        ctx.SaveChanges();
    }

    private AuditService NewService() =>
        new(new EfUnitOfWork(_fx.CreateContext()), NullLogger<AuditService>.Instance);

    private static AuditEntry Entry(string action) =>
        new("operator1", action, "routine", "old", "new", "comment", "Approved by operator1");

    [Fact]
    public async Task Records_chain_and_verifies()
    {
        var svc = NewService();
        await svc.RecordAsync(Entry("BatchApprove"), default);
        await svc.RecordAsync(Entry("RecipeEdit"), default);

        (await NewService().VerifyChainAsync(default)).Should().BeTrue();
    }

    [Fact]
    public async Task Tampering_breaks_chain()
    {
        var svc = NewService();
        await svc.RecordAsync(Entry("BatchApprove"), default);

        // Tamper directly in the store.
        await using (var ctx = _fx.CreateContext())
        {
            var row = ctx.AuditHistory.OrderByDescending(x => x.Id).First();
            row.NewValue = "tampered";
            await ctx.SaveChangesAsync();
        }

        (await NewService().VerifyChainAsync(default)).Should().BeFalse();
    }
}
