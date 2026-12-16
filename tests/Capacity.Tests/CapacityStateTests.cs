using Grpc.Core;
using Xunit;

public class CapacityStateTests
{
    private static StatusCode CodeOf(Action action) =>
        Assert.Throws<RpcException>(action).StatusCode;

    [Fact]
    public void Starts_with_the_configured_capacities()
    {
        var s = new CapacityState();
        Assert.Equal((4354, 4354), s.Get("4334-R1"));
        Assert.Equal((4359, 4359), s.Get("4334-R2"));
        Assert.Equal((4364, 4364), s.Get("4334-R3"));
    }

    [Fact]
    public void Reserve_reduces_available_seats()
    {
        var s = new CapacityState();
        Assert.Equal(4349, s.Reserve("r1", "4334-R1", 5));
        Assert.Equal((4354, 4349), s.Get("4334-R1"));
    }

    [Fact]
    public void Reserve_rejects_invalid_requests_and_changes_nothing()
    {
        var s = new CapacityState();
        Assert.Equal(StatusCode.InvalidArgument, CodeOf(() => s.Reserve("r1", "4334-R1", 6)));
        Assert.Equal(StatusCode.InvalidArgument, CodeOf(() => s.Reserve("r1", "4334-R1", 0)));
        Assert.Equal(StatusCode.NotFound, CodeOf(() => s.Reserve("r1", "4334-R9", 1)));
        Assert.Equal(4354, s.Get("4334-R1").Available);
    }

    [Fact]
    public void Reserve_with_an_existing_reservation_id_is_rejected()
    {
        var s = new CapacityState();
        s.Reserve("r1", "4334-R1", 3);
        Assert.Equal(StatusCode.AlreadyExists, CodeOf(() => s.Reserve("r1", "4334-R1", 2)));
        Assert.Equal(4351, s.Get("4334-R1").Available);
    }

    [Fact]
    public void Reserve_beyond_available_capacity_is_rejected_and_changes_nothing()
    {
        var s = new CapacityState();
        for (var i = 0; i < 870; i++) s.Reserve($"r{i}", "4334-R1", 5);   // leaves 4 seats
        Assert.Equal(4, s.Get("4334-R1").Available);

        Assert.Equal(StatusCode.FailedPrecondition, CodeOf(() => s.Reserve("late", "4334-R1", 5)));
        Assert.Equal(4, s.Get("4334-R1").Available);
    }

    [Fact]
    public void Adjust_changes_the_reservation_and_rejects_bad_values()
    {
        var s = new CapacityState();
        s.Reserve("r1", "4334-R1", 3);
        Assert.Equal(4349, s.Adjust("r1", 5).Available);
        Assert.Equal(4353, s.Adjust("r1", 1).Available);
        Assert.Equal(StatusCode.InvalidArgument, CodeOf(() => s.Adjust("r1", 6)));
        Assert.Equal(StatusCode.NotFound, CodeOf(() => s.Adjust("nope", 2)));
        Assert.Equal(4353, s.Get("4334-R1").Available);
    }

    [Fact]
    public void Release_returns_the_seats()
    {
        var s = new CapacityState();
        s.Reserve("r1", "4334-R1", 4);
        Assert.Equal(4354, s.Release("r1").Available);
    }

    [Fact]
    public void Duplicate_release_is_rejected_and_capacity_is_not_returned_twice()
    {
        var s = new CapacityState();
        s.Reserve("r1", "4334-R1", 4);
        s.Release("r1");

        Assert.Equal(StatusCode.FailedPrecondition, CodeOf(() => s.Release("r1")));
        Assert.Equal(4354, s.Get("4334-R1").Available);
    }

    [Fact]
    public void Release_of_an_unknown_reservation_is_not_found()
    {
        var s = new CapacityState();
        Assert.Equal(StatusCode.NotFound, CodeOf(() => s.Release("never-existed")));
    }

    [Fact]
    public void Reset_restores_the_initial_capacities_and_forgets_reservations()
    {
        var s = new CapacityState();
        s.Reserve("r1", "4334-R1", 5);
        s.Release("r1");
        s.Reserve("r2", "4334-R2", 5);

        s.Reset();

        Assert.Equal((4354, 4354), s.Get("4334-R1"));
        Assert.Equal((4359, 4359), s.Get("4334-R2"));
        Assert.Equal(StatusCode.NotFound, CodeOf(() => s.Release("r2")));
    }
}
