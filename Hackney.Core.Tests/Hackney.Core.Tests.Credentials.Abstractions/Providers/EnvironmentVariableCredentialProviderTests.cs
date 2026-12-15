using AwesomeAssertions;
using Hackney.Core.Credentials;
using Xunit;

namespace Hackney.Core.Credentials.Abstractions.Tests;

public sealed class EnvironmentVariableCredentialProviderTests
{
    #region Constructor

    [Fact]
    public void Constructor_WhenLookupDelegateIsNull_ThrowsArgumentNullException()
    {
        // arrange
        Action createEnvironmentVariableCredentialProvider =
            () => new EnvironmentVariableCredentialProvider(null!);

        // act, assert
        createEnvironmentVariableCredentialProvider.Should().Throw<ArgumentNullException>();
    }

    #endregion

    #region GetValueAsync

    [Fact]
    public async Task GetValueAsync_WhenVariableExists_ReturnsValue()
    {
        // arrange
        // here and in later tests this uses the internal constructor not available via public interface because we don't want to
        // pollute the shared environment by setting environment variable for the system environment to pick up. instead we use
        // a dummy delegate replacement for Environment.GetEnvironmentVariable to preserve the purity of parallel test runs.
        var environmentVariableCredentialProvider = new EnvironmentVariableCredentialProvider(
            environmentVariableName => environmentVariableName == "VENDOR_API_KEY" ? "super-secret-key" : null);

        // act
        var credentialValue = await environmentVariableCredentialProvider.GetValueAsync(
            "VENDOR_API_KEY",
            TestContext.Current.CancellationToken);

        // assert
        credentialValue.Should().Be("super-secret-key");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetValueAsync_WhenVariableIsMissingOrBlank_ThrowsInvalidOperationException(string? storedCredentialValue)
    {
        // arrange
        // to add to the previous tests's comment, this internal constructor as can be seen here, simplifies the testing as well.
        var environmentVariableCredentialProvider =
            new EnvironmentVariableCredentialProvider(_ => storedCredentialValue);

        // act
        Func<Task> getCredentialValue =
            () => environmentVariableCredentialProvider.GetValueAsync(
                "MISSING_KEY",
                TestContext.Current.CancellationToken);

        // assert
        var environmentVariableCredentialException =
            await getCredentialValue.Should().ThrowAsync<InvalidOperationException>();

        environmentVariableCredentialException.Which.Message.Should().Contain("MISSING_KEY");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetValueAsync_WhenKeyIsNullOrWhiteSpace_ThrowsArgumentException(string? invalidCredentialKey)
    {
        // arrange
        var environmentVariableCredentialProvider =
            new EnvironmentVariableCredentialProvider(_ => "value");

        // act
        Func<Task> getCredentialValue =
            () => environmentVariableCredentialProvider.GetValueAsync(
                invalidCredentialKey!,
                TestContext.Current.CancellationToken);

        // assert
        await getCredentialValue.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task GetValueAsync_WhenCancelled_ThrowsOperationCanceledExceptionWithoutCallingLookup()
    {
        // arrange
        var environmentVariableLookupCalled = false;
        var environmentVariableCredentialProvider = new EnvironmentVariableCredentialProvider(_ =>
        {
            environmentVariableLookupCalled = true;
            return "value";
        });

        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();

        // act
        Func<Task> retrieveCredentialValueWithCancelledToken =
            () => environmentVariableCredentialProvider.GetValueAsync(
                "VENDOR_API_KEY",
                cancellationTokenSource.Token);

        // assert
        await retrieveCredentialValueWithCancelledToken.Should().ThrowAsync<OperationCanceledException>();
        environmentVariableLookupCalled.Should().BeFalse();
    }

    #endregion

    #region ParameterlessConstructor

    [Fact]
    public async Task ParameterlessConstructor_ReadsFromProcessEnvironment()
    {
        // arrange
        var environmentVariableName = $"HACKNEY_TEST_SECRET_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(environmentVariableName, "process-secret");

        try
        {
            var environmentVariableCredentialProvider = new EnvironmentVariableCredentialProvider();

            // act
            var credentialValue =
                await environmentVariableCredentialProvider.GetValueAsync(
                    environmentVariableName,
                    TestContext.Current.CancellationToken);

            // assert
            credentialValue.Should().Be("process-secret");
        }
        finally
        {
            Environment.SetEnvironmentVariable(environmentVariableName, null);
        }
    }

    #endregion
}
