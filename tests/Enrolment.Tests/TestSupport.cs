using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Xunit;

/// <summary>In-memory stand-in for the capacity service, with the same rules as the real one.</summary>
public class FakeGateway : ICapacityGateway
{
    private readonly object _lock = new();
    private readonly Dictionary<string, int> _total = new();
    private readonly Dictionary<string, int> _available = new();
    private readonly Dictionary<Guid, (string Course, int Seats)> _active = new();
    private readonly HashSet<Guid> _released = new();

    public volatile bool Down;

    public FakeGateway() => Seed();

    private void Seed()
    {
        _total.Clear(); _available.Clear(); _active.Clear(); _released.Clear();
        foreach (var (id, cap) in new[] { ("4334-R1", 4354), ("4334-R2", 4359), ("4334-R3", 4364) })
        {
            _total[id] = cap;
            _available[id] = cap;
        }
    }

    public int Available(string course) { lock (_lock) return _available[course]; }
    public void SetAvailable(string course, int value) { lock (_lock) _available[course] = value; }

    private void CheckUp()
    {
        if (Down) throw new AppException(503, "Capacity service unavailable");
    }

    public Task<int> ReserveAsync(Guid id, string course, int seats)
    {
        CheckUp();
        lock (_lock)
        {
            if (!_available.ContainsKey(course)) throw new AppException(404, $"Unknown resource: {course}");
            if (_active.ContainsKey(id)) throw new AppException(409, "Reservation already exists");
            if (_available[course] < seats) throw new AppException(409, "Insufficient capacity");
            _available[course] -= seats;
            _active[id] = (course, seats);
            return Task.FromResult(_available[course]);
        }
    }

    public Task<int> AdjustAsync(Guid id, int newSeats)
    {
        CheckUp();
        lock (_lock)
        {
            if (!_active.TryGetValue(id, out var cur)) throw new AppException(404, "Reservation not found");
            var delta = newSeats - cur.Seats;
            if (delta > _available[cur.Course]) throw new AppException(409, "Insufficient capacity");
            _available[cur.Course] -= delta;
            _active[id] = (cur.Course, newSeats);
            return Task.FromResult(_available[cur.Course]);
        }
    }

    public Task<int> ReleaseAsync(Guid id)
    {
        CheckUp();
        lock (_lock)
        {
            if (!_active.TryGetValue(id, out var cur))
                throw _released.Contains(id)
                    ? new AppException(409, "Reservation already released")
                    : new AppException(404, "Reservation not found");
            _available[cur.Course] += cur.Seats;
            _active.Remove(id);
            _released.Add(id);
            return Task.FromResult(_available[cur.Course]);
        }
    }

    public Task<(int Total, int Available)> GetAvailabilityAsync(string course)
    {
        CheckUp();
        lock (_lock)
        {
            if (!_available.ContainsKey(course)) throw new AppException(404, $"Unknown resource: {course}");
            return Task.FromResult((_total[course], _available[course]));
        }
    }

    public Task ResetAsync()
    {
        CheckUp();
        lock (_lock) Seed();
        return Task.CompletedTask;
    }
}

/// <summary>Creates test tokens. The key is for tests only and is not the real signing key.</summary>
public static class TestAuth
{
    public static readonly string Key = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    public static string Token(string role, string mode = "valid")
    {
        var now = DateTime.UtcNow;
        var key = Key;
        var issuer = "scm-4334-issuer";
        var audience = "scm-4334-api";
        var notBefore = now.AddMinutes(-1);
        var expires = now.AddMinutes(30);

        switch (mode)
        {
            case "expired": notBefore = now.AddMinutes(-10); expires = now.AddMinutes(-5); break;
            case "wrongkey": key += "-tampered"; break;
            case "wrongaud": audience = "other-api"; break;
            case "wrongissuer": issuer = "other-issuer"; break;
        }

        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(issuer, audience,
            new[] { new Claim("sub", role == "admin" ? "root" : "alice"), new Claim("role", role) },
            notBefore, expires, creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public class TestFactory : WebApplicationFactory<Program>
{
    public FakeGateway Gateway { get; } = new();

    static TestFactory() =>
        Environment.SetEnvironmentVariable("JWT_SIGNING_KEY", TestAuth.Key);

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<ICapacityGateway>();
            s.AddSingleton<ICapacityGateway>(Gateway);
        });
}

public abstract class ApiTestBase : IClassFixture<TestFactory>
{
    protected readonly TestFactory Factory;
    protected readonly HttpClient Client;
    protected FakeGateway Gateway => Factory.Gateway;

    protected ApiTestBase(TestFactory factory)
    {
        Factory = factory;
        Client = factory.CreateClient();
        Gateway.Down = false;
        Send(HttpMethod.Post, "/api/admin/reset", "admin").GetAwaiter().GetResult();
    }

    protected Task<HttpResponseMessage> Send(HttpMethod method, string url, string? role,
        object? body = null, string mode = "valid")
    {
        var request = new HttpRequestMessage(method, url);
        if (role != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestAuth.Token(role, mode));
        if (body != null)
            request.Content = JsonContent.Create(body);
        return Client.SendAsync(request);
    }

    protected Task<HttpResponseMessage> Create(string team, string course, int seats, string role = "user") =>
        Send(HttpMethod.Post, "/api/enrolments", role, new { teamId = team, courseId = course, seats });

    protected static async Task<Guid> IdOf(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    protected async Task<JsonElement> Read(Guid id)
    {
        var response = await Send(HttpMethod.Get, $"/api/enrolments/{id}", "user");
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }
}
