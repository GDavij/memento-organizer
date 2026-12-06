using MementoOrganizer.Application.Validators.Requests.Notes;
using MementoOrganizer.Application.Validators.Requests.Users;
using MementoOrganizer.Domain.Models.Requests.Notes;
using MementoOrganizer.Domain.Models.Requests.Users;
using Shouldly;

namespace MementoOrganizer.Tests.Unit;

public sealed class RequestValidatorTests
{
    [Fact]
    public void CreateUserValidator_ShouldPass_WhenEmailAndLongPassphraseAreValid()
    {
        // Arrange
        var request = new CreateUserRequest { Email = "person@example.com", Passphrase = "0123456789abcdef" };

        // Act
        var result = new CreateUserRequestValidator().Validate(request);

        // Assert
        result.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null, "0123456789abcdef")]
    [InlineData("not-an-email", "0123456789abcdef")]
    [InlineData("person@example.com", null)]
    [InlineData("person@example.com", "short")]
    public void CreateUserValidator_ShouldFail_WhenEmailOrPassphraseIsInvalid(string? email, string? passphrase)
    {
        // Arrange
        var request = new CreateUserRequest { Email = email, Passphrase = passphrase };

        // Act
        var result = new CreateUserRequestValidator().Validate(request);

        // Assert
        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void CreateNoteValidator_ShouldFail_WhenNameIsMissing()
    {
        // Arrange
        var request = new CreateNoteRequest { Description = "no name" };

        // Act
        var result = new CreateNoteRequestValidator().Validate(request);

        // Assert
        result.IsValid.ShouldBeFalse();
    }
}
