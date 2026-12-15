namespace AddisEats.Api.Controllers;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AddisEats.Api.Background;
using AddisEats.Api.Common;
using AddisEats.Api.Models;
using AddisEats.Api.Services;
using AddisEats.Api.Validation;

[ApiController]
[Authorize]
[EnableRateLimiting("orders")]
[Tags("Orders")]
[Route("api/v1/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly IRestaurantService _restaurantService;
    private readonly INotificationJobQueue _notificationQueue;
    private readonly IAuthorizationService _authorizationService;
    private readonly IFileStorage _fileStorage;
    private readonly IClock _clock;

    public OrdersController(
        IOrderService orderService,
        IRestaurantService restaurantService,
        INotificationJobQueue notificationQueue,
        IAuthorizationService authorizationService,
        IFileStorage fileStorage,
        IClock clock)
    {
        _orderService = orderService;
        _restaurantService = restaurantService;
        _notificationQueue = notificationQueue;
        _authorizationService = authorizationService;
        _fileStorage = fileStorage;
        _clock = clock;
    }

    /// <summary>
    /// Lists all orders currently recorded in the system.
    /// </summary>
    /// <returns>The full collection of orders.</returns>
    /// <response code="200">Returns the list of orders.</response>
    /// <response code="401">Authentication required.</response>
    [HttpGet]
    [Authorize(Roles = UserRoles.Admin)]
    [ProducesResponseType(typeof(IEnumerable<Order>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public IActionResult GetAll()
    {
        return Ok(_orderService.GetAll());
    }

    /// <summary>
    /// Retrieves a single order by its numeric identifier.
    /// </summary>
    /// <param name="id">Unique order identifier.</param>
    /// <returns>The matching order details.</returns>
    /// <response code="200">Order found and returned.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="404">No order exists with the specified ID.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(Order), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Order>> GetById(int id)
    {
        var order = _orderService.GetById(id);
        if (order == null)
        {
            return NotFound(new ProblemDetails
            {
                Type = "https://addiseats.et/errors/not-found",
                Title = "Order Not Found",
                Status = StatusCodes.Status404NotFound,
                Detail = $"The requested order with ID {id} could not be found."
            });
        }

        var authResult = await _authorizationService.AuthorizeAsync(User, order, "OrderRead");
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        return Ok(order);
    }

    /// <summary>
    /// Places a new customer order with server-computed pricing.
    /// </summary>
    /// <param name="request">The order creation payload.</param>
    /// <returns>The newly created order with Location header.</returns>
    /// <response code="201">Order placed successfully.</response>
    /// <response code="400">One or more fields failed validation.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="404">The target restaurant does not exist.</response>
    /// <response code="409">The target restaurant is currently closed.</response>
    /// <response code="422">An ordered menu item is invalid or the total ETB amount is non-positive.</response>
    [HttpPost]
    [ProducesResponseType(typeof(Order), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create([FromBody] CreateOrderRequest request)
    {
        var userIdValue = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        _ = int.TryParse(userIdValue, out var customerId);

        var result = await _orderService.PlaceAsync(request, customerId, HttpContext.RequestAborted);
        if (result.IsFailure)
        {
            var problemDetails = new ProblemDetails
            {
                Type = $"https://addiseats.et/errors/{result.Error.Code.ToLowerInvariant().Replace('_', '-')}",
                Title = result.Error.Code,
                Status = result.Error.StatusCode,
                Detail = result.Error.Message
            };

            return StatusCode(result.Error.StatusCode, problemDetails);
        }

        var order = result.Value!;
        var restaurantName = _restaurantService.GetById(order.RestaurantId)?.Name ?? "Addis Eats";
        await _notificationQueue.EnqueueAsync(
            new OrderConfirmationEmailJob(order, restaurantName),
            CancellationToken.None);

        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    /// <summary>
    /// Updates the lifecycle status of an existing order.
    /// </summary>
    /// <param name="id">Unique order identifier.</param>
    /// <param name="request">The new order status payload.</param>
    /// <returns>The updated order.</returns>
    /// <response code="200">Order status updated successfully.</response>
    /// <response code="400">The status payload failed validation.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="404">No order exists with the specified ID.</response>
    /// <response code="409">The order has already been delivered and cannot be cancelled.</response>
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = $"{UserRoles.Restaurant},{UserRoles.Courier},{UserRoles.Admin}")]
    [ProducesResponseType(typeof(Order), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateOrderStatusRequest request)
    {
        var result = await _orderService.UpdateStatusAsync(id, request.Status, HttpContext.RequestAborted);
        if (result.IsFailure)
        {
            var problemDetails = new ProblemDetails
            {
                Type = $"https://addiseats.et/errors/{result.Error.Code.ToLowerInvariant().Replace('_', '-')}",
                Title = result.Error.Code,
                Status = result.Error.StatusCode,
                Detail = result.Error.Message
            };

            return StatusCode(result.Error.StatusCode, problemDetails);
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Retrieves all orders for administrative review.
    /// </summary>
    /// <returns>All orders when authorized as an administrator.</returns>
    /// <response code="200">Admin authorization succeeded; returns all orders.</response>
    /// <response code="401">Missing or invalid JWT bearer token.</response>
    /// <response code="403">Authenticated user lacks administrator role.</response>
    [HttpGet("admin")]
    [Authorize(Roles = UserRoles.Admin)]
    [ProducesResponseType(typeof(IEnumerable<Order>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public IActionResult GetAdminOrders()
    {
        return Ok(_orderService.GetAll());
    }

    [HttpPost("{id:int}/confirmation")]
    [Authorize(Roles = UserRoles.Courier)]
    [RequestSizeLimit(ImageUploadValidator.MaxImageBytes)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(FileUploadResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status415UnsupportedMediaType)]
    public async Task<IActionResult> UploadConfirmation(int id, IFormFile? file, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "private, no-store";

        var order = _orderService.GetById(id);
        if (order is null)
        {
            var error = Error.OrderNotFound(id);
            return StatusCode(error.StatusCode, error.ToProblemDetails());
        }

        var uploadResult = await ImageUploadValidator.ValidateAndSaveAsync(
            file,
            "courier-confirmations",
            _fileStorage,
            _clock,
            order.DeliveryConfirmation?.StorageKey,
            cancellationToken);

        if (uploadResult.IsFailure)
        {
            return StatusCode(uploadResult.Error.StatusCode, uploadResult.Error.ToProblemDetails());
        }

        var metadata = uploadResult.Value!;
        order.DeliveryConfirmation = metadata;

        var location = Url.Action(nameof(GetConfirmation), new { id }) ?? $"/api/v1/orders/{id}/confirmation";
        var response = new FileUploadResponse(
            id,
            metadata.StoredFileName,
            metadata.OriginalFileName,
            metadata.ContentType,
            metadata.SizeBytes,
            location);

        return CreatedAtAction(nameof(GetConfirmation), new { id }, response);
    }

    [HttpGet("{id:int}/confirmation")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetConfirmation(int id, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "private, no-store";

        var order = _orderService.GetById(id);
        if (order is null)
        {
            var error = Error.OrderNotFound(id);
            return StatusCode(error.StatusCode, error.ToProblemDetails());
        }

        var isCourierOrAdmin = User.IsInRole(UserRoles.Courier) || User.IsInRole(UserRoles.Admin);
        if (!isCourierOrAdmin)
        {
            var authResult = await _authorizationService.AuthorizeAsync(User, order, "OrderRead");
            if (!authResult.Succeeded)
            {
                return Forbid();
            }
        }

        if (order.DeliveryConfirmation is null)
        {
            var error = Error.FileNotFound($"No delivery confirmation found for order {id}.");
            return StatusCode(error.StatusCode, error.ToProblemDetails());
        }

        var confirmation = order.DeliveryConfirmation;
        var stream = await _fileStorage.OpenReadAsync(confirmation.StorageKey, cancellationToken);
        if (stream is null)
        {
            var error = Error.FileNotFound($"No delivery confirmation found for order {id}.");
            return StatusCode(error.StatusCode, error.ToProblemDetails());
        }

        return File(stream, confirmation.ContentType);
    }
}
