using System.Security.Cryptography;
using System.Text;
using MementoOrganizer.Domain.Providers;
using MementoOrganizer.Domain.Services;
using MementoOrganizer.Infrastructure.Providers;
using MongoDB.Bson;
using Shouldly;

namespace MementoOrganizer.Tests.Unit;

public sealed class SecurityServiceTests
{
    private readonly SecurityService _sut = new();
    private readonly IIdentityProvider<ObjectId> _identity = new MongoIdentityProvider();

    [Fact]
    public void DerivePassphrase_ShouldMatchKnownPbkdf2Output_WhenInputsAreFixed()
    {
        // Arrange: golden value computed independently (Python hashlib.pbkdf2_hmac, SHA-512, 210000 iterations, 512 bytes).
        const string expectedHash = "4db56ee2f415a406574f9374866a2a05c9e5b4b3fab24c996120f72b6ba5f685";

        // Act
        var derived = _sut.DerivePassphrase("correct horse battery staple", "2024-01-01 00:00:00");

        // Assert: stored passphrases created before the Pbkdf2 migration keep authenticating.
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(derived))).ToLowerInvariant().ShouldBe(expectedHash);
    }

    [Fact]
    public void DerivePassphrase_ShouldGiveSameResult_WhenGivenStringOrItsUtf8Bytes()
    {
        // Arrange
        const string passphrase = "a sufficiently long passphrase";

        // Act
        var fromString = _sut.DerivePassphrase(passphrase, "salt");
        var fromBytes = _sut.DerivePassphrase(Encoding.UTF8.GetBytes(passphrase), "salt");

        // Assert
        fromBytes.ShouldBe(fromString);
    }

    [Fact]
    public async Task EncriptData_ShouldRoundTrip_WhenDecryptedWithSameKeyAndIv()
    {
        // Arrange
        const string content = "private note content";

        // Act
        var encrypted = await _sut.EncriptData(content, "key", "iv");
        var decrypted = await _sut.DecriptData(encrypted, "key", "iv");

        // Assert
        encrypted.ShouldNotBe(Encoding.UTF8.GetBytes(content));
        decrypted.ShouldBe(content);
    }

    [Fact]
    public async Task DecriptData_ShouldNotReturnPlaintext_WhenKeyIsDifferent()
    {
        // Arrange
        var encrypted = await _sut.EncriptData("private note content", "key", "iv");

        // Act
        string? result = null;
        try
        {
            result = await _sut.DecriptData(encrypted, "another key", "iv");
        }
        catch (CryptographicException)
        {
            // Padding failure is an acceptable outcome of a wrong key.
        }

        // Assert
        result.ShouldNotBe("private note content");
    }

    [Fact]
    public void TryParseToken_ShouldReturnIdAndPassphrase_WhenTokenWasGenerated()
    {
        // Arrange
        var id = ObjectId.GenerateNewId();
        var token = _sut.GenerateToken(id, "derived");

        // Act
        var parsed = _sut.TryParseToken(token, _identity);

        // Assert
        parsed.ShouldNotBeNull();
        parsed.Id.ShouldBe(id);
        parsed.Passphrase.ShouldBe("derived");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-jwt")]
    public void TryParseToken_ShouldReturnNull_WhenTokenIsMalformed(string? token)
    {
        // Arrange / Act
        var parsed = _sut.TryParseToken(token, _identity);

        // Assert
        parsed.ShouldBeNull();
    }
}
