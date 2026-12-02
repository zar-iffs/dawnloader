using Dawnloader.Core;
using Xunit;

namespace Dawnloader.Tests
{
    // installed with Scoop or winget: those keep the app up to date, so Update now hands over to them
    public class PackageManagerTests
    {
        [Theory]
        [InlineData(@"C:\Users\ana\scoop\apps\dawnloader\2026.12.9\Dawnloader.exe", "scoop")]
        [InlineData(@"D:\Scoop\apps\dawnloader\current\Dawnloader.exe", "scoop")]
        [InlineData(@"C:\Users\ana\AppData\Local\Microsoft\WinGet\Packages\zar-iffs.Dawnloader_Microsoft.Winget.Source_8wekyb3d8bbwe\Dawnloader.exe", "winget")]
        [InlineData(@"C:\Users\ana\Downloads\Dawnloader\Dawnloader.exe", null)]
        [InlineData("/home/ana/apps/Dawnloader/Dawnloader", null)]
        public void TheInstallerIsRecognisedFromWhereTheAppLives(string path, string expected)
        {
            Assert.Equal(expected, SelfUpdate.ManagedBy(path));
        }

        [Fact]
        public void EachInstallerHasItsOwnUpdateCommand()
        {
            Assert.Equal("scoop update dawnloader", SelfUpdate.UpdateCommand("scoop"));
            Assert.Equal("winget upgrade zar-iffs.Dawnloader", SelfUpdate.UpdateCommand("winget"));
            Assert.Null(SelfUpdate.UpdateCommand(null));
        }
    }
}
