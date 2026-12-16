using System.Net;
using Xunit;

public class EnrolmentApiTests : ApiTestBase
{
    public EnrolmentApiTests(TestFactory factory) : base(factory) { }

    [Fact]
    public async Task Create_valid_returns_201_and_reserves_seats()
    {
        var r = await Create("team1", "4334-R1", 3);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.NotNull(r.Headers.Location);
        Assert.Equal(4351, Gateway.Available("4334-R1"));
    }

    [Fact]
    public async Task Get_returns_the_enrolment_or_404()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 2));
        var found = await Send(HttpMethod.Get, $"/api/enrolments/{id}", "user");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var missing = await Send(HttpMethod.Get, $"/api/enrolments/{Guid.NewGuid()}", "user");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Update_changes_seats_and_capacity()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 3));
        var r = await Send(HttpMethod.Put, $"/api/enrolments/{id}", "admin", new { seats = 5 });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(4349, Gateway.Available("4334-R1"));
        Assert.Equal(5, (await Read(id)).GetProperty("seats").GetInt32());
    }

    [Fact]
    public async Task Cancel_releases_seats_and_second_cancel_is_409()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 4));
        var first = await Send(HttpMethod.Delete, $"/api/enrolments/{id}", "admin");
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(4354, Gateway.Available("4334-R1"));

        var second = await Send(HttpMethod.Delete, $"/api/enrolments/{id}", "admin");
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(4354, Gateway.Available("4334-R1"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(6)]
    [InlineData(100)]
    public async Task Create_with_invalid_seats_returns_400_and_changes_nothing(int seats)
    {
        var r = await Create("team1", "4334-R1", seats);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(4354, Gateway.Available("4334-R1"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public async Task Create_with_boundary_seats_is_accepted(int seats)
    {
        var r = await Create("team1", "4334-R1", seats);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal(4354 - seats, Gateway.Available("4334-R1"));
    }

    [Theory]
    [InlineData(null, "4334-R1")]
    [InlineData("", "4334-R1")]
    [InlineData("team1", null)]
    [InlineData("team1", "  ")]
    public async Task Create_with_missing_fields_returns_400(string? team, string? course)
    {
        var r = await Send(HttpMethod.Post, "/api/enrolments", "user",
            new { teamId = team, courseId = course, seats = 2 });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Create_for_unknown_course_returns_404()
    {
        var r = await Create("team1", "4334-R9", 1);
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Update_with_invalid_seats_returns_400_and_changes_nothing()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 3));
        var r = await Send(HttpMethod.Put, $"/api/enrolments/{id}", "admin", new { seats = 6 });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(4351, Gateway.Available("4334-R1"));
        Assert.Equal(3, (await Read(id)).GetProperty("seats").GetInt32());
    }

    [Fact]
    public async Task Update_of_cancelled_enrolment_returns_409()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 3));
        await Send(HttpMethod.Delete, $"/api/enrolments/{id}", "admin");
        var r = await Send(HttpMethod.Put, $"/api/enrolments/{id}", "admin", new { seats = 2 });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
    }
}

public class BusinessRuleTests : ApiTestBase
{
    public BusinessRuleTests(TestFactory factory) : base(factory) { }

    [Fact]
    public async Task Second_active_enrolment_for_same_team_and_course_is_409_and_changes_nothing()
    {
        Assert.Equal(HttpStatusCode.Created, (await Create("team1", "4334-R1", 3)).StatusCode);
        var again = await Create("team1", "4334-R1", 2);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(4351, Gateway.Available("4334-R1"));
    }

    [Fact]
    public async Task Same_team_may_enrol_in_a_different_course()
    {
        await Create("team1", "4334-R1", 3);
        var r = await Create("team1", "4334-R2", 3);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }

    [Fact]
    public async Task Different_team_may_enrol_in_the_same_course()
    {
        await Create("team1", "4334-R1", 3);
        var r = await Create("team2", "4334-R1", 3);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }

    [Fact]
    public async Task Team_may_enrol_again_after_cancelling()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 3));
        await Send(HttpMethod.Delete, $"/api/enrolments/{id}", "admin");
        var r = await Create("team1", "4334-R1", 3);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
    }
}

public class CapacityTests : ApiTestBase
{
    public CapacityTests(TestFactory factory) : base(factory) { }

    [Fact]
    public async Task Insufficient_capacity_returns_409_and_nothing_is_stored()
    {
        Gateway.SetAvailable("4334-R1", 2);
        var r = await Create("team1", "4334-R1", 3);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(2, Gateway.Available("4334-R1"));

        // If the rejected request had been stored, this would be a duplicate (409).
        var retry = await Create("team1", "4334-R1", 2);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
    }

    [Fact]
    public async Task Update_beyond_available_capacity_returns_409_and_changes_nothing()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 3));
        Gateway.SetAvailable("4334-R1", 1);
        var r = await Send(HttpMethod.Put, $"/api/enrolments/{id}", "admin", new { seats = 5 });
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal(1, Gateway.Available("4334-R1"));
        Assert.Equal(3, (await Read(id)).GetProperty("seats").GetInt32());
    }
}
