using System.Reflection;
using Maximus.ConfigUI.Controllers;
using Maximus.ConfigUI.Services;
using Maximus.Core.Security;
using Maximus.Infrastructure.Csv;
using Maximus.Infrastructure.Logging;
using Maximus.Infrastructure.Security;
using Maximus.Licensing;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;
using Xunit;

namespace Maximus.SecurityTests;

public class ApplicationWebAndSecretSecurityTests
{
    [Fact]
    public void SecretProtection_DpapiRoundTrip_EnvResolution_AndRedaction()
    {
        var svc = new SecretProtectionService();
        var original = "Super$ecret!Pass#2026";
        var cipher = svc.Protect(original);
        cipher.Should().StartWith("dpapi:");
        cipher.Should().NotContain(original);
        svc.Unprotect(cipher).Should().Be(original);

        string envVar = $"CCS_TEST_SEC_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(envVar, "EnvSecret#99");
        try
        {
            svc.ResolveSecret($"env:{envVar}").Should().Be("EnvSecret#99");
            string conn = $"Server=sql01;Database=CCS;User Id=sa;Password={cipher};";
            var resolved = svc.ResolveConnectionString(conn);
            resolved.Should().Contain("Password=Super$ecret!Pass#2026;");

            var redacted = svc.RedactConnectionString(resolved);
            redacted.Should().Contain("Password=***REDACTED***");
            redacted.Should().NotContain("Super$ecret!Pass#2026");
        }
        finally
        {
            Environment.SetEnvironmentVariable(envVar, null);
        }

        svc.RedactSecrets("mqtt://alice:MyBrokerPass@broker.local:8883")
            .Should().Be("mqtt://alice:***REDACTED***@broker.local:8883");
    }

    [Fact]
    public void SecretRedactingEnricher_ScrubsSensitiveStructuredProperties()
    {
        var enricher = new SecretRedactingEnricher();
        var template = new MessageTemplateParser().Parse("Test event");
        var props = new[]
        {
            new LogEventProperty("Password", new ScalarValue("TopSecret123")),
            new LogEventProperty("Connection", new ScalarValue("Server=db;Pwd=SqlPass!123;"))
        };
        var evt = new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Information, null, template, props);

        var factory = new Mock<ILogEventPropertyFactory>();
        factory.Setup(f => f.CreateProperty(It.IsAny<string>(), It.IsAny<object?>(), It.IsAny<bool>()))
               .Returns<string, object?, bool>((n, v, _) => new LogEventProperty(n, new ScalarValue(v)));

        enricher.Enrich(evt, factory.Object);

        evt.Properties["Password"].ToString().Should().Contain("***REDACTED***");
        evt.Properties["Connection"].ToString().Should().NotContain("SqlPass!123");
    }

    [Theory]
    [InlineData("=cmd|'/C calc'!A0", "'=cmd|'/C calc'!A0")]
    [InlineData("+1+1", "'+1+1")]
    [InlineData("-1+1", "'-1+1")]
    [InlineData("@SUM(1,1)", "'@SUM(1,1)")]
    [InlineData("\t=HYPERLINK(\"http://evil\")", "'\t=HYPERLINK(\"http://evil\")")]
    [InlineData("-45.67", "-45.67")] // Negative numbers remain pure numbers!
    public void CsvAndDomainValidation_NeutralizesSpreadsheetFormulaInjection(string input, string expected)
    {
        DomainValidation.SanitizeSpreadsheetCell(input).Should().Be(expected);
        CsvTagLogger.Esc(input).Should().Contain(expected.Replace("\"", "\"\""));
    }

    [Fact]
    public void DesktopSettingsService_BlocksArbitraryPathTraversal()
    {
        var cfg = new ConfigurationBuilder().Build();
        var env = new Mock<IWebHostEnvironment>();
        env.Setup(e => e.ContentRootPath).Returns(AppContext.BaseDirectory);

        var svc = new DesktopSettingsService(cfg, env.Object, NullLogger<DesktopSettingsService>.Instance);
        Action act = () => svc.Resolve(@"C:\Windows\System32\drivers\etc\hosts");
        act.Should().Throw<UnauthorizedAccessException>();
    }

    [Fact]
    public void LicenseValidator_TamperedPayload_ReturnsTamperedStatus()
    {
        var json = "{\"payloadB64\":\"eyJNYWNoaW5lSWQiOiJURVNUIiwiRWRpdGlvbiI6IkVudGVycHJpc2UifQ==\",\"signature\":\"AAAA\"}";
        var res = LicenseValidator.Validate(json, "TEST", DateTimeOffset.UtcNow);
        res.IsValid.Should().BeFalse();
        res.Status.Should().Be(LicenseStatus.Tampered);
    }

    [Fact]
    public void ConfigUiControllers_AllNonAccountControllersEnforceAuthorizeAndAntiForgeryOnPost()
    {
        var configUiAsm = typeof(AccountController).Assembly;
        var controllers = configUiAsm.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t) && !t.IsAbstract)
            .ToList();

        controllers.Count.Should().BeGreaterThanOrEqualTo(12);

        foreach (var ctrl in controllers)
        {
            if (ctrl == typeof(AccountController))
                continue;

            ctrl.GetCustomAttribute<AuthorizeAttribute>()
                .Should().NotBeNull($"Controller {ctrl.Name} must enforce [Authorize]");

            var postMethods = ctrl.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttribute<HttpPostAttribute>() != null);

            foreach (var m in postMethods)
            {
                bool hasAntiForgery = m.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() != null ||
                                      ctrl.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>() != null ||
                                      m.GetCustomAttribute<AutoValidateAntiforgeryTokenAttribute>() != null ||
                                      ctrl.GetCustomAttribute<AutoValidateAntiforgeryTokenAttribute>() != null;

                hasAntiForgery.Should().BeTrue($"{ctrl.Name}.{m.Name} [HttpPost] must be protected against CSRF");
            }
        }
    }
}
