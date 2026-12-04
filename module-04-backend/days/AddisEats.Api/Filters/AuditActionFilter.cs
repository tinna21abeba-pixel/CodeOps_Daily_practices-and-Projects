namespace AddisEats.Api.Filters;

using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Filters;

public class AuditActionFilter : IActionFilter
{
    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "authorization",
        "token",
        "accesstoken",
        "refreshtoken",
        "apikey",
        "api_key",
        "x-api-key",
        "password",
        "secret",
        "customername",
        "customerphone",
        "mobilenumber",
        "deliveryaddress",
        "specialinstructions",
        "ownerphone",
        "phone",
        "address"
    };

    private readonly ILogger<AuditActionFilter> _logger;

    public AuditActionFilter(ILogger<AuditActionFilter> logger)
    {
        _logger = logger;
    }

    public void OnActionExecuting(ActionExecutingContext context)
    {
        var actionName = context.ActionDescriptor.DisplayName;
        var sanitized = SanitizeArguments(context.ActionArguments);
        var argumentsJson = JsonSerializer.Serialize(sanitized);

        _logger.LogInformation(
            "Audit: Executing {ActionName} with arguments {ActionArguments}",
            actionName,
            argumentsJson);
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }

    private static JsonObject SanitizeArguments(IDictionary<string, object?> actionArguments)
    {
        var root = new JsonObject();
        foreach (var (key, value) in actionArguments)
        {
            if (SensitiveKeys.Contains(key))
            {
                root[key] = value is null ? null : "[REDACTED]";
                continue;
            }

            if (value is CancellationToken)
            {
                continue;
            }

            if (value is IFormFile formFile)
            {
                root[key] = new JsonObject
                {
                    ["fileName"] = formFile.FileName,
                    ["contentType"] = formFile.ContentType,
                    ["length"] = formFile.Length
                };
                continue;
            }

            var node = JsonSerializer.SerializeToNode(value);
            root[key] = SanitizeNode(node);
        }

        return root;
    }

    private static JsonNode? SanitizeNode(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            foreach (var key in obj.Select(kvp => kvp.Key).ToList())
            {
                if (SensitiveKeys.Contains(key))
                {
                    if (obj[key] is not null)
                    {
                        obj[key] = "[REDACTED]";
                    }
                }
                else
                {
                    var current = obj[key];
                    var updated = SanitizeNode(current);
                    if (!ReferenceEquals(updated, current))
                    {
                        obj[key] = updated;
                    }
                }
            }

            return obj;
        }

        if (node is JsonArray array)
        {
            for (var i = 0; i < array.Count; i++)
            {
                var current = array[i];
                var updated = SanitizeNode(current);
                if (!ReferenceEquals(updated, current))
                {
                    array[i] = updated;
                }
            }

            return array;
        }

        if (node is JsonValue val &&
            val.TryGetValue<string>(out var str) &&
            str.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return JsonValue.Create("[REDACTED]");
        }

        return node;
    }
}
