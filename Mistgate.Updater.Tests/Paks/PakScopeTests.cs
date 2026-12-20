using Mistgate.Updater.Paks;
using Xunit;

namespace Mistgate.Updater.Tests.Paks;

public sealed class PakScopeTests
{
    [Theory]
    [InlineData("Dir.Maps.Chapt01_03_202510311404.pak", "/game/maps/chapt01/")]
    [InlineData("Dir.Sound.Sound_Weapon_00_202512091135.pak", "/game/sound/sound_weapon/")]
    [InlineData("Dir_18_202610191335.pak", "/game/")]
    [InlineData("Skeleton.Characters.PC.Pca.Pca_01_Skeleton_00_202601011200.pak", "/game/characters/pc/pca/pca_01_skeleton")]
    public void ThePakNameGivesItsContentRoot(string pak, string root)
    {
        Assert.Equal(root, PakScope.Root(pak));
    }

    [Fact]
    public void NamesOutsideTheConventionMayHoldAnything()
    {
        Assert.Null(PakScope.Root("ShaderArchive-GameClient-PCD3D_SM5.ushaderbytecode.pak"));
        Assert.True(PakScope.MayContain("ShaderArchive-GameClient-PCD3D_SM5.ushaderbytecode.pak", "/game/maps/a.umap"));
        Assert.False(PakScope.MayContain("Dir.Maps.Chapt01_03_202510311404.pak", "/game/maps/chapt02/a.umap"));
    }

    [Fact]
    public void LaterTimestampsApplyLater()
    {
        string[] paks = ["Dir_02_202612011200.pak", "ShaderArchive.pak", "Dir.Maps.PVE_00_202511051120.pak"];

        var ordered = paks.Order(Comparer<string>.Create(PakScope.Compare)).ToList();

        Assert.Equal(["ShaderArchive.pak", "Dir.Maps.PVE_00_202511051120.pak", "Dir_02_202612011200.pak"], ordered);
    }

    [Theory]
    [InlineData("GameClient/Content/Maps/Chapt10/FD/X.uexp", "/game/maps/chapt10/fd/x.uexp")]
    [InlineData("../../../GameClient/Content//Maps\\Y.umap", "/game/maps/y.umap")]
    [InlineData("SectorGrade/A.csv", "/sectorgrade/a.csv")]
    public void PakPathsAreNormalizedLikeTheTables(string path, string key)
    {
        Assert.Equal(key, PakPaths.Normalize(path));
    }
}
