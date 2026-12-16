/// <summary>Request body for creating an enrolment.</summary>
public class CreateEnrolmentRequest
{
    /// <summary>Team identifier (free text).</summary>
    /// <example>team1</example>
    public string? TeamId { get; set; }

    /// <summary>Course (resource) identifier: 4334-R1, 4334-R2 or 4334-R3.</summary>
    /// <example>4334-R1</example>
    public string? CourseId { get; set; }

    /// <summary>Number of seats, from 1 to 5.</summary>
    /// <example>3</example>
    public int Seats { get; set; }
}

/// <summary>Request body for changing the seat count of an active enrolment.</summary>
public class UpdateEnrolmentRequest
{
    /// <summary>New number of seats, from 1 to 5.</summary>
    /// <example>4</example>
    public int Seats { get; set; }
}

/// <summary>Error body returned for every failed request.</summary>
public record ErrorResponse(string Error);
