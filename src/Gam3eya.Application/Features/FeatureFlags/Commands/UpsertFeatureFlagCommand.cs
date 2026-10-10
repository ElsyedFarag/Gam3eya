using FluentValidation;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Admin.Common;
using Gam3eya.Application.Features.FeatureFlags.Queries;
using Gam3eya.Application.Features.Group.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.FeatureFlags.Commands;

/// <summary>Creates the flag if it doesn't exist, otherwise updates it. SuperAdmin only.</summary>
public record UpsertFeatureFlagCommand(
    string Key,
    string? Description,
    bool IsEnabled,
    int RolloutPercentage,
    bool AdminsOnly) : IRequest<FeatureFlagResponse>;

public class UpsertFeatureFlagCommandValidator : AbstractValidator<UpsertFeatureFlagCommand>
{
    public UpsertFeatureFlagCommandValidator()
    {
        RuleFor(x => x.Key)
            .NotEmpty().WithMessage("اسم الميزة مطلوب.")
            .MaximumLength(100)
            .Matches("^[a-z0-9]+(-[a-z0-9]+)*$")
            .WithMessage("اسم الميزة حروف إنجليزية صغيرة وأرقام وشرطات فقط (مثال: instant-payouts).");

        RuleFor(x => x.RolloutPercentage)
            .InclusiveBetween(0, 100).WithMessage("نسبة الإطلاق بين 0 و100.");

        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public class UpsertFeatureFlagCommandHandler : IRequestHandler<UpsertFeatureFlagCommand, FeatureFlagResponse>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IFeatureFlagService _flags;

    public UpsertFeatureFlagCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IFeatureFlagService flags)
    {
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _flags = flags;
    }

    public async Task<FeatureFlagResponse> Handle(
        UpsertFeatureFlagCommand request,
        CancellationToken cancellationToken)
    {
        // Rolling a feature out to (or pulling it from) real users is a
        // platform-wide decision, so it's reserved for SuperAdmin like plan
        // pricing - a plain Admin can read but not change.
        if (!GroupAuthorizationGuard.IsSuperAdmin(_currentUser))
        {
            throw new UnauthorizedAccessException("تعديل الـ Feature Flags مقصور على المشرف العام (SuperAdmin).");
        }

        var repository = _unitOfWork.Repository<Domain.Entities.FeatureFlag>();

        var flag = await repository.Query()
            .FirstOrDefaultAsync(f => f.Key == request.Key, cancellationToken);

        object? before = null;

        if (flag is null)
        {
            flag = new Domain.Entities.FeatureFlag { Id = Guid.NewGuid(), Key = request.Key };
            await repository.AddAsync(flag, cancellationToken);
        }
        else
        {
            before = Snapshot(flag);
        }

        flag.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        flag.IsEnabled = request.IsEnabled;
        flag.RolloutPercentage = request.RolloutPercentage;
        flag.AdminsOnly = request.AdminsOnly;

        if (before is not null)
        {
            repository.Update(flag);
        }

        await AdminAuditLogger.LogAsync(
            _unitOfWork, _currentUser,
            action: before is null ? "FeatureFlagCreated" : "FeatureFlagUpdated",
            entityName: nameof(Domain.Entities.FeatureFlag),
            entityId: flag.Id,
            oldValues: before,
            newValues: Snapshot(flag),
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        _flags.Invalidate();

        return new FeatureFlagResponse(
            flag.Id, flag.Key, flag.Description, flag.IsEnabled,
            flag.RolloutPercentage, flag.AdminsOnly, flag.UpdatedAt ?? flag.CreatedAt);
    }

    private static object Snapshot(Domain.Entities.FeatureFlag f) => new
    {
        f.Key,
        f.IsEnabled,
        f.RolloutPercentage,
        f.AdminsOnly,
    };
}
