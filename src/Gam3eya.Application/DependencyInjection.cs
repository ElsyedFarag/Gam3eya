using FluentValidation;
using Gam3eya.Application.Common.Behaviours;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.FeatureFlags.Common;
using Microsoft.Extensions.DependencyInjection;

namespace Gam3eya.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly);
            cfg.AddOpenBehavior(typeof(ValidationBehaviour<,>));
            cfg.AddOpenBehavior(typeof(CachingBehaviour<,>));
        });

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        // Feature flags: the snapshot is process-wide (one DB read per TTL);
        // the service itself is per-request because it evaluates for the
        // current user.
        services.AddSingleton<FeatureFlagSnapshotCache>();
        services.AddScoped<IFeatureFlagService, FeatureFlagService>();

        return services;
    }
}
