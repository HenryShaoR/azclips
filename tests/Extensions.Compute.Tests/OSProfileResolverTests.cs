// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Core.Abstractions;
using Microsoft.Azure.Azclips.Extensions.Compute.Processors;

namespace Extensions.Compute.Tests;

public class OSProfileResolverTests
{
    private const string LongVmName = "contoso-frontend-prod-01";

    [Fact]
    public void ResolveCustomData_Omitted_ReturnsNull()
    {
        Assert.Null(OSProfileResolver.ResolveCustomData(null));
    }

    [Fact]
    public void ResolveCustomData_Text_IsBase64Encoded()
    {
        Assert.Equal(
            "I2Nsb3VkLWNvbmZpZwpwYWNrYWdlczogW25naW54XQo=",
            OSProfileResolver.ResolveCustomData("#cloud-config\npackages: [nginx]\n"));
    }

    [Fact]
    public void ResolveCustomData_File_IsBase64Encoded()
    {
        string path = Path.ChangeExtension(typeof(OSProfileResolverTests).Assembly.Location, ".runtimeconfig.json");

        Assert.Equal(Convert.ToBase64String(File.ReadAllBytes(path)), OSProfileResolver.ResolveCustomData(path));
    }

    [Fact]
    public void ResolveCustomData_TextOverTheLimit_IsRejected()
    {
        Assert.Throws<UsageErrorException>(() => OSProfileResolver.ResolveCustomData(new string('a', 65536)));
    }

    [Fact]
    public void ResolveCustomData_FileOverTheLimit_IsRejected()
    {
        // Any file over 65,535 bytes will do; the extension's own assembly is one.
        string path = typeof(OSProfileResolver).Assembly.Location;
        Assert.True(new FileInfo(path).Length > 65535);

        Assert.Throws<UsageErrorException>(() => OSProfileResolver.ResolveCustomData(path));
    }

    [Theory]
    [InlineData(null, "web01", "Windows", "web01")]
    [InlineData("web01", LongVmName, "Windows", "web01")]
    [InlineData(null, LongVmName, "Linux", LongVmName)]
    public void ResolveComputerName_IsTheRequestedNameOrTheVmName(string? computerName, string vmName, string operatingSystemType, string expected)
    {
        Assert.Equal(expected, OSProfileResolver.ResolveComputerName(computerName, vmName, operatingSystemType));
    }

    [Theory]
    [InlineData(null, LongVmName)]
    [InlineData(LongVmName, "web01")]
    [InlineData("", "web01")]
    public void ResolveComputerName_InvalidForWindows_IsRejected(string? computerName, string vmName)
    {
        Assert.Throws<UsageErrorException>(() => OSProfileResolver.ResolveComputerName(computerName, vmName, "Windows"));
    }
}
