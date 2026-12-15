using AwesomeAssertions;
using Hackney.Core.Credentials;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Hackney.Core.Credentials.Abstractions.Tests;

public sealed class ConfigurationCredentialProviderTests
{
    #region Constructor

    [Fact]
    public void Constructor_WhenConfigurationIsNull_ThrowsArgumentNullException()
    {
        // arrange
        Action createConfigurationCredentialProvider =
            () => new ConfigurationCredentialProvider(null!);

        // act, assert
        createConfigurationCredentialProvider.Should().Throw<ArgumentNullException>();
    }

    #endregion

    #region GetValueAsync

    [Theory]
    [InlineData("TenureApiToken", "token-123")]
    [InlineData("ExternalApis:Housing:ApiKey", "nested-secret-456")]
    public async Task GetValueAsync_WhenKeyExists_ReturnsValue(string credentialKey, string expectedCredentialValue)
    {
        // arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TenureApiToken"] = "token-123",
                ["ExternalApis:Housing:ApiKey"] = "nested-secret-456"
            })
            .Build();

        var credentialProvider = new ConfigurationCredentialProvider(configuration);

        // act
        var credentialValue = await credentialProvider.GetValueAsync(
            credentialKey,
            TestContext.Current.CancellationToken);

        // assert
        credentialValue.Should().Be(expectedCredentialValue);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetValueAsync_WhenValueIsMissingOrBlank_ThrowsInvalidOperationException(string? storedCredentialValue)
    {
        // arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["BlankKey"] = storedCredentialValue
            })
            .Build();

        var credentialProvider = new ConfigurationCredentialProvider(configuration);

        // act
        Func<Task> getCredentialValue = () => credentialProvider.GetValueAsync(
            "BlankKey",
            TestContext.Current.CancellationToken);

        // assert
        var configurationCredentialException =
            await getCredentialValue.Should().ThrowAsync<InvalidOperationException>();
        configurationCredentialException.Which.Message.Should().Contain("BlankKey");
    }

    [Fact]
    public async Task GetValueAsync_WhenKeyDoesNotExist_ThrowsInvalidOperationException()
    {
        // arrange
        var configuration = new ConfigurationBuilder().Build();
        var credentialProvider = new ConfigurationCredentialProvider(configuration);

        // act
        Func<Task> getCredentialValue = () => credentialProvider.GetValueAsync(
            "NonExistent:Key",
            TestContext.Current.CancellationToken);

        // assert
        var configurationCredentialException =
            await getCredentialValue.Should().ThrowAsync<InvalidOperationException>();
        configurationCredentialException.Which.Message.Should().Contain("NonExistent:Key");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetValueAsync_WhenKeyIsNullOrWhiteSpace_ThrowsArgumentException(string? invalidCredentialKey)
    {
        // arrange
        var configuration = new ConfigurationBuilder().Build();
        var credentialProvider = new ConfigurationCredentialProvider(configuration);

        // act
        Func<Task> getCredentialValue = () => credentialProvider.GetValueAsync(
            invalidCredentialKey!,
            TestContext.Current.CancellationToken);

        // assert
        await getCredentialValue.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task GetValueAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        // arrange
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Key"] = "value" })
            .Build();

        var credentialProvider = new ConfigurationCredentialProvider(configuration);

        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();

        // act
        Func<Task> getCredentialValue =
            () => credentialProvider.GetValueAsync("Key", cancellationTokenSource.Token);

        // assert
        await getCredentialValue.Should().ThrowAsync<OperationCanceledException>();
    }

    #endregion
}
