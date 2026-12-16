public interface ICapacityGateway
{
    Task<int> ReserveAsync(Guid reservationId, string courseId, int seats);
    Task<int> AdjustAsync(Guid reservationId, int newSeats);
    Task<int> ReleaseAsync(Guid reservationId);
    Task<(int Total, int Available)> GetAvailabilityAsync(string courseId);
    Task ResetAsync();
}
