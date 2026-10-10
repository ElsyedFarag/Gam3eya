using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ClosedXML.Excel;
using FluentAssertions;
using Gam3eya.Application.Features.Auth.Commands;
using Gam3eya.Contracts.Responses;
using Gam3eya.Domain.Enums;
using Gam3eya.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Bulk group import from Excel. Seed facts these tests rely on: every demo
/// user is on the default plan (1 active group, 8 members per group);
/// member1 already owns the seeded group, member5 owns none.
/// </summary>
public class GroupImportTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Url = "/api/v1/admin/import/groups";
    private readonly CustomWebApplicationFactory _factory;

    public GroupImportTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    // ------------------------------------------------------------ helpers

    private async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = _factory.CreateTestClient();
        var response = await client.PostJsonAsync("/api/v1/auth/login", new { Email = email, Password = password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var login = (await response.Content.ReadAsync<ApiResponse<LoginResult>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        return client;
    }

    // xunit builds a new class instance per test, so the admin client is cached
    // statically: logging in once per test would exceed the /auth rate limit
    // (10 requests/minute) and make the suite flaky.
    private static HttpClient? _admin;
    private static readonly SemaphoreSlim AdminGate = new(1, 1);

    private async Task<HttpClient> AdminAsync()
    {
        await AdminGate.WaitAsync();
        try
        {
            return _admin ??= await LoginAsync("superadmin@gam3eya.com", "Integration#Tests1Aa");
        }
        finally
        {
            AdminGate.Release();
        }
    }

    private static byte[] Workbook(
        string name,
        string ownerEmail,
        IEnumerable<string?> members,
        string amount = "1000",
        string? startDate = null,
        string frequency = "Monthly")
    {
        using var wb = new XLWorkbook();
        var g = wb.Worksheets.Add("Group");
        var headers = new[] { "Name", "Description", "ContributionAmount", "Frequency", "StartDate", "EndDate", "Currency", "OwnerEmail" };
        var values = new[] { name, "اختبار", amount, frequency, startDate ?? DateTime.UtcNow.AddDays(30).ToString("yyyy-MM-dd"), "", "EGP", ownerEmail };
        for (var i = 0; i < headers.Length; i++)
        {
            g.Cell(1, i + 1).Value = headers[i];
            g.Cell(2, i + 1).Style.NumberFormat.Format = "@";
            g.Cell(2, i + 1).Value = values[i];
        }

        var m = wb.Worksheets.Add("Members");
        m.Cell(1, 1).Value = "Email";
        var row = 2;
        foreach (var email in members)
        {
            if (email is not null) m.Cell(row, 1).Value = email;
            row++;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static MultipartFormDataContent Upload(byte[] file)
    {
        var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(file);
        part.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(part, "file", "import.xlsx");
        return form;
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").Clone();
    }

    private Gam3eyaDbContext NewDb() =>
        _factory.Services.CreateScope().ServiceProvider.GetRequiredService<Gam3eyaDbContext>();

    private static string UniqueName() => "جمعية استيراد " + Guid.NewGuid().ToString("N")[..8];

    // -------------------------------------------------------------- tests

    [Fact]
    public async Task Only_admins_can_use_the_import()
    {
        using var member = await LoginAsync("member1@gam3eya.demo", "Demo@12345");

        (await member.GetAsync($"{Url}/template")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.PostAsync($"{Url}/preview", Upload(Workbook("x", "member5@gam3eya.demo", new[] { "member2@gam3eya.demo" }))))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_template_downloads_as_a_real_xlsx_that_the_importer_itself_reads()
    {
        var admin = await AdminAsync();

        var response = await admin.GetAsync($"{Url}/template");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Contain("spreadsheetml");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        using var wb = new XLWorkbook(new MemoryStream(bytes));
        wb.Worksheets.Select(w => w.Name).Should().Contain(new[] { "Group", "Members" });

        // Round trip: the untouched template is understood (it fails validation only
        // because its example emails are not real accounts - not because it is unreadable).
        var preview = await DataAsync(await admin.PostAsync($"{Url}/preview", Upload(bytes)));
        preview.GetProperty("canCommit").GetBoolean().Should().BeFalse();
        preview.GetProperty("errors").EnumerateArray().Select(e => e.GetString()).Should()
            .NotContain(e => e!.Contains("ورقتين"), "the sheets and columns were found");
    }

    [Fact]
    public async Task A_valid_file_previews_cleanly_and_the_preview_changes_nothing()
    {
        var admin = await AdminAsync();
        var name = UniqueName();

        var response = await admin.PostAsync($"{Url}/preview",
            Upload(Workbook(name, "member5@gam3eya.demo", new[] { "member2@gam3eya.demo", "member3@gam3eya.demo" })));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var preview = await DataAsync(response);
        preview.GetProperty("errors").GetArrayLength().Should().Be(0);
        preview.GetProperty("canCommit").GetBoolean().Should().BeTrue();
        preview.GetProperty("inviteCount").GetInt32().Should().Be(2);
        preview.GetProperty("group").GetProperty("name").GetString().Should().Be(name);

        await using var db = NewDb();
        (await db.Groups.AnyAsync(g => g.Name == name)).Should().BeFalse("a preview is a dry run");
    }

    [Fact]
    public async Task Problem_rows_are_reported_individually_and_block_the_commit()
    {
        var admin = await AdminAsync();

        var response = await admin.PostAsync($"{Url}/preview", Upload(Workbook(
            UniqueName(),
            "member5@gam3eya.demo",
            new[]
            {
                "member2@gam3eya.demo",     // row 2 ok
                "nobody@nowhere.example",   // row 3 no such account
                "not-an-email",             // row 4 bad format
                "MEMBER2@gam3eya.demo",     // row 5 duplicate of row 2 (case-insensitive)
                "member5@gam3eya.demo",     // row 6 the owner themselves
            })));

        var preview = await DataAsync(response);
        preview.GetProperty("canCommit").GetBoolean().Should().BeFalse();

        var rows = preview.GetProperty("members").EnumerateArray()
            .ToDictionary(r => r.GetProperty("row").GetInt32(), r => r.GetProperty("status").GetString());
        rows[2].Should().Be("ok");
        rows[3].Should().Be("error");
        rows[4].Should().Be("error");
        rows[5].Should().Be("error");
        rows[6].Should().Be("warning", "the owner is added automatically, so listing them is harmless");
    }

    [Fact]
    public async Task Group_level_mistakes_are_reported()
    {
        var admin = await AdminAsync();

        var badAmount = await DataAsync(await admin.PostAsync($"{Url}/preview",
            Upload(Workbook(UniqueName(), "member5@gam3eya.demo", new[] { "member2@gam3eya.demo" }, amount: "100.505"))));
        var badFrequency = await DataAsync(await admin.PostAsync($"{Url}/preview",
            Upload(Workbook(UniqueName(), "member5@gam3eya.demo", new[] { "member2@gam3eya.demo" }, frequency: "Daily"))));
        var pastDate = await DataAsync(await admin.PostAsync($"{Url}/preview",
            Upload(Workbook(UniqueName(), "member5@gam3eya.demo", new[] { "member2@gam3eya.demo" }, startDate: "2020-01-01"))));

        foreach (var preview in new[] { badAmount, badFrequency, pastDate })
        {
            preview.GetProperty("canCommit").GetBoolean().Should().BeFalse();
            preview.GetProperty("errors").GetArrayLength().Should().BeGreaterThan(0);
        }
    }

    [Fact]
    public async Task The_owners_plan_limits_apply_to_imports_too()
    {
        var admin = await AdminAsync();

        // member1 already owns the seeded group; the default plan allows exactly one.
        var preview = await DataAsync(await admin.PostAsync($"{Url}/preview",
            Upload(Workbook(UniqueName(), "member1@gam3eya.demo", new[] { "member2@gam3eya.demo" }))));

        preview.GetProperty("canCommit").GetBoolean().Should().BeFalse();
        preview.GetProperty("errors").EnumerateArray().Select(e => e.GetString())
            .Should().Contain(e => e!.StartsWith("المالك"));
    }

    [Fact]
    public async Task Commit_creates_the_group_owner_invitations_notifications_and_an_audit_entry_and_a_re_upload_is_refused()
    {
        var admin = await AdminAsync();
        var name = UniqueName();
        var file = Workbook(name, "member5@gam3eya.demo", new[] { "member2@gam3eya.demo", "member3@gam3eya.demo" });

        var response = await admin.PostAsync($"{Url}/commit", Upload(file));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var groupId = (await DataAsync(response)).GetProperty("groupId").GetGuid();

        await using var db = NewDb();
        var group = await db.Groups.AsNoTracking().SingleAsync(g => g.Id == groupId);
        group.Status.Should().Be(Status.Draft, "an imported group is a draft until someone activates it");
        group.Name.Should().Be(name);

        var owner = await db.GroupMembers.AsNoTracking().SingleAsync(m => m.GroupId == groupId);
        owner.Role.Should().Be(GroupMemberRole.Owner);

        var invitations = await db.Invitations.AsNoTracking().Where(i => i.GroupId == groupId).ToListAsync();
        invitations.Should().HaveCount(2);
        invitations.Should().OnlyContain(i => i.Status == InvitationStatus.Pending, "members must still accept - nobody is enrolled without consent");
        invitations.Should().OnlyContain(i => i.Token.Length > 0 && i.ExpiresAt > DateTime.UtcNow);

        var invitedIds = invitations.Select(i => i.InvitedUserId).ToList();
        (await db.Notifications.CountAsync(n => invitedIds.Contains(n.UserId) && n.Type == NotificationType.Invitation && n.Message.Contains(name)))
            .Should().Be(2);

        (await db.AuditLogs.AnyAsync(a => a.EntityId == groupId && a.Action == "GroupImported")).Should().BeTrue();

        // One queued invitation email per invitation - nothing is mailed inside the request.
        var invitationIds = invitations.Select(i => i.Id).ToList();
        var outbox = await db.InvitationEmailOutboxes.AsNoTracking()
            .Where(o => invitationIds.Contains(o.InvitationId)).ToListAsync();
        outbox.Should().HaveCount(2);
        outbox.Should().OnlyContain(o => o.Status == ExternalMessageStatus.Pending && o.AttemptCount == 0);

        // Uploading the same file again must not create a second copy.
        var again = await admin.PostAsync($"{Url}/commit", Upload(file));
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await using var db2 = NewDb();
        (await db2.Groups.CountAsync(g => g.Name == name)).Should().Be(1);
    }

    [Fact]
    public async Task A_commit_with_any_error_creates_nothing()
    {
        var admin = await AdminAsync();
        var name = UniqueName();

        var response = await admin.PostAsync($"{Url}/commit",
            Upload(Workbook(name, "member5@gam3eya.demo", new[] { "member2@gam3eya.demo", "ghost@nowhere.example" })));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        await using var db = NewDb();
        (await db.Groups.AnyAsync(g => g.Name == name)).Should().BeFalse("all or nothing");
    }

    [Theory]
    [InlineData("plain text, not a spreadsheet")]
    [InlineData("PK\u0003\u0004 this starts like a zip but is garbage")]
    public async Task Garbage_uploads_are_rejected_politely_not_with_a_server_error(string content)
    {
        var admin = await AdminAsync();

        var response = await admin.PostAsync($"{Url}/preview", Upload(System.Text.Encoding.UTF8.GetBytes(content)));

        response.StatusCode.Should().Be(HttpStatusCode.OK, "bad input is reported in the preview, it must not become a 500");
        var preview = await DataAsync(response);
        preview.GetProperty("canCommit").GetBoolean().Should().BeFalse();
        preview.GetProperty("errors").GetArrayLength().Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task A_workbook_without_the_required_sheets_is_rejected()
    {
        var admin = await AdminAsync();
        using var wb = new XLWorkbook();
        wb.Worksheets.Add("Sheet1").Cell(1, 1).Value = "hello";
        using var ms = new MemoryStream();
        wb.SaveAs(ms);

        var preview = await DataAsync(await admin.PostAsync($"{Url}/preview", Upload(ms.ToArray())));

        preview.GetProperty("canCommit").GetBoolean().Should().BeFalse();
    }
}
