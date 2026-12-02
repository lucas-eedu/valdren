using Valdren.Server.Accounts;
using Valdren.Server.Network;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Serviço de contas com o repositório falso em memória e hash com
/// parâmetros baixos.
/// </summary>
public class AccountServiceTests
{
    private const string Password = "senha-boa-1";

    private readonly FakeAccountRepository _repository = new();
    private readonly StringWriter _log = new();
    private readonly AccountService _service;

    public AccountServiceTests()
    {
        _service = new AccountService(_repository, new PasswordHasher(new Argon2Parameters(1024, 1, 1)), _log);
    }

    [Fact]
    public async Task Create_ThenVerify_LogsInWithStoredUsername()
    {
        Assert.Equal(AccountOutcome.Created(), await _service.CreateAsync("Aldric_1", Password));

        var outcome = await _service.VerifyAsync("ALDRIC_1", Password);

        var account = Assert.Single(_repository.Accounts);
        Assert.Equal(AccountOutcome.LoggedIn(account.Id, "Aldric_1"), outcome);
        Assert.Equal("ALDRIC_1", account.NormalizedUsername);
        Assert.Equal(TimeSpan.Zero, account.CreatedAt.Offset);
        Assert.StartsWith("$argon2id$v=19$", account.PasswordHash);
        Assert.DoesNotContain(Password, account.PasswordHash);
    }

    [Fact]
    public async Task WrongPassword_IsInvalidCredentials()
    {
        await _service.CreateAsync("Aldric", Password);

        Assert.Equal(
            AccountOutcome.Failed(AccountOperation.Login, RejectReason.InvalidCredentials),
            await _service.VerifyAsync("Aldric", "senha-errada"));
    }

    [Fact]
    public async Task UnknownUser_IsInvalidCredentialsAndStillComputesAHash()
    {
        var before = _service.HashesComputed;

        var outcome = await _service.VerifyAsync("Ninguem", Password);

        Assert.Equal(AccountOutcome.Failed(AccountOperation.Login, RejectReason.InvalidCredentials), outcome);
        Assert.Equal(before + 1, _service.HashesComputed);
    }

    [Fact]
    public async Task WrongPasswordAndUnknownUser_GiveTheSameAnswer()
    {
        await _service.CreateAsync("Aldric", Password);

        var wrong = await _service.VerifyAsync("Aldric", "senha-errada");
        var unknown = await _service.VerifyAsync("Ninguem", Password);
        var invalid = await _service.VerifyAsync("x", Password);

        Assert.Equal(wrong, unknown);
        Assert.Equal(wrong, invalid);
    }

    [Theory]
    [InlineData("aldric")]
    [InlineData("ALDRIC")]
    [InlineData("Aldric")]
    public async Task CreateWithSameUsernameInOtherCase_IsUsernameTaken(string again)
    {
        await _service.CreateAsync("Aldric", Password);

        Assert.Equal(
            AccountOutcome.Failed(AccountOperation.CreateAccount, RejectReason.UsernameTaken),
            await _service.CreateAsync(again, "outra-senha-1"));
        Assert.Single(_repository.Accounts);
    }

    [Fact]
    public async Task CreateLosingTheRaceOnInsert_IsUsernameTaken()
    {
        await _service.CreateAsync("Aldric", Password);
        _repository.HideOnFind = true;

        Assert.Equal(
            AccountOutcome.Failed(AccountOperation.CreateAccount, RejectReason.UsernameTaken),
            await _service.CreateAsync("ALDRIC", Password));
    }

    [Theory]
    [InlineData("ab", Password)]
    [InlineData("Ana Maria", Password)]
    [InlineData("Aldric", "curta")]
    [InlineData(null, Password)]
    [InlineData("Aldric", null)]
    public async Task OutsideRules_IsInvalidCredentialsWithoutDatabase(string? username, string? password)
    {
        Assert.Equal(
            AccountOutcome.Failed(AccountOperation.CreateAccount, RejectReason.InvalidCredentials),
            await _service.CreateAsync(username, password));
        Assert.Equal(
            AccountOutcome.Failed(AccountOperation.Login, RejectReason.InvalidCredentials),
            await _service.VerifyAsync(username, password));
        Assert.Equal(0, _repository.Calls);
    }

    [Fact]
    public async Task DatabaseFailure_IsUnknownAndLogHasNoPassword()
    {
        _repository.FailWith = new InvalidOperationException("banco fora do ar");

        Assert.Equal(
            AccountOutcome.Failed(AccountOperation.CreateAccount, RejectReason.Unknown),
            await _service.CreateAsync("Aldric", "segredo123"));
        Assert.Equal(
            AccountOutcome.Failed(AccountOperation.Login, RejectReason.Unknown),
            await _service.VerifyAsync("Aldric", "segredo123"));

        var log = _log.ToString();
        Assert.Contains("banco fora do ar", log);
        Assert.DoesNotContain("segredo123", log);
    }

    [Fact]
    public void Constructor_RejectsZeroConcurrentHashes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new AccountService(_repository, new PasswordHasher(new Argon2Parameters(1024, 1, 1)), _log, 0));
    }

    [Fact]
    public void MaxConcurrentHashes_IsFour()
    {
        Assert.Equal(4, AccountService.MaxConcurrentHashes);
    }

    [Fact]
    public async Task QueuedAuthenticator_WritesOutcomeWithoutPasswordToQueue()
    {
        var commands = new CommandQueue();
        var authenticator = new QueuedAccountAuthenticator(_service, commands, _log);

        authenticator.Begin(3, AccountOperation.CreateAccount, "Aldric", "segredo123");
        var created = await commands.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(IncomingCommand.AccountCompleted(3, AccountOutcome.Created()), created);

        await authenticator.RunAsync(4, AccountOperation.Login, "aldric", "segredo123");
        Assert.True(commands.TryRead(out var loggedIn));
        Assert.Equal(IncomingCommandKind.AccountCompleted, loggedIn.Kind);
        Assert.Equal(4, loggedIn.SessionId);
        Assert.True(loggedIn.Account!.Success);
        Assert.Equal("Aldric", loggedIn.Account.Username);
        Assert.DoesNotContain("segredo123", loggedIn.ToString());
    }

    [Fact]
    public async Task QueuedAuthenticator_UnexpectedFailure_StillAnswersUnknown()
    {
        var commands = new CommandQueue();
        _repository.FailWith = new NotSupportedException("falha inesperada");
        var authenticator = new QueuedAccountAuthenticator(_service, commands, _log);

        await authenticator.RunAsync(5, AccountOperation.Login, "Aldric", Password);

        Assert.True(commands.TryRead(out var command));
        Assert.Equal(
            IncomingCommand.AccountCompleted(5, AccountOutcome.Failed(AccountOperation.Login, RejectReason.Unknown)),
            command);
    }
}
