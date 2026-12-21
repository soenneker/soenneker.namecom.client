using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Utils.HttpClientCache;
using Soenneker.NameCom.Client.Abstract;
using Soenneker.Tests.HostedUnit;

namespace Soenneker.NameCom.Client.Tests;

[ClassDataSource<Host>(Shared = SharedType.PerTestSession)]
public class NameComClientUtilTests : HostedUnitTest
{
    private readonly INameComClientUtil _util;

    public NameComClientUtilTests(Host host) : base(host)
    {
        _util = Resolve<INameComClientUtil>(true);
    }

    [Test]
    public async Task AuthorizationRespectsEnvironmentAndUtf8(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        const string username = "josé";
        config["NameCom:Username"] = username;
        foreach (int length in new[] { 1, 242, 243, 247, 248, 512 })
        {
            string token = new string('x', length) + "ü";
            config["NameCom:Token"] = token;
            await using var provider = new NameComClientUtil(cache, config);
            foreach (bool test in new[] { false, true })
            {
                var client = await provider.Get(test, cancellationToken);
                string expectedHost = test ? "api.dev.name.com" : "api.name.com";
                string credentials = username + (test ? "-test:" : ":") + token;
                string expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials));
                if (client.BaseAddress?.Host != expectedHost || client.DefaultRequestHeaders.Authorization?.ToString() != expected)
                    throw new InvalidOperationException("NameCom endpoint or credentials were incorrect.");
            }
        }
    }
}
