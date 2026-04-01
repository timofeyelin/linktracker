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
        logger.LogError(exception, "Перехвачено необработанное исключение: {Message}", exception.Message);

        var (statusCode, description) = exception switch
        {
            ChatNotFoundException or LinkNotFoundException => (404, exception.Message),
            ChatAlreadyExistsException or LinkAlreadyTrackedException => (409, exception.Message),
            NotSupportedLinkException => (400, exception.Message),
            _ => (500, "Произошла непредвиденная ошибка на сервере")
        };

        var errorResponse = new ApiErrorResponse
        {
            Description = description,
            Code = statusCode.ToString(),
            ExceptionName = exception.GetType().Name,
            ExceptionMessage = env.IsDevelopment() || statusCode != 500 ? exception.Message : "Скрыто в целях безопасности",
            Stacktrace = env.IsDevelopment()
                ? exception.StackTrace?.Split('\n').Select(s => s.Trim()).ToList() ?? []
                : []
        };

        context.Result = new ObjectResult(errorResponse) { StatusCode = statusCode };

        context.ExceptionHandled = true;
    }
}