using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AddisEats.Api.Authorization;
using AddisEats.Api.Common;
using AddisEats.Api.DTOs;
using AddisEats.Api.Models;
using AddisEats.Api.Services;
using AddisEats.Api.Services.MenuService;
using AddisEats.Api.Validation;
using Microsoft.Extensions.Options;

namespace AddisEats.Api.Controllers;

/// <summary>
/// Manages standalone Addis Eats menu items.
/// </summary>
[ApiController]
[Authorize]
[Tags("Menu")]
[Route("api/v1/menu-items")]
public class MenuController : ControllerBase
{
    private readonly IMenuService _menuService;
    private readonly IAuthorizationService _authorizationService;
    private readonly IFileStorage _fileStorage;
    private readonly MenuOptions _options;

    public MenuController(
        IMenuService menuService,
        IAuthorizationService authorizationService,
        IFileStorage fileStorage,
        IOptions<MenuOptions> options)
    {
        _menuService = menuService;
        _authorizationService = authorizationService;
        _fileStorage = fileStorage;
        _options = options.Value;
    }

    /// <summary>
    /// Lists menu items with optional category filtering and pagination.
    /// </summary>
    /// <param name="category">Optional menu category filter (case-insensitive).</param>
    /// <param name="page">Optional 1-based page number.</param>
    /// <param name="pageSize">Optional page size (clamped between 1 and 50).</param>
    /// <returns>A paginated collection of menu items.</returns>
    /// <response code="200">Returns the matching page of menu items.</response>
    /// <response code="400">An invalid query value or unrecognized query parameter was supplied.</response>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<MenuItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public ActionResult<PagedResponse<MenuItem>> GetAll(
        [FromQuery] string? category,
        [FromQuery] int? page = null,
        [FromQuery] int? pageSize = null)
    {
        const int maxPage = 1000;
        const int maxPageSize = 50;
        int currentPage = page.HasValue
            ? (page.Value > maxPage ? maxPage : (page.Value < 1 ? 1 : page.Value))
            : 1;
        int currentPageSize = pageSize.HasValue
            ? (pageSize.Value > maxPageSize ? maxPageSize : (pageSize.Value < 1 ? 1 : pageSize.Value))
            : _options.DefaultPageSize;

        var items = _menuService.GetAll(category, currentPage, currentPageSize);
        return Ok(new PagedResponse<MenuItem>(items, currentPage, currentPageSize));
    }

    /// <summary>
    /// Retrieves a single menu item by its numeric identifier.
    /// </summary>
    /// <param name="id">Unique menu item identifier.</param>
    /// <returns>The matching menu item.</returns>
    /// <response code="200">Menu item found and returned.</response>
    /// <response code="404">No menu item exists with the specified ID.</response>
    [AllowAnonymous]
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(MenuItem), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<MenuItem> GetById(int id)
    {
        var result = _menuService.GetById(id);
        if (result.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, result.Error);
        }

        return Ok(result.Value!);
    }

    /// <summary>
    /// Creates a new menu item in the catalogue for the authenticated verified restaurant.
    /// </summary>
    /// <param name="request">The menu item creation payload.</param>
    /// <returns>The newly created menu item with Location header.</returns>
    /// <response code="201">Menu item created successfully.</response>
    /// <response code="400">One or more fields failed validation.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="403">Caller is not a verified restaurant or attempted to add a menu item for another restaurant.</response>
    /// <response code="422">The menu item price is not a positive ETB amount.</response>
    [Authorize(Policy = "VerifiedRestaurant")]
    [HttpPost]
    [ProducesResponseType(typeof(MenuItem), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<MenuItem>> Create([FromBody] CreateMenuItemRequest request)
    {
        if (!int.TryParse(User.FindFirstValue("restaurant_id"), out var targetRestaurantId) ||
            targetRestaurantId <= 0)
        {
            return Forbid();
        }

        var candidate = new MenuItem { RestaurantId = targetRestaurantId };
        var authResult = await _authorizationService.AuthorizeAsync(User, candidate, MenuOperations.Manage);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var result = _menuService.Add(request, targetRestaurantId);
        if (result.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, result.Error);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value!);
    }

    /// <summary>
    /// Deletes an existing menu item owned by the authenticated verified restaurant.
    /// </summary>
    /// <param name="id">Unique menu item identifier.</param>
    /// <returns>No content when deletion succeeds.</returns>
    /// <response code="204">Menu item deleted successfully.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="403">Caller is not a verified restaurant or attempted to delete another restaurant's menu item.</response>
    /// <response code="404">No menu item exists with the specified ID.</response>
    [Authorize(Policy = "VerifiedRestaurant")]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var existing = _menuService.GetById(id);
        if (existing.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, existing.Error);
        }

        var authResult = await _authorizationService.AuthorizeAsync(User, existing.Value!, MenuOperations.Manage);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var photoKey = existing.Value!.Photo?.StorageKey;
        var result = _menuService.Delete(id);
        if (result.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, result.Error);
        }

        if (!string.IsNullOrWhiteSpace(photoKey))
        {
            await _fileStorage.DeleteAsync(photoKey, HttpContext.RequestAborted);
        }

        return NoContent();
    }

    [Authorize(Policy = "VerifiedRestaurant")]
    [HttpPost("{id:int}/photo")]
    [RequestSizeLimit(ImageUploadValidator.MaxImageBytes + 1024 * 1024)]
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
        var existing = _menuService.GetById(id);
        if (existing.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, existing.Error);
        }

        var authResult = await _authorizationService.AuthorizeAsync(User, existing.Value!, MenuOperations.Manage);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var uploadResult = await ImageUploadValidator.ValidateAndSaveAsync(
            file,
            "menu-items",
            _fileStorage,
            existing.Value!.Photo?.StorageKey,
            cancellationToken);

        if (uploadResult.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, uploadResult.Error);
        }

        var metadata = uploadResult.Value!;
        existing.Value!.Photo = metadata;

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

    [AllowAnonymous]
    [HttpGet("{id:int}/photo")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(int id, CancellationToken cancellationToken)
    {
        var existing = _menuService.GetById(id);
        if (existing.IsFailure || existing.Value!.Photo is null)
        {
            return ProblemDetailsHelper.CreateProblemResult(
                HttpContext,
                Error.FileNotFound($"No photo found for menu item {id}."));
        }

        var photo = existing.Value!.Photo;
        var stream = await _fileStorage.OpenReadAsync(photo.StorageKey, cancellationToken);
        if (stream is null)
        {
            return ProblemDetailsHelper.CreateProblemResult(
                HttpContext,
                Error.FileNotFound($"No photo found for menu item {id}."));
        }

        Response.Headers.CacheControl = "public, max-age=86400";
        return File(stream, photo.ContentType);
    }
}
