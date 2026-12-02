using System.Text.RegularExpressions;
using Valdren.Server.Accounts;

namespace Valdren.Tests;

/// <summary>
/// Hash Argon2id. Os testes usam parâmetros baixos, para rodar rápido; só um
/// confere os parâmetros padrão.
/// </summary>
public class PasswordHasherTests
{
    private static readonly Argon2Parameters Fast = new(1024, 1, 1);

    private readonly PasswordHasher _hasher = new(Fast);

    [Fact]
    public void Hash_ThenVerify_AcceptsRightPasswordAndRejectsWrong()
    {
        var stored = _hasher.Hash("senha-boa-1");

        Assert.True(_hasher.Verify("senha-boa-1", stored));
        Assert.False(_hasher.Verify("senha-boa-2", stored));
        Assert.False(_hasher.Verify("SENHA-BOA-1", stored));
        Assert.False(_hasher.Verify(string.Empty, stored));
        Assert.False(_hasher.Verify(null, stored));
    }

    [Fact]
    public void Hash_UsesNewSaltEachTime()
    {
        var first = _hasher.Hash("senha-boa-1");
        var second = _hasher.Hash("senha-boa-1");

        Assert.NotEqual(first, second);
        Assert.NotEqual(first.Split('$')[4], second.Split('$')[4]);
        Assert.True(_hasher.Verify("senha-boa-1", first));
        Assert.True(_hasher.Verify("senha-boa-1", second));
    }

    [Fact]
    public void Hash_HasPhcFormatWithParametersSaltAndHash()
    {
        var stored = _hasher.Hash("senha-boa-1");

        var match = Regex.Match(
            stored,
            @"^\$argon2id\$v=19\$m=1024,t=1,p=1\$(?<salt>[A-Za-z0-9+/]+)\$(?<hash>[A-Za-z0-9+/]+)$");
        Assert.True(match.Success, stored);
        Assert.Equal(PasswordHasher.SaltLength, FromBase64(match.Groups["salt"].Value).Length);
        Assert.Equal(PasswordHasher.HashLength, FromBase64(match.Groups["hash"].Value).Length);
        Assert.DoesNotContain("senha-boa-1", stored);
    }

    [Fact]
    public void Default_Is64MiB3IterationsParallelism1AndIsWrittenInTheHash()
    {
        Assert.Equal(new Argon2Parameters(65536, 3, 1), Argon2Parameters.Default);

        var hasher = new PasswordHasher();
        var stored = hasher.Hash("senha-boa-1");

        Assert.StartsWith("$argon2id$v=19$m=65536,t=3,p=1$", stored);
        Assert.True(hasher.Verify("senha-boa-1", stored));
    }

    [Fact]
    public void Verify_ReadsParametersFromStoredText()
    {
        // Hash feito com parâmetros diferentes dos atuais ainda verifica.
        var old = new PasswordHasher(new Argon2Parameters(2048, 2, 2)).Hash("senha-antiga");

        Assert.StartsWith("$argon2id$v=19$m=2048,t=2,p=2$", old);
        Assert.True(_hasher.Verify("senha-antiga", old));
        Assert.False(_hasher.Verify("senha-outra", old));
    }

    [Fact]
    public void NeedsRehash_IsTrueOnlyForOtherParameters()
    {
        var current = _hasher.Hash("senha-boa-1");
        var old = new PasswordHasher(new Argon2Parameters(2048, 2, 1)).Hash("senha-boa-1");

        Assert.False(_hasher.NeedsRehash(current));
        Assert.True(_hasher.NeedsRehash(old));
        Assert.True(_hasher.NeedsRehash("não é hash"));
        Assert.True(_hasher.NeedsRehash(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("texto qualquer")]
    [InlineData("$argon2i$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=16$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=1024,t=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=x,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=-1,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=1024,t=0,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=1024,t=1,p=0$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=99999999,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=1024,t=1,p=1$$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$")]
    [InlineData("$argon2id$v=19$m=1024,t=1,p=1$***$aGFzaGhhc2hoYXNoaGFzaA")]
    [InlineData("$argon2id$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA$extra")]
    [InlineData("$argon2id$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA==")]
    public void Verify_MalformedStoredText_ReturnsFalseWithoutThrowing(string stored)
    {
        Assert.False(_hasher.Verify("senha-boa-1", stored));
    }

    [Fact]
    public void Verify_NullStoredText_ReturnsFalse()
    {
        Assert.False(_hasher.Verify("senha-boa-1", null));
    }

    [Fact]
    public void Verify_TamperedHash_ReturnsFalse()
    {
        var stored = _hasher.Hash("senha-boa-1");
        var parts = stored.Split('$');
        var hash = FromBase64(parts[5]);
        hash[0] ^= 1;
        parts[5] = Convert.ToBase64String(hash).TrimEnd('=');

        Assert.False(_hasher.Verify("senha-boa-1", string.Join('$', parts)));
    }

    [Fact]
    public void Constructor_RejectsParametersOutOfLimits()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordHasher(new Argon2Parameters(1024, 0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PasswordHasher(new Argon2Parameters(4, 1, 1)));
    }

    private static byte[] FromBase64(string text) =>
        Convert.FromBase64String(text.PadRight(text.Length + ((4 - (text.Length % 4)) % 4), '='));
}
