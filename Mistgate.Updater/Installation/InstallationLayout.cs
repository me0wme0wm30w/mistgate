namespace Mistgate.Updater.Installation;

/// <summary>
/// Where the updater works, all inside the GameData folder the server reads, so every move is a same-volume rename:
/// <code>
/// GameData/tables, navmesh, update-state.json   live set (what the server loads)
/// GameData/.update/staging/                     the next set, built here and moved into place as a whole
/// GameData/.update/previous/                    the set the last update replaced (manual rollback)
/// GameData/.update/downloads/                   resumable downloads
/// GameData/.update/swap.json                    present only while a swap runs
/// </code>
/// </summary>
public sealed class InstallationLayout(string root)
{
    public const string TablesName = "tables";
    public const string NavMeshName = "navmesh";
    public const string StateName = "update-state.json";

    public string Root => root;

    public string Tables => Live(TablesName);

    public string NavMesh => Live(NavMeshName);

    public string StateFile => Live(StateName);

    public string WorkDir => Path.Combine(root, ".update");

    public string Staging => Path.Combine(WorkDir, "staging");

    public string Previous => Path.Combine(WorkDir, "previous");

    public string Downloads => Path.Combine(WorkDir, "downloads");

    public string Journal => Path.Combine(WorkDir, "swap.json");

    public string Live(string name) => Path.Combine(root, name);

    public string Staged(string name) => Path.Combine(Staging, name);

    public string Replaced(string name) => Path.Combine(Previous, name);
}
