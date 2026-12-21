namespace Soenneker.Csv.SepCsvUtil.Tests.Dtos;

public sealed class IndexedRow
{
    public int Id { get; set; }
    public int ReadOnly => Id;
    public string this[int index]
    {
        get => Name;
        set => Name = value;
    }
    public string Name { get; set; } = string.Empty;
}
