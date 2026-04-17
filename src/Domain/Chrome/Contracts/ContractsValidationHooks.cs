using System;
using System.Linq;
using System.Reflection;

namespace AiteProfiles.Domain.Chrome.Contracts;

public static class ContractsValidationHooks
{
    public static void ValidateContractsShape()
    {
        ValidateProfileScannerDefaults();
        ValidateApiBrowserActionsMembers();
        ValidateBrowserLaunchActionsMembers();
    }

    private static void ValidateProfileScannerDefaults()
    {
        var method = typeof(IProfileScanner).GetMethod(nameof(IProfileScanner.ScanProfiles))
            ?? throw new InvalidOperationException("IProfileScanner.ScanProfiles method is missing.");

        var parameters = method.GetParameters();
        if (parameters.Length != 3)
        {
            throw new InvalidOperationException("IProfileScanner.ScanProfiles must have 3 parameters.");
        }

        if (!parameters[0].HasDefaultValue || parameters[0].DefaultValue is not null)
        {
            throw new InvalidOperationException("IProfileScanner.ScanProfiles cache must default to null.");
        }

        if (!parameters[1].HasDefaultValue || parameters[1].DefaultValue is not true)
        {
            throw new InvalidOperationException("IProfileScanner.ScanProfiles includeStats must default to true.");
        }

        if (!parameters[2].HasDefaultValue)
        {
            throw new InvalidOperationException("IProfileScanner.ScanProfiles cancellationToken must have a default value.");
        }
    }

    private static void ValidateApiBrowserActionsMembers()
    {
        var expected = new[]
        {
            nameof(IApiBrowserActions.OpenProfileInChrome),
            nameof(IApiBrowserActions.OpenProfileInIncognito),
            nameof(IApiBrowserActions.OpenGmailCompose),
        };

        var actual = typeof(IApiBrowserActions).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Select(method => method.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        var sortedExpected = expected.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        if (!actual.SequenceEqual(sortedExpected, StringComparer.Ordinal))
        {
            throw new InvalidOperationException("IApiBrowserActions method set differs from expected integration-facing names.");
        }
    }

    private static void ValidateBrowserLaunchActionsMembers()
    {
        var expectedOwn = new[]
        {
            nameof(IBrowserLaunchActions.OpenUrlsInProfile),
            nameof(IBrowserLaunchActions.OpenProfilePicker),
            nameof(IBrowserLaunchActions.OpenGmail),
            nameof(IBrowserLaunchActions.OpenGoogleDrive),
            nameof(IBrowserLaunchActions.OpenGemini),
            nameof(IBrowserLaunchActions.OpenGoogleAccountSettings),
            nameof(IBrowserLaunchActions.OpenFolder),
        };

        var ownMethods = typeof(IBrowserLaunchActions).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(method => method.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        var sortedExpectedOwn = expectedOwn.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        if (!ownMethods.SequenceEqual(sortedExpectedOwn, StringComparer.Ordinal))
        {
            throw new InvalidOperationException("IBrowserLaunchActions declared method set differs from expected integration-facing names.");
        }

        if (!typeof(IApiBrowserActions).IsAssignableFrom(typeof(IBrowserLaunchActions)))
        {
            throw new InvalidOperationException("IBrowserLaunchActions must extend IApiBrowserActions.");
        }
    }
}
