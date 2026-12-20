using Mistgate.GameData;
using Xunit;

namespace Mistgate.Server.Tests.GameData;

/// <summary>
/// CsvTable reading edge cases, with the results the previous hand-written reader gave: quoted commas, doubled quotes,
/// line breaks inside quotes, BOM, blank / single-field rows skipped, short rows, duplicate and case-insensitive
/// headers,
/// tabs kept as data, and a last row without a line break.
/// </summary>
public sealed class CsvTableTests : IDisposable
{
    private const string Text =
        "\uFEFF\"Id\",\"Name\",\"Note\",\"Name\"\r\n"
        + "\"1\",\"a,b\",\"say \"\"hi\"\"\",\"dup\"\r\n"
        + "\"2\",\"line1\r\nline2\",\"\",\"\"\r\n"
        + "\r\n"
        + "\"3\",plain,a\tb,\r\n"
        + "\"4\",\"short\"\r\n"
        + "\"5\"\r\n"
        + "\"6\",\"(1.5,-2,3)\",\"no newline\",\"z\"";

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"csv-{Guid.NewGuid():N}.csv");

    public void Dispose() => File.Delete(_path);

    private CsvTable Load(string text)
    {
        File.WriteAllText(_path, text);

        return CsvTable.Load(_path);
    }

    [Fact]
    public void Header_keeps_every_column_and_the_first_duplicate_wins()
    {
        var table = Load(Text);

        Assert.Equal(["Id", "Name", "Note", "Name"], table.Columns);
        Assert.Equal("a,b", table.Rows[0]["name"]);
    }

    [Fact]
    public void Blank_and_single_field_rows_are_skipped()
    {
        var table = Load(Text);

        Assert.Equal([1, 2, 3, 4, 6], table.Rows.Select(row => row.Int("Id")));
    }

    [Fact]
    public void Quoted_fields_are_unescaped()
    {
        var table = Load(Text);

        Assert.Equal("say \"hi\"", table.Rows[0]["Note"]);
        Assert.Equal("line1\r\nline2", table.Rows[1]["Name"]);
        Assert.Equal("", table.Rows[1]["Note"]);
    }

    [Fact]
    public void Unquoted_fields_short_rows_and_missing_columns_read_as_written_or_empty()
    {
        var table = Load(Text);

        Assert.Equal("plain", table.Rows[2]["Name"]);
        Assert.Equal("short", table.Rows[3]["Name"]);
        Assert.Equal("", table.Rows[3]["Note"]);
        Assert.Equal("", table.Rows[0]["NoSuchColumn"]);
        Assert.Equal(0, table.Rows[3].Int("Note"));
    }

    [Fact]
    public void Tabs_are_data_not_separators()
    {
        var table = Load(Text);

        Assert.Equal(4, table.Columns.Count);
        Assert.Equal("a\tb", table.Rows[2]["Note"]);
    }

    [Fact]
    public void Last_row_without_line_break_and_lookups()
    {
        var table = Load(Text);

        Assert.Equal("no newline", table.Find("Id", 6)?["Note"]);
        Assert.Equal([1.5f, -2f, 3f], table.Rows[4].Vector("Name"));
        Assert.Single(table.Where("Id", 2));
        Assert.Null(table.Find("Id", 5));
    }

    [Fact]
    public void Empty_file_has_no_columns_or_rows()
    {
        var table = Load("");

        Assert.Empty(table.Columns);
        Assert.Empty(table.Rows);
    }
}
