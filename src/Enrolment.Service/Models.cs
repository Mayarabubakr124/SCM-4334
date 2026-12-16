using System.Text.Json;

public enum EnrolmentStatus { Active, Cancelled }

public record EnrolmentRecord(Guid Id, string TeamId, string CourseId, int Seats, EnrolmentStatus Status);

public record CreateEnrolmentRequest(string? TeamId, string? CourseId, int Seats);

public record UpdateEnrolmentRequest(int Seats);

public record EnrolmentResult(EnrolmentRecord Enrolment, int Remaining);

public class AppException : Exception
{
    public int StatusCode { get; }
    public AppException(int statusCode, string message) : base(message) => StatusCode = statusCode;
}

public class BusinessRule
{
    public int MaxSeatsPerEnrolment { get; set; }
}

public class AssignmentConfig
{
    public BusinessRule BusinessRule { get; set; } = new();

    public static AssignmentConfig Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "assignment-config.json");
        if (!File.Exists(path))
            throw new FileNotFoundException("assignment-config.json not found", path);

        return JsonSerializer.Deserialize<AssignmentConfig>(
            File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Invalid assignment-config.json");
    }
}
