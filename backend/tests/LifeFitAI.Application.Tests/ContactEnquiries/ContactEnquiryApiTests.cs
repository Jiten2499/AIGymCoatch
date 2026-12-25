using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using LifeFitAI.Application.Tests.Platform;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace LifeFitAI.Application.Tests.ContactEnquiries;

[Collection("LifeFitApi")]
public sealed class ContactEnquiryApiTests : IClassFixture<ContactLimitApiFactory>
{
    private readonly ContactLimitApiFactory _factory;

    public ContactEnquiryApiTests(ContactLimitApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Public_endpoint_validates_input_and_is_rate_limited()
    {
        using var client = _factory.CreateClient();
        var body = new { fullName = "", email = "bad", phoneNumber = "1", enquiryType = "General", message = "", privacyConsent = false, tenantId = Guid.NewGuid() };

        var first = await client.PostAsJsonAsync("/api/v1/public/contact-enquiries", body);
        var second = await client.PostAsJsonAsync("/api/v1/public/contact-enquiries", body);

        first.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        second.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Theory]
    [InlineData("/api/v1/platform/contact-enquiries")]
    [InlineData("/api/v1/platform/contact-enquiries/export")]
    [InlineData("/api/v1/platform/contact-enquiry-settings")]
    public async Task Super_admin_endpoints_require_authentication(string path)
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

public sealed class ContactLimitApiFactory : WebApplicationFactory<Program>
{
    static ContactLimitApiFactory() => TestHost.Configure();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("RateLimit:ContactPermitLimit", "1");
        builder.UseSetting("RateLimit:GlobalPermitLimit", "50");
    }
}
