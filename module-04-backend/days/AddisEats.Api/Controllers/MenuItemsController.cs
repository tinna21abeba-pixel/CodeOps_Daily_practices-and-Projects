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
    private readonly IClock _clock;

    public MenuItemsController(IRestaurantService restaurantService, IFileStorage fileStorage, IClock clock)
    {
        _restaurantService = restaurantService;
        _fileStorage = fileStorage;
        _clock = clock;
    }

    [HttpPost("{id:int}/photo")]
    [Authorize(Roles = UserRoles.Restaurant)]
    [RequestSizeLimit(ImageUploadValidator.MaxImageBytes)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(FileUploadResponse), StatusCodes.Status201Created)]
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
            var error = Error.PermissionDenied();
            return StatusCode(error.StatusCode, error.ToProblemDetails());
        }

        var match = _restaurantService.GetMenuItem(id);
        if (match is null)
        {
            var error = Error.MenuItemNotFound(id);
            return StatusCode(error.StatusCode, error.ToProblemDetails());
        }

        if (match.Value.Restaurant.OwnerUserId != userId)
        {
            var error = Error.PermissionDenied("You do not own the restaurant for this menu item.");
            return StatusCode(error.StatusCode, error.ToProblemDetails());
        }

        var uploadResult = await ImageUploadValidator.ValidateAndSaveAsync(
            file,
            "menu-items",
            _fileStorage,
            _clock,
            match.Value.Item.Photo?.StorageKey,
            cancellationToken);

        if (uploadResult.IsFailure)
        {
            return StatusCode(uploadResult.Error.StatusCode, uploadResult.Error.ToProblemDetails());
        }

        var metadata = uploadResult.Value!;
        match.Value.Item.Photo = metadata;

        var location = Url.Action(nameof(GetPhoto), new { id }) ?? $"/api/v1/menu-items/{id}/photo";
        var response = new FileUploadResponse(
            id,
            metadata.StoredFileName,
            metadata.OriginalFileName,
            metadata.ContentType,
            metadata.SizeBytes,
            location);

        return CreatedAtAction(nameof(GetPhoto), new { id }, response);
    }

    [HttpGet("{id:int}/photo")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(int id, CancellationToken cancellationToken)
    {
        var match = _restaurantService.GetMenuItem(id);
        if (match is null || match.Value.Item.Photo is null)
        {
            var error = Error.FileNotFound($"No photo found for menu item {id}.");
            return StatusCode(error.StatusCode, error.ToProblemDetails());
        }

        var photo = match.Value.Item.Photo;
        var stream = await _fileStorage.OpenReadAsync(photo.StorageKey, cancellationToken);
        if (stream is null)
        {
            var error = Error.FileNotFound($"No photo found for menu item {id}.");
            return StatusCode(error.StatusCode, error.ToProblemDetails());
        }

        Response.Headers.CacheControl = "public, max-age=86400";
        return File(stream, photo.ContentType);
    }
}
