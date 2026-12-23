using System.Threading.Tasks;
using Soenneker.Utils.File.Abstract;
using Soenneker.Csv.SepCsvUtil.Abstract;
using Soenneker.Tests.HostedUnit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using Soenneker.Csv.SepCsvUtil.Tests.Dtos;
using AwesomeAssertions;
using System.Threading;

namespace Soenneker.Csv.SepCsvUtil.Tests;

[ClassDataSource<Host>(Shared = SharedType.PerTestSession)]
public class SepCsvUtilTests : HostedUnitTest
{
    private readonly IFileUtil _fileUtil;

    private readonly ISepCsvUtil _csvUtil;

    public SepCsvUtilTests(Host host) : base(host)
    {
        _fileUtil = Resolve<IFileUtil>(true);
        _csvUtil = Resolve<ISepCsvUtil>(true);
    }

    [Test]
    public async ValueTask Read_and_write_share_only_writable_non_indexed_columns()
    {
        string path = Path.GetTempFileName();
        try
        {
            _csvUtil.Write(new List<IndexedRow> { new() { Id = 42, Name = "sample" } }, path);
            (await _fileUtil.ReadAsLines(path)).First().Should().Be("Id,Name");
            IndexedRow row = _csvUtil.Read<IndexedRow>(path).Single();
            row.Id.Should().Be(42);
            row.Name.Should().Be("sample");
        }
        finally
        {
            await _fileUtil.Delete(path);
        }
    }

    [Test]
    public async ValueTask Read_resolves_ordinals_again_for_each_header()
    {
        string path = Path.GetTempFileName();
        try
        {
            await _fileUtil.Write(path, "Age,Name,IsActive,BirthDate,Balance,Note\n42,Sam,true,2000-01-01,12.50,first\n");
            Person first = _csvUtil.Read<Person>(path).Single();
            first.Name.Should().Be("Sam");
            first.Age.Should().Be(42);

            await _fileUtil.Write(path, "Extra,Note,Name,Age,Balance,BirthDate,IsActive\nx,second,Lee,25,2.75,2001-01-01,false\n");
            Person second = _csvUtil.Read<Person>(path).Single();
            second.Name.Should().Be("Lee");
            second.Age.Should().Be(25);
            second.Note.Should().Be("second");
            second.Balance.Should().Be(2.75m);
        }
        finally
        {
            await _fileUtil.Delete(path);
        }
    }

    [Test]
    public async ValueTask Write_And_Read_Should_Preserve_Data(CancellationToken cancellationToken)
    {
        // Arrange
        string tempPath = Path.Combine(Path.GetTempPath(), $"people_{Guid.NewGuid()}.csv");

        var people = new List<Person>
        {
            new Person { Name = "Alice", Age = 30, IsActive = true, BirthDate = new DateTime(1994, 4, 1) },
            new Person { Name = "Bob", Age = 45, IsActive = false, BirthDate = new DateTime(1979, 7, 15) },
        };

        // Act
        _csvUtil.Write(people, tempPath);
        List<Person> result = _csvUtil.Read<Person>(tempPath);

        // Assert
        result.Should().NotBeNull();
        result.Should().HaveCount(2);

        result[0].Name.Should().Be("Alice");
        result[0].Age.Should().Be(30);
        result[0].IsActive.Should().BeTrue();
        result[0].BirthDate.Should().Be(new DateTime(1994, 4, 1));

        result[1].Name.Should().Be("Bob");
        result[1].Age.Should().Be(45);
        result[1].IsActive.Should().BeFalse();
        result[1].BirthDate.Should().Be(new DateTime(1979, 7, 15));

        // Cleanup
        if ((await _fileUtil.Exists(tempPath, cancellationToken: cancellationToken)))
            await _fileUtil.Delete(tempPath, cancellationToken: cancellationToken);
    }

    [Test]
    public async ValueTask Read_Should_Handle_Empty_File(CancellationToken cancellationToken)
    {
        // Arrange
        string tempPath = Path.Combine(Path.GetTempPath(), $"empty_{Guid.NewGuid()}.csv");
        await _fileUtil.Write(tempPath, string.Empty, cancellationToken: cancellationToken);

        // Act
        List<Person> result = _csvUtil.Read<Person>(tempPath);

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();

        await _fileUtil.Delete(tempPath, cancellationToken: cancellationToken);
    }

    [Test]
    public async ValueTask Write_Should_Create_File(CancellationToken cancellationToken)
    {
        // Arrange
        string tempPath = Path.Combine(Path.GetTempPath(), $"write_{Guid.NewGuid()}.csv");
        var people = new List<Person>
        {
            new Person { Name = "Charlie", Age = 20, IsActive = true, BirthDate = DateTime.Today }
        };

        // Act
        _csvUtil.Write(people, tempPath);

        // Assert
        (await _fileUtil.Exists(tempPath, cancellationToken: cancellationToken)).Should().BeTrue();

        string content = (await _fileUtil.Read(tempPath, cancellationToken: cancellationToken));
        content.Should().Contain("Charlie");

        await _fileUtil.Delete(tempPath, cancellationToken: cancellationToken);
    }

    [Test]
    public async ValueTask Write_And_Read_Use_Invariant_Formats_And_Preserve_Empty_Strings(CancellationToken cancellationToken)
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"culture_{Guid.NewGuid()}.csv");
        CultureInfo previousCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var people = new List<Person>
            {
                new()
                {
                    Name = "Alice",
                    Age = 30,
                    BirthDate = new DateTime(1994, 4, 1, 12, 30, 0, DateTimeKind.Utc),
                    Balance = 12.5m,
                    Note = string.Empty
                }
            };

            _csvUtil.Write(people, tempPath);
            List<Person> result = _csvUtil.Read<Person>(tempPath);

            result.Should().ContainSingle();
            result[0].Balance.Should().Be(12.5m);
            result[0].BirthDate.Should().Be(people[0].BirthDate);
            result[0].Note.Should().BeEmpty();
            (await _fileUtil.Read(tempPath, cancellationToken: cancellationToken)).Should().NotContain("DisplayName");
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            if ((await _fileUtil.Exists(tempPath)))
                await _fileUtil.Delete(tempPath);
        }
    }
}
