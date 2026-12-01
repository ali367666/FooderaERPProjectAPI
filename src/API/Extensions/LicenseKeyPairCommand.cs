using Infrastructure.Services;

namespace API.Extensions;

public static class LicenseKeyPairCommand
{
    private const string Argument = "--generate-license-keypair";

    /// <summary>Prints a new licensing key pair when asked to on the command line; the web app is then not started.</summary>
    public static bool TryRun(string[] args)
    {
        if (!args.Contains(Argument))
            return false;

        var (privatePem, publicPem) = LicenseKeyService.GenerateKeyPair();
        Console.WriteLine("# Licensing:PrivateKeyPem — central server ONLY, keep secret:");
        Console.WriteLine(privatePem);
        Console.WriteLine("# Licensing:PublicKeyPem — every installation:");
        Console.WriteLine(publicPem);
        return true;
    }
}
