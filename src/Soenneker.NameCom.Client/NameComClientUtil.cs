using System;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using System.Text;
using Soenneker.Extensions.Configuration;
using Soenneker.Extensions.ValueTask;
using Soenneker.NameCom.Client.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.NameCom.Client;

/// <inheritdoc cref="INameComClientUtil" />
public sealed class NameComClientUtil : INameComClientUtil
{
    private readonly IHttpClientCache _httpClientCache;
    private readonly string _username;
    private readonly string _token;

    private static readonly Uri _prodBaseUrl = new("https://api.name.com/v4/", UriKind.Absolute);
    private static readonly Uri _testBaseUrl = new("https://api.dev.name.com/v4/", UriKind.Absolute);
    private static readonly string _prefix = nameof(NameComClientUtil) + ":" + System.Security.Cryptography.RandomNumberGenerator.GetHexString(16, lowercase: true);
    private static long _nextId;
    private readonly string _clientId = string.Create(_prefix.Length + 16, Interlocked.Increment(ref _nextId), static (buffer, id) =>
    {
        _prefix.AsSpan().CopyTo(buffer);
        id.TryFormat(buffer[_prefix.Length..], out _, "x16");
    });
    private readonly string _testClientId;

    public NameComClientUtil(IHttpClientCache httpClientCache, IConfiguration configuration)
    {
        _httpClientCache = httpClientCache;
        _testClientId = $"{_clientId}:test";
        _username = configuration.GetStringStrict("NameCom:Username");
        _token = configuration.GetStringStrict("NameCom:Token");
    }

    public ValueTask<HttpClient> Get(bool test = false, CancellationToken cancellationToken = default)
    {
        return _httpClientCache.Get(test ? _testClientId : _clientId, (provider: this, test), static state => new HttpClientOptions
        {
            BaseAddress = state.test ? _testBaseUrl : _prodBaseUrl,
            DefaultRequestHeaders = new System.Collections.Generic.Dictionary<string, string>
            {
                { "Authorization", state.provider.CreateAuthorization(state.test) }
            }
        }, cancellationToken);
    }

    private string CreateAuthorization(bool test)
    {
        const string prefix = "Basic ";
        int count = checked(Encoding.UTF8.GetByteCount(_username) + (test ? 6 : 1) + Encoding.UTF8.GetByteCount(_token));
        int length = checked(prefix.Length + (count + 2) / 3 * 4);
        return string.Create(length, (_username, _token, test, count), static (destination, state) =>
        {
            prefix.AsSpan().CopyTo(destination);
            Span<byte> bytes = state.count <= 256 ? stackalloc byte[state.count] : new byte[state.count];
            try
            {
                int offset = Encoding.UTF8.GetBytes(state._username, bytes);
                ReadOnlySpan<byte> separator = state.test ? "-test:"u8 : ":"u8;
                separator.CopyTo(bytes[offset..]);
                Encoding.UTF8.GetBytes(state._token, bytes[(offset + separator.Length)..]);
                Convert.TryToBase64Chars(bytes, destination[prefix.Length..], out _);
            }
            finally
            {
                System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);
            }
        });
    }

    public void Dispose()
    {
        _httpClientCache.RemoveSync(_clientId);
        _httpClientCache.RemoveSync(_testClientId);
    }

    public async ValueTask DisposeAsync()
    {
        await _httpClientCache.Remove(_clientId).NoSync();
        await _httpClientCache.Remove(_testClientId).NoSync();
    }
}
