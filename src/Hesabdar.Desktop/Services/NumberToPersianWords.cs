namespace Hesabdar;

static class NumberToPersianWords
{
    static readonly string[] Small = "صفر یک دو سه چهار پنج شش هفت هشت نه ده یازده دوازده سیزده چهارده پانزده شانزده هفده هجده نوزده".Split(' ');
    static readonly string[] Tens = "۰ ۱۰ بیست سی چهل پنجاه شصت هفتاد هشتاد نود".Split(' ');
    static readonly string[] Hundreds = "۰ یکصد دویست سیصد چهارصد پانصد ششصد هفتصد هشتصد نهصد".Split(' ');
    static readonly string[] Units = " هزار میلیون میلیارد تریلیون کوادریلیون کوینتیلیون سکستیلیون سپتیلیون اکتیلیون".Split(' ');

    static string Triple(int n)
    {
        var parts = new List<string>();
        if (n >= 100) parts.Add(Hundreds[n / 100]);
        n %= 100;
        if (n >= 20) { parts.Add(Tens[n / 10]); n %= 10; }
        if (n > 0) parts.Add(Small[n]);
        return string.Join(" و ", parts);
    }

    public static string Rial(decimal value)
    {
        var n = Math.Abs(value);
        if (n == decimal.Truncate(n)) return Whole(n) + " ریال";
        var fraction = (n % 1).ToString("0.############################", System.Globalization.CultureInfo.InvariantCulture)[2..];
        return Whole(decimal.Truncate(n)) + " ممیز " + string.Join(" ", fraction.Select(c => Small[c - '0'])) + " ریال";
    }

    static string Whole(decimal n)
    {
        if (n == 0) return "صفر";
        var parts = new Stack<string>();
        for (int i = 0; n > 0; i++, n = decimal.Truncate(n / 1000))
        {
            var triple = (int)(n % 1000);
            if (triple != 0) parts.Push((Triple(triple) + " " + Units[i]).Trim());
        }
        return string.Join(" و ", parts);
    }
}
