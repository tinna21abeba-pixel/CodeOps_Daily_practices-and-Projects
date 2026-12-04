namespace AddisEats.Api.Controllers;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using AddisEats.Api.Common;
using AddisEats.Api.Models;
using AddisEats.Api.Services;
using AddisEats.Api.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Authorize]
[Tags("MenuItems")]
[Route("api/v1/menu-items")]
public class MenuItemsController : ControllerBase
{
    private readonly IRestaurantService _restaurantService;
    private readonly IFileStorage _fileStorage;

    public MenuItemsController(IRestaurantService restaurantService, IFileStorage fileStorage)
    {
        _restaurantService = restaurantService;
        _fileStorage = fileStorage;
    }

    [HttpPost("{id:int}/photo")]
    [Authorize(Roles = UserRoles.Restaurant)]
    [RequestSizeLimit(ImageUploadValidator.MaxImageBytes)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(FileUploadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status415UnsupportedMediaType)]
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

        var validation = ImageUploadValidator.ValidateMetadata(file);
        if (validation.IsFailure)
        {
            return FailureProblem(validation.Error);
        }

        var validated = validation.Value!;
        var signatureResult = await ImageUploadValidator.ValidateSignatureAsync(file!, validated.Extension, cancellationToken);
        if (signatureResult.IsFailure)
        {
            return FailureProblem(signatureResult.Error);
        }

        var storageKey = $"menu-items/{id}{validated.Extension}";

        await using var stream = file!.OpenReadStream();
        await _fileStorage.SaveAsync(storageKey, stream, cancellationToken);

        return Ok(new FileUploadResponse(id, storageKey, validated.ContentType, file.Length));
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
