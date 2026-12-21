using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Utils.HttpClientCache;

namespace Soenneker.NameCom.Client.Tests;

public sealed class ClientIsolationTests
{
    [Test]
    public async Task Clients_are_reused_only_within_the_same_provider(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        config["NameCom:Username"] = "example";
        config["NameCom:Token"] = "example";

        await using var first = new NameComClientUtil(cache, config);
        await using var second = new NameComClientUtil(cache, config);
        var client = await first.Get(cancellationToken: cancellationToken);
        if (client != await first.Get(cancellationToken: cancellationToken) || client == await second.Get(cancellationToken: cancellationToken))
            throw new InvalidOperationException("Unexpected cache sharing.");

        var other = await first.Get(true, cancellationToken);
        if (other == client || other != await first.Get(true, cancellationToken))
            throw new InvalidOperationException("Unexpected secondary client.");
    }
}
