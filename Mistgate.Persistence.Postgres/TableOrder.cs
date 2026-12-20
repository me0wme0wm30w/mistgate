using Microsoft.EntityFrameworkCore.Metadata;

namespace Mistgate.Persistence.Postgres;

/// <summary>Tables ordered so every table comes after the tables its foreign keys point to (self references ignored).</summary>
public static class TableOrder
{
    public static List<ITable> ParentsFirst(IReadOnlyList<ITable> tables)
    {
        var ordered = new List<ITable>(tables.Count);
        var done = new HashSet<ITable>();
        var visiting = new HashSet<ITable>();

        void Visit(ITable table)
        {
            // A cycle falls back to declaration order.
            if (done.Contains(table) || !visiting.Add(table))
            {
                return;
            }

            foreach (var foreignKey in table.ForeignKeyConstraints)
            {
                if (foreignKey.PrincipalTable != table)
                {
                    Visit(foreignKey.PrincipalTable);
                }
            }

            visiting.Remove(table);
            done.Add(table);
            ordered.Add(table);
        }

        foreach (var table in tables.OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            Visit(table);
        }

        return ordered;
    }
}
