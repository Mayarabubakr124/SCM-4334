using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

/// <summary>Create, read, update and cancel course enrolments.</summary>
[ApiController]
[Route("api/enrolments")]
[Authorize]
[Produces("application/json")]
public class EnrolmentsController : ControllerBase
{
    private readonly EnrolmentService _service;

    private readonly EnrolmentEvents _events;

    public EnrolmentsController(EnrolmentService service, EnrolmentEvents events) => (_service, _events) = (service, events);

    /// <summary>Create an enrolment and reserve its seats.</summary>
    /// <remarks>A team may hold only one active enrolment per course, with at most 5 seats.</remarks>
    [HttpPost]
    [ProducesResponseType<EnrolmentRecord>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Create(CreateEnrolmentRequest request)
    {
        var result = await _service.CreateAsync(request);
        await _events.PublishAsync("enrolment.created", result);
        return CreatedAtAction(nameof(Get), new { id = result.Enrolment.Id }, result.Enrolment);
    }

    /// <summary>Get one enrolment by id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EnrolmentRecord>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id) =>
        Ok(await _service.GetAsync(id));

    /// <summary>Change the seat count of an active enrolment.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType<EnrolmentRecord>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Update(Guid id, UpdateEnrolmentRequest request)
    {
        var result = await _service.UpdateAsync(id, request);
        await _events.PublishAsync("enrolment.updated", result);
        return Ok(result.Enrolment);
    }

    /// <summary>Cancel an enrolment and release its seats.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "AdminOnly")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var result = await _service.CancelAsync(id);
        await _events.PublishAsync("enrolment.cancelled", result);
        return NoContent();
    }
}

/// <summary>Administrative operations.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = "AdminOnly")]
public class AdminController : ControllerBase
{
    private readonly EnrolmentService _service;

    public AdminController(EnrolmentService service) => _service = service;

    /// <summary>Reset both services to the initial capacities and clear all enrolments.</summary>
    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Reset()
    {
        await _service.ResetAsync();
        return NoContent();
    }
}
