using Mistgate.Updater.Tables;
using Mistgate.Updater.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Updater.Tests.Tables;

public sealed class CsvRecordsTests
{
    [Fact]
    public void QuotedFieldsAndShortRowsAreRead()
    {
        using var dir = new TempDirectory();
        var path = dir.Write("T.csv", "﻿\"Id\",\"Name\",\"Level\"\n\"1\",\"a, \"\"b\"\"\",\"/Game/Maps/X.X\"\n\"2\",\"c\"\n");

        var rows = CsvRecords.Read(path);

        Assert.Equal(2, rows.Count);
        Assert.Equal("a, \"b\"", rows[0]["Name"]);
        Assert.Equal("/Game/Maps/X.X", rows[0]["Level"]);
        Assert.Equal("", rows[1]["Level"]);
    }
}
