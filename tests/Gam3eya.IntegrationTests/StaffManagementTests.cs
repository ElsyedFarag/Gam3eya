using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Application.Features.StaffAccounts.Dtos;
using Gam3eya.Contracts.Constants;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Entities;
using Gam3eya.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// End to end through the real host: the SuperAdmin creates staff accounts and hands out roles, and
/// each role then gets exactly its own screens. Every staff member is created through the API (so
/// the create path is exercised too); the only shortcut is setting a known password directly,
/// because in real life the person picks theirs from the emailed link.
/// </summary>
public class StaffManagementTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string SuperAdminEmail = "superadmin@gam3eya.com";
    private const string SuperAdminPassword = "Integration#Tests1Aa";
    private const string StaffPassword = "Staff#Pass1Aa";
    private const string Base = "/api/v1/admin";

    private readonly CustomWebApplicationFactory _factory;

    public StaffManagementTests(CustomWebApplicationFactory factory) => _factory = factory;

    // ------------------------------------------------------------------ creating staff

    [Fact]
    public async Task SuperAdmin_creates_a_Finance_account_and_that_person_gets_exactly_the_finance_desk()
    {
        var email = NewEmail();
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);

        var created = await CreateStaffAsync(admin, email, [Roles.Finance]);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = (await created.Content.ReadAsync<ApiResponse<CreateStaffResult>>())!.Data!;
        body.InvitationEmailSent.Should().BeTrue();

        var mail = _factory.Services.GetRequiredService<FakeEmailService>().Sent
            .Single(e => e.Kind == "StaffInvitation" && e.To == email);
        mail.Extras.Should().Contain("مسئول مالي");

        await SetKnownPasswordAsync(email);
        var finance = await LoginAsync(email, StaffPassword);

        var access = (await (await finance.GetAsync($"{Base}/access")).Content.ReadAsync<ApiResponse<StaffAccessResponse>>())!.Data!;
        access.Roles.Should().BeEquivalentTo([Roles.Finance]);
        access.Permissions.Should().Contain(Permissions.WalletReview).And.NotContain(Permissions.StaffManage);

        await AssertAllowed(finance, HttpMethod.Get, $"{Base}/wallet/withdrawals");
        await AssertAllowed(finance, HttpMethod.Get, $"{Base}/users");
        await AssertForbidden(finance, HttpMethod.Get, "/api/v1/audit-logs");
        await AssertForbidden(finance, HttpMethod.Get, $"{Base}/support/stats");
        await AssertForbidden(finance, HttpMethod.Get, $"{Base}/kyc");
        await AssertForbidden(finance, HttpMethod.Post, $"{Base}/plans");
        await AssertForbidden(finance, HttpMethod.Get, $"{Base}/staff");
    }

    [Fact]
    public async Task A_plain_Admin_runs_the_back_office_but_cannot_manage_staff()
    {
        var admin = await CreateAndLoginAsync(Roles.Admin);

        await AssertAllowed(admin, HttpMethod.Get, $"{Base}/users");
        await AssertAllowed(admin, HttpMethod.Get, $"{Base}/support/stats");
        await AssertForbidden(admin, HttpMethod.Get, $"{Base}/staff");
        await AssertForbidden(admin, HttpMethod.Post, $"{Base}/staff");
        await AssertForbidden(admin, HttpMethod.Put, $"{Base}/staff/{Guid.NewGuid()}/roles");
        await AssertForbidden(admin, HttpMethod.Post, $"{Base}/plans");
    }

    [Fact]
    public async Task An_Auditor_can_look_but_every_change_is_refused()
    {
        var auditor = await CreateAndLoginAsync(Roles.Auditor);

        await AssertAllowed(auditor, HttpMethod.Get, $"{Base}/users");
        await AssertAllowed(auditor, HttpMethod.Get, "/api/v1/audit-logs");
        await AssertForbidden(auditor, HttpMethod.Patch, $"{Base}/users/{Guid.NewGuid()}/status");
        await AssertForbidden(auditor, HttpMethod.Post, $"{Base}/wallet/withdrawals/{Guid.NewGuid()}/review");
        await AssertForbidden(auditor, HttpMethod.Post, $"{Base}/kyc/{Guid.NewGuid()}/review");
        await AssertForbidden(auditor, HttpMethod.Post, $"{Base}/support/tickets/{Guid.NewGuid()}/update");
    }

    [Fact]
    public async Task Anonymous_callers_get_401_and_ordinary_members_get_403()
    {
        var anonymous = _factory.CreateTestClient();
        (await anonymous.GetAsync($"{Base}/staff")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"{Base}/access")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var member = await LoginAsync("member1@gam3eya.demo", "Demo@12345");
        await AssertForbidden(member, HttpMethod.Get, $"{Base}/staff");
        await AssertForbidden(member, HttpMethod.Get, $"{Base}/access");
        await AssertForbidden(member, HttpMethod.Get, $"{Base}/users");
    }

    [Fact]
    public async Task Creation_is_validated_and_refuses_duplicates()
    {
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var email = NewEmail();

        (await CreateStaffAsync(admin, email, [Roles.Support])).StatusCode.Should().Be(HttpStatusCode.Created);
        (await CreateStaffAsync(admin, email, [Roles.Support])).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await CreateStaffAsync(admin, NewEmail(), [])).StatusCode.Should().Be(HttpStatusCode.BadRequest, "at least one role is required");
        (await CreateStaffAsync(admin, NewEmail(), ["User"])).StatusCode.Should().Be(HttpStatusCode.BadRequest, "'User' is not a staff role");
        (await CreateStaffAsync(admin, NewEmail(), ["Root"])).StatusCode.Should().Be(HttpStatusCode.BadRequest, "unknown role");
        (await CreateStaffAsync(admin, "not-an-email", [Roles.Support])).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task When_the_invitation_email_fails_the_account_still_exists_and_the_caller_is_told()
    {
        var mail = _factory.Services.GetRequiredService<FakeEmailService>();
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var email = NewEmail();

        mail.FailWith = new InvalidOperationException("smtp is down");
        HttpResponseMessage response;
        try { response = await CreateStaffAsync(admin, email, [Roles.Compliance]); }
        finally { mail.FailWith = null; }

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.Content.ReadAsync<ApiResponse<CreateStaffResult>>())!.Data!.InvitationEmailSent.Should().BeFalse();
        (await FindUserIdAsync(email)).Should().NotBeNull("the account is created either way");
    }

    // ------------------------------------------------------------------ changing roles

    [Fact]
    public async Task Roles_can_be_changed_and_removed_and_each_change_is_audited()
    {
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var email = NewEmail();
        await CreateStaffAsync(admin, email, [Roles.Support]);
        var id = (await FindUserIdAsync(email))!.Value;
        await SetKnownPasswordAsync(email);

        // Support -> Finance
        (await PutRolesAsync(admin, id, [Roles.Finance])).StatusCode.Should().Be(HttpStatusCode.OK);
        var staff = await ListStaffAsync(admin);
        staff.Single(s => s.Id == id).Roles.Should().BeEquivalentTo([Roles.Finance]);

        var finance = await LoginAsync(email, StaffPassword);
        await AssertAllowed(finance, HttpMethod.Get, $"{Base}/wallet/withdrawals");
        await AssertForbidden(finance, HttpMethod.Get, $"{Base}/support/stats");

        // Finance -> nothing: back to an ordinary member who can still sign in but has no back-office.
        (await PutRolesAsync(admin, id, [])).StatusCode.Should().Be(HttpStatusCode.OK);
        (await ListStaffAsync(admin)).Should().NotContain(s => s.Id == id);
        var member = await LoginAsync(email, StaffPassword);
        await AssertForbidden(member, HttpMethod.Get, $"{Base}/access");

        await using var db = NewDb();
        (await db.AuditLogs.CountAsync(a => a.EntityId == id && a.Action == "StaffRolesChanged")).Should().Be(2);
        (await db.AuditLogs.AnyAsync(a => a.EntityId == id && a.Action == "StaffCreated")).Should().BeTrue();
    }

    [Fact]
    public async Task Setting_the_roles_a_person_already_has_changes_nothing_and_writes_no_audit_row()
    {
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var email = NewEmail();
        await CreateStaffAsync(admin, email, [Roles.Auditor]);
        var id = (await FindUserIdAsync(email))!.Value;

        (await PutRolesAsync(admin, id, [Roles.Auditor])).StatusCode.Should().Be(HttpStatusCode.OK);

        await using var db = NewDb();
        (await db.AuditLogs.CountAsync(a => a.EntityId == id && a.Action == "StaffRolesChanged")).Should().Be(0);
    }

    [Fact]
    public async Task A_SuperAdmin_cannot_change_their_own_roles()
    {
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var ownId = (await FindUserIdAsync(SuperAdminEmail))!.Value;

        (await PutRolesAsync(admin, ownId, [Roles.Auditor])).StatusCode.Should().Be(HttpStatusCode.Conflict);

        await using var db = NewDb();
        var roles = await _factory.Services.CreateScope().ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>()
            .GetRolesAsync((await db.Users.FirstAsync(u => u.Id == ownId)));
        roles.Should().Contain(Roles.SuperAdmin);
    }

    [Fact]
    public async Task Role_changes_to_an_unknown_person_or_with_an_unknown_role_are_rejected()
    {
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);

        (await PutRolesAsync(admin, Guid.NewGuid(), [Roles.Auditor])).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var email = NewEmail();
        await CreateStaffAsync(admin, email, [Roles.Auditor]);
        var id = (await FindUserIdAsync(email))!.Value;
        (await PutRolesAsync(admin, id, ["Root"])).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ------------------------------------------------------------------ suspending staff

    [Fact]
    public async Task Only_the_SuperAdmin_can_suspend_a_staff_account()
    {
        var superAdmin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var email = NewEmail();
        await CreateStaffAsync(superAdmin, email, [Roles.Finance]);
        var targetId = (await FindUserIdAsync(email))!.Value;

        var admin = await CreateAndLoginAsync(Roles.Admin);
        var byAdmin = await SetStatusAsync(admin, targetId, active: false);
        byAdmin.StatusCode.Should().Be(HttpStatusCode.Forbidden, "an Admin may not switch off another staff member");

        var bySuper = await SetStatusAsync(superAdmin, targetId, active: false);
        bySuper.StatusCode.Should().Be(HttpStatusCode.OK);

        await SetKnownPasswordAsync(email);
        var login = await _factory.CreateTestClient().PostJsonAsync("/api/v1/auth/login", new { Email = email, Password = StaffPassword });
        login.StatusCode.Should().Be(HttpStatusCode.Forbidden, "a suspended account cannot sign in");
    }

    // ------------------------------------------------------------------ resending the invitation

    [Fact]
    public async Task The_invitation_can_be_resent_until_the_person_has_signed_in()
    {
        var mail = _factory.Services.GetRequiredService<FakeEmailService>();
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var email = NewEmail();
        await CreateStaffAsync(admin, email, [Roles.Support]);
        var id = (await FindUserIdAsync(email))!.Value;

        (await admin.PostAsync($"{Base}/staff/{id}/resend-invitation", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        mail.Sent.Count(e => e.Kind == "StaffInvitation" && e.To == email).Should().Be(2);

        await SetKnownPasswordAsync(email);
        await LoginAsync(email, StaffPassword); // stamps LastLoginAt

        (await admin.PostAsync($"{Base}/staff/{id}/resend-invitation", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Resending_for_someone_who_is_not_staff_looks_like_no_such_user()
    {
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var memberId = (await FindUserIdAsync("member2@gam3eya.demo"))!.Value;

        (await admin.PostAsync($"{Base}/staff/{memberId}/resend-invitation", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ------------------------------------------------------------------ catalog

    [Fact]
    public async Task The_role_catalog_lists_every_staff_role_with_an_arabic_label()
    {
        var admin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var roles = (await (await admin.GetAsync($"{Base}/staff/roles")).Content.ReadAsync<ApiResponse<List<StaffRoleInfo>>>())!.Data!;

        roles.Select(r => r.Role).Should().BeEquivalentTo(StaffAccess.StaffRoles, o => o.WithStrictOrdering());
        roles.Should().OnlyContain(r => !string.IsNullOrWhiteSpace(r.Label) && r.Label != r.Role && r.Permissions.Count > 0);
    }

    // ------------------------------------------------------------------ helpers

    private static string NewEmail() => $"{Guid.NewGuid():N}@staff.test";

    private Gam3eyaDbContext NewDb() =>
        _factory.Services.CreateScope().ServiceProvider.GetRequiredService<Gam3eyaDbContext>();

    private async Task<Guid?> FindUserIdAsync(string email)
    {
        await using var db = NewDb();
        return await db.Users.AsNoTracking().Where(u => u.Email == email.ToLowerInvariant())
            .Select(u => (Guid?)u.Id).FirstOrDefaultAsync();
    }

    /// <summary>Stands in for the person opening the emailed link and choosing a password.</summary>
    private async Task SetKnownPasswordAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email.ToLowerInvariant());
        var token = await users.GeneratePasswordResetTokenAsync(user!);
        (await users.ResetPasswordAsync(user!, token, StaffPassword)).Succeeded.Should().BeTrue();
    }

    private async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = _factory.CreateTestClient();
        var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email = email, Password = password });
        response.StatusCode.Should().Be(HttpStatusCode.OK, $"{email} must be able to sign in");
        var login = (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    private async Task<HttpClient> CreateAndLoginAsync(string role)
    {
        var superAdmin = await LoginAsync(SuperAdminEmail, SuperAdminPassword);
        var email = NewEmail();
        (await CreateStaffAsync(superAdmin, email, [role])).StatusCode.Should().Be(HttpStatusCode.Created);
        await SetKnownPasswordAsync(email);
        return await LoginAsync(email, StaffPassword);
    }

    private static Task<HttpResponseMessage> CreateStaffAsync(HttpClient client, string email, IReadOnlyList<string> roles) =>
        client.PostJsonAsync($"{Base}/staff", new CreateStaffRequest(email, "Test", "Staff", "01000000000", roles));

    private static Task<HttpResponseMessage> PutRolesAsync(HttpClient client, Guid id, IReadOnlyList<string> roles) =>
        client.PutAsJsonAsync($"{Base}/staff/{id}/roles", new SetStaffRolesRequest(roles), TestJson.Options);

    private static async Task<HttpResponseMessage> SetStatusAsync(HttpClient client, Guid id, bool active)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"{Base}/users/{id}/status")
        {
            Content = JsonContent.Create(new { IsActive = active }, options: TestJson.Options),
        };
        return await client.SendAsync(request);
    }

    private static async Task<List<StaffMemberDto>> ListStaffAsync(HttpClient client) =>
        (await (await client.GetAsync($"{Base}/staff")).Content.ReadAsync<ApiResponse<List<StaffMemberDto>>>())!.Data!;

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url)
    {
        using var request = new HttpRequestMessage(method, url);
        if (method != HttpMethod.Get)
        {
            request.Content = JsonContent.Create(new { }, options: TestJson.Options);
        }
        return await client.SendAsync(request);
    }

    /// <summary>"Allowed" = got past authorization. The action itself may still answer 400/404 for an empty probe request.</summary>
    private static async Task AssertAllowed(HttpClient client, HttpMethod method, string url)
    {
        var response = await SendAsync(client, method, url);
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden, $"{method} {url} should be open to this role");
        response.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized, $"{method} {url}");
    }

    private static async Task AssertForbidden(HttpClient client, HttpMethod method, string url)
    {
        var response = await SendAsync(client, method, url);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{method} {url} should be closed to this role");
    }
}
