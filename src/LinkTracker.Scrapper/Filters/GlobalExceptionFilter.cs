using LinkTracker.Scrapper.DTOs;
using LinkTracker.Scrapper.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace LinkTracker.Scrapper.Filters;

public class GlobalExceptionFilter(IHostEnvironment env, ILogger<GlobalExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var exception = context.Exception;
        
        logger.LogError(exception, "Перехвачено необработанное исключение: {Message}", exception.Message);

        var errorResponse = new ApiErrorResponse
        {
            Description = "Произошла ошибка при обработке запроса",
            Code = "500",
            ExceptionName = exception.GetType().Name,
            ExceptionMessage = exception.Message,
            
            Stacktrace = env.IsDevelopment()
                ? exception.StackTrace?.Split('\n').Select(s => s.Trim()).ToList() ?? []
                : []
        };

        if (exception is ChatNotFoundException)
        {
            errorResponse.Code = "404";
            errorResponse.Description = "Чат не существует";
            context.Result = new NotFoundObjectResult(errorResponse);
        }
        else if (exception is LinkNotFoundException)
        {
            errorResponse.Code = "404";
            errorResponse.Description = "Чат не существует или ссылка не найдена";
            context.Result = new NotFoundObjectResult(errorResponse);
        }
        else if (exception is ChatAlreadyExistsException or LinkAlreadyTrackedException)
        {
            errorResponse.Code = "409";
            errorResponse.Description = exception is ChatAlreadyExistsException
                ? "Чат уже существует"
                : "Ссылка уже отслеживается";

            context.Result = new ConflictObjectResult(errorResponse);
        }
        else
        {
            context.Result = new ObjectResult(errorResponse) { StatusCode = 500 };
        }

        context.ExceptionHandled = true;
    }
}