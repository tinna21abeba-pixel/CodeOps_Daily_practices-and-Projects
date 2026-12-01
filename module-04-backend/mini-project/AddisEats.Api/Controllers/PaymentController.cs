namespace AddisEats.Api.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AddisEats.Api.Authorization;
using AddisEats.Api.Common;
using AddisEats.Api.DTOs;
using AddisEats.Api.Services;

/// <summary>
/// Processes Ethiopian mobile money payments (TeleBirr and CBE Birr).
/// </summary>
[ApiController]
[Authorize]
[Tags("Payments")]
[Route("api/v1/payment")]
public class PaymentController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly IOrderService _orderService;
    private readonly IAuthorizationService _authorizationService;

    public PaymentController(
        IPaymentService paymentService,
        IOrderService orderService,
        IAuthorizationService authorizationService)
    {
        _paymentService = paymentService;
        _orderService = orderService;
        _authorizationService = authorizationService;
    }

    /// <summary>
    /// Processes a mobile money payment.
    /// </summary>
    /// <param name="request">The payment request payload containing provider, ETB amount, and customer mobile number.</param>
    /// <returns>The settled payment confirmation.</returns>
    /// <response code="200">Payment processed successfully.</response>
    /// <response code="400">One or more payment request fields failed validation.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="402">Payment was declined by the provider (for example, exceeding transaction limits).</response>
    /// <response code="403">Only customer accounts may initiate payments.</response>
    [Authorize(Roles = UserRoles.Customer)]
    [HttpPost("")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public IActionResult Process([FromBody] PaymentRequest request)
    {
        var result = _paymentService.ProcessPayment(request);
        if (result.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, result.Error);
        }

        return Ok(result.Value!);
    }

    /// <summary>
    /// Processes a mobile money payment for a specific customer order.
    /// </summary>
    /// <param name="orderId">Unique order identifier.</param>
    /// <param name="request">The payment request payload containing provider, ETB amount, and customer mobile number.</param>
    /// <returns>The settled payment confirmation.</returns>
    /// <response code="200">Payment processed successfully.</response>
    /// <response code="400">One or more payment request fields failed validation.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="402">Payment was declined by the provider (for example, exceeding transaction limits).</response>
    /// <response code="403">Caller does not own this order or lacks customer permissions.</response>
    /// <response code="404">No order exists with the specified ID.</response>
    [Authorize(Roles = UserRoles.Customer)]
    [HttpPost("/api/v1/orders/{orderId:int}/payments")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ProcessOrderPayment(int orderId, [FromBody] PaymentRequest request)
    {
        var orderResult = _orderService.GetById(orderId);
        if (orderResult.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, orderResult.Error);
        }

        var authResult = await _authorizationService.AuthorizeAsync(User, orderResult.Value!, OrderOperations.Pay);
        if (!authResult.Succeeded)
        {
            return Forbid();
        }

        var result = _paymentService.ProcessPayment(request);
        if (result.IsFailure)
        {
            return ProblemDetailsHelper.CreateProblemResult(HttpContext, result.Error);
        }

        return Ok(result.Value!);
    }

    /// <summary>
    /// Simulates a TeleBirr payment using a query-supplied ETB amount.
    /// </summary>
    /// <param name="amount">Payment amount in Ethiopian Birr (ETB).</param>
    /// <returns>The simulated payment confirmation.</returns>
    /// <response code="200">Payment processed successfully.</response>
    /// <response code="400">Invalid amount query parameter or unknown query key.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="402">Payment declined because the amount is non-positive or exceeds 50,000 ETB.</response>
    /// <response code="403">Only customer accounts may initiate payments.</response>
    [Authorize(Roles = UserRoles.Customer)]
    [HttpGet]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public IActionResult ProcessQuery([FromQuery] decimal amount)
    {
        if (amount <= 0m || amount > 50000m)
        {
            return ProblemDetailsHelper.CreateProblemResult(
                HttpContext,
                Error.PaymentDeclined("Your payment was declined by the provider. Please verify your balance and retry."));
        }

        var response = new PaymentResponse
        {
            TransactionId = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(),
            Provider = "TeleBirr",
            Amount = amount,
            Status = "Completed",
            ProcessedAt = DateTime.UtcNow
        };

        return Ok(response);
    }
}
