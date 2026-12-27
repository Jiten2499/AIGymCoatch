using FluentAssertions;
using LifeFitAI.Application.Identity.Password;
using LifeFitAI.Application.Identity.Register;
using LifeFitAI.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace LifeFitAI.Application.Tests.Identity;

public sealed class PasswordPolicyTests
{
    private readonly PasswordPolicy _policy = new(Options.Create(new PasswordOptions()));

    [Theory]
    [InlineData("Abcde1!x", true)]
    [InlineData("Abcd1!x", false)]
    [InlineData("abcde1!x", false)]
    [InlineData("ABCDE1!X", false)]
    [InlineData("Abcdef!x", false)]
    [InlineData("Abcdef1x", false)]
    [InlineData("", false)]
    public void Password_RequiresEightCharactersAndEveryCharacterType(string password, bool valid)
    {
        _policy.IsValid(password).Should().Be(valid);
        new RegisterCommandValidator(_policy)
            .Validate(new RegisterCommand("ada@example.com", password, "Ada", "Lovelace", null))
            .IsValid.Should().Be(valid);
        new ResetPasswordCommandValidator(_policy)
            .Validate(new ResetPasswordCommand("token", password))
            .IsValid.Should().Be(valid);
    }

    [Fact]
    public void InvalidPassword_ReturnsEachFailedRequirement()
    {
        _policy.ErrorFor("abc").Should().Be(
            "Password must be at least 8 characters. Password must include an uppercase letter. Password must include a number. Password must include a special character.");
        _policy.ErrorFor("").Should().Be("Enter a password.");

        var result = new ResetPasswordCommandValidator(_policy).Validate(new ResetPasswordCommand("", "abcde1!x"));
        result.Errors.Select(error => error.ErrorMessage).Should().Contain("Password must include an uppercase letter.");
        result.Errors.Select(error => error.ErrorMessage).Should().Contain("This password link is missing a token. Open the link from your email again.");
    }
}
