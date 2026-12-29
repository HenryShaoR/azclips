// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Microsoft.Azure.Azclips.Extensions.Compute.Processors;

using System.Text;
using Core.Abstractions;

internal static class OSProfileResolver
{
    private const int MaxWindowsComputerNameLength = 15;
    private const int MaxLinuxComputerNameLength = 64;

    // Counted before base64 encoding, as the service does.
    private const int MaxCustomDataBytes = 65535;

    internal static ResolvedLinuxProfile? Resolve(
        IReadOnlyList<string> sshKeyValues,
        string adminUsername,
        string? adminPassword)
    {
        if (sshKeyValues.Count == 0)
        {
            return null;
        }

        var authorizedKeysPath = $"/home/{adminUsername}/.ssh/authorized_keys";
        return new ResolvedLinuxProfile
        {
            DisablePasswordAuthentication = string.IsNullOrWhiteSpace(adminPassword),
            SshPublicKeyPaths = sshKeyValues.Select(_ => authorizedKeysPath).ToList(),
            SshPublicKeyData = sshKeyValues.Select(ResolveSshKeyValue).ToList()
        };
    }

    private static string ResolveSshKeyValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw AzclipsErrorException.UsageError("SSH public key value cannot be empty.");
        }

        var trimmedValue = value.Trim();
        var keyData = File.Exists(trimmedValue)
            ? File.ReadAllText(trimmedValue).Trim()
            : trimmedValue;

        return keyData;
    }

    /// <summary>
    /// Returns the host name for the OS profile: the requested computer name, or the VM name when none is given.
    /// A VM name can be longer than a host name may be, so the length is checked either way.
    /// </summary>
    internal static string ResolveComputerName(string? computerName, string vmName, string operatingSystemType)
    {
        if (computerName is not null && string.IsNullOrWhiteSpace(computerName))
        {
            throw AzclipsErrorException.UsageError("Computer name must not be empty or whitespace.");
        }

        string hostName = computerName?.Trim() ?? vmName;
        int maxLength = operatingSystemType.Equals(OperatingSystemTypes.Windows, StringComparison.OrdinalIgnoreCase)
            ? MaxWindowsComputerNameLength
            : MaxLinuxComputerNameLength;
        if (hostName.Length > maxLength)
        {
            throw AzclipsErrorException.UsageError(
                $"'{hostName}' is longer than the {maxLength} characters a {operatingSystemType} computer name can have. Use --computer-name to set a shorter one.");
        }

        return hostName;
    }

    /// <summary>
    /// Returns the custom data as the base64 string the service expects, or null when none is given.
    /// <paramref name="customData"/> is text or a file path, like an SSH public key.
    /// </summary>
    internal static string? ResolveCustomData(string? customData)
    {
        if (string.IsNullOrWhiteSpace(customData))
        {
            return null;
        }

        byte[] content = File.Exists(customData) ? ReadCustomDataFile(customData) : Encoding.UTF8.GetBytes(customData);
        if (content.Length is 0 or > MaxCustomDataBytes)
        {
            throw AzclipsErrorException.UsageError($"Custom data must be between 1 and {MaxCustomDataBytes} bytes.");
        }

        return Convert.ToBase64String(content);
    }

    private static byte[] ReadCustomDataFile(string path)
    {
        FileStream file = File.OpenRead(path);

        // One byte over the limit is enough for the size check to fail, so a larger file is never loaded whole.
        byte[] buffer = new byte[MaxCustomDataBytes + 1];
        int count = file.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return buffer[..count];
    }
}

internal sealed class ResolvedLinuxProfile
{
    public bool DisablePasswordAuthentication { get; init; }
    public List<string> SshPublicKeyPaths { get; init; } = [];
    public List<string> SshPublicKeyData { get; init; } = [];
}
