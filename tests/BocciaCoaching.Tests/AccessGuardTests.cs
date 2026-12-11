using System.Security.Claims;
using BocciaCoaching.Data;
using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Utils;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BocciaCoaching.Tests;

/// <summary>
/// Reglas de acceso a datos ajenos (auditoría de seguridad A-02 y A-03): otro usuario debe
/// recibir "no" aunque conozca los identificadores.
/// </summary>
public class AccessGuardTests
{
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid CoCoach = Guid.NewGuid();
    private static readonly Guid OtherCoach = Guid.NewGuid();
    private static readonly Guid Athlete = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid Admin = Guid.NewGuid();
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid EvaluationId = Guid.NewGuid();

    private static (AccessGuard Guard, ApplicationDbContext Db) Build()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        foreach (var (id, name) in new[] { (Coach, "coach"), (CoCoach, "co"), (OtherCoach, "other"), (Athlete, "athlete"), (Stranger, "stranger"), (Admin, "admin") })
            db.Users.Add(new User { UserId = id, FirstName = name, Email = $"{name}@x.com", CreatedAt = DateTime.UtcNow });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = Coach, RolId = RoleIds.Coach });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = CoCoach, RolId = RoleIds.Coach });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = OtherCoach, RolId = RoleIds.Coach });
        db.UserRoles.Add(new UserRol { Id = Guid.NewGuid(), UserId = Athlete, RolId = RoleIds.Athlete });
        db.Teams.Add(new Team { TeamId = TeamId, CoachId = Coach, NameTeam = "Córdoba", Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = Athlete, TeamId = TeamId, Status = true });
        db.TeamsUsers.Add(new TeamUser { IdTeamUser = Guid.NewGuid(), UserId = CoCoach, TeamId = TeamId, Status = true });
        db.AssessStrengths.Add(new AssessStrength
        {
            AssessStrengthId = EvaluationId, TeamId = TeamId, CoachId = Coach,
            EvaluationDate = DateTime.UtcNow, CreatedAt = DateTime.UtcNow, State = "A",
        });
        db.SaveChanges();
        return (new AccessGuard(db), db);
    }

    private static ClaimsPrincipal As(Guid id, string? role = null)
    {
        var claims = new List<Claim> { new("sub", id.ToString()) };
        if (role != null) claims.Add(new Claim("role", role));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test", "sub", "role"));
    }

    [Fact]
    public async Task Only_the_coach_co_coach_or_admin_manage_a_team()
    {
        var (guard, _) = Build();
        (await guard.CanManageTeamAsync(As(Coach, AuthRoles.Coach), TeamId)).Should().BeTrue();
        (await guard.CanManageTeamAsync(As(CoCoach, AuthRoles.Coach), TeamId)).Should().BeTrue();
        (await guard.CanManageTeamAsync(As(Admin, AuthRoles.Admin), TeamId)).Should().BeTrue();
        (await guard.CanManageTeamAsync(As(OtherCoach, AuthRoles.Coach), TeamId)).Should().BeFalse();
        (await guard.CanManageTeamAsync(As(Athlete, AuthRoles.Athlete), TeamId)).Should().BeFalse();
        (await guard.CanManageTeamAsync(As(Stranger), TeamId)).Should().BeFalse();
    }

    [Fact]
    public async Task Members_see_the_team_strangers_do_not()
    {
        var (guard, _) = Build();
        (await guard.CanViewTeamAsync(As(Athlete, AuthRoles.Athlete), TeamId)).Should().BeTrue();
        (await guard.CanViewTeamAsync(As(OtherCoach, AuthRoles.Coach), TeamId)).Should().BeFalse();
        (await guard.CanViewTeamAsync(As(Stranger), TeamId)).Should().BeFalse();
    }

    [Fact]
    public async Task An_athlete_is_seen_by_himself_and_his_coaches_only()
    {
        var (guard, _) = Build();
        (await guard.CanViewAthleteAsync(As(Athlete, AuthRoles.Athlete), Athlete)).Should().BeTrue();
        (await guard.CanViewAthleteAsync(As(Coach, AuthRoles.Coach), Athlete)).Should().BeTrue();
        (await guard.CanViewAthleteAsync(As(CoCoach, AuthRoles.Coach), Athlete)).Should().BeTrue();
        (await guard.CanViewAthleteAsync(As(OtherCoach, AuthRoles.Coach), Athlete)).Should().BeFalse();
        (await guard.CanViewAthleteAsync(As(Stranger), Athlete)).Should().BeFalse();
    }

    [Fact]
    public async Task Leaving_the_team_removes_access()
    {
        var (guard, db) = Build();
        var member = db.TeamsUsers.Single(m => m.UserId == Athlete);
        member.Status = false;
        db.SaveChanges();
        (await guard.CanViewTeamAsync(As(Athlete, AuthRoles.Athlete), TeamId)).Should().BeFalse();
        (await guard.CanViewAthleteAsync(As(Coach, AuthRoles.Coach), Athlete)).Should().BeFalse();
    }

    [Fact]
    public async Task Evaluations_follow_their_team()
    {
        var (guard, _) = Build();
        (await guard.CanManageEvaluationAsync(As(Coach, AuthRoles.Coach), EvaluationKind.Strength, EvaluationId)).Should().BeTrue();
        (await guard.CanViewEvaluationAsync(As(Athlete, AuthRoles.Athlete), EvaluationKind.Strength, EvaluationId)).Should().BeTrue();
        (await guard.CanManageEvaluationAsync(As(Athlete, AuthRoles.Athlete), EvaluationKind.Strength, EvaluationId)).Should().BeFalse();
        (await guard.CanViewEvaluationAsync(As(OtherCoach, AuthRoles.Coach), EvaluationKind.Strength, EvaluationId)).Should().BeFalse();
        (await guard.CanManageEvaluationAsync(As(Coach, AuthRoles.Coach), EvaluationKind.Strength, Guid.NewGuid())).Should().BeFalse();
    }

    [Fact]
    public void Per_user_data_is_only_for_that_user_or_an_admin()
    {
        var (guard, _) = Build();
        guard.IsSelfOrAdmin(As(Coach, AuthRoles.Coach), Coach).Should().BeTrue();
        guard.IsSelfOrAdmin(As(Coach, AuthRoles.Coach), OtherCoach).Should().BeFalse();
        guard.IsSelfOrAdmin(As(Admin, AuthRoles.Admin), OtherCoach).Should().BeTrue();
        guard.IsSelfOrAdmin(As(Coach, AuthRoles.Coach), Guid.Empty).Should().BeFalse();
    }
}
