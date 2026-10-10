using FluentValidation;
using Gam3eya.Application.Common.Exceptions;
using Gam3eya.Application.Common.Helpers;
using Gam3eya.Application.Common.Interfaces;
using Gam3eya.Application.Features.Users.Dtos;
using Gam3eya.Domain.Entities;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Gam3eya.Application.Features.Users.Queries.LookupUserByContact
{
    /// <summary>
    /// Finds a single user by their exact email address or phone number -
    /// this is how a group Owner/Manager finds the ID of the person they
    /// want to invite, since asking them to paste a raw GUID (as the old
    /// "invite by user ID" flow did) isn't something anyone can be expected
    /// to know. Deliberately an *exact* match rather than a partial/fuzzy
    /// search: this endpoint is reachable by any authenticated user, so a
    /// "search" that returned partial matches would let someone enumerate
    /// other users' contact details just by typing a few characters.
    /// </summary>
    public record LookupUserByContactQuery(string Contact) : IRequest<UserLookupResponse>;

    public class LookupUserByContactQueryValidator : AbstractValidator<LookupUserByContactQuery>
    {
        public LookupUserByContactQueryValidator()
        {
            RuleFor(x => x.Contact)
                .NotEmpty().WithMessage("لازم تدخل الإيميل أو رقم الهاتف اللي عايز تبحث بيه.");
        }
    }

    public class LookupUserByContactQueryHandler
        : IRequestHandler<LookupUserByContactQuery, UserLookupResponse>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICurrentUserService _currentUser;

        public LookupUserByContactQueryHandler(
            UserManager<ApplicationUser> userManager,
            ICurrentUserService currentUser)
        {
            _userManager = userManager;
            _currentUser = currentUser;
        }

        public async Task<UserLookupResponse> Handle(
            LookupUserByContactQuery request,
            CancellationToken cancellationToken)
        {
            var contact = request.Contact.Trim();

            var user = contact.Contains('@')
                ? await _userManager.FindByEmailAsync(contact)
                : await _userManager.Users
                    .SingleOrDefaultAsync(u => u.PhoneNumber == contact, cancellationToken);

            if (user is null)
            {
                throw new NotFoundException(
                    "محدش لقيناه بالإيميل أو رقم الهاتف ده - اتأكد إنه مسجّل في التطبيق وإن البيانات صحيحة.");
            }

            if (user.Id == _currentUser.UserId)
            {
                throw new ConflictException("معرفتش تدعي نفسك - ده حسابك انت.");
            }

            return new UserLookupResponse(
                user.Id,
                user.FirstName,
                user.LastName,
                string.IsNullOrWhiteSpace(user.Email) ? null : EmailMasking.Mask(user.Email),
                string.IsNullOrWhiteSpace(user.PhoneNumber) ? null : PhoneMasking.Mask(user.PhoneNumber));
        }
    }
}
