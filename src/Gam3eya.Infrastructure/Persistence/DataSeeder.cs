using Gam3eya.Contracts.Constants;
using Gam3eya.Domain.Entities;
using Gam3eya.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Gam3eya.Infrastructure.Persistence;

public static class DataSeeder
{
    private static readonly string[] AllRoles =
    {
        Roles.SuperAdmin,
        Roles.Admin,
        Roles.Finance,
        Roles.Support,
        Roles.Compliance,
        Roles.Auditor,
        Roles.User
    };

    /// <summary>
    /// Roles and the SuperAdmin account are seeded in every environment -
    /// authorization simply doesn't work without the roles existing, and a
    /// SuperAdmin account is a normal, intentional part of any deployment
    /// (its password always comes from configuration, never a hardcoded
    /// value - see <see cref="SeedSuperAdminAsync"/>).
    ///
    /// <paramref name="seedDemoData"/> gates the fabricated demo
    /// group/members/payments (<see cref="SeedDemoGroupAsync"/>) - those
    /// exist purely so a fresh Development/Testing database has something
    /// to explore immediately, and must never run in Staging/Production:
    /// doing so would silently create real, publicly-guessable accounts
    /// (member1@gam3eya.demo.../"Demo@12345") and fake financial records in
    /// a live database. Callers must pass <c>true</c> only for
    /// Development/Testing environments.
    /// </summary>
    public static async Task SeedAsync(IServiceProvider serviceProvider, bool seedDemoData)
    {
        using var scope = serviceProvider.CreateScope();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scope.ServiceProvider
            .GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(nameof(DataSeeder));

        var dbContext = scope.ServiceProvider.GetRequiredService<Gam3eyaDbContext>();

        await SeedRolesAsync(roleManager, logger);
        await SeedSuperAdminAsync(userManager, configuration, logger);
        await SeedPlansAsync(dbContext, logger);

        if (seedDemoData)
        {
            await SeedDemoGroupAsync(dbContext, userManager, logger);
        }
        else
        {
            logger.LogInformation(
                "Skipping demo group seeding - not a Development/Testing environment.");
        }
    }

    private static async Task SeedRolesAsync(
        RoleManager<ApplicationRole> roleManager,
        ILogger logger)
    {
        foreach (var roleName in AllRoles)
        {
            if (await roleManager.RoleExistsAsync(roleName))
                continue;

            var role = new ApplicationRole
            {
                Name = roleName
            };

            var result = await roleManager.CreateAsync(role);

            if (result.Succeeded)
            {
                logger.LogInformation("Role '{RoleName}' created.", roleName);
            }
            else
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                logger.LogError("Failed to create role '{RoleName}': {Errors}", roleName, errors);
            }
        }
    }

    /// <summary>
    /// Seeds the three subscription tiers every environment needs (Free,
    /// Basic, Pro) if the Plans table is empty. Runs every startup but is
    /// a no-op once seeded - deliberately never updates an existing row
    /// (an operator may have since changed prices/limits from an admin
    /// screen, and a restart must not silently revert that).
    /// </summary>
    private static async Task SeedPlansAsync(Gam3eyaDbContext dbContext, ILogger logger)
    {
        if (await dbContext.Plans.IgnoreQueryFilters().AnyAsync())
        {
            return;
        }

        var plans = new[]
        {
            new Plan
            {
                Code = PlanCodes.Free,
                Name = "مجانية",
                Description = "للتجربة أو المنظّمين اللي بيديروا جمعية واحدة بعدد أعضاء محدود.",
                MonthlyPrice = 0,
                YearlyPrice = 0,
                Currency = Currency.EGP,
                MaxActiveGroups = 1,
                MaxMembersPerGroup = 8,
                AllowOnlinePayments = false,
                AllowExternalNotifications = false,
                IsDefault = true,
                IsActive = true,
                SortOrder = 0,
            },
            new Plan
            {
                Code = PlanCodes.Basic,
                Name = "أساسية",
                Description = "لمنظّمين بيديروا كذا جمعية بعدد أعضاء أكبر، مع الدفع الإلكتروني.",
                MonthlyPrice = 99,
                YearlyPrice = 990,
                Currency = Currency.EGP,
                MaxActiveGroups = 5,
                MaxMembersPerGroup = 25,
                AllowOnlinePayments = true,
                AllowExternalNotifications = true,
                IsDefault = false,
                IsActive = true,
                SortOrder = 1,
            },
            new Plan
            {
                Code = PlanCodes.Pro,
                Name = "احترافية",
                Description = "لمنظّمين محترفين بعدد جمعيات وأعضاء غير محدود.",
                MonthlyPrice = 249,
                YearlyPrice = 2490,
                Currency = Currency.EGP,
                MaxActiveGroups = null,
                MaxMembersPerGroup = null,
                AllowOnlinePayments = true,
                AllowExternalNotifications = true,
                IsDefault = false,
                IsActive = true,
                SortOrder = 2,
            },
        };

        await dbContext.Plans.AddRangeAsync(plans);
        await dbContext.SaveChangesAsync();

        logger.LogInformation("Seeded {Count} subscription plan(s).", plans.Length);
    }

    private static async Task SeedSuperAdminAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        var email = configuration["SuperAdmin:Email"] ?? "superadmin@gam3eya.com";
        var password = configuration["SuperAdmin:Password"];
        var firstName = configuration["SuperAdmin:FirstName"] ?? "Super";
        var lastName = configuration["SuperAdmin:LastName"] ?? "Admin";

        // No hardcoded fallback password: a fixed, source-controlled
        // default (e.g. the previous "SuperAdmin@123") would be a
        // publicly-known credential for the highest-privilege account the
        // moment this repo is public - the same reasoning JwtSettings applies
        // to its own SecretKey. Roles are still seeded either way; an admin
        // can be promoted later once a real password is configured.
        if (string.IsNullOrWhiteSpace(password)
            || password.Contains("REPLACE_WITH", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(
                "SuperAdmin:Password is not configured (see src/Gam3eya.API/SECRETS.md) - " +
                "skipping SuperAdmin account creation. Set it via User Secrets or an " +
                "environment variable and restart to create the account.");
            return;
        }

        var existingUser = await userManager.FindByEmailAsync(email);

        if (existingUser is not null)
        {
            if (!await userManager.IsInRoleAsync(existingUser, Roles.SuperAdmin))
            {
                await userManager.AddToRoleAsync(existingUser, Roles.SuperAdmin);
                logger.LogInformation("Existing user '{Email}' added to SuperAdmin role.", email);
            }

            return;
        }

        var superAdmin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            EmailConfirmed = true,
            IsActive = true,
            // Seeded operator account, not a real self-registration - no
            // one to click a consent checkbox, so there's nothing
            // meaningful to gate; treat it as pre-accepted rather than
            // making the very first login demand a Terms prompt for an
            // account the deployer just created themselves.
            AcceptedTermsAt = DateTime.UtcNow,
            AcceptedTermsVersion = Gam3eya.Contracts.Constants.LegalDocuments.CurrentTermsVersion,
        };

        var createResult = await userManager.CreateAsync(superAdmin, password);

        if (!createResult.Succeeded)
        {
            var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
            logger.LogError("Failed to create SuperAdmin user: {Errors}", errors);
            return;
        }

        var roleResult = await userManager.AddToRoleAsync(superAdmin, Roles.SuperAdmin);

        if (roleResult.Succeeded)
        {
            logger.LogInformation("SuperAdmin user '{Email}' created and assigned to role.", email);
        }
        else
        {
            var errors = string.Join(", ", roleResult.Errors.Select(e => e.Description));
            logger.LogError("Failed to assign SuperAdmin role to '{Email}': {Errors}", email, errors);
        }
    }

    /// <summary>
    /// Seeds one demo ROSCA end-to-end (§12 of the requirements): 5 members,
    /// 5 monthly cycles, every Installment those cycles imply, and Payments
    /// / Payouts for the cycles that have already elapsed - so the API has
    /// real data to exercise immediately after first run, instead of an
    /// empty database nobody can explore without manually driving every
    /// endpoint first. No-ops if the demo group already exists.
    /// </summary>
    private static async Task SeedDemoGroupAsync(
        Gam3eyaDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ILogger logger)
    {
        const string demoGroupName = "جمعية تجريبية - الموظفين";

        if (await dbContext.Groups.AnyAsync(g => g.Name == demoGroupName))
        {
            return;
        }

        var demoUsersInfo = new (string Email, string FirstName, string LastName)[]
        {
            ("member1@gam3eya.demo", "أحمد", "سعيد"),
            ("member2@gam3eya.demo", "منى", "عبد الله"),
            ("member3@gam3eya.demo", "كريم", "فتحي"),
            ("member4@gam3eya.demo", "سارة", "يوسف"),
            ("member5@gam3eya.demo", "محمود", "حسن"),
        };

        var demoUsers = new List<ApplicationUser>();

        foreach (var info in demoUsersInfo)
        {
            var user = await userManager.FindByEmailAsync(info.Email);

            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = info.Email,
                    Email = info.Email,
                    FirstName = info.FirstName,
                    LastName = info.LastName,
                    EmailConfirmed = true,
                    IsActive = true,
                    // Same reasoning as the SuperAdmin block above - a
                    // demo account exists to let someone explore the app
                    // immediately, not to exercise the Terms-acceptance
                    // gate on every demo login.
                    AcceptedTermsAt = DateTime.UtcNow,
                    AcceptedTermsVersion = Gam3eya.Contracts.Constants.LegalDocuments.CurrentTermsVersion,
                };

                var createResult = await userManager.CreateAsync(user, "Demo@12345");

                if (!createResult.Succeeded)
                {
                    var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                    logger.LogError("Failed to create demo user '{Email}': {Errors}", info.Email, errors);
                    return;
                }

                await userManager.AddToRoleAsync(user, Roles.User);
            }

            demoUsers.Add(user);
        }

        const decimal contributionAmount = 1000m;
        const int memberCount = 5;
        var totalPotPerCycle = contributionAmount * memberCount;

        // Started 3 months ago so cycles 1-3 are already elapsed (demoing
        // Paid installments/payouts), cycle 4 is the current one in progress
        // (a realistic partial-payment snapshot), and cycle 5 hasn't started.
        var groupStartDate = DateTime.UtcNow.Date.AddMonths(-3);

        var group = new Group
        {
            Id = Guid.NewGuid(),
            Name = demoGroupName,
            Description = "جمعية تجريبية شهرية لتوضيح دورة حياة النظام بالكامل (بيانات تجريبية).",
            ContributionAmount = contributionAmount,
            Frequency = Frequency.Monthly,
            StartDate = groupStartDate,
            Currency = Currency.EGP,
            Status = Status.Active,
        };

        var members = new List<GroupMember>();
        for (var i = 0; i < demoUsers.Count; i++)
        {
            members.Add(new GroupMember
            {
                Id = Guid.NewGuid(),
                GroupId = group.Id,
                UserId = demoUsers[i].Id,
                Role = i == 0 ? GroupMemberRole.Owner : GroupMemberRole.Member,
                JoinDate = groupStartDate,
                Status = GroupMemberStatus.Active,
                CollectionOrder = i + 1,
                ContributionAmount = contributionAmount,
            });
        }

        // Mirrors GenerateGroupCyclesCommandHandler's date math (Monthly ->
        // AddMonths(1) per cycle) so the demo data matches what the real
        // Business Operation would have produced had it been called at
        // group-activation time.
        var cycleBoundaries = new List<DateTime> { groupStartDate };
        for (var i = 0; i < memberCount; i++)
        {
            cycleBoundaries.Add(cycleBoundaries[i].AddMonths(1));
        }

        var cycles = new List<GroupCycle>();
        var installments = new List<Installment>();
        var payouts = new List<Payout>();
        var payments = new List<Payment>();
        var allocations = new List<PaymentAllocation>();

        var today = DateTime.UtcNow.Date;

        for (var i = 0; i < memberCount; i++)
        {
            var beneficiary = members[i];
            var cycleId = Guid.NewGuid();
            var cycleStart = cycleBoundaries[i];
            var cycleDue = cycleBoundaries[i + 1].AddDays(-1);

            // Cycles that have fully elapsed are Completed with a Paid
            // payout; cycle index 3 (the 4th, current one) is Active with a
            // partial-payment snapshot; anything after is untouched Pending.
            var cycleHasElapsed = cycleDue < today;
            var isCurrentCycle = cycleStart <= today && today <= cycleDue;

            var cycle = new GroupCycle
            {
                Id = cycleId,
                GroupId = group.Id,
                CycleNumber = i + 1,
                StartDate = cycleStart,
                DueDate = cycleDue,
                BeneficiaryMemberId = beneficiary.Id,
                ExpectedPayoutAmount = totalPotPerCycle,
                Status = cycleHasElapsed
                    ? GroupCycleStatus.Completed
                    : isCurrentCycle
                        ? GroupCycleStatus.Active
                        : GroupCycleStatus.Pending,
            };
            cycles.Add(cycle);

            for (var m = 0; m < members.Count; m++)
            {
                var member = members[m];
                var installment = new Installment
                {
                    Id = Guid.NewGuid(),
                    GroupCycleId = cycleId,
                    GroupId = group.Id,
                    GroupMemberId = member.Id,
                    Amount = member.ContributionAmount,
                    DueDate = cycleDue,
                    Status = InstallmentStatus.Pending,
                };

                // Elapsed cycles: everyone paid in full. Current cycle: only
                // the first 3 of 5 members have paid so far, so the API has
                // a realistic mix of Paid/Pending Installments to show on
                // day one instead of everything being either 100% done or
                // 100% untouched.
                var shouldRecordPayment = cycleHasElapsed || (isCurrentCycle && m < 3);

                if (shouldRecordPayment)
                {
                    installment.PaidAmount = installment.Amount;
                    installment.Status = InstallmentStatus.Paid;
                    installment.PaidAt = cycleStart.AddDays(2);

                    var payment = new Payment
                    {
                        Id = Guid.NewGuid(),
                        GroupId = group.Id,
                        GroupMemberId = member.Id,
                        Amount = installment.Amount,
                        PaymentDate = installment.PaidAt.Value,
                        PaymentMethod = PaymentMethod.Cash,
                        RecordedByUserId = beneficiary.UserId,
                    };
                    payments.Add(payment);

                    allocations.Add(new PaymentAllocation
                    {
                        Id = Guid.NewGuid(),
                        PaymentId = payment.Id,
                        InstallmentId = installment.Id,
                        AllocatedAmount = installment.Amount,
                    });
                }

                installments.Add(installment);
            }

            payouts.Add(new Payout
            {
                Id = Guid.NewGuid(),
                GroupId = group.Id,
                GroupCycleId = cycleId,
                BeneficiaryMemberId = beneficiary.Id,
                Amount = totalPotPerCycle,
                PayoutDate = cycleDue,
                Status = cycleHasElapsed ? PayoutStatus.Paid : PayoutStatus.Pending,
                PaymentMethod = PaymentMethod.Cash,
                RecordedByUserId = cycleHasElapsed ? beneficiary.UserId : null,
            });
        }

        await dbContext.Groups.AddAsync(group);
        await dbContext.GroupMembers.AddRangeAsync(members);
        await dbContext.GroupCycles.AddRangeAsync(cycles);
        await dbContext.Installments.AddRangeAsync(installments);
        await dbContext.Payments.AddRangeAsync(payments);
        await dbContext.PaymentAllocations.AddRangeAsync(allocations);
        await dbContext.Payouts.AddRangeAsync(payouts);

        await dbContext.SaveChangesAsync();

        logger.LogInformation(
            "Demo group '{GroupName}' seeded with {MemberCount} members, {CycleCount} cycles, " +
            "{InstallmentCount} installments and {PaymentCount} payments.",
            demoGroupName,
            members.Count,
            cycles.Count,
            installments.Count,
            payments.Count);
    }
}