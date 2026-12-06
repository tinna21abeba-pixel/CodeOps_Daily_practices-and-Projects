namespace AddisEats.Api.Middleware;

using Microsoft.AspNetCore.Http.Features;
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
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            var maxBodyBytes = context.Features.Get<IHttpMaxRequestBodySizeFeature>()?.MaxRequestBodySize;
            var limitDetail = maxBodyBytes.HasValue
                ? $"Request body is too large. The maximum allowed request body size is {Math.Max(1, maxBodyBytes.Value / (1024 * 1024))} MB."
                : "Request body is too large.";
            _logger.LogWarning(ex, "Request payload exceeded size limit. TraceId: {TraceId}", traceId);
            await WriteProblemAsync(
                context,
                traceId,
                StatusCodes.Status413PayloadTooLarge,
                "https://addiseats.et/errors/payload-too-large",
                "PAYLOAD_TOO_LARGE",
                limitDetail);
        }
        catch (Exception ex)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            _logger.LogError(ex, "Unhandled exception occurred. TraceId: {TraceId}", traceId);
            await WriteProblemAsync(
                context,
                traceId,
                (int)HttpStatusCode.InternalServerError,
                "https://addiseats.et/errors/internal-server-error",
                "INTERNAL_SERVER_ERROR",
                "An unexpected error occurred on the server. Please contact support with the trace identifier.");
        }
    }

    private static Task WriteProblemAsync(
        HttpContext context,
        string traceId,
        int statusCode,
        string type,
        string code,
        string detail)
    {
        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Type = type,
            Title = code,
            Status = statusCode,
            Detail = detail,
            Instance = context.Request.Path
        };

        problemDetails.Extensions["code"] = code;
        problemDetails.Extensions["traceId"] = traceId;

        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        var json = JsonSerializer.Serialize(problemDetails, options);
        return context.Response.WriteAsync(json);
    }
}
