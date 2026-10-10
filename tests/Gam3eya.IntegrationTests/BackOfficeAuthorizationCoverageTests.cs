using System.Reflection;
using FluentAssertions;
using Gam3eya.API.Common;
using Gam3eya.API.Controllers;
using Gam3eya.Contracts.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// The back-office controllers authorize with a class-level "any staff" policy plus a
/// per-action permission. The risk in that shape is a NEW action that forgets its own
/// permission and is therefore open to every staff role (a Support agent reaching plan
/// editing, say). This walks every controller and fails if any action in a staff
/// controller relies on the broad "any staff" policy alone.
/// </summary>
public class BackOfficeAuthorizationCoverageTests
{
    // Echoes the caller's OWN roles/permissions, so "any staff" is exactly right (see its doc comment).
    private static readonly HashSet<Type> AnyStaffByDesign = [typeof(StaffAccessController)];

    private static IEnumerable<Type> Controllers() =>
        typeof(ApiControllerBase).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract);

    private static IEnumerable<string> PoliciesOf(MemberInfo member) =>
        member.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
              .Select(a => a.Policy)
              .OfType<string>();

    private static bool IsAction(MethodInfo m) =>
        m.IsPublic && !m.IsStatic && !m.IsDefined(typeof(NonActionAttribute), inherit: true)
        && m.GetCustomAttributes(inherit: true).Any(a => a is Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute);

    [Fact]
    public void No_action_in_a_staff_controller_relies_on_the_any_staff_policy_alone()
    {
        var offenders = new List<string>();

        foreach (var controller in Controllers().Where(c => !AnyStaffByDesign.Contains(c)))
        {
            var classPolicies = PoliciesOf(controller).ToList();
            var classIsStaffOnly = classPolicies.Contains(Permissions.Staff);

            foreach (var action in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(IsAction))
            {
                var actionPolicies = PoliciesOf(action).ToList();

                // Class says "any staff" and the action adds nothing narrower: open to every staff role.
                if (classIsStaffOnly && !actionPolicies.Any(p => p != Permissions.Staff))
                {
                    offenders.Add($"{controller.Name}.{action.Name}");
                }
            }
        }

        offenders.Should().BeEmpty(
            "each of these actions needs its own [Authorize(Policy = Permissions.X)]");
    }

    [Fact]
    public void No_controller_still_authorizes_by_a_hardcoded_admin_role_list()
    {
        var legacy = Controllers()
            .SelectMany(c => c.GetCustomAttributes<AuthorizeAttribute>(true).Select(a => (c.Name, a))
                .Concat(c.GetMethods().SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>(true).Select(a => ($"{c.Name}.{m.Name}", a)))))
            .Where(x => x.a.Roles is not null && (x.a.Roles.Contains(Roles.Admin) || x.a.Roles.Contains(Roles.SuperAdmin)))
            .Select(x => x.Item1)
            .ToList();

        legacy.Should().BeEmpty("admin access goes through Permissions policies so Finance/Support/Compliance/Auditor stay in sync");
    }

    [Fact]
    public void Staff_management_is_SuperAdmin_only_at_the_controller()
    {
        PoliciesOf(typeof(StaffController)).Should().Contain(Permissions.StaffManage);
    }
}
