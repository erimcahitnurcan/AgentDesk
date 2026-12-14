using System.Net;
using AgentDesk.Api.Tests.Infrastructure;

namespace AgentDesk.Api.Tests;

/// <summary>
/// The API has no login (single-user local demo), so it must only answer requests addressed to
/// localhost. Otherwise a web page could use DNS rebinding (its own domain resolving to 127.0.0.1)
/// to become "same origin" with the API and read or change tasks despite CORS.
/// </summary>
public sealed class HostFilteringTests(AgentDeskApiFactory factory) : IClassFixture<AgentDeskApiFactory>
{
    [Theory]
    [InlineData("localhost")]
    [InlineData("localhost:5080")]
    [InlineData("127.0.0.1:5080")]
    public async Task LocalHostNames_AreAccepted(string host)
    {
        var response = await SendWithHostAsync(host);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("rebind.attacker.example")]
    [InlineData("rebind.attacker.example:5080")]
    public async Task ForeignHostNames_AreRejected(string host)
    {
        var response = await SendWithHostAsync(host);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<HttpResponseMessage> SendWithHostAsync(string host)
    {
        var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/tasks?pageSize=1");
        request.Headers.Host = host;
        return await client.SendAsync(request);
    }
}
