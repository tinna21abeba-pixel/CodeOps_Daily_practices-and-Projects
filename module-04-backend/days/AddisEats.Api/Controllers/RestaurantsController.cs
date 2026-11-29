namespace AddisEats.Api.Controllers;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AddisEats.Api.Models;
using AddisEats.Api.Services;

[ApiController]
[Authorize]
[Tags("Restaurants")]
[Route("api/v1/[controller]")]
public class RestaurantsController : ControllerBase
{
    private readonly IRestaurantService _restaurantService;

    public RestaurantsController(IRestaurantService restaurantService)
    {
        _restaurantService = restaurantService;
    }

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IEnumerable<RestaurantDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public IActionResult Search([FromQuery] RestaurantQuery query)
    {
        var restaurants = _restaurantService.Search(query);
        var dtos = restaurants.Select(r => r.ToDto());
        return Ok(dtos);
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(RestaurantDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<RestaurantDto> GetOne(int id)
    {
        var restaurant = _restaurantService.GetById(id);
        if (restaurant == null)
        {
            return NotFound(new ProblemDetails
            {
                Type = "https://addiseats.et/errors/restaurant-not-found",
                Title = "RESTAURANT_NOT_FOUND",
                Status = StatusCodes.Status404NotFound,
                Detail = "The requested restaurant could not be found."
            });
        }

        return Ok(restaurant.ToDto());
    }

    [HttpGet("{id:int}/menu")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(List<MenuItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult GetMenu(int id)
    {
        var restaurant = _restaurantService.GetById(id);
        if (restaurant == null)
        {
            return NotFound(new ProblemDetails
            {
                Type = "https://addiseats.et/errors/restaurant-not-found",
                Title = "RESTAURANT_NOT_FOUND",
                Status = StatusCodes.Status404NotFound,
                Detail = "The requested restaurant could not be found."
            });
        }

        return Ok(restaurant.Menu);
    }

    [HttpPost("{id:int}/menu")]
    [Authorize(Roles = "Restaurant")]
    [ProducesResponseType(typeof(MenuItem), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<MenuItem> CreateMenuItem(int id, [FromBody] CreateMenuItemRequest request)
    {
        var result = _restaurantService.AddMenuItem(id, request);
        if (result.IsFailure)
        {
            return NotFound(new ProblemDetails
            {
                Type = "https://addiseats.et/errors/restaurant-not-found",
                Title = result.Error.Code,
                Status = result.Error.StatusCode,
                Detail = result.Error.Message
            });
        }

        return CreatedAtAction(nameof(GetMenu), new { id }, result.Value);
    }

    [HttpGet("dashboard")]
    [Authorize(Policy = "VerifiedRestaurant")]
    [ProducesResponseType(typeof(RestaurantDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public ActionResult<RestaurantDto> GetVerifiedDashboard()
    {
        var userIdValue = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(userIdValue, out var userId))
        {
            return Forbid();
        }

        var restaurant = _restaurantService.GetByOwnerUserId(userId);
        if (restaurant == null)
        {
            return NotFound(new ProblemDetails
            {
                Type = "https://addiseats.et/errors/restaurant-not-found",
                Title = "RESTAURANT_NOT_FOUND",
                Status = StatusCodes.Status404NotFound,
                Detail = "No restaurant is associated with this verified restaurant account."
            });
        }

        return Ok(restaurant.ToDto());
    }
}
