using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Core.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace LinkTracker.Scrapper.Filters;

public class GlobalExceptionFilter(IHostEnvironment env, ILogger<GlobalExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var exception = context.Exception;

        var (statusCode, description) = exception switch
        {
            ChatNotFoundException or LinkNotFoundException or TagNotFoundException => (404, exception.Message),
            ChatAlreadyExistsException or LinkAlreadyTrackedException or TagAlreadyExistsException => (409, exception.Message),
            NotSupportedLinkException or ArgumentException => (400, exception.Message),
            _ => (500, "Произошла непредвиденная ошибка на сервере")
        };

        if (statusCode == 500)
        {
            logger.LogError(exception, "Критическая ошибка сервера (500): {Message}", exception.Message);
        }
        else
        {
            logger.LogWarning("Бизнес-исключение {ExceptionType} ({StatusCode}): {Message}",
                exception.GetType().Name, statusCode, exception.Message);
        }

        var errorResponse = new ApiErrorResponse
        {
            Description = description,
            Code = statusCode.ToString(),
            ExceptionName = exception.GetType().Name,
            ExceptionMessage = env.IsDevelopment() || statusCode != 500
                ? exception.Message
                : "Скрыто в целях безопасности",
            Stacktrace = env.IsDevelopment()
                ? exception.StackTrace?.Split('\n').Select(s => s.Trim()).ToList() ?? []
                : []
        };

        context.Result = new ObjectResult(errorResponse) { StatusCode = statusCode };
        context.ExceptionHandled = true;
    }
}