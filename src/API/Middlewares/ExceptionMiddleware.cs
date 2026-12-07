using System.Net;
using System.Text.Json;
using Application.Common.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace API.Middlewares;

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
        catch (ValidationException ex)
        {
            var errors = ex.Errors
                .Select(x => new
                {
                    Property = x.PropertyName,
                    // The rejected value is left out on purpose: it may be a password.
                    Error = x.ErrorMessage
                })
                .ToList();

            _logger.LogWarning(
                "Validation xətası baş verdi. Path: {Path}, Method: {Method}, Errors: {@Errors}",
                context.Request.Path,
                context.Request.Method,
                errors);

            context.Response.Clear();
            context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
            context.Response.ContentType = "application/json";

            var response = new
            {
                Success = false,
                Message = "Validation failed",
                Errors = errors.Select(x => x.Error).ToList()
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(response));
        }
        catch (BadRequestException ex)
        {
            _logger.LogWarning(
                ex,
                "Bad request xətası baş verdi. Path: {Path}, Method: {Method}",
                context.Request.Path,
                context.Request.Method);

            context.Response.Clear();
            context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
            context.Response.ContentType = "application/json";

            var response = new
            {
                Success = false,
                Message = ex.Message
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(response));
        }
        catch (NotFoundException ex)
        {
            _logger.LogWarning(
                ex,
                "Not found xətası baş verdi. Path: {Path}, Method: {Method}",
                context.Request.Path,
                context.Request.Method);

            context.Response.Clear();
            context.Response.StatusCode = (int)HttpStatusCode.NotFound;
            context.Response.ContentType = "application/json";

            var response = new
            {
                Success = false,
                Message = ex.Message
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(response));
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Someone else changed the same record first (a debt paid and sold on at the same moment, say).
            _logger.LogWarning(ex, "Eyni anda dəyişiklik. Path: {Path}, Method: {Method}",
                context.Request.Path, context.Request.Method);

            context.Response.Clear();
            context.Response.StatusCode = (int)HttpStatusCode.Conflict;
            context.Response.ContentType = "application/json";

            var response = new
            {
                Success = false,
                Message = "Məlumat eyni anda dəyişdirildi. Yenidən cəhd edin."
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(response));
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Gözlənilməz xəta baş verdi. Path: {Path}, Method: {Method}",
                context.Request.Path,
                context.Request.Method);

            context.Response.Clear();
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
            context.Response.ContentType = "application/json";

            var response = new
            {
                Success = false,
                Message = ex.Message
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(response));
        }
    }
}