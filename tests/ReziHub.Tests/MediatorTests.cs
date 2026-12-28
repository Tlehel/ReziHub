using Microsoft.Extensions.DependencyInjection;
using ReziHub.Api.Common.Mediator;

namespace ReziHub.Tests;

public class MediatorTests
{
    private sealed record PingRequest(string Message) : IQuery<string>;

    private sealed class PingHandler : IRequestHandler<PingRequest, string>
    {
        public Task<string> HandleAsync(PingRequest request, CancellationToken ct) =>
            Task.FromResult($"pong:{request.Message}");
    }

    private sealed record UnregisteredRequest : IQuery<string>;

    [Fact]
    public async Task SendAsync_RegisteredHandler_ReturnsExpectedResult()
    {
        var services = new ServiceCollection();
        services.AddCustomMediator(typeof(MediatorTests).Assembly);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var response = await mediator.SendAsync(new PingRequest("hello"));

        Assert.Equal("pong:hello", response);
    }

    [Fact]
    public async Task SendAsync_MissingHandler_ThrowsInvalidOperationException()
    {
        var services = new ServiceCollection();
        services.AddCustomMediator(typeof(MediatorTests).Assembly);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => mediator.SendAsync(new UnregisteredRequest()));
    }
}
