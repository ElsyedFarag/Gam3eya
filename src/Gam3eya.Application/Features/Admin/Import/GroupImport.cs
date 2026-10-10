using System.Globalization;
using System.Net.Mail;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Common;
using Gam3eya.Application.Features.Group.Commands.CreateGroup;
using Gam3eya.Application.Features.Group.Common;
using Gam3eya.Application.Features.Kyc.Common;
using Gam3eya.Application.Features.Notifications.Common;
using Gam3eya.Application.Features.Subscriptions.Common;
using Gam3eya.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Admin.Import;

public static class GroupImportLimits
{
    public const int MaxFileBytes = 1 * 1024 * 1024;
    public const int MaxInvitees = 200;
}

public record ImportGroupSummary(
    string Name,
    decimal ContributionAmount,
    string Frequency,
    string Currency,
    DateTime StartDate,
    DateTime? EndDate,
    string OwnerEmail,
    string OwnerName);

/// <param name="Status">"ok" | "warning" | "error"</param>
public record ImportMemberRowResult(int Row, string Email, string Status, string? Message, string? FullName);

public record GroupImportPreview(
    bool CanCommit,
    ImportGroupSummary? Group,
    IReadOnlyList<ImportMemberRowResult> Members,
    IReadOnlyList<string> Errors,
    int InviteCount);

public record GroupImportResult(Guid GroupId, string GroupName, int Invited);

/// <summary>
/// One analysis shared by preview and commit, so what an admin approves on
/// screen is exactly what gets created - the commit re-runs it against the
/// current database rather than trusting anything the client sends back.
/// </summary>
internal static class GroupImportAnalyzer
{
    internal sealed record Analysis(
        GroupImportPreview Preview,
        CreateGroupCommand? Command,
        Guid OwnerId,
        IReadOnlyList<Guid> InviteeIds);

    public static async Task<Analysis> AnalyzeAsync(
        IUnitOfWork unitOfWork,
        GroupImportSheet sheet,
        CancellationToken ct)
    {
        var errors = new List<string>();
        var rows = new List<ImportMemberRowResult>();

        if (sheet.FileError is not null)
        {
            return Fail(sheet.FileError);
        }

        var g = sheet.Group!;

        // ---------------------------------------------------------- group
        var name = g.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name)) errors.Add("الجمعية: الاسم (Name) مطلوب.");

        decimal amount = 0;
        if (!decimal.TryParse(g.ContributionAmount?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out amount))
        {
            errors.Add("الجمعية: قيمة المساهمة (ContributionAmount) مطلوبة ويجب أن تكون رقمًا، مثال 500 أو 500.50.");
        }

        if (!TryEnum<Frequency>(g.Frequency, out var frequency))
        {
            errors.Add("الجمعية: التكرار (Frequency) يجب أن يكون Weekly أو BiWeekly أو Monthly.");
        }

        if (!TryEnum<Currency>(g.Currency, out var currency))
        {
            errors.Add("الجمعية: العملة (Currency) يجب أن تكون EGP أو USD أو EUR أو GBP.");
        }

        if (!TryDate(g.StartDate, out var startDate))
        {
            errors.Add("الجمعية: تاريخ البداية (StartDate) مطلوب بصيغة yyyy-MM-dd، مثال 2026-12-01.");
        }

        DateTime? endDate = null;
        if (!string.IsNullOrWhiteSpace(g.EndDate))
        {
            if (TryDate(g.EndDate, out var parsedEnd)) endDate = parsedEnd;
            else errors.Add("الجمعية: تاريخ النهاية (EndDate) غير صالح - استخدم yyyy-MM-dd أو اتركه فارغًا.");
        }

        // Reuse the real CreateGroup rules (amount > 0 + precision, start not in
        // the past, end after start, length limits) so an import can never
        // create something the normal screen would have refused.
        CreateGroupCommand? command = null;
        if (errors.Count == 0)
        {
            command = new CreateGroupCommand(
                name!, string.IsNullOrWhiteSpace(g.Description) ? null : g.Description.Trim(),
                amount, frequency, startDate, endDate, currency);

            var result = new CreateGroupCommandValidator().Validate(command);
            errors.AddRange(result.Errors.Select(e => "الجمعية: " + e.ErrorMessage).Distinct());
            if (!result.IsValid) command = null;
        }

        // ---------------------------------------------------------- owner
        Domain.Entities.ApplicationUser? owner = null;
        var ownerEmail = g.OwnerEmail?.Trim();
        if (!IsEmail(ownerEmail))
        {
            errors.Add("الجمعية: إيميل المالك (OwnerEmail) مطلوب وبصيغة صحيحة.");
        }
        else
        {
            owner = await FindUsersAsync(unitOfWork, new[] { ownerEmail! }, ct) is { Count: > 0 } found ? found[0] : null;
            if (owner is null) errors.Add($"المالك: لا يوجد حساب بالإيميل {ownerEmail}.");
            else if (!owner.IsActive) errors.Add($"المالك: حساب {ownerEmail} غير نشط.");
        }

        // Owner-side platform rules apply to an import exactly as to a normal
        // create: an admin importing for someone must not quietly bypass the
        // owner's plan limits or the KYC requirement for large groups.
        if (owner is not null && command is not null)
        {
            await Guard(() => SubscriptionLimitGuard.EnsureCanCreateGroupAsync(unitOfWork, owner.Id, ct));
            await Guard(() => KycGuard.EnsureVerifiedForLargeGroupAsync(unitOfWork, owner.Id, command.ContributionAmount, ct));

            var duplicate = await unitOfWork.Repository<Domain.Entities.GroupMember>().Query().AsNoTracking()
                .AnyAsync(m => m.UserId == owner.Id
                               && m.Role == GroupMemberRole.Owner
                               && m.Group.Name == command.Name
                               && m.Group.StartDate.Date == command.StartDate.Date
                               && m.Status != GroupMemberStatus.Withdrawn, ct);
            if (duplicate)
            {
                errors.Add("هذه الجمعية موجودة بالفعل لنفس المالك (نفس الاسم وتاريخ البداية) - لتجنب التكرار عند إعادة رفع الملف.");
            }
        }

        // -------------------------------------------------------- members
        var candidates = sheet.Members.Where(m => !string.IsNullOrWhiteSpace(m.Email)).ToList();
        if (candidates.Count == 0) errors.Add("ورقة Members فارغة - أضف إيميل عضو واحد على الأقل.");
        if (candidates.Count > GroupImportLimits.MaxInvitees)
        {
            errors.Add($"الحد الأقصى {GroupImportLimits.MaxInvitees} عضو في الملف الواحد (الملف به {candidates.Count}).");
        }

        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var toLookUp = new List<string>();
        foreach (var m in candidates.Take(GroupImportLimits.MaxInvitees))
        {
            var email = m.Email!.Trim();
            if (!IsEmail(email))
            {
                rows.Add(new(m.RowNumber, email, "error", "صيغة الإيميل غير صحيحة.", null));
            }
            else if (seen.TryGetValue(email, out var firstRow))
            {
                rows.Add(new(m.RowNumber, email, "error", $"مكرر (ظهر أول مرة في الصف {firstRow}).", null));
            }
            else if (owner is not null && string.Equals(email, owner.Email, StringComparison.OrdinalIgnoreCase))
            {
                seen[email] = m.RowNumber;
                rows.Add(new(m.RowNumber, email, "warning", "هو المالك - يُضاف تلقائيًا ولن تُرسل له دعوة.", null));
            }
            else
            {
                seen[email] = m.RowNumber;
                toLookUp.Add(email);
            }
        }

        var users = toLookUp.Count == 0
            ? new List<Domain.Entities.ApplicationUser>()
            : await FindUsersAsync(unitOfWork, toLookUp, ct);
        var byEmail = users.ToDictionary(u => u.Email!, StringComparer.OrdinalIgnoreCase);

        var inviteeIds = new List<Guid>();
        foreach (var email in toLookUp)
        {
            var row = seen[email];
            if (!byEmail.TryGetValue(email, out var user))
            {
                rows.Add(new(row, email, "error", "لا يوجد حساب بهذا الإيميل - اطلب منه التسجيل أولًا.", null));
            }
            else if (!user.IsActive)
            {
                rows.Add(new(row, email, "error", "الحساب غير نشط.", NameOf(user)));
            }
            else
            {
                inviteeIds.Add(user.Id);
                rows.Add(new(row, email, "ok", null, NameOf(user)));
            }
        }

        if (owner is not null && command is not null && inviteeIds.Count > 0)
        {
            var plan = (await SubscriptionLimitGuard.GetOrCreateAsync(unitOfWork, owner.Id, ct)).Plan;
            if (plan.MaxMembersPerGroup is int max && 1 + inviteeIds.Count > max)
            {
                errors.Add($"باقة المالك ({plan.Name}) تسمح بحد أقصى {max} عضو لكل جمعية، والملف يطلب {1 + inviteeIds.Count} (مع المالك).");
            }
        }

        if (rows.Any(r => r.Status == "error"))
        {
            errors.Add($"{rows.Count(r => r.Status == "error")} صف/صفوف بها أخطاء في ورقة Members - صحّحها وأعد الرفع.");
        }

        var ordered = rows.OrderBy(r => r.Row).ToList();
        var summary = command is null || owner is null
            ? null
            : new ImportGroupSummary(
                command.Name, command.ContributionAmount, command.Frequency.ToString(), command.Currency.ToString(),
                command.StartDate, command.EndDate, owner.Email ?? string.Empty, NameOf(owner));

        var canCommit = errors.Count == 0 && command is not null && owner is not null && inviteeIds.Count > 0;
        return new Analysis(
            new GroupImportPreview(canCommit, summary, ordered, errors, inviteeIds.Count),
            canCommit ? command : null,
            owner?.Id ?? Guid.Empty,
            inviteeIds);

        // ------------------------------------------------------- helpers
        Analysis Fail(string message) =>
            new(new GroupImportPreview(false, null, Array.Empty<ImportMemberRowResult>(), new[] { message }, 0),
                null, Guid.Empty, Array.Empty<Guid>());

        async Task Guard(Func<Task> check)
        {
            try { await check(); }
            catch (ConflictException ex) { errors.Add("المالك: " + ex.Message); }
        }
    }

    private static string NameOf(Domain.Entities.ApplicationUser u) =>
        $"{u.FirstName} {u.LastName}".Trim();

    private static bool TryEnum<T>(string? raw, out T value) where T : struct, Enum
    {
        value = default;
        var s = raw?.Trim();
        // IsDefined stops numeric strings like "7" sneaking through Enum.TryParse.
        return !string.IsNullOrEmpty(s)
               && !char.IsDigit(s[0])
               && Enum.TryParse(s, ignoreCase: true, out value)
               && Enum.IsDefined(value);
    }

    private static bool TryDate(string? raw, out DateTime value) =>
        DateTime.TryParseExact(raw?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);

    private static bool IsEmail(string? s)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Length > 254) return false;
        try { return new MailAddress(s).Address == s; }
        catch (FormatException) { return false; }
    }

    private static async Task<List<Domain.Entities.ApplicationUser>> FindUsersAsync(
        IUnitOfWork unitOfWork, IReadOnlyCollection<string> emails, CancellationToken ct)
    {
        var normalized = emails.Select(e => e.ToUpperInvariant()).Distinct().ToList();
        return await unitOfWork.Repository<Domain.Entities.ApplicationUser>().Query().AsNoTracking()
            .Where(u => u.NormalizedEmail != null && normalized.Contains(u.NormalizedEmail))
            .ToListAsync(ct);
    }
}

// =============================================================== preview

/// <summary>Dry run: parse + validate the uploaded workbook, change nothing.</summary>
public record PreviewGroupImportQuery(byte[] File) : IRequest<GroupImportPreview>;

public class PreviewGroupImportQueryHandler : IRequestHandler<PreviewGroupImportQuery, GroupImportPreview>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IGroupImportService _import;

    public PreviewGroupImportQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IGroupImportService import)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _import = import;
    }

    public async Task<GroupImportPreview> Handle(PreviewGroupImportQuery request, CancellationToken cancellationToken)
    {
        if (!GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
        {
            throw new UnauthorizedAccessException("Bulk import is restricted to administrators.");
        }

        var sheet = _import.Read(request.File);
        return (await GroupImportAnalyzer.AnalyzeAsync(_unitOfWork, sheet, cancellationToken)).Preview;
    }
}

// ================================================================ commit

/// <summary>
/// Creates the group (Draft) with the named owner and creates a normal pending
/// invitation (plus a queued invitation email) for every listed member - members still ACCEPT, exactly as with
/// a manual invite, so nobody is enrolled in a savings group (and its
/// financial obligations) without consenting. All-or-nothing: one SaveChanges.
/// </summary>
public record CommitGroupImportCommand(byte[] File) : IRequest<GroupImportResult>;

public class CommitGroupImportCommandHandler : IRequestHandler<CommitGroupImportCommand, GroupImportResult>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IGroupImportService _import;

    public CommitGroupImportCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUser, IGroupImportService import)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _import = import;
    }

    public async Task<GroupImportResult> Handle(CommitGroupImportCommand request, CancellationToken cancellationToken)
    {
        if (!GroupAuthorizationGuard.IsGlobalAdmin(_currentUser))
        {
            throw new UnauthorizedAccessException("Bulk import is restricted to administrators.");
        }

        // Re-analyse against the database as it is NOW; never trust a prior preview.
        var analysis = await GroupImportAnalyzer.AnalyzeAsync(
            _unitOfWork, _import.Read(request.File), cancellationToken);

        if (!analysis.Preview.CanCommit || analysis.Command is not { } cmd)
        {
            throw new ConflictException(
                "الملف به أخطاء ولم يتم إنشاء أي شيء: " + string.Join(" | ", analysis.Preview.Errors.Take(5)));
        }

        var group = new Domain.Entities.Group
        {
            Name = cmd.Name,
            Description = cmd.Description,
            ContributionAmount = cmd.ContributionAmount,
            Frequency = cmd.Frequency,
            Currency = cmd.Currency,
            Status = Status.Draft,
            StartDate = cmd.StartDate,
            EndDate = cmd.EndDate,
        };
        await _unitOfWork.Repository<Domain.Entities.Group>().AddAsync(group, cancellationToken);

        await _unitOfWork.Repository<Domain.Entities.GroupMember>().AddAsync(
            new Domain.Entities.GroupMember
            {
                GroupId = group.Id,
                UserId = analysis.OwnerId,
                Role = GroupMemberRole.Owner,
                Status = GroupMemberStatus.Active,
                JoinDate = DateTime.UtcNow,
                CollectionOrder = 1,
                ContributionAmount = cmd.ContributionAmount,
            }, cancellationToken);

        foreach (var inviteeId in analysis.InviteeIds)
        {
            var invitation = new Domain.Entities.Invitation
            {
                GroupId = group.Id,
                InvitedUserId = inviteeId,
                Token = Guid.NewGuid().ToString("N"),
                ExpiresAt = DateTime.UtcNow.AddDays(3),
                Status = InvitationStatus.Pending,
            };
            await _unitOfWork.Repository<Domain.Entities.Invitation>().AddAsync(invitation, cancellationToken);

            // The email goes through the outbox (sent later by
            // InvitationEmailDispatcherBackgroundService), saved in the SAME
            // SaveChanges as the invitation: up to 200 SMTP calls never run
            // inside this request, and an SMTP outage can't fail the import.
            // Linked by navigation, so EF fills the FK whatever order the
            // keys are generated in.
            await _unitOfWork.Repository<Domain.Entities.InvitationEmailOutbox>().AddAsync(
                new Domain.Entities.InvitationEmailOutbox { Invitation = invitation },
                cancellationToken);

            await NotificationDispatcher.NotifyAsync(
                _unitOfWork,
                inviteeId,
                title: "دعوة جديدة للانضمام إلى جمعية",
                message: $"تمت دعوتك للانضمام إلى جمعية \"{group.Name}\".",
                type: NotificationType.Invitation,
                cancellationToken);
        }

        await AdminAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: "GroupImported",
            entityName: nameof(Domain.Entities.Group),
            entityId: group.Id,
            oldValues: null,
            newValues: new
            {
                group.Name,
                OwnerId = analysis.OwnerId,
                Invited = analysis.InviteeIds.Count,
                group.ContributionAmount,
                Currency = group.Currency.ToString(),
            },
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new GroupImportResult(group.Id, group.Name, analysis.InviteeIds.Count);
    }
}
