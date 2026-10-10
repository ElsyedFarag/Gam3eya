using FluentAssertions;
using Gam3eya.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Gam3eya.SqlServerTests;

/// <summary>
/// Guards against "changed an entity, forgot `dotnet ef migrations add`".
///
/// Program.cs runs Database.MigrateAsync() on startup in every environment but
/// "Testing", and EF Core 9+ makes Migrate THROW when the model differs from
/// the last migration's snapshot. So that mistake doesn't surface as a quiet
/// schema drift - it surfaces as the API refusing to boot (and, with the
/// staging auto-deploy, as a failed deploy). This turns it into a red CI run.
///
/// Needs no Docker and no database: the check compares the compiled model with
/// the snapshot only, so the connection string below is never opened.
/// </summary>
public class MigrationsInSyncTests
{
    [Fact]
    public void The_model_has_no_changes_that_are_missing_from_the_migrations()
    {
        var options = new DbContextOptionsBuilder<Gam3eyaDbContext>()
            .UseSqlServer("Server=never-connected;Database=never-connected;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;

        using var db = new Gam3eyaDbContext(options, new HttpContextAccessor());

        db.Database.HasPendingModelChanges().Should().BeFalse(
            "the entity model differs from the migration snapshot - run: " +
            "dotnet ef migrations add <Name> -p src/Gam3eya.Infrastructure -s src/Gam3eya.API");
    }
}
