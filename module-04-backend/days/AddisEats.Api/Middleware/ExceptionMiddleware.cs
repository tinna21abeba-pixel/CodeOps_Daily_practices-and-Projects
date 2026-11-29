namespace AddisEats.Api.Middleware;

using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using System.Net;
using System.Text.Json;

public class ExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (BadHttpRequestException ex)
        {
            _logger.LogWarning("Bad HTTP request caught by middleware: {StatusCode} {Message}", ex.StatusCode, ex.Message);
            await HandleBadHttpRequestAsync(context, ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception caught by middleware: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleBadHttpRequestAsync(HttpContext context, BadHttpRequestException exception)
    {
        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = exception.StatusCode;

        var isPayloadTooLarge = exception.StatusCode == StatusCodes.Status413PayloadTooLarge;
        var problemDetails = new ProblemDetails
        {
            Type = isPayloadTooLarge
                ? "https://addiseats.et/errors/payload-too-large"
                : "https://addiseats.et/errors/bad-request",
            Title = isPayloadTooLarge ? "PAYLOAD_TOO_LARGE" : "BAD_REQUEST",
            Status = exception.StatusCode,
            Detail = exception.Message,
            Instance = context.Request.Path
        };

        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        var json = JsonSerializer.Serialize(problemDetails, options);
        return context.Response.WriteAsync(json);
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

        var problemDetails = new ProblemDetails
        {
            Type = "https://addiseats.et/errors/internal-server-error",
            Title = "An unexpected error occurred",
            Status = StatusCodes.Status500InternalServerError,
            Detail = "An unexpected error occurred on the server. Please contact support with the trace identifier.",
            Instance = context.Request.Path
        };
        problemDetails.Extensions["traceId"] = traceId;

        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        var json = JsonSerializer.Serialize(problemDetails, options);
        return context.Response.WriteAsync(json);
    }
}
