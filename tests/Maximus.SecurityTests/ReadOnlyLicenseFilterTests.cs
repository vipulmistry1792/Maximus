using FluentAssertions;
using Maximus.ConfigUI.Filters;
using Maximus.Licensing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Moq;
using Xunit;

namespace Maximus.SecurityTests;

public class ReadOnlyLicenseFilterTests
{
    private static ActionExecutingContext MakeContext(string method, string controller, string action, bool ajax = false)
    {
        var httpCtx = new DefaultHttpContext();
        httpCtx.Request.Method = method;
        httpCtx.Request.Host = new HostString("localhost", 5000);
        if (ajax)
        {
            httpCtx.Request.Headers["X-Requested-With"] = "XMLHttpRequest";
        }

        var routeData = new RouteData();
        routeData.Values["controller"] = controller;
        routeData.Values["action"] = action;

        var actionContext = new ActionContext(httpCtx, routeData, new ActionDescriptor());
        return new ActionExecutingContext(
            actionContext,
            new List<IFilterMetadata>(),
            new Dictionary<string, object?>(),
            controller: new object());
    }

    private static ReadOnlyUnlicensedFilter CreateFilter(LicenseValidationResult status, out Mock<ITempDataDictionary> tempDataMock)
    {
        var lic = new Mock<ILicenseService>();
        lic.SetupGet(x => x.Current).Returns(status);

        tempDataMock = new Mock<ITempDataDictionary>();
        var tdFactory = new Mock<ITempDataDictionaryFactory>();
        tdFactory.Setup(x => x.GetTempData(It.IsAny<HttpContext>())).Returns(tempDataMock.Object);

        return new ReadOnlyUnlicensedFilter(lic.Object, tdFactory.Object);
    }

    [Fact]
    public async Task MissingLicense_AllowsGetRequests_ForViewing()
    {
        var filter = CreateFilter(LicenseValidationResult.Fail(LicenseStatus.Missing, "no license file"), out _);
        var ctx = MakeContext("GET", "Servers", "Index");
        bool nextCalled = false;

        await filter.OnActionExecutionAsync(ctx, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(ctx, new List<IFilterMetadata>(), new object()));
        });

        nextCalled.Should().BeTrue();
        ctx.Result.Should().BeNull();
    }

    [Theory]
    [InlineData("Servers", "Create")]
    [InlineData("Tags", "Delete")]
    [InlineData("Mappings", "Save")]
    [InlineData("Energy", "SaveMeter")]
    public async Task MissingLicense_BlocksPostMutations_ForHtmlForm(string ctrl, string act)
    {
        var filter = CreateFilter(LicenseValidationResult.Fail(LicenseStatus.Missing, "no license file"), out var tdMock);
        var ctx = MakeContext("POST", ctrl, act, ajax: false);
        bool nextCalled = false;

        await filter.OnActionExecutionAsync(ctx, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(ctx, new List<IFilterMetadata>(), new object()));
        });

        nextCalled.Should().BeFalse();
        ctx.Result.Should().BeOfType<RedirectToActionResult>();
        tdMock.VerifySet(d => d["err"] = It.Is<string>(s => s.Contains("View-only mode")), Times.Once);
    }

    [Fact]
    public async Task MissingLicense_Returns403Json_ForAjaxMutations()
    {
        var filter = CreateFilter(LicenseValidationResult.Fail(LicenseStatus.Expired, "expired"), out _);
        var ctx = MakeContext("POST", "Mappings", "BatchSave", ajax: true);
        bool nextCalled = false;

        await filter.OnActionExecutionAsync(ctx, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(ctx, new List<IFilterMetadata>(), new object()));
        });

        nextCalled.Should().BeFalse();
        var json = ctx.Result.Should().BeOfType<JsonResult>().Subject;
        json.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    [Theory]
    [InlineData("Account", "Login")]
    [InlineData("Account", "Setup")]
    [InlineData("Licensing", "Upload")]
    [InlineData("Mappings", "DryRunPreview")]
    [InlineData("Reporting", "TestConnection")]
    public async Task MissingLicense_AllowsAuth_LicensingUpload_AndReadOnlyInspection(string ctrl, string act)
    {
        var filter = CreateFilter(LicenseValidationResult.Fail(LicenseStatus.Missing, "missing"), out _);
        var ctx = MakeContext("POST", ctrl, act);
        bool nextCalled = false;

        await filter.OnActionExecutionAsync(ctx, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(ctx, new List<IFilterMetadata>(), new object()));
        });

        nextCalled.Should().BeTrue();
        ctx.Result.Should().BeNull();
    }

    [Fact]
    public async Task ValidLicense_AllowsPostMutations()
    {
        var ok = LicenseValidationResult.Ok(new LicenseInfo { MachineName = "TEST", Edition = "Enterprise" });
        var filter = CreateFilter(ok, out _);
        var ctx = MakeContext("POST", "Tags", "Save");
        bool nextCalled = false;

        await filter.OnActionExecutionAsync(ctx, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(ctx, new List<IFilterMetadata>(), new object()));
        });

        nextCalled.Should().BeTrue();
        ctx.Result.Should().BeNull();
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task QueueWriter_RespectsLicenseStatus(bool licenseValid, int expectedSinkCalls)
    {
        var q = new Maximus.Infrastructure.Queue.BackgroundTaskQueue(10);
        var metrics = Mock.Of<Maximus.Core.Abstractions.IMetrics>();
        var pipeOpts = new Maximus.Configuration.PipelineOptions
        {
            BatchSize = 1,
            BatchFlushIntervalMs = 100,
            WriterParallelism = 1,
            RetryCount = 1
        };
        var pol = new Maximus.Infrastructure.Resilience.ResiliencePolicyFactory(
            pipeOpts, Microsoft.Extensions.Logging.Abstractions.NullLogger<Maximus.Infrastructure.Resilience.ResiliencePolicyFactory>.Instance);

        var sinkMock = new Mock<Maximus.Core.Abstractions.ITagDataSink>();
        sinkMock.SetupGet(s => s.Name).Returns("TestSink");
        sinkMock.Setup(s => s.WriteBatchAsync(It.IsAny<IReadOnlyList<Maximus.Core.Domain.TagReading>>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

        var dispatcher = new Maximus.Application.Pipeline.BatchDispatcher(
            new[] { sinkMock.Object },
            metrics,
            pol.Executor,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Maximus.Application.Pipeline.BatchDispatcher>.Instance,
            pipeOpts);

        var licMock = new Mock<ILicenseService>();
        licMock.SetupGet(x => x.Current).Returns(licenseValid
            ? LicenseValidationResult.Ok(new LicenseInfo { MachineName = "TEST", Edition = "Enterprise" })
            : LicenseValidationResult.Fail(LicenseStatus.Missing, "no license file"));

        var svc = new Maximus.Services.QueueWriterHostedService(
            q,
            dispatcher,
            metrics,
            Microsoft.Extensions.Options.Options.Create(pipeOpts),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Maximus.Services.QueueWriterHostedService>.Instance,
            licMock.Object);

        await svc.StartAsync(CancellationToken.None);
        await q.EnqueueAsync(new Maximus.Core.Domain.TagReading
        {
            Machine = "M1", ServerId = "S1", DeviceId = "D1", TagName = "T1",
            Value = 42.0, Quality = Maximus.Core.Enums.Quality.Good, SourceTimestamp = DateTimeOffset.UtcNow
        }, CancellationToken.None);

        await Task.Delay(250);
        await svc.StopAsync(CancellationToken.None);

        sinkMock.Verify(
            s => s.WriteBatchAsync(It.IsAny<IReadOnlyList<Maximus.Core.Domain.TagReading>>(), It.IsAny<CancellationToken>()),
            expectedSinkCalls == 0 ? Times.Never() : Times.AtLeastOnce());
    }
}
