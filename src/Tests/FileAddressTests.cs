using System.Text.Json;
using API.Serialization;
using Infrastructure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>A stored picture is shown from the address the browser is using now, not the one it had when uploaded.</summary>
public class FileAddressTests
{
    private const string Stored = "http://192.168.0.6:9002/foodera-files/plov.jpg";

    private static FileAddress Address(string? publicEndpoint, string? browsedAt)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Minio:Endpoint"] = "localhost:9002",
            ["Minio:PublicEndpoint"] = publicEndpoint,
            ["Minio:Bucket"] = "foodera-files",
        }).Build();
        var accessor = Substitute.For<IHttpContextAccessor>();
        HttpContext? context = null;
        if (browsedAt is not null)
        {
            context = new DefaultHttpContext();
            context.Request.Host = new HostString(browsedAt, 5167);
        }
        accessor.HttpContext.Returns(context);
        return new FileAddress(configuration, accessor);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("192.168.0.5")]
    public void An_old_address_is_replaced_by_the_one_the_browser_used(string browsedAt) =>
        Assert.Equal($"http://{browsedAt}:9002/foodera-files/plov.jpg", Address("{host}:9002", browsedAt).Current(Stored));

    [Fact]
    public void A_fixed_public_address_is_used_for_everyone() =>
        Assert.Equal("http://files.example.az/foodera-files/plov.jpg", Address("files.example.az", "localhost").Current(Stored));

    [Theory]
    [InlineData("https://example.com/photos/plov.jpg")]                  // someone else's picture
    [InlineData("http://example.com/x?u=/foodera-files/plov.jpg")]
    [InlineData("/foodera-files/plov.jpg")]
    [InlineData("Plov")]
    [InlineData("")]
    public void Anything_that_is_not_our_stored_file_is_left_alone(string value) =>
        Assert.Equal(value, Address("{host}:9002", "192.168.0.5").Current(value));

    [Fact]
    public void Without_a_browser_or_a_setting_the_stored_address_stays()
    {
        Assert.Equal(Stored, Address("{host}:9002", null).Current(Stored));
        Assert.Equal(Stored, Address(null, "192.168.0.5").Current(Stored));
    }

    [Fact]
    public void A_new_upload_gets_an_address_that_can_be_opened()
    {
        Assert.Equal("http://192.168.0.5:9002/foodera-files/a.png", Address("{host}:9002", "192.168.0.5").For("a.png"));
        Assert.Equal("http://localhost:9002/foodera-files/a.png", Address("{host}:9002", null).For("a.png"));
        Assert.Equal("http://localhost:9002/foodera-files/a.png", Address(null, "192.168.0.5").For("a.png"));
    }

    [Fact]
    public void Responses_carry_the_current_address_and_keep_other_text_nulls_and_keys()
    {
        var options = new JsonSerializerOptions { Converters = { new FileUrlJsonConverter(Address("{host}:9002", "192.168.0.5")) } };
        var response = new { image = Stored, name = "Plov", logo = (string?)null, byName = new Dictionary<string, int> { ["Plov"] = 1 } };

        var json = JsonSerializer.Serialize(response, options);

        Assert.Equal("""{"image":"http://192.168.0.5:9002/foodera-files/plov.jpg","name":"Plov","logo":null,"byName":{"Plov":1}}""", json);
        Assert.Equal(1, JsonSerializer.Deserialize<Dictionary<string, int>>("""{"Plov":1}""", options)!["Plov"]);
        Assert.Equal(Stored, JsonSerializer.Deserialize<string>($"\"{Stored}\"", options));      // what is sent in is not touched
    }
}
