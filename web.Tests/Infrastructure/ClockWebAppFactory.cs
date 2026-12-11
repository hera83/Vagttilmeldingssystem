using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace web.Tests.Infrastructure;

/// <summary>
/// Som <see cref="WebAppFactory"/>, men hele appens <see cref="TimeProvider"/> er et ur, testene kan stille frem (<see cref="Clock"/>).
/// Login-cookiens handler bruger også dette ur, så "Husk mig" og udløb kan testes over dage og måneder (step 31).
/// Workerne for påmindelser og beskeder er slået fra som i <see cref="WebAppFactory"/>.
/// </summary>
public class ClockWebAppFactory : WebAppFactory
{
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    protected override void ConfigureTestServices(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
}
