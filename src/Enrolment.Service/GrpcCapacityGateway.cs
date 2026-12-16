using Capacity.Grpc;
using Grpc.Core;
using Grpc.Net.Client;

public class GrpcCapacityGateway : ICapacityGateway
{
    private readonly CapacityService.CapacityServiceClient _client;

    public GrpcCapacityGateway(IConfiguration configuration)
    {
        var url = configuration["CAPACITY_URL"] ?? "http://localhost:8081";
        _client = new CapacityService.CapacityServiceClient(GrpcChannel.ForAddress(url));
    }

    private static DateTime Deadline() => DateTime.UtcNow.AddSeconds(3);

    private static async Task<T> Run<T>(Func<Task<T>> call)
    {
        try { return await call(); }
        catch (RpcException ex) { throw Translate(ex); }
    }

    private static AppException Translate(RpcException ex) => ex.StatusCode switch
    {
        StatusCode.InvalidArgument => new AppException(400, ex.Status.Detail),
        StatusCode.NotFound => new AppException(404, ex.Status.Detail),
        StatusCode.FailedPrecondition or StatusCode.AlreadyExists => new AppException(409, ex.Status.Detail),
        StatusCode.Unavailable or StatusCode.DeadlineExceeded => new AppException(503, "Capacity service unavailable"),
        _ => new AppException(502, "Unexpected capacity service error")
    };

    public Task<int> ReserveAsync(Guid reservationId, string courseId, int seats) =>
        Run(async () => (await _client.ReserveAsync(new ReserveRequest
        {
            ReservationId = reservationId.ToString(),
            ResourceId = courseId,
            Seats = seats
        }, deadline: Deadline())).Available);

    public Task<int> AdjustAsync(Guid reservationId, int newSeats) =>
        Run(async () => (await _client.AdjustAsync(new AdjustRequest
        {
            ReservationId = reservationId.ToString(),
            NewSeats = newSeats
        }, deadline: Deadline())).Available);

    public Task<int> ReleaseAsync(Guid reservationId) =>
        Run(async () => (await _client.ReleaseAsync(new ReleaseRequest
        {
            ReservationId = reservationId.ToString()
        }, deadline: Deadline())).Available);

    public Task<(int Total, int Available)> GetAvailabilityAsync(string courseId) =>
        Run(async () =>
        {
            var r = await _client.GetAvailabilityAsync(new AvailabilityRequest { ResourceId = courseId }, deadline: Deadline());
            return (r.Total, r.Available);
        });

    public async Task ResetAsync() =>
        await Run(async () =>
        {
            await _client.ResetAsync(new ResetRequest(), deadline: Deadline());
            return 0;
        });
}
