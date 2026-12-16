using System.Net;
using Xunit;

public class CapacityServiceFailureTests : ApiTestBase
{
    public CapacityServiceFailureTests(TestFactory factory) : base(factory) { }

    [Fact]
    public async Task Create_when_capacity_service_is_down_returns_503_and_stores_nothing()
    {
        Gateway.Down = true;
        var r = await Create("team1", "4334-R1", 3);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);

        Gateway.Down = false;
        // If the failed request had been stored, this would be a duplicate (409).
        var retry = await Create("team1", "4334-R1", 3);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal(4351, Gateway.Available("4334-R1"));
    }

    [Fact]
    public async Task Update_when_capacity_service_is_down_returns_503_and_keeps_old_seats()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 3));
        Gateway.Down = true;
        var r = await Send(HttpMethod.Put, $"/api/enrolments/{id}", "admin", new { seats = 5 });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);

        Gateway.Down = false;
        Assert.Equal(3, (await Read(id)).GetProperty("seats").GetInt32());
        Assert.Equal(4351, Gateway.Available("4334-R1"));
    }

    [Fact]
    public async Task Cancel_when_capacity_service_is_down_returns_503_and_enrolment_stays_active()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 3));
        Gateway.Down = true;
        var r = await Send(HttpMethod.Delete, $"/api/enrolments/{id}", "admin");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);

        Gateway.Down = false;
        Assert.Equal("Active", (await Read(id)).GetProperty("status").GetString());
        var cancel = await Send(HttpMethod.Delete, $"/api/enrolments/{id}", "admin");
        Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        Assert.Equal(4354, Gateway.Available("4334-R1"));
    }

    [Fact]
    public async Task Reset_when_capacity_service_is_down_returns_503_and_keeps_enrolments()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 3));
        Gateway.Down = true;
        var r = await Send(HttpMethod.Post, "/api/admin/reset", "admin");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);

        Gateway.Down = false;
        var still = await Send(HttpMethod.Get, $"/api/enrolments/{id}", "user");
        Assert.Equal(HttpStatusCode.OK, still.StatusCode);
    }
}

public class SecurityTests : ApiTestBase
{
    private static readonly string AnyId = Guid.NewGuid().ToString();

    public SecurityTests(TestFactory factory) : base(factory) { }

    [Fact]
    public async Task Missing_token_returns_401()
    {
        var r = await Send(HttpMethod.Get, $"/api/enrolments/{AnyId}", null);
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("wrongkey")]
    [InlineData("wrongaud")]
    [InlineData("wrongissuer")]
    public async Task Invalid_token_returns_401(string mode)
    {
        var r = await Send(HttpMethod.Get, $"/api/enrolments/{AnyId}", "admin", mode: mode);
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task User_token_can_create_and_read()
    {
        var created = await Create("team1", "4334-R1", 2, role: "user");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = await IdOf(created);
        var read = await Send(HttpMethod.Get, $"/api/enrolments/{id}", "user");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
    }

    [Fact]
    public async Task User_token_is_forbidden_on_put_delete_and_reset()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 2));

        var put = await Send(HttpMethod.Put, $"/api/enrolments/{id}", "user", new { seats = 3 });
        var delete = await Send(HttpMethod.Delete, $"/api/enrolments/{id}", "user");
        var reset = await Send(HttpMethod.Post, "/api/admin/reset", "user");

        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reset.StatusCode);
        Assert.Equal(4352, Gateway.Available("4334-R1"));
    }

    [Fact]
    public async Task Admin_token_is_allowed_on_put_delete_and_reset()
    {
        var id = await IdOf(await Create("team1", "4334-R1", 2));

        var put = await Send(HttpMethod.Put, $"/api/enrolments/{id}", "admin", new { seats = 3 });
        var delete = await Send(HttpMethod.Delete, $"/api/enrolments/{id}", "admin");
        var reset = await Send(HttpMethod.Post, "/api/admin/reset", "admin");

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
    }

    [Fact]
    public async Task Health_endpoint_is_open()
    {
        var r = await Send(HttpMethod.Get, "/health", null);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }
}
