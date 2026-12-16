public class EnrolmentService
{
    private readonly ICapacityGateway _gateway;
    private readonly int _maxSeats;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<Guid, EnrolmentRecord> _items = new();

    public EnrolmentService(ICapacityGateway gateway, AssignmentConfig config)
    {
        _gateway = gateway;
        _maxSeats = config.BusinessRule.MaxSeatsPerEnrolment;
    }

    private void ValidateSeats(int seats)
    {
        if (seats < 1 || seats > _maxSeats)
            throw new AppException(400, $"Seats must be between 1 and {_maxSeats}");
    }

    public async Task<EnrolmentResult> CreateAsync(CreateEnrolmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TeamId))
            throw new AppException(400, "teamId is required");
        if (string.IsNullOrWhiteSpace(request.CourseId))
            throw new AppException(400, "courseId is required");
        ValidateSeats(request.Seats);

        var team = request.TeamId.Trim();
        var course = request.CourseId.Trim();

        await _gate.WaitAsync();
        try
        {
            var duplicate = _items.Values.Any(e =>
                e.Status == EnrolmentStatus.Active &&
                e.TeamId.Equals(team, StringComparison.OrdinalIgnoreCase) &&
                e.CourseId.Equals(course, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
                throw new AppException(409, "Team already has an active enrolment for this course");

            var id = Guid.NewGuid();
            var remaining = await _gateway.ReserveAsync(id, course, request.Seats);

            var enrolment = new EnrolmentRecord(id, team, course, request.Seats, EnrolmentStatus.Active);
            _items[id] = enrolment;
            return new EnrolmentResult(enrolment, remaining);
        }
        finally { _gate.Release(); }
    }

    public async Task<EnrolmentRecord> GetAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            return _items.TryGetValue(id, out var e)
                ? e
                : throw new AppException(404, "Enrolment not found");
        }
        finally { _gate.Release(); }
    }

    public async Task<EnrolmentResult> UpdateAsync(Guid id, UpdateEnrolmentRequest request)
    {
        ValidateSeats(request.Seats);

        await _gate.WaitAsync();
        try
        {
            if (!_items.TryGetValue(id, out var current))
                throw new AppException(404, "Enrolment not found");
            if (current.Status != EnrolmentStatus.Active)
                throw new AppException(409, "Enrolment is cancelled");

            var remaining = await _gateway.AdjustAsync(id, request.Seats);

            var updated = current with { Seats = request.Seats };
            _items[id] = updated;
            return new EnrolmentResult(updated, remaining);
        }
        finally { _gate.Release(); }
    }

    public async Task<EnrolmentResult> CancelAsync(Guid id)
    {
        await _gate.WaitAsync();
        try
        {
            if (!_items.TryGetValue(id, out var current))
                throw new AppException(404, "Enrolment not found");
            if (current.Status != EnrolmentStatus.Active)
                throw new AppException(409, "Enrolment is already cancelled");

            var remaining = await _gateway.ReleaseAsync(id);

            var cancelled = current with { Status = EnrolmentStatus.Cancelled };
            _items[id] = cancelled;
            return new EnrolmentResult(cancelled, remaining);
        }
        finally { _gate.Release(); }
    }

    public async Task ResetAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await _gateway.ResetAsync();
            _items.Clear();
        }
        finally { _gate.Release(); }
    }
}
