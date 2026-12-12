namespace CastleStoryPlusPlus.Launcher.Core;

// Release tags look like v0.3.0 (or v0.3.0-rc1).
public static class TagVersion
{
	public static Version? Parse(string? tag)
	{
		if (string.IsNullOrWhiteSpace(tag))
		{
			return null;
		}
		string text = tag.Trim().TrimStart('v', 'V');
		int cut = text.IndexOfAny(new[] { '-', '+' });
		if (cut >= 0)
		{
			text = text.Substring(0, cut);
		}
		if (!text.Contains('.'))
		{
			text += ".0";
		}
		return Version.TryParse(text, out Version? version) ? version : null;
	}

	// What follows the numbers: "rc1" of v0.3.0-rc1, "" of v0.3.0.
	public static string Suffix(string? tag)
	{
		if (string.IsNullOrWhiteSpace(tag))
		{
			return "";
		}
		string text = tag.Trim();
		int cut = text.IndexOfAny(new[] { '-', '+' });
		return cut >= 0 ? text.Substring(cut + 1) : "";
	}

	// Orders tags: by the numbers, then the release after its pre-releases (v0.3.0 after v0.3.0-rc6), then pre-releases
	// by their suffix with numbers read as numbers (rc10 after rc9). A tag that is no version comes first.
	public static int Compare(string? a, string? b)
	{
		Version? va = Parse(a);
		Version? vb = Parse(b);
		if (va == null || vb == null)
		{
			return (va == null ? 0 : 1) - (vb == null ? 0 : 1);
		}
		int byNumbers = va.CompareTo(vb);
		if (byNumbers != 0)
		{
			return byNumbers;
		}
		string sa = Suffix(a);
		string sb = Suffix(b);
		if (sa.Length == 0 || sb.Length == 0)
		{
			return sb.Length - sa.Length == 0 ? 0 : sa.Length == 0 ? 1 : -1;
		}
		return NaturalCompare(sa, sb);
	}

	private static int NaturalCompare(string a, string b)
	{
		int i = 0, j = 0;
		while (i < a.Length && j < b.Length)
		{
			if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
			{
				int si = i, sj = j;
				while (i < a.Length && char.IsDigit(a[i]))
				{
					i++;
				}
				while (j < b.Length && char.IsDigit(b[j]))
				{
					j++;
				}
				string na = a.Substring(si, i - si).TrimStart('0');
				string nb = b.Substring(sj, j - sj).TrimStart('0');
				int c = na.Length != nb.Length ? na.Length.CompareTo(nb.Length) : string.CompareOrdinal(na, nb);
				if (c != 0)
				{
					return c;
				}
			}
			else
			{
				int c = char.ToLowerInvariant(a[i]).CompareTo(char.ToLowerInvariant(b[j]));
				if (c != 0)
				{
					return c;
				}
				i++;
				j++;
			}
		}
		return (a.Length - i).CompareTo(b.Length - j);
	}
}

public enum Edition
{
	Full,
	Essentials
}
