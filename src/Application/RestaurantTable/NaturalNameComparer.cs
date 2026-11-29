using System.Globalization;

namespace Application.RestaurantTables;

/// <summary>Orders names the way people count them: "Masa 2" before "Masa 10".</summary>
public sealed class NaturalNameComparer : IComparer<string>
{
    public static readonly NaturalNameComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        x ??= string.Empty;
        y ??= string.Empty;
        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                var a = ReadDigits(x, ref i).TrimStart('0');
                var b = ReadDigits(y, ref j).TrimStart('0');
                var byNumber = a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);
                if (byNumber != 0)
                    return byNumber;
                continue;
            }

            var byChar = string.Compare(x, i, y, j, 1, CultureInfo.InvariantCulture, CompareOptions.IgnoreCase);
            if (byChar != 0)
                return byChar;
            i++;
            j++;
        }

        return (x.Length - i).CompareTo(y.Length - j);
    }

    private static string ReadDigits(string value, ref int index)
    {
        var start = index;
        while (index < value.Length && char.IsAsciiDigit(value[index]))
            index++;
        return value[start..index];
    }
}
