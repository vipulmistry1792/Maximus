using System;
using System.Security.Cryptography;
using System.Text;
using Maximus.Auth.Core.Services;
using FluentAssertions;
using Xunit;

namespace Maximus.Auth.Tests;

public class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new(useCapicomSha1: true);

    [Fact]
    public void HashPassword_WithCapicom_Produces32CharHexAndEmptySalt()
    {
        var password = "0000";
        var hash = _hasher.HashPassword(password, out var salt);

        hash.Should().NotBeNullOrWhiteSpace();
        hash.Length.Should().Be(32); // 32 hex chars for CAPICOM Algorithm = 1
        hash.Should().Be("E31EA632303BD762C159F2B9D6460DD0"); // Exact WinCC CAPICOM hash for "0000"
        salt.Should().BeEmpty(); // No salt for CAPICOM backward compatibility
    }

    [Fact]
    public void HashPassword_WithPbkdf2_GeneratesSaltAndHash_Successfully()
    {
        var pbkdf2Hasher = new PasswordHasher(useCapicomSha1: false);
        var password = "SuperSecret#123";
        var hash = pbkdf2Hasher.HashPassword(password, out var salt);

        hash.Should().NotBeNullOrWhiteSpace();
        salt.Should().NotBeNullOrWhiteSpace();
        salt.Length.Should().Be(64); // 32 bytes hex
        hash.Length.Should().Be(64); // 32 bytes hex

        var isValid = pbkdf2Hasher.VerifyPassword(password, hash, salt);
        isValid.Should().BeTrue();
    }

    [Fact]
    public void VerifyPassword_ValidPassword_ReturnsTrue()
    {
        var password = "MySecurePassword#2026";
        var hash = _hasher.HashPassword(password, out var salt);

        var isValid = _hasher.VerifyPassword(password, hash, salt);

        isValid.Should().BeTrue();
    }

    [Fact]
    public void VerifyPassword_WithLegacyCapicomMd2Hash_ReturnsTrue()
    {
        // "0000" hashed in WinCC via CAPICOM.HashedData with Algorithm = 1 (MD2 in CAPICOM)
        var password = "0000";
        var hash = "E31EA632303BD762C159F2B9D6460DD0";

        var isValid = _hasher.VerifyPassword(password, hash, null);
        isValid.Should().BeTrue();
    }

    [Fact]
    public void VerifyPassword_WrongPassword_ReturnsFalse()
    {
        var password = "MySecurePassword#2026";
        var hash = _hasher.HashPassword(password, out var salt);

        var isValid = _hasher.VerifyPassword("WrongPassword#999", hash, salt);

        isValid.Should().BeFalse();
    }

    [Fact]
    public void VerifyPassword_CapicomSha1_ReturnsTrue_AndIdentifiesAsLegacy()
    {
        var plain = "LegacyPass123";
        var sha1Hex = PasswordHasher.ComputeCapicomSha1(plain);

        // CAPICOM SHA-1 has empty/null salt
        var isLegacy = _hasher.IsLegacyHash(sha1Hex, null);
        var isValid = _hasher.VerifyPassword(plain, sha1Hex, null);

        isLegacy.Should().BeTrue();
        isValid.Should().BeTrue();
    }
}
