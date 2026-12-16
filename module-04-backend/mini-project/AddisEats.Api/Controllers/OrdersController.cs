namespace AddisEats.Api.Controllers;

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using AddisEats.Api.Common;
using AddisEats.Api.Authorization;
using AddisEats.Api.Background;
using AddisEats.Api.DTOs;
using AddisEats.Api.Models;
using AddisEats.Api.Services;
using AddisEats.Api.Validation;

/// <summary>
/// Places, queries, and transitions customer food orders.
/// </summary>
[ApiController]
[Authorize]
[EnableRateLimiting("orders")]
[Tags("Orders")]
[Route("api/v1/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;
    private readonly IRestaurantService _restaurantService;
    private readonly IAuthorizationService _authorizationService;
    private readonly IFileStorage _fileStorage;
    private readonly INotificationJobQueue _notificationQueue;

    public OrdersController(
        IOrderService orderService,
        IRestaurantService restaurantService,
        IAuthorizationService authorizationService,
        IFileStorage fileStorage,
        INotificationJobQueue notificationQueue)
    {
        _orderService = orderService;
        _restaurantService = restaurantService;
        _authorizationService = authorizationService;
        _fileStorage = fileStorage;
        _notificationQueue = notificationQueue;
    }

    /// <summary>
    /// Lists all orders currently recorded in the system.
    /// </summary>
    /// <returns>The full collection of orders.</returns>
    /// <response code="200">Returns the list of orders.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="403">Authenticated user lacks administrator permissions.</response>
    [Authorize(Roles = UserRoles.Admin)]
    [HttpGet]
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
    /// <response code="403">Caller does not own or fulfill this order.</response>
    /// <response code="404">No order exists with the specified ID.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(Order), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Order>> GetById(int id)
    {
        var result = _orderService.GetById(id);
        if (result.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, result.Error);
        }

        var authResult = await _authorizationService.AuthorizeAsync(User, result.Value!, OrderOperations.Read);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        return Ok(result.Value!);
    }

    /// <summary>
    /// Places a new customer order with server-computed ETB pricing.
    /// </summary>
    /// <param name="request">The order creation payload.</param>
    /// <returns>The newly created order with Location header.</returns>
    /// <response code="201">Order placed successfully.</response>
    /// <response code="400">One or more fields failed validation.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="403">Only customer accounts may place orders for themselves.</response>
    /// <response code="404">The target restaurant does not exist.</response>
    /// <response code="409">The target restaurant is currently closed or inactive.</response>
    /// <response code="422">An ordered menu item is invalid or the total ETB amount is non-positive.</response>
    [Authorize(Roles = UserRoles.Customer)]
    [HttpPost]
    [ProducesResponseType(typeof(Order), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create([FromBody] CreateOrderRequest request)
    {
        var userIdClaim = User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userIdClaim, out var customerId))
        {
            return Forbid();
        }

        var draftOrder = new Order
        {
            CustomerId = customerId,
            RestaurantId = request.RestaurantId
        };

        var authResult = await _authorizationService.AuthorizeAsync(User, draftOrder, OrderOperations.Create);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var result = _orderService.Place(request, customerId);
        if (result.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, result.Error);
        }

        var order = result.Value!;
        var restaurantResult = _restaurantService.GetById(order.RestaurantId);
        var restaurantName = restaurantResult.IsSuccess && restaurantResult.Value is not null
            ? restaurantResult.Value.Name
            : $"Restaurant #{order.RestaurantId}";

        await _notificationQueue.EnqueueAsync(
            new OrderConfirmationNotificationJob(order, restaurantName),
            CancellationToken.None);

        return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
    }

    /// <summary>
    /// Updates the lifecycle status of an existing order.
    /// </summary>
    /// <param name="id">Unique order identifier.</param>
    /// <param name="request">The target order status payload.</param>
    /// <returns>The updated order.</returns>
    /// <response code="200">Order status updated successfully.</response>
    /// <response code="400">The status payload failed validation.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="403">Caller is not permitted to perform this status transition on this order.</response>
    /// <response code="404">No order exists with the specified ID.</response>
    /// <response code="409">The order has already been delivered and cannot be cancelled.</response>
    [Authorize(Roles = $"{UserRoles.Customer},{UserRoles.Restaurant},{UserRoles.Courier},{UserRoles.Admin}")]
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(Order), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateOrderStatusRequest request)
    {
        var existing = _orderService.GetById(id);
        if (existing.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, existing.Error);
        }

        var requirement = request.Status == OrderStatus.Cancelled
            ? OrderOperations.Cancel
            : OrderOperations.UpdateStatus(request.Status);

        var authResult = await _authorizationService.AuthorizeAsync(User, existing.Value!, requirement);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var result = _orderService.UpdateStatus(id, request.Status);
        if (result.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, result.Error);
        }

        return Ok(result.Value!);
    }

    /// <summary>
    /// Retrieves all orders for administrative review.
    /// </summary>
    /// <returns>All orders when authorized as an administrator.</returns>
    /// <response code="200">Admin authorization succeeded; returns all orders.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="403">Authenticated user lacks administrator permissions.</response>
    [Authorize(Roles = UserRoles.Admin)]
    [HttpGet("admin")]
    [ProducesResponseType(typeof(IEnumerable<Order>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public IActionResult GetAdminOrders()
    {
        return Ok(_orderService.GetAll());
    }

    [Authorize(Roles = UserRoles.Courier)]
    [HttpPost("{id:int}/confirmation")]
    [RequestSizeLimit(ImageUploadValidator.MaxImageBytes + 1024 * 1024)]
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

        var existing = _orderService.GetById(id);
        if (existing.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, existing.Error);
        }

        var authResult = await _authorizationService.AuthorizeAsync(User, existing.Value!, OrderOperations.ConfirmDelivery);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var uploadResult = await ImageUploadValidator.ValidateAndSaveAsync(
            file,
            "courier-confirmations",
            _fileStorage,
            existing.Value!.DeliveryConfirmation?.StorageKey,
            cancellationToken);

        if (uploadResult.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, uploadResult.Error);
        }

        var metadata = uploadResult.Value!;
        existing.Value!.DeliveryConfirmation = metadata;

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

        var existing = _orderService.GetById(id);
        if (existing.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, existing.Error);
        }

        var authResult = await _authorizationService.AuthorizeAsync(User, existing.Value!, OrderOperations.Read);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        if (existing.Value!.DeliveryConfirmation is null)
        {
            return ProblemDetailsHelper.CreateProblemResult(
                HttpContext,
                Error.FileNotFound($"No delivery confirmation found for order {id}."));
        }

        var confirmation = existing.Value!.DeliveryConfirmation;
        var stream = await _fileStorage.OpenReadAsync(confirmation.StorageKey, cancellationToken);
        if (stream is null)
        {
            return ProblemDetailsHelper.CreateProblemResult(
                HttpContext,
                Error.FileNotFound($"No delivery confirmation found for order {id}."));
        }

        return File(stream, confirmation.ContentType);
    }
}
