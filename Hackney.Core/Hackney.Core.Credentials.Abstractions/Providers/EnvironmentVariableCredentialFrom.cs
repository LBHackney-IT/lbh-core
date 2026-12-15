namespace Hackney.Core.Credentials;

public static class EnvironmentVariableCredentialFrom
{
    private static readonly EnvironmentVariableCredentialProvider Provider = new();

    extension(CredentialFrom)
    {
        public static CredentialReference EnvironmentVariable(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);

            return new CredentialReference(
                Source: "EnvironmentVariable",
                Key: name,
                Register: static _ => { },
                Resolve: static _ => Provider);
        }
    }
}
