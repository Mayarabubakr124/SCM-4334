using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/enrolments")]
public class EnrolmentsController : ControllerBase
{
    private readonly EnrolmentService _service;

    public EnrolmentsController(EnrolmentService service) => _service = service;

    [HttpPost]
    public async Task<IActionResult> Create(CreateEnrolmentRequest request)
    {
        var result = await _service.CreateAsync(request);
        return CreatedAtAction(nameof(Get), new { id = result.Enrolment.Id }, result.Enrolment);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id) =>
        Ok(await _service.GetAsync(id));

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateEnrolmentRequest request)
    {
        var result = await _service.UpdateAsync(id, request);
        return Ok(result.Enrolment);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id)
    {
        await _service.CancelAsync(id);
        return NoContent();
    }
}

[ApiController]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly EnrolmentService _service;

    public AdminController(EnrolmentService service) => _service = service;

    [HttpPost("reset")]
    public async Task<IActionResult> Reset()
    {
        await _service.ResetAsync();
        return NoContent();
    }
}
