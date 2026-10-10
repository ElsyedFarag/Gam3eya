using FluentAssertions;
using Gam3eya.Contracts.Constants;
using Xunit;

namespace Gam3eya.IntegrationTests;

/// <summary>
/// Pins the role-to-permission table (Contracts/Constants/StaffAccess.cs). These are the rules
/// the whole back-office rests on, so they are asserted explicitly: a future edit that quietly
/// widens a role fails here and has to be a conscious decision.
/// </summary>
public class StaffAccessTableTests
{
    [Fact]
    public void SuperAdmin_holds_every_permission()
    {
        foreach (var permission in Permissions.All)
        {
            StaffAccess.Has([Roles.SuperAdmin], permission).Should().BeTrue(permission);
        }
    }

    [Fact]
    public void Only_SuperAdmin_can_manage_staff()
    {
        StaffAccess.RolesWith(Permissions.StaffManage).Should().BeEquivalentTo([Roles.SuperAdmin]);
    }

    [Fact]
    public void Monitoring_can_be_viewed_by_oversight_roles_but_the_test_alert_is_SuperAdmin_only()
    {
        StaffAccess.RolesWith(Permissions.MonitoringManage).Should().BeEquivalentTo([Roles.SuperAdmin]);
        StaffAccess.RolesWith(Permissions.MonitoringView).Should()
            .BeEquivalentTo([Roles.SuperAdmin, Roles.Admin, Roles.Auditor]);
    }

    [Theory]
    [InlineData(Permissions.StaffManage)]
    [InlineData(Permissions.PlansManage)]
    [InlineData(Permissions.SubscriptionsManage)]
    [InlineData(Permissions.FeatureFlagsManage)]
    public void Admin_does_not_hold_the_SuperAdmin_only_permissions(string permission)
    {
        StaffAccess.Has([Roles.Admin], permission).Should().BeFalse();
    }

    [Fact]
    public void Auditor_is_strictly_read_only()
    {
        var granted = StaffAccess.PermissionsOfRole(Roles.Auditor);
        granted.Should().NotBeEmpty();
        granted.Should().OnlyContain(p => p == Permissions.Staff || p.EndsWith(".view"),
            "an Auditor can look at everything and change nothing");
    }

    [Theory]
    [InlineData(Roles.Finance, Permissions.WalletReview, true)]
    [InlineData(Roles.Finance, Permissions.KycReview, false)]
    [InlineData(Roles.Finance, Permissions.SupportHandle, false)]
    [InlineData(Roles.Support, Permissions.SupportHandle, true)]
    [InlineData(Roles.Support, Permissions.WalletReview, false)]
    [InlineData(Roles.Support, Permissions.AuditView, false)]
    [InlineData(Roles.Compliance, Permissions.KycReview, true)]
    [InlineData(Roles.Compliance, Permissions.WalletReview, false)]
    public void Specialist_roles_get_only_their_own_desk(string role, string permission, bool expected)
    {
        StaffAccess.Has([role], permission).Should().Be(expected);
    }

    [Fact]
    public void A_regular_user_has_no_back_office_permission_at_all()
    {
        StaffAccess.IsStaffRole(Roles.User).Should().BeFalse();
        foreach (var permission in Permissions.All)
        {
            StaffAccess.Has([Roles.User], permission).Should().BeFalse(permission);
        }
    }

    [Fact]
    public void Permissions_combine_when_a_person_holds_several_roles()
    {
        StaffAccess.Has([Roles.Finance, Roles.Support], Permissions.WalletReview).Should().BeTrue();
        StaffAccess.Has([Roles.Finance, Roles.Support], Permissions.SupportHandle).Should().BeTrue();
        StaffAccess.Has([Roles.Finance, Roles.Support], Permissions.KycReview).Should().BeFalse();
    }

    [Fact]
    public void Every_permission_is_held_by_at_least_one_role()
    {
        foreach (var permission in Permissions.All)
        {
            StaffAccess.RolesWith(permission).Should().NotBeEmpty(permission);
        }
    }
}
