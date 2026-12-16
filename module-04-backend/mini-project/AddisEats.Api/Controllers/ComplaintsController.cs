namespace AddisEats.Api.Controllers;

using System.Security.Claims;
using AddisEats.Api.Authorization;
using AddisEats.Api.Common;
using AddisEats.Api.DTOs;
using AddisEats.Api.Services.Complaints;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Authorize]
[Tags("Complaints")]
[Route("api/v1/[controller]")]
public class ComplaintsController : ControllerBase
{
    private readonly IComplaintService _complaintService;
    private readonly IComplaintClassificationQueue _classificationQueue;

    public ComplaintsController(
        IComplaintService complaintService,
        IComplaintClassificationQueue classificationQueue)
    {
        _complaintService = complaintService;
        _classificationQueue = classificationQueue;
    }

    [Authorize(Roles = UserRoles.Customer)]
    [HttpPost]
    [ProducesResponseType(typeof(ComplaintResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create([FromBody] CreateComplaintRequest request)
    {
        var userIdClaim = User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userIdClaim, out var customerId))
        {
            return Forbid();
        }

        var complaint = _complaintService.Create(request, customerId);
        await _classificationQueue.EnqueueAsync(complaint.Id, CancellationToken.None);

        return CreatedAtAction(
            nameof(GetById),
            new { id = complaint.Id },
            ComplaintResponse.From(complaint));
    }

    [Authorize(Roles = $"{UserRoles.Customer},{UserRoles.Admin}")]
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ComplaintResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult GetById(int id)
    {
        var result = _complaintService.GetById(id);
        if (result.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, result.Error);
        }

        var complaint = result.Value!;
        if (User.IsInRole(UserRoles.Admin))
        {
            return Ok(ComplaintAdminResponse.From(complaint));
        }

        var userIdClaim = User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userIdClaim, out var customerId) || complaint.CustomerId != customerId)
        {
            return Forbid();
        }

        return Ok(ComplaintResponse.From(complaint));
    }

    [Authorize(Roles = UserRoles.Admin)]
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<ComplaintAdminResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public IActionResult GetAll()
    {
        var complaints = _complaintService.GetAll()
            .Select(ComplaintAdminResponse.From);
        return Ok(complaints);
    }
}
