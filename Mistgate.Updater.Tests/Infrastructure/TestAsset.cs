namespace Mistgate.Updater.Tests.Infrastructure;

/// <summary>Real data some tests read in place; each test is skipped when its data is not on this machine.</summary>
public enum TestAsset
{
    /// <summary>The operator's pak key (pak_key.json in the update staging folder).</summary>
    PakKey,

    /// <summary>A small content pak in the update staging folder.</summary>
    SoundPak,

    /// <summary>The table pak in the update staging folder.</summary>
    TablePak,

    /// <summary>The captured live documents (bootstrap, version check, content and table manifests).</summary>
    LiveCaptures,

    /// <summary>An installed client (executable and build settings).</summary>
    ClientExe,

    /// <summary>The installed client's Patches folder.</summary>
    ClientPatches,

    /// <summary>The server's GameData tables and navmesh.</summary>
    GameData,
}
