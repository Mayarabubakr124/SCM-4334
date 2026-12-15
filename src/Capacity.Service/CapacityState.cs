using System.Text.Json;
using Grpc.Core;

public class ResourceSeed
{
    public string Id { get; set; } = "";
    public int Capacity { get; set; }
}

public class BusinessRule
{
    public int MaxSeatsPerEnrolment { get; set; }
}

public class AssignmentConfig
{
    public List<ResourceSeed> Resources { get; set; } = new();
    public BusinessRule BusinessRule { get; set; } = new();
}

public class CapacityState
{
    private sealed record Reservation(string ResourceId, int Seats);

    private readonly object _lock = new();
    private readonly AssignmentConfig _config;
    private readonly Dictionary<string, int> _total = new();
    private readonly Dictionary<string, int> _available = new();
    private readonly Dictionary<string, Reservation> _active = new();
    private readonly HashSet<string> _released = new();

    public CapacityState()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assignment-config.json");
        if (!File.Exists(path))
            throw new FileNotFoundException("assignment-config.json not found", path);

        _config = JsonSerializer.Deserialize<AssignmentConfig>(
            File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Invalid assignment-config.json");

        Reset();
    }

    private static RpcException Fail(StatusCode code, string message) =>
        new(new Status(code, message));

    private void ValidateSeats(int seats)
    {
        var max = _config.BusinessRule.MaxSeatsPerEnrolment;
        if (seats < 1 || seats > max)
            throw Fail(StatusCode.InvalidArgument, $"Seats must be between 1 and {max}");
    }

    public (int Total, int Available) Get(string resourceId)
    {
        lock (_lock)
        {
            if (!_total.ContainsKey(resourceId))
                throw Fail(StatusCode.NotFound, $"Unknown resource: {resourceId}");
            return (_total[resourceId], _available[resourceId]);
        }
    }

    public int Reserve(string reservationId, string resourceId, int seats)
    {
        lock (_lock)
        {
            if (string.IsNullOrWhiteSpace(reservationId))
                throw Fail(StatusCode.InvalidArgument, "Reservation id is required");
            ValidateSeats(seats);
            if (!_available.ContainsKey(resourceId))
                throw Fail(StatusCode.NotFound, $"Unknown resource: {resourceId}");
            if (_active.ContainsKey(reservationId))
                throw Fail(StatusCode.AlreadyExists, "Reservation already exists");
            if (_available[resourceId] < seats)
                throw Fail(StatusCode.FailedPrecondition, "Insufficient capacity");

            _available[resourceId] -= seats;
            _active[reservationId] = new Reservation(resourceId, seats);
            _released.Remove(reservationId);
            return _available[resourceId];
        }
    }

    public (string ResourceId, int Available) Adjust(string reservationId, int newSeats)
    {
        lock (_lock)
        {
            ValidateSeats(newSeats);
            if (!_active.TryGetValue(reservationId, out var current))
                throw Fail(StatusCode.NotFound, "Reservation not found");

            var delta = newSeats - current.Seats;
            if (delta > _available[current.ResourceId])
                throw Fail(StatusCode.FailedPrecondition, "Insufficient capacity");

            _available[current.ResourceId] -= delta;
            _active[reservationId] = current with { Seats = newSeats };
            return (current.ResourceId, _available[current.ResourceId]);
        }
    }

    public (string ResourceId, int Available) Release(string reservationId)
    {
        lock (_lock)
        {
            if (!_active.TryGetValue(reservationId, out var current))
            {
                if (_released.Contains(reservationId))
                    throw Fail(StatusCode.FailedPrecondition, "Reservation already released");
                throw Fail(StatusCode.NotFound, "Reservation not found");
            }

            _available[current.ResourceId] += current.Seats;
            _active.Remove(reservationId);
            _released.Add(reservationId);
            return (current.ResourceId, _available[current.ResourceId]);
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _total.Clear();
            _available.Clear();
            _active.Clear();
            _released.Clear();
            foreach (var r in _config.Resources)
            {
                _total[r.Id] = r.Capacity;
                _available[r.Id] = r.Capacity;
            }
        }
    }
}
