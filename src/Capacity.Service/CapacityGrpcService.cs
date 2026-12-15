using Capacity.Grpc;
using Grpc.Core;

public class CapacityGrpcService : CapacityService.CapacityServiceBase
{
    private readonly CapacityState _state;

    public CapacityGrpcService(CapacityState state) => _state = state;

    public override Task<AvailabilityReply> GetAvailability(AvailabilityRequest request, ServerCallContext context)
    {
        var (total, available) = _state.Get(request.ResourceId);
        return Task.FromResult(new AvailabilityReply
        {
            ResourceId = request.ResourceId,
            Total = total,
            Available = available
        });
    }

    public override Task<ChangeReply> Reserve(ReserveRequest request, ServerCallContext context)
    {
        var available = _state.Reserve(request.ReservationId, request.ResourceId, request.Seats);
        return Task.FromResult(new ChangeReply { ResourceId = request.ResourceId, Available = available });
    }

    public override Task<ChangeReply> Adjust(AdjustRequest request, ServerCallContext context)
    {
        var (resourceId, available) = _state.Adjust(request.ReservationId, request.NewSeats);
        return Task.FromResult(new ChangeReply { ResourceId = resourceId, Available = available });
    }

    public override Task<ChangeReply> Release(ReleaseRequest request, ServerCallContext context)
    {
        var (resourceId, available) = _state.Release(request.ReservationId);
        return Task.FromResult(new ChangeReply { ResourceId = resourceId, Available = available });
    }

    public override Task<ResetReply> Reset(ResetRequest request, ServerCallContext context)
    {
        _state.Reset();
        return Task.FromResult(new ResetReply());
    }
}
