using System.Runtime.Serialization;
using CoreWCF;

[ServiceContract(Namespace = "http://scm-4334/availability")]
public interface IAvailabilityService
{
    [OperationContract]
    [FaultContract(typeof(AvailabilityFault))]
    Task<Availability> GetAvailability(string courseId);
}

[DataContract(Namespace = "http://scm-4334/availability")]
public class Availability
{
    [DataMember] public string CourseId { get; set; } = "";
    [DataMember] public int Total { get; set; }
    [DataMember] public int Available { get; set; }
}

[DataContract(Namespace = "http://scm-4334/availability")]
public class AvailabilityFault
{
    [DataMember] public string Message { get; set; } = "";
}

public class AvailabilityService : IAvailabilityService
{
    private readonly ICapacityGateway _gateway;

    public AvailabilityService(ICapacityGateway gateway) => _gateway = gateway;

    public async Task<Availability> GetAvailability(string courseId)
    {
        if (string.IsNullOrWhiteSpace(courseId))
            throw Fault("courseId is required", "Client");
        try
        {
            var (total, available) = await _gateway.GetAvailabilityAsync(courseId);
            return new Availability { CourseId = courseId, Total = total, Available = available };
        }
        catch (AppException ex)
        {
            throw Fault(ex.Message, ex.StatusCode < 500 ? "Client" : "Server");
        }
    }

    private static FaultException<AvailabilityFault> Fault(string message, string code) =>
        new(new AvailabilityFault { Message = message },
            new FaultReason(message),
            new FaultCode(code, "http://schemas.xmlsoap.org/soap/envelope/"),
            null);
}
