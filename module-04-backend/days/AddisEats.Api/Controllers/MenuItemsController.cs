namespace AddisEats.Api.Controllers;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AddisEats.Api.Common;
using AddisEats.Api.Models;
using AddisEats.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Authorize]
[Tags("MenuItems")]
[Route("api/v1/menu-items")]
public class MenuItemsController : ControllerBase
{
    private const long MaxPhotoBytes = 5 * 1024 * 1024;
    private readonly IRestaurantService _restaurantService;
    private readonly IFileStorage _fileStorage;

    public MenuItemsController(IRestaurantService restaurantService, IFileStorage fileStorage)
    {
        _restaurantService = restaurantService;
        _fileStorage = fileStorage;
    }

    [HttpPost("{id:int}/photo")]
    [Authorize(Roles = UserRoles.Restaurant)]
    [RequestSizeLimit(MaxPhotoBytes)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(FileUploadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> UploadPhoto(int id, IFormFile? file, CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(userIdValue, out var userId))
        {
            return FailureProblem(Error.PermissionDenied());
        }

        var match = _restaurantService.GetMenuItem(id);
        if (match is null)
        {
            return FailureProblem(Error.MenuItemNotFound(id));
        }

        if (match.Value.Restaurant.OwnerUserId != userId)
        {
            return FailureProblem(Error.PermissionDenied("You do not own the restaurant for this menu item."));
        }

        if (file is null || file.Length == 0)
        {
            return FailureProblem(Error.ValidationFailed("Photo file is required."));
        }

        var extension = Path.GetExtension(file.FileName);
        var storageKey = $"menu-items/{id}{extension}";

        await using var stream = file.OpenReadStream();
        await _fileStorage.SaveAsync(storageKey, stream, cancellationToken);

        return Ok(new FileUploadResponse(id, storageKey, file.ContentType, file.Length));
    }

    private ObjectResult FailureProblem(Error error)
    {
        var problemDetails = new ProblemDetails
        {
            Type = $"https://addiseats.et/errors/{error.Code.ToLowerInvariant().Replace('_', '-')}",
            Title = error.Code,
            Status = error.StatusCode,
            Detail = error.Message
        };

        return StatusCode(error.StatusCode, problemDetails);
    }
}
