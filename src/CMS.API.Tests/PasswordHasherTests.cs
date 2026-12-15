using CMS.API.Infrastructure;

namespace CMS.API.Tests;

public class PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Hash_IsSalted_AndFitsThePasswordHashColumn()
    {
        var first = _hasher.Hash("S3cret-pass");
        var second = _hasher.Hash("S3cret-pass");

        Assert.NotEqual(first, second);
        Assert.DoesNotContain("S3cret-pass", first);
        Assert.InRange(first.Length, 1, 800); // dbo.AppUser.PasswordHash is nvarchar(800)
    }

    [Fact]
    public void Verify_AcceptsTheRightPasswordOnly()
    {
        var hash = _hasher.Hash("S3cret-pass");

        Assert.True(_hasher.Verify(hash, "S3cret-pass"));
        Assert.False(_hasher.Verify(hash, "s3cret-pass"));
    }

    [Fact]
    public void Verify_ReturnsFalseForHashesInAnotherFormat()
    {
        // e.g. a 64-char hex digest written by another system
        Assert.False(_hasher.Verify(new string('a', 64), "anything"));
        Assert.False(_hasher.Verify("not base64 !!", "anything"));
    }
}
