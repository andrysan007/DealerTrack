using System.Net;
using DealerTrack.Web.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace DealerTrack.IntegrationTests;

public sealed class RuntimeGuardTests
{
    private sealed class FakeEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "DealerTrack.Web";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static IConfiguration Config(bool enabled, bool withKeys = true)
    {
        var values = new Dictionary<string, string?>
        {
            ["Simulation:Enabled"] = enabled ? "true" : "false"
        };
        if (withKeys)
        {
            values["Security:OtpHmacKey"] = DealerTrackTestFactory.TestOtpKey;
            values["Security:RateLimitHmacKey"] = DealerTrackTestFactory.TestRateKey;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public void SimulationEnabled_InProduction_RejectsStartup()
    {
        var env = new FakeEnvironment { EnvironmentName = Environments.Production };
        var ex = Assert.Throws<InvalidOperationException>(() => SimulationRuntimeGuard.ValidateStartup(env, Config(true)));
        Assert.Contains("Development", ex.Message);
    }

    [Fact]
    public void SimulationEnabled_InStaging_RejectsStartup()
    {
        var env = new FakeEnvironment { EnvironmentName = Environments.Staging };
        Assert.Throws<InvalidOperationException>(() => SimulationRuntimeGuard.ValidateStartup(env, Config(true)));
    }

    [Fact]
    public void SimulationDisabled_InProduction_StartsWithoutKeys()
    {
        var env = new FakeEnvironment { EnvironmentName = Environments.Production };
        SimulationRuntimeGuard.ValidateStartup(env, Config(false, withKeys: false));
    }

    [Fact]
    public void SimulationEnabled_InDevelopment_RequiresValidKeys()
    {
        var env = new FakeEnvironment();
        Assert.Throws<InvalidOperationException>(() => SimulationRuntimeGuard.ValidateStartup(env, Config(true, withKeys: false)));
        SimulationRuntimeGuard.ValidateStartup(env, Config(true));
    }

    [Fact]
    public void SimulationEnabled_InDevelopment_RejectsShortKey()
    {
        var env = new FakeEnvironment();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Simulation:Enabled"] = "true",
            ["Security:OtpHmacKey"] = Convert.ToBase64String(new byte[16]),
            ["Security:RateLimitHmacKey"] = DealerTrackTestFactory.TestRateKey
        }).Build();
        Assert.Throws<InvalidOperationException>(() => SimulationRuntimeGuard.ValidateStartup(env, config));
    }

    [Theory]
    [InlineData("localhost", true)]
    [InlineData("LOCALHOST", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("[::1]", true)]
    [InlineData("::1", true)]
    [InlineData("evil.example", false)]
    [InlineData("localhost.evil.example", false)]
    [InlineData("192.168.1.10", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void AllowedHost_AllowlistMatchesLoopbackOnly(string? host, bool expected)
    {
        Assert.Equal(expected, SimulationRuntimeGuard.IsAllowedHost(host));
    }

    [Fact]
    public void DatabaseAutoInitialize_InProduction_RejectsStartup()
    {
        var env = new FakeEnvironment { EnvironmentName = Environments.Production };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:AutoInitialize"] = "true"
        }).Build();
        var ex = Assert.Throws<InvalidOperationException>(() => DatabaseInitializationPolicy.ValidateStartup(env, config));
        Assert.Contains("Development", ex.Message);
    }

    [Fact]
    public void DatabaseAutoInitialize_InDevelopment_IsAllowed()
    {
        var env = new FakeEnvironment();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:AutoInitialize"] = "true"
        }).Build();
        Assert.True(DatabaseInitializationPolicy.ValidateStartup(env, config));
    }

    [Fact]
    public void DatabaseAutoInitialize_Disabled_IsAllowedInProduction()
    {
        var env = new FakeEnvironment { EnvironmentName = Environments.Production };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:AutoInitialize"] = "false"
        }).Build();
        Assert.False(DatabaseInitializationPolicy.ValidateStartup(env, config));
    }

    [Fact]
    public void LocalRequest_RequiresHttps_AllowedHost_AndLoopbackRemote()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("localhost", 7243);
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        Assert.True(SimulationRuntimeGuard.IsAllowedLocalRequest(context.Request));

        context.Request.Scheme = "http";
        Assert.False(SimulationRuntimeGuard.IsAllowedLocalRequest(context.Request));

        context.Request.Scheme = "https";
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.5");
        Assert.False(SimulationRuntimeGuard.IsAllowedLocalRequest(context.Request));

        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Host = new HostString("evil.example");
        Assert.False(SimulationRuntimeGuard.IsAllowedLocalRequest(context.Request));

        context.Request.Host = new HostString("localhost");
        context.Connection.RemoteIpAddress = null;
        Assert.False(SimulationRuntimeGuard.IsAllowedLocalRequest(context.Request));
    }
}
