using FluentAssertions;
using TAE32.LLVirtualTest.Infrastructure.Sdk;

namespace TAE32.LLVirtualTest.Tests.Sdk;

public sealed class SdkSourcePathResolverTests
{
    [Fact]
    public void TryResolve_finds_header_under_repo_sdk_content()
    {
        var repo = FindRepoRoot();
        if (repo is null) return;

        var rel = @"SDKContent\Tai-Action.TAE32G58xx_DFP.2.0.0 ReleaseV2.0.0\SDK\Drivers\TAE32G58xx_Driver\LL\tae32g58xx_ll_gpio.h";
        SdkSourcePathResolver.TryResolve(rel, sdkRootPath: null, out var path).Should().BeTrue();
        path.Should().EndWith("tae32g58xx_ll_gpio.h");
        File.Exists(path).Should().BeTrue();
    }

    [Fact]
    public void TryResolve_with_sdkRoot_finds_repo_relative_path_like_installed_app()
    {
        var repo = FindRepoRoot();
        if (repo is null) return;

        var sdkRoot = Path.Combine(repo, "SDKContent", "TAE32F561x_FW_AlphaV2.0.0");
        if (!Directory.Exists(sdkRoot)) return;

        // Same shape as DB FilePath when running installed exe (BaseDirectory has no SDKContent).
        var rel =
            @"SDKContent\TAE32F561x_FW_AlphaV2.0.0\Drivers\TAE32F561x_Driver\LL\tae32f561x_ll_cmp.h";

        SdkSourcePathResolver.TryResolve(rel, sdkRoot, out var path).Should().BeTrue(
            "install-like resolve must use SdkRootPath, not AppContext.BaseDirectory");
        path.Should().EndWith("tae32f561x_ll_cmp.h");
        File.Exists(path).Should().BeTrue();
        path.Should().StartWith(sdkRoot);
    }

    [Fact]
    public void TryResolve_with_sdkRoot_finds_ll_header_by_file_name()
    {
        var repo = FindRepoRoot();
        if (repo is null) return;

        var sdkRoot = Path.Combine(repo, "SDKContent", "TAE32F561x_FW_AlphaV2.0.0");
        if (!Directory.Exists(sdkRoot)) return;

        // Stale / shortened relative path — only file name is trustworthy.
        SdkSourcePathResolver.TryResolve("tae32f561x_ll_cmp.h", sdkRoot, out var path).Should().BeTrue();
        path.Should().EndWith("tae32f561x_ll_cmp.h");
        File.Exists(path).Should().BeTrue();
    }

    private static string? FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 10 && !string.IsNullOrEmpty(dir); i++)
        {
            if (Directory.Exists(Path.Combine(dir, "SDKContent")))
                return dir;
            dir = Path.GetDirectoryName(dir);
        }
        return null;
    }
}
