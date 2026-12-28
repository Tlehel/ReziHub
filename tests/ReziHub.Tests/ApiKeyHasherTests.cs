using ReziHub.Api.Infrastructure.Auth;

namespace ReziHub.Tests;

public class ApiKeyHasherTests
{
    [Fact]
    public void Hash_SameKey_IsDeterministicLowercaseSha256()
    {
        const string key = "abc";
        const string expectedSha256 = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";

        var firstHash = ApiKeyHasher.Hash(key);
        var secondHash = ApiKeyHasher.Hash(key);

        Assert.Equal(64, firstHash.Length);
        Assert.Equal(firstHash.ToLowerInvariant(), firstHash);
        Assert.Equal(firstHash, secondHash);
        Assert.Equal(expectedSha256, firstHash);
    }

    [Fact]
    public void Hash_DifferentKeys_ProducesDifferentHashes()
    {
        var hashA = ApiKeyHasher.Hash("rezihub-key-alpha");
        var hashB = ApiKeyHasher.Hash("rezihub-key-beta");

        Assert.NotEqual(hashA, hashB);
    }
}
