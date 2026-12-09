using System.Text.Json;
using API.Middlewares;
using Application.Common.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Tests;

public class ExceptionMiddlewareTests
{
    private static async Task<(int Status, string Message)> Handle(Exception error)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await new ExceptionMiddleware(_ => throw error, NullLogger<ExceptionMiddleware>.Instance).InvokeAsync(context);

        context.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, body.RootElement.GetProperty("Message").GetString()!);
    }

    [Fact]
    public async Task A_message_written_for_the_user_reaches_the_user()
    {
        Assert.Equal((500, "Masa tapılmadı."), await Handle(new Exception("Masa tapılmadı.")));
        Assert.Equal((400, "Seçim edin."), await Handle(new BadRequestException("Seçim edin.")));
        Assert.Equal((404, "Sifariş tapılmadı."), await Handle(new NotFoundException("Sifariş tapılmadı.")));
    }

    [Theory]
    [InlineData("The DELETE statement conflicted with the REFERENCE constraint \"FK_Orders_Employees_WaiterId\".", "silmək olmur")]
    [InlineData("23503: update or delete on table \"Employees\" violates foreign key constraint", "silmək olmur")]
    [InlineData("Cannot insert duplicate key row in object 'dbo.Warehouses'.", "artıq mövcuddur")]
    [InlineData("23505: duplicate key value violates unique constraint \"IX_Warehouses_Name\"", "artıq mövcuddur")]
    public async Task A_refusal_of_the_database_says_what_the_user_can_do(string reason, string expected)
    {
        var (_, message) = await Handle(new DbUpdateException("An error occurred while saving the entity changes.", new Exception(reason)));

        Assert.Contains(expected, message);
        Assert.DoesNotContain("FK_", message);
    }

    [Fact]
    public async Task The_technical_text_of_an_unexpected_failure_is_not_shown()
    {
        var failures = new Exception[]
        {
            new InvalidOperationException("The LINQ expression 'DbSet<User>' could not be translated."),
            new NullReferenceException(),
            new DbUpdateException("An error occurred while saving the entity changes.", new Exception("FK_Orders_Tables")),
        };

        foreach (var failure in failures)
        {
            var (status, message) = await Handle(failure);

            Assert.Equal(500, status);
            Assert.DoesNotContain(failure.Message, message);
            Assert.StartsWith("Əməliyyat alınmadı", message);
        }
    }
}
