#pragma warning disable CS0618, CA1416, CA1422

using Android.Content;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HalaqaAttendance;

// ============================================================
// 1. أدوات اللغة العربية، التطبيع الإملائي الشامل، والتاريخ الذكي
// ============================================================
public static class ArabicHelper
{
    private static readonly string[] HijriMonths = {
        "محرم", "صفر", "ربيع الأول", "ربيع الآخر", "جمادى الأولى", "جمادى الآخرة",
        "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة"
    };

    private static readonly string[] ArabicDays = {
        "الأحد", "الإثنين", "الثلاثاء", "الأربعاء", "الخميس", "الجمعة", "السبت"
    };

    public static string GetArabicDayName(DateTime dt) => ArabicDays[(int)dt.DayOfWeek];
    public static string GetArabicDayName(int dayOfWeek) =>
        (dayOfWeek >= 0 && dayOfWeek <= 6) ? ArabicDays[dayOfWeek] : "";

    public static string FormatArabicSurahCount(int count)
    {
        if (count <= 0) return "";
        if (count == 1) return "سورة واحدة";
        if (count == 2) return "سورتان";
        if (count >= 3 && count <= 10) return $"{count} سور";
        return $"{count} سورة";
    }

    public static int ParseArabicDayOfWeek(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return -1;
        string n = Normalize(text);
        if (n.Contains("احد")) return (int)DayOfWeek.Sunday;
        if (n.Contains("اثنين") || n.Contains("تنين")) return (int)DayOfWeek.Monday;
        if (n.Contains("ثلاثا") || n.Contains("ثلثا") || n.Contains("ثلوث") || n.Contains("ثلاث")) return (int)DayOfWeek.Tuesday;
        if (n.Contains("اربعا") || n.Contains("ربيعاء") || n.Contains("ربيعا") || n.Contains("ربوع") || n.Contains("اربع")) return (int)DayOfWeek.Wednesday;
        if (n.Contains("خميس")) return (int)DayOfWeek.Thursday;
        if (n.Contains("جمعه")) return (int)DayOfWeek.Friday;
        if (n.Contains("سبت")) return (int)DayOfWeek.Saturday;
        return -1;
    }

    private static readonly Regex SurrogateEmojiRx = new(@"[\uD800-\uDBFF][\uDC00-\uDFFF]", RegexOptions.Compiled);
    private static readonly Regex DecorSymbolsRx = new(@"[\u2500-\u27BF\uFE00-\uFE0F\u2022\u2026\u2300-\u23FF═━─┈┅┄•▪▫◆◇✥❖✦✧★☆✪✫✬✭✮✯✿❀❁❃❄❅❆❇❈❉❊❋]+", RegexOptions.Compiled);
    private static readonly Regex MultiSpaceRx = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex NonDigitsRx = new(@"[^\d]", RegexOptions.Compiled);

    public static string StripDecorations(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        string s = input
            .Replace("<تم تعديل هذه الرسالة>", " ")
            .Replace("<This message was edited>", " ")
            .Replace("\u00A0", " ")
            .Replace("\u200B", "").Replace("\u200C", "").Replace("\u200D", "")
            .Replace("\u200E", "").Replace("\u200F", "").Replace("\uFEFF", "")
            .Replace("\u202A", "").Replace("\u202B", "").Replace("\u202C", "")
            .Replace("\u202D", "").Replace("\u202E", "")
            .Replace("\u2066", "").Replace("\u2067", "").Replace("\u2068", "").Replace("\u2069", "")
            .Replace("\u0640", "")
            .Replace('：', ':')
            .Replace("*", "").Replace("~", "").Replace("`", "")
            .Replace("_", " ");

        s = SurrogateEmojiRx.Replace(s, " ");
        s = DecorSymbolsRx.Replace(s, " ");
        return MultiSpaceRx.Replace(s, " ").Trim();
    }

    public static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        string stripped = StripDecorations(input);
        var sb = new StringBuilder(stripped.Length);
        bool prevSpace = false;

        foreach (char ch in stripped)
        {
            if ((ch >= '\u0610' && ch <= '\u061A') ||
                (ch >= '\u064B' && ch <= '\u065F') ||
                ch == '\u0670' ||
                (ch >= '\u06D6' && ch <= '\u06ED'))
                continue;

            char mapped = ch switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                'ة' or 'ە' or 'ھ' or 'ۃ' => 'ه',
                'ى' or 'ی' or 'ئ' => 'ي',
                'ؤ' => 'و',
                'ک' => 'ك',
                'ࢪ' => 'ر',
                '٠' or '۰' => '0',
                '١' or '۱' => '1',
                '٢' or '۲' => '2',
                '٣' or '۳' => '3',
                '٤' or '۴' => '4',
                '٥' or '۵' => '5',
                '٦' or '۶' => '6',
                '٧' or '۷' => '7',
                '٨' or '۸' => '8',
                '٩' or '۹' => '9',
                _ => ch
            };

            if (char.IsWhiteSpace(mapped))
            {
                if (!prevSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
            }
            else
            {
                sb.Append(mapped);
                prevSpace = false;
            }
        }

        if (sb.Length > 0 && sb[^1] == ' ') sb.Length--;
        return sb.ToString();
    }

    public static string NormalizeCompact(string? input) => Normalize(input).Replace(" ", "");

    public static string CleanPhone(string? phone) => NonDigitsRx.Replace(Normalize(phone), "");

    public static string Last9Digits(string? phone)
    {
        string d = CleanPhone(phone);
        return d.Length > 9 ? d.Substring(d.Length - 9) : d;
    }

    public static int Levenshtein(string a, string b)
    {
        if (a == b) return 0;
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;

        int[,] d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        }
        return d[a.Length, b.Length];
    }

    public static int DamerauLevenshtein(string a, string b)
    {
        if (a == b) return 0;
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;

        int[,] d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                int val = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    val = Math.Min(val, d[i - 2, j - 2] + 1);
                d[i, j] = val;
            }
        }
        return d[a.Length, b.Length];
    }

    private static int _hijriDayOffset = 0;
    public static int HijriDayOffset
    {
        get => _hijriDayOffset;
        set => _hijriDayOffset = Math.Clamp(value, -2, 2);
    }

    public static void SyncHijriOffset(ISharedPreferences? prefs)
    {
        if (prefs != null)
            HijriDayOffset = prefs.GetInt("HijriDayOffset", 0);
    }

    public static string ToHijriNumeric(DateTime dt)
    {
        DateTime adj = dt.AddDays(_hijriDayOffset);
        try
        {
            var cal = new UmAlQuraCalendar();
            return $"{cal.GetYear(adj):D4}-{cal.GetMonth(adj):D2}-{cal.GetDayOfMonth(adj):D2} هـ";
        }
        catch
        {
            var cal = new HijriCalendar();
            return $"{cal.GetYear(adj):D4}-{cal.GetMonth(adj):D2}-{cal.GetDayOfMonth(adj):D2} هـ";
        }
    }

    public static string ToHijriSlashNumeric(DateTime dt)
    {
        DateTime adj = dt.AddDays(_hijriDayOffset);
        try
        {
            var cal = new UmAlQuraCalendar();
            return $"{cal.GetDayOfMonth(adj)} / {cal.GetMonth(adj)} / {cal.GetYear(adj)} هـ";
        }
        catch
        {
            var cal = new HijriCalendar();
            return $"{cal.GetDayOfMonth(adj)} / {cal.GetMonth(adj)} / {cal.GetYear(adj)} هـ";
        }
    }

    public static string ToHijriFull(DateTime dt)
    {
        DateTime adj = dt.AddDays(_hijriDayOffset);
        try
        {
            var cal = new UmAlQuraCalendar();
            int y = cal.GetYear(adj);
            int m = cal.GetMonth(adj);
            int d = cal.GetDayOfMonth(adj);
            string mName = (m >= 1 && m <= 12) ? HijriMonths[m - 1] : m.ToString();
            return $"{d} {mName} {y} هـ";
        }
        catch
        {
            return ToHijriNumeric(dt);
        }
    }

    public static string ToHijriFromIso(string isoDate)
    {
        if (DateTime.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return ToHijriFull(dt);
        return ToHijriFull(DateTime.Now);
    }

    /// <summary>
    /// استخراج تاريخين لبطاقة يومين (مثل: 1448/ربيع الثاني/19،20 أو 2026/4/19،20).
    /// </summary>
    public static (string Date1Raw, string Date2Raw, bool FoundPair) TryExtractTwoDatesFromRaw(string? rawDate)
    {
        if (string.IsNullOrWhiteSpace(rawDate)) return ("", "", false);
        string norm = Normalize(rawDate);

        var mPair = Regex.Match(norm, @"^(.*?)(\d{1,2})\s*[،,و\-]\s*(\d{1,2})(.*)$");
        if (mPair.Success)
        {
            int d1 = int.Parse(mPair.Groups[2].Value, CultureInfo.InvariantCulture);
            int d2 = int.Parse(mPair.Groups[3].Value, CultureInfo.InvariantCulture);
            if (d1 >= 1 && d1 <= 31 && d2 >= 1 && d2 <= 31 && Math.Abs(d2 - d1) <= 2)
            {
                string prefix = mPair.Groups[1].Value;
                string suffix = mPair.Groups[4].Value;
                return ($"{prefix}{d1}{suffix}".Trim(), $"{prefix}{d2}{suffix}".Trim(), true);
            }
        }

        // دعم صيغة سطرين منضمين مثل: "1448/ربيع الاول/17 ه ، /18 ه"
        var mSlashPair = Regex.Match(norm, @"^(.*?/)(\d{1,2})\s*(?:هـ?|ه|م)?\s*[،,و\-]\s*/?\s*(\d{1,2})\s*(?:هـ?|ه|م)?(.*)$");
        if (mSlashPair.Success)
        {
            int d1 = int.Parse(mSlashPair.Groups[2].Value, CultureInfo.InvariantCulture);
            int d2 = int.Parse(mSlashPair.Groups[3].Value, CultureInfo.InvariantCulture);
            if (d1 >= 1 && d1 <= 31 && d2 >= 1 && d2 <= 31 && Math.Abs(d2 - d1) <= 2)
            {
                string prefix = mSlashPair.Groups[1].Value;
                string suffix = mSlashPair.Groups[4].Value;
                return ($"{prefix}{d1}{suffix}".Trim(), $"{prefix}{d2}{suffix}".Trim(), true);
            }
        }
        return ("", "", false);
    }

    public static (string GregIso, string HijriText, string DayName, bool HasDayDateMismatch) ResolveSmartDateDetailed(
        string? rawDate, string? rawDayName, DateTime? messageTimestamp)
    {
        DateTime anchor = messageTimestamp ?? DateTime.Now;
        int statedDow = ParseArabicDayOfWeek(rawDayName);
        DateTime? parsedCardDate = TryParseRawDate(rawDate, anchor);

        bool dayDateMismatch = false;
        if (parsedCardDate.HasValue && statedDow != -1)
        {
            DateTime cDate = parsedCardDate.Value.Date;
            int actualDow = (int)cDate.DayOfWeek;
            int diffDays = Math.Abs(actualDow - statedDow);
            if (diffDays > 3) diffDays = 7 - diffDays;
            if (diffDays > 1 && Math.Abs((cDate - anchor.Date).TotalDays) <= 370)
                dayDateMismatch = true;
        }

        DateTime chosen;

        if (parsedCardDate.HasValue)
        {
            DateTime cDate = parsedCardDate.Value.Date;
            double daysDiffFromAnchor = Math.Abs((cDate - anchor.Date).TotalDays);

            if (statedDow != -1 && (int)cDate.DayOfWeek == statedDow && daysDiffFromAnchor <= 370)
                chosen = cDate;
            else if (statedDow != -1 && (int)anchor.DayOfWeek == statedDow && daysDiffFromAnchor <= 3)
                chosen = anchor.Date;
            else if (statedDow != -1 && daysDiffFromAnchor <= 370 && (int)cDate.AddDays(1).DayOfWeek == statedDow)
                chosen = cDate.AddDays(1);
            else if (statedDow != -1 && daysDiffFromAnchor <= 370 && (int)cDate.AddDays(-1).DayOfWeek == statedDow)
                chosen = cDate.AddDays(-1);
            else if (daysDiffFromAnchor <= 3)
                chosen = cDate;
            else if (messageTimestamp.HasValue && daysDiffFromAnchor > 20)
            {
                chosen = anchor.Date;
                if (statedDow != -1 && (int)anchor.DayOfWeek != statedDow)
                {
                    for (int back = 1; back <= 3; back++)
                    {
                        DateTime cand = anchor.Date.AddDays(-back);
                        if ((int)cand.DayOfWeek == statedDow) { chosen = cand; break; }
                    }
                }
            }
            else
                chosen = cDate;
        }
        else
        {
            chosen = anchor.Date;
            if (statedDow != -1 && (int)anchor.DayOfWeek != statedDow)
            {
                for (int back = 1; back <= 3; back++)
                {
                    DateTime candidate = anchor.Date.AddDays(-back);
                    if ((int)candidate.DayOfWeek == statedDow)
                    {
                        chosen = candidate;
                        break;
                    }
                }
            }
        }

        return (chosen.ToString("yyyy-MM-dd"), ToHijriFull(chosen), GetArabicDayName(chosen), dayDateMismatch);
    }

    public static bool IsCardDateOlderThanThreeDays(string? rawDate, DateTime messageTimestamp)
    {
        if (string.IsNullOrWhiteSpace(rawDate)) return false;
        var parsed = TryParseRawDate(rawDate, messageTimestamp);
        if (!parsed.HasValue) return false;
        return (messageTimestamp.Date - parsed.Value.Date).TotalDays > 3.0;
    }

    public static (string GregIso, string HijriText, string DayName) ResolveSmartDate(
        string? rawDate, string? rawDayName, DateTime? messageTimestamp)
    {
        var det = ResolveSmartDateDetailed(rawDate, rawDayName, messageTimestamp);
        return (det.GregIso, det.HijriText, det.DayName);
    }

    private static DateTime? TryHijriToGregorian(int year, int month, int day)
    {
        if (year < 1400 || year > 1550 || month < 1 || month > 12 || day < 1 || day > 30)
            return null;

        try { return new UmAlQuraCalendar().ToDateTime(year, month, day, 12, 0, 0, 0).AddDays(-_hijriDayOffset); } catch { }
        if (day == 30)
        {
            try { return new UmAlQuraCalendar().ToDateTime(year, month, 29, 12, 0, 0, 0).AddDays(1 - _hijriDayOffset); } catch { }
        }
        try { return new HijriCalendar().ToDateTime(year, month, Math.Min(day, 29), 12, 0, 0, 0).AddDays(-_hijriDayOffset); } catch { }
        return null;
    }

    public static DateTime? TryParseRawDate(string? rawDate, DateTime anchor)
    {
        if (string.IsNullOrWhiteSpace(rawDate)) return null;
        string norm = Normalize(rawDate);
        norm = Regex.Replace(norm, @"/{2,}", "/");

        DateTime? numericCandidate = TryParseNumericDate(norm, anchor);
        DateTime? hijriTextCandidate = TryParseHijriTextDate(norm, anchor);
        DateTime? gregTextCandidate = TryParseGregorianTextDate(norm, anchor);

        if (numericCandidate.HasValue && hijriTextCandidate.HasValue)
        {
            double diffNum = Math.Abs((numericCandidate.Value.Date - anchor.Date).TotalDays);
            double diffHij = Math.Abs((hijriTextCandidate.Value.Date - anchor.Date).TotalDays);
            if (diffNum > 7 && diffHij <= 7)
                return hijriTextCandidate;
            return numericCandidate;
        }

        if (numericCandidate.HasValue) return numericCandidate;
        if (hijriTextCandidate.HasValue) return hijriTextCandidate;
        if (gregTextCandidate.HasValue) return gregTextCandidate;

        var m2 = Regex.Match(norm, @"\b(\d{1,2})\s*[\-/\.\\]\s*(\d{1,2})\b");
        if (m2.Success)
        {
            int d = int.Parse(m2.Groups[1].Value, CultureInfo.InvariantCulture);
            int m = int.Parse(m2.Groups[2].Value, CultureInfo.InvariantCulture);
            if (m > 12 && d >= 1 && d <= 12) (d, m) = (m, d);

            bool hintHijri = norm.Contains("هـ") || Regex.IsMatch(norm, @"\d\s*ه\b");
            if (hintHijri && m >= 1 && m <= 12 && d >= 1 && d <= 30)
            {
                int hy = GetCurrentHijriYear(anchor);
                var hDt = TryHijriToGregorian(hy, m, d);
                if (hDt.HasValue) return hDt;
            }

            if (m >= 1 && m <= 12 && d >= 1 && d <= 31)
            {
                try
                {
                    var dt = new DateTime(anchor.Year, m, d);
                    if ((dt.Date - anchor.Date).TotalDays > 30)
                        dt = new DateTime(anchor.Year - 1, m, d);
                    return dt;
                }
                catch { }
            }
        }

        return null;
    }

    private static DateTime? TryParseNumericDate(string norm, DateTime anchor)
    {
        var m3 = Regex.Match(norm, @"(\d{1,4})\s*[\-/\.\\]\s*(\d{1,4})\s*[\-/\.\\]\s*(\d{1,4})");
        if (!m3.Success) return null;

        int n1 = int.Parse(m3.Groups[1].Value, CultureInfo.InvariantCulture);
        int n2 = int.Parse(m3.Groups[2].Value, CultureInfo.InvariantCulture);
        int n3 = int.Parse(m3.Groups[3].Value, CultureInfo.InvariantCulture);

        int year = 0, month = 0, day = 0;
        bool hintHijri = norm.Contains("هـ") || Regex.IsMatch(norm, @"\d\s*ه\b");

        if (n1 >= 1300) { year = n1; month = n2; day = n3; }
        else if (n3 >= 1300) { day = n1; month = n2; year = n3; }
        else if (n2 >= 1300) { day = n1; year = n2; month = n3; }
        else if (n3 >= 20 && n3 <= 99)
        {
            year = (hintHijri || (n3 >= 40 && n3 <= 59)) ? (1400 + n3) : (2000 + n3);
            day = n1; month = n2;
        }
        else if (n1 >= 20 && n1 <= 99)
        {
            year = (hintHijri || (n1 >= 40 && n1 <= 59)) ? (1400 + n1) : (2000 + n1);
            month = n2; day = n3;
        }

        if (month > 12 && day >= 1 && day <= 12)
            (day, month) = (month, day);

        if (year >= 1400 && year <= 1550)
            return TryHijriToGregorian(year, month, day);

        if (year >= 2000 && year <= 2099 && month >= 1 && month <= 12 && day >= 1 && day <= 31)
        {
            try { return new DateTime(year, month, day); } catch { }
        }
        return null;
    }

    private static DateTime? TryParseHijriTextDate(string norm, DateTime anchor)
    {
        var mRev = Regex.Match(norm, @"\b(14\d{2}|15\d{2})\s*[/\-\s]+\s*([\u0621-\u064A\s]{3,22}?)\s*[/\-\s]+\s*(\d{1,2})\b");
        if (mRev.Success)
        {
            int y = int.Parse(mRev.Groups[1].Value, CultureInfo.InvariantCulture);
            int m = ParseHijriMonthName(mRev.Groups[2].Value);
            int d = int.Parse(mRev.Groups[3].Value, CultureInfo.InvariantCulture);
            if (m >= 1 && m <= 12 && d >= 1 && d <= 30)
            {
                var hDt = TryHijriToGregorian(y, m, d);
                if (hDt.HasValue) return hDt;
            }
        }

        var mMonthFirst = Regex.Match(norm, @"\b([\u0621-\u064A]{3,12}(?:\s+(?:الاول|الثاني|الاخر|الاولي|الثانيه|الاخره|القعده|الحجه))?)\s*(?:(14\d{2}|15\d{2})\s*[/\-\s]+)?(\d{1,2})\b");
        if (mMonthFirst.Success)
        {
            int m = ParseHijriMonthName(mMonthFirst.Groups[1].Value);
            int d = int.Parse(mMonthFirst.Groups[3].Value, CultureInfo.InvariantCulture);
            if (m >= 1 && m <= 12 && d >= 1 && d <= 30)
            {
                int y = mMonthFirst.Groups[2].Success
                    ? int.Parse(mMonthFirst.Groups[2].Value, CultureInfo.InvariantCulture)
                    : GetCurrentHijriYear(anchor);
                var hDt = TryHijriToGregorian(y, m, d);
                if (hDt.HasValue) return hDt;
            }
        }

        var mHijriText = Regex.Match(norm, @"\b(\d{1,2})\s*[/\-\s]+\s*([\u0621-\u064A\s]{3,22}?)(?:\s*[/\-\s]*\s*(14\d{2}|15\d{2}))?(?:\s*ه|\b|$)");
        if (mHijriText.Success)
        {
            int d = int.Parse(mHijriText.Groups[1].Value, CultureInfo.InvariantCulture);
            int m = ParseHijriMonthName(mHijriText.Groups[2].Value);
            if (m >= 1 && m <= 12 && d >= 1 && d <= 30)
            {
                int y = mHijriText.Groups[3].Success
                    ? int.Parse(mHijriText.Groups[3].Value, CultureInfo.InvariantCulture)
                    : GetCurrentHijriYear(anchor);

                var hDt = TryHijriToGregorian(y, m, d);
                if (hDt.HasValue)
                {
                    if (!mHijriText.Groups[3].Success && (hDt.Value.Date - anchor.Date).TotalDays > 30)
                        hDt = TryHijriToGregorian(y - 1, m, d) ?? hDt;
                    return hDt;
                }
            }
        }

        return null;
    }

    private static DateTime? TryParseGregorianTextDate(string norm, DateTime anchor)
    {
        var mGregText = Regex.Match(norm, @"\b(\d{1,2})\s+([\u0621-\u064Aa-zA-Z\s]{3,18}?)(?:\s*[/\-\s]+\s*(20\d{2}))?(?:\s*م\b|$|[\s/\-])");
        if (mGregText.Success)
        {
            int d = int.Parse(mGregText.Groups[1].Value, CultureInfo.InvariantCulture);
            int m = ParseGregorianMonthName(mGregText.Groups[2].Value);
            if (m >= 1 && m <= 12 && d >= 1 && d <= 31)
            {
                int y = mGregText.Groups[3].Success
                    ? int.Parse(mGregText.Groups[3].Value, CultureInfo.InvariantCulture)
                    : anchor.Year;
                try
                {
                    var dt = new DateTime(y, m, d);
                    if (!mGregText.Groups[3].Success && (dt.Date - anchor.Date).TotalDays > 30)
                        dt = new DateTime(y - 1, m, d);
                    return dt;
                }
                catch { }
            }
        }
        return null;
    }

    private static int GetCurrentHijriYear(DateTime dt)
    {
        DateTime adj = dt.AddDays(_hijriDayOffset);
        try { return new UmAlQuraCalendar().GetYear(adj); }
        catch { return new HijriCalendar().GetYear(adj); }
    }

    private static int ParseHijriMonthName(string monthText)
    {
        string m = Normalize(monthText);
        if (m.Contains("محرم")) return 1;
        if (m.Contains("صفر")) return 2;
        if (m.Contains("ربيع") && (m.Contains("اول") || m.Contains("1"))) return 3;
        if (m.Contains("ربيع") && (m.Contains("ثان") || m.Contains("اخر") || m.Contains("2"))) return 4;
        if (m.Contains("جماد") && (m.Contains("اول") || m.Contains("1"))) return 5;
        if (m.Contains("جماد") && (m.Contains("ثان") || m.Contains("اخر") || m.Contains("2"))) return 6;
        if (m.Contains("رجب")) return 7;
        if (m.Contains("شعبان")) return 8;
        if (m.Contains("رمضان")) return 9;
        if (m.Contains("شوال")) return 10;
        if (m.Contains("قعده")) return 11;
        if (m.Contains("حجه")) return 12;
        return 0;
    }

    private static int ParseGregorianMonthName(string monthText)
    {
        string m = Normalize(monthText).ToLowerInvariant();
        if (m.Contains("يناير") || m.Contains("كانون ثان") || m.Contains("jan")) return 1;
        if (m.Contains("فبراير") || m.Contains("شباط") || m.Contains("feb")) return 2;
        if (m.Contains("مارس") || m.Contains("اذار") || m.Contains("mar")) return 3;
        if (m.Contains("ابريل") || m.Contains("نيسان") || m.Contains("apr")) return 4;
        if (m.Contains("مايو") || m.Contains("ايار") || m.Contains("may")) return 5;
        if (m.Contains("يونيو") || m.Contains("حزيران") || m.Contains("jun")) return 6;
        if (m.Contains("يوليو") || m.Contains("تموز") || m.Contains("jul")) return 7;
        if (m.Contains("اغسطس") || m.Contains("اب") || m.Contains("aug")) return 8;
        if (m.Contains("سبتمبر") || m.Contains("ايلول") || m.Contains("sep")) return 9;
        if (m.Contains("اكتوبر") || m.Contains("تشرين اول") || m.Contains("oct")) return 10;
        if (m.Contains("نوفمبر") || m.Contains("تشرين ثان") || m.Contains("nov")) return 11;
        if (m.Contains("ديسمبر") || m.Contains("كانون اول") || m.Contains("dec")) return 12;
        return 0;
    }
}

// ============================================================
// 2. محرك القرآن الكريم المتقدم (114 سورة + الأوجه والصفحات + الصيغ الموحدة + الفحص الذكي)
// ============================================================
public readonly record struct VerseSegment(int SurahIndex, int StartVerse, int EndVerse);

public static class QuranParser
{
    public static readonly string[] Surahs = {
        "الفاتحة", "البقرة", "آل عمران", "النساء", "المائدة", "الأنعام", "الأعراف", "الأنفال", "التوبة", "يونس",
        "هود", "يوسف", "الرعد", "إبراهيم", "الحجر", "النحل", "الإسراء", "الكهف", "مريم", "طه",
        "الأنبياء", "الحج", "المؤمنون", "النور", "الفرقان", "الشعراء", "النمل", "القصص", "العنكبوت", "الروم",
        "لقمان", "السجدة", "الأحزاب", "سبأ", "فاطر", "يس", "الصافات", "ص", "الزمر", "غافر",
        "فصلت", "الشورى", "الزخرف", "الدخان", "الجاثية", "الأحقاف", "محمد", "الفتح", "الحجرات", "ق",
        "الذاريات", "الطور", "النجم", "القمر", "الرحمن", "الواقعة", "الحديد", "المجادلة", "الحشر", "الممتحنة",
        "الصف", "الجمعة", "المنافقون", "التغابن", "الطلاق", "التحريم", "الملك", "القلم", "الحاقة", "المعارج",
        "نوح", "الجن", "المزمل", "المدثر", "القيامة", "الإنسان", "المرسلات", "النبأ", "النازعات", "عبس",
        "التكوير", "الانفطار", "المطففين", "الانشقاق", "البروج", "الطارق", "الأعلى", "الغاشية", "الفجر", "البلد",
        "الشمس", "الليل", "الضحى", "الشرح", "التين", "العلق", "القدر", "البينة", "الزلزلة", "العاديات",
        "القارعة", "التكاثر", "العصر", "الهمزة", "الفيل", "قريش", "الماعون", "الكوثر", "الكافرون", "النصر",
        "المسد", "الإخلاص", "الفلق", "الناس"
    };

    public static readonly int[] VerseCounts = {
        7, 286, 200, 176, 120, 165, 206, 75, 129, 109,
        123, 111, 43, 52, 99, 128, 111, 110, 98, 135,
        112, 78, 118, 64, 77, 227, 93, 88, 69, 60,
        34, 30, 73, 54, 45, 83, 182, 88, 75, 85,
        54, 53, 89, 59, 37, 35, 38, 29, 18, 45,
        60, 49, 62, 55, 78, 96, 29, 22, 24, 13,
        14, 11, 11, 18, 12, 12, 30, 52, 52, 44,
        28, 28, 20, 56, 40, 31, 50, 40, 46, 42,
        29, 19, 36, 25, 22, 17, 19, 26, 30, 20,
        15, 21, 11, 8, 8, 19, 5, 8, 8, 11,
        11, 8, 3, 9, 5, 4, 7, 3, 6, 3,
        5, 4, 5, 6
    };

    // تُملأ تلقائياً عند وجود ملف MushafPages.cs المولّد ببيانات مصحف المدينة (604 صفحة)
    public static (int SurahIdx, int Verse)[] MushafPageStarts = Array.Empty<(int, int)>();

    private static readonly string[] NormalizedSurahs;
    private static readonly string[] StrippedSurahs;

    static QuranParser()
    {
        NormalizedSurahs = new string[Surahs.Length];
        StrippedSurahs = new string[Surahs.Length];
        for (int i = 0; i < Surahs.Length; i++)
        {
            NormalizedSurahs[i] = ArabicHelper.Normalize(Surahs[i]);
            StrippedSurahs[i] = StripAl(NormalizedSurahs[i]);
        }
    }

    public static string StripTrailingSummaryTag(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText)) return "";
        return Regex.Replace(rawText, @"\s*\[[^\]]+\]\s*$", "").Trim();
    }

    private static readonly int[] JuzStartPages =
    {
        1, 22, 42, 62, 82, 102, 121, 142, 162, 182,
        201, 222, 242, 262, 282, 302, 322, 342, 362, 382,
        402, 422, 442, 462, 482, 502, 522, 542, 562, 582
    };

    public static bool HasIncompleteVerseRange(string? rawVal)
    {
        if (string.IsNullOrWhiteSpace(rawVal)) return false;
        string clean = ArabicHelper.StripDecorations(StripTrailingSummaryTag(rawVal));
        if (string.IsNullOrWhiteSpace(clean)) return false;
        string norm = ArabicHelper.Normalize(clean);
        return Regex.IsMatch(norm, @"\d{1,3}\s*(?:[»«]+|>{2,}|<{2,}|-+|–|—|~|\b(?:الي|الا|حتي))\s*[\)\]\}\.\،,]*\s*$");
    }

    public sealed class JuzProgressDetail
    {
        public int JuzNumber { get; set; }
        public int State { get; set; } // 0: لم يبدأ | 1: جارٍ | 2: مكتمل
        public int Percent { get; set; }
        public string FirstDateIso { get; set; } = "";
        public string LastDateIso { get; set; } = "";
        public int UniqueVerses { get; set; }
        public List<string> SurahNames { get; set; } = new();
        public HashSet<string> TouchedDates { get; set; } = new();
    }

    private static readonly string[] ArabicJuzNames =
    {
        "الأول", "الثاني", "الثالث", "الرابع", "الخامس",
        "السادس", "السابع", "الثامن", "التاسع", "العاشر",
        "الحادي عشر", "الثاني عشر", "الثالث عشر", "الرابع عشر", "الخامس عشر",
        "السادس عشر", "السابع عشر", "الثامن عشر", "التاسع عشر", "العشرون",
        "الحادي والعشرون", "الثاني والعشرون", "الثالث والعشرون", "الرابع والعشرون", "الخامس والعشرون",
        "السادس والعشرون", "السابع والعشرون", "الثامن والعشرون", "التاسع والعشرون", "الثلاثون"
    };

    private static readonly string[] ArabicJuzAccusativeNames =
    {
        "الأول", "الثاني", "الثالث", "الرابع", "الخامس",
        "السادس", "السابع", "الثامن", "التاسع", "العاشر",
        "الحادي عشر", "الثاني عشر", "الثالث عشر", "الرابع عشر", "الخامس عشر",
        "السادس عشر", "السابع عشر", "الثامن عشر", "التاسع عشر", "العشرين",
        "الحادي والعشرين", "الثاني والعشرين", "الثالث والعشرين", "الرابع والعشرين", "الخامس والعشرين",
        "السادس والعشرين", "السابع والعشرين", "الثامن والعشرين", "التاسع والعشرين", "الثلاثين"
    };

    public static string GetArabicJuzName(int juzOneBased) =>
        (juzOneBased >= 1 && juzOneBased <= 30) ? $"الجزء {ArabicJuzNames[juzOneBased - 1]}" : $"الجزء {juzOneBased}";

    public static string GetArabicJuzAccusativeName(int juzOneBased) =>
        (juzOneBased >= 1 && juzOneBased <= 30) ? $"الجزء {ArabicJuzAccusativeNames[juzOneBased - 1]}" : $"الجزء {juzOneBased}";

    public static (string SurahName, int VerseCount) DetectCompletedSurahInfo(string? tasmeeText)
    {
        if (string.IsNullOrWhiteSpace(tasmeeText)) return ("", 0);
        var segs = ExtractVerseSegments(tasmeeText);
        if (segs.Count == 0) return ("", 0);
        for (int i = segs.Count - 1; i >= 0; i--)
        {
            var sg = segs[i];
            if (sg.SurahIndex >= 0 && sg.SurahIndex < VerseCounts.Length && sg.EndVerse >= VerseCounts[sg.SurahIndex])
                return (Surahs[sg.SurahIndex], VerseCounts[sg.SurahIndex]);
        }
        return ("", 0);
    }

    public static string DetectCompletedSurahName(string? tasmeeText) =>
        DetectCompletedSurahInfo(tasmeeText).SurahName;

    public static (JuzProgressDetail[] Details, int CompletedJuz, int PartialJuz, int UniqueVerses, int ApproxPages, int PercentMushaf)
        ComputeDetailedMushafJuzProgress(IEnumerable<(string DateIso, string TasmeeText)> datedRecitations)
    {
        var seenBySurah = new Dictionary<int, HashSet<int>>();
        var pagesTouched = new HashSet<int>();
        var pagesPerJuz = new HashSet<int>[30];
        var surahsPerJuz = new HashSet<int>[30];
        var datesPerJuz = new HashSet<string>[30];
        var versesPerJuz = new HashSet<long>[30];

        for (int j = 0; j < 30; j++)
        {
            pagesPerJuz[j] = new HashSet<int>();
            surahsPerJuz[j] = new HashSet<int>();
            datesPerJuz[j] = new HashSet<string>();
            versesPerJuz[j] = new HashSet<long>();
        }

        int lastSurah = -1, lastVerse = 0;
        foreach (var (dateIso, entry) in datedRecitations)
        {
            if (string.IsNullOrWhiteSpace(entry)) continue;
            var segs = ExtractVerseSegments(entry, lastSurah, lastVerse);
            foreach (var seg in segs)
            {
                if (seg.SurahIndex < 0 || seg.SurahIndex >= VerseCounts.Length) continue;
                int maxV = VerseCounts[seg.SurahIndex];
                int s = Math.Clamp(seg.StartVerse, 1, maxV);
                int e = Math.Clamp(seg.EndVerse, s, maxV);
                if (!seenBySurah.TryGetValue(seg.SurahIndex, out var set))
                {
                    set = new HashSet<int>();
                    seenBySurah[seg.SurahIndex] = set;
                }
                for (int v = s; v <= e; v++)
                {
                    set.Add(v);
                    int page = GetMushafPageForVerse(seg.SurahIndex, v);
                    if (page >= 1)
                    {
                        pagesTouched.Add(page);
                        int juz = GetJuzFromPage(page);
                        if (juz >= 0 && juz < 30)
                        {
                            pagesPerJuz[juz].Add(page);
                            surahsPerJuz[juz].Add(seg.SurahIndex);
                            versesPerJuz[juz].Add(((long)seg.SurahIndex << 16) | (uint)v);
                            if (!string.IsNullOrWhiteSpace(dateIso))
                                datesPerJuz[juz].Add(dateIso);
                        }
                    }
                }
                lastSurah = seg.SurahIndex;
                lastVerse = e;
            }
        }

        int totalUnique = seenBySurah.Values.Sum(x => x.Count);
        var details = new JuzProgressDetail[30];
        int doneCnt = 0, partCnt = 0;

        for (int j = 0; j < 30; j++)
        {
            int jStart = JuzStartPages[j];
            int jEnd = (j + 1 < 30) ? (JuzStartPages[j + 1] - 1) : 604;
            int jTotalPages = Math.Max(1, jEnd - jStart + 1);
            int covered = pagesPerJuz[j].Count;
            int jPct = Math.Clamp((int)Math.Round(covered * 100.0 / jTotalPages), 0, 100);
            int st = covered == 0 ? 0 : (covered >= Math.Max(1, (int)Math.Floor(jTotalPages * 0.85)) ? 2 : 1);
            if (st == 2) { doneCnt++; jPct = Math.Max(jPct, 95); }
            else if (st == 1) partCnt++;

            string firstD = "", lastD = "";
            if (datesPerJuz[j].Count > 0)
            {
                var orderedDates = datesPerJuz[j].OrderBy(d => d, StringComparer.Ordinal).ToList();
                firstD = orderedDates[0];
                lastD = orderedDates[^1];
            }

            details[j] = new JuzProgressDetail
            {
                JuzNumber = j + 1,
                State = st,
                Percent = jPct,
                FirstDateIso = firstD,
                LastDateIso = lastD,
                UniqueVerses = versesPerJuz[j].Count,
                SurahNames = surahsPerJuz[j].OrderBy(idx => idx).Select(idx => Surahs[idx]).ToList(),
                TouchedDates = datesPerJuz[j]
            };
        }

        int pct = Math.Clamp((int)Math.Round(totalUnique * 100.0 / 6236.0), 0, 100);
        return (details, doneCnt, partCnt, totalUnique, pagesTouched.Count, pct);
    }

    public static int GetMushafPageForVerse(int surahIdx, int verse)
    {
        if (MushafPageStarts.Length < 604) return -1;
        int lo = 0, hi = MushafPageStarts.Length - 1, ans = 0;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var p = MushafPageStarts[mid];
            int cmp = p.SurahIdx != surahIdx ? p.SurahIdx.CompareTo(surahIdx) : p.Verse.CompareTo(verse);
            if (cmp <= 0) { ans = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return ans + 1;
    }

    public static int GetJuzFromPage(int pageOneBased)
    {
        if (pageOneBased < 1) return -1;
        for (int j = JuzStartPages.Length - 1; j >= 0; j--)
        {
            if (pageOneBased >= JuzStartPages[j]) return j;
        }
        return 0;
    }

    public static (int[] JuzStates, int CompletedJuz, int PartialJuz, int UniqueVerses, int ApproxPages, int PercentMushaf)
        ComputeMushafJuzProgress(IEnumerable<string?> recitationTexts)
    {
        var seenBySurah = new Dictionary<int, HashSet<int>>();
        int lastSurah = -1, lastVerse = 0;

        foreach (var entry in recitationTexts)
        {
            if (string.IsNullOrWhiteSpace(entry)) continue;
            var segs = ExtractVerseSegments(entry, lastSurah, lastVerse);
            foreach (var seg in segs)
            {
                if (seg.SurahIndex < 0 || seg.SurahIndex >= VerseCounts.Length) continue;
                int maxV = VerseCounts[seg.SurahIndex];
                int s = Math.Clamp(seg.StartVerse, 1, maxV);
                int e = Math.Clamp(seg.EndVerse, s, maxV);
                if (!seenBySurah.TryGetValue(seg.SurahIndex, out var set))
                {
                    set = new HashSet<int>();
                    seenBySurah[seg.SurahIndex] = set;
                }
                for (int v = s; v <= e; v++) set.Add(v);
                lastSurah = seg.SurahIndex;
                lastVerse = e;
            }
        }

        int totalUnique = 0;
        var pagesTouched = new HashSet<int>();
        var pagesPerJuz = new HashSet<int>[30];
        for (int j = 0; j < 30; j++) pagesPerJuz[j] = new HashSet<int>();

        foreach (var kv in seenBySurah)
        {
            totalUnique += kv.Value.Count;
            foreach (int v in kv.Value)
            {
                int page = GetMushafPageForVerse(kv.Key, v);
                if (page >= 1)
                {
                    pagesTouched.Add(page);
                    int juz = GetJuzFromPage(page);
                    if (juz >= 0 && juz < 30) pagesPerJuz[juz].Add(page);
                }
            }
        }

        int[] states = new int[30];
        int doneCnt = 0, partCnt = 0;
        for (int j = 0; j < 30; j++)
        {
            int jStart = JuzStartPages[j];
            int jEnd = (j + 1 < 30) ? (JuzStartPages[j + 1] - 1) : 604;
            int jTotalPages = Math.Max(1, jEnd - jStart + 1);
            int covered = pagesPerJuz[j].Count;
            if (covered == 0) states[j] = 0;
            else if (covered >= Math.Max(1, (int)Math.Floor(jTotalPages * 0.85)))
            {
                states[j] = 2;
                doneCnt++;
            }
            else
            {
                states[j] = 1;
                partCnt++;
            }
        }

        int pct = Math.Clamp((int)Math.Round(totalUnique * 100.0 / 6236.0), 0, 100);
        return (states, doneCnt, partCnt, totalUnique, pagesTouched.Count, pct);
    }

    public static bool ContainsOpenTaSurah(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;
        string clean = ArabicHelper.StripDecorations(text);
        return Regex.IsMatch(clean, @"(?:^|[^\p{L}])سورت(?:$|[^\p{L}])");
    }

    public static bool IsUnrecognizedQuranFieldValue(string? rawVal)
    {
        string clean = ArabicHelper.StripDecorations(StripTrailingSummaryTag(rawVal));
        if (string.IsNullOrWhiteSpace(clean)) return false;

        string norm = ArabicHelper.Normalize(clean);
        if (norm.Length <= 1 ||
            Regex.IsMatch(norm, @"^[\p{P}\p{S}\s]+$") ||
            NonQuranValues.Contains(norm) ||
            norm.StartsWith("لا يوجد") || norm.StartsWith("لايوجد") ||
            norm.StartsWith("ما تيسر") || norm.StartsWith("ماتيسر") ||
            norm.StartsWith("ما حفظ"))
            return false;

        var parsed = ParseQuranEntry(clean, -1, 0, 0, false);
        if (parsed.VerseCount > 0) return false;

        if (ContainsOpenTaSurah(clean)) return true;

        bool hasSurahOrPartKeyword = Regex.IsMatch(norm,
            @"\b(?:ال)?(سوره|سور|جزء|جز|اجزاء|حزب|احزاب|ربع|ارباع|نصف|ثمن|وجه|وجهين|اوجه|صفحه|صفحتين|صفحات|ايه|ايات|كامله|كامل|تكمله|بقيه|اواخر|خواتيم)\b");
        if (hasSurahOrPartKeyword)
        {
            if (Regex.IsMatch(norm, @"\b(?:ال)?(سوره|سور)\b"))
            {
                var (_, foundS) = TokenizeAndFindSurahs(clean, -1);
                if (foundS.Count == 0) return true;
            }
            return false;
        }

        var (_, foundAny) = TokenizeAndFindSurahs(clean, -1);
        return foundAny.Count == 0;
    }

    public static string FormatLastProgress(int surahIndex, int lastVerse)
    {
        if (surahIndex < 0 || surahIndex >= Surahs.Length) return "";
        string name = Surahs[surahIndex];
        int maxV = VerseCounts[surahIndex];
        if (lastVerse <= 0) return name;
        if (lastVerse >= maxV) return $"{name} (إلى آخرها)";
        return $"{name} (آية {lastVerse})";
    }

    /// <summary>
    /// تنسيق سورة ونطاق آياتها أو أوجهها حسب الصيغة الموحدة ونمط الطباعة (0: آيات | 1: سور | 2: أوجه) والقالب المخصص.
    /// </summary>
    public static string FormatSurahRange(
        int surahIdx,
        int startV,
        int endV,
        string rawPortion,
        int formatStyle,
        int printMode = 0,
        string customTemplate = "")
    {
        if (surahIdx < 0 || surahIdx >= Surahs.Length) return rawPortion ?? "";
        string surahName = Surahs[surahIdx];
        int maxV = VerseCounts[surahIdx];

        // نمط الطباعة كسور فقط
        if (printMode == 1)
            return surahName;

        if (startV > 0 && endV >= startV)
        {
            startV = Math.Clamp(startV, 1, maxV);
            endV = Math.Clamp(endV, startV, maxV);

            // نمط الطباعة كأوجه
            if (printMode == 2)
            {
                var (fStart, fEnd) = TryGetSurahFaceRange(surahIdx, startV, endV);
                if (fStart > 0 && fEnd >= fStart)
                {
                    if (fStart == fEnd)
                        return formatStyle == 0 ? $"{surahName} الوجه {fStart}" : $"{surahName} (الوجه {fStart})";

                    if (!string.IsNullOrWhiteSpace(customTemplate) && customTemplate.Contains("{السورة}"))
                    {
                        return customTemplate
                            .Replace("{السورة}", surahName)
                            .Replace("{البداية}", $"الوجه {fStart}")
                            .Replace("{النهاية}", $"الوجه {fEnd}");
                    }

                    return formatStyle switch
                    {
                        1 => $"{surahName} (من الوجه {fStart} إلى {fEnd})",
                        2 => $"{surahName} (الوجه {fStart} - {fEnd})",
                        _ => $"{surahName} الوجه {fStart} إلى {fEnd}"
                    };
                }
            }

            if (startV == 1 && endV == maxV)
                return formatStyle == 0 ? $"{surahName} كاملة" : $"{surahName} (كاملة)";

            if (startV == endV)
                return formatStyle == 0 ? $"{surahName} آية {startV}" : $"{surahName} (آية {startV})";

            bool toEnd = (endV == maxV);
            string endLabel = toEnd ? "آخرها" : endV.ToString(CultureInfo.InvariantCulture);

            if (!string.IsNullOrWhiteSpace(customTemplate) && customTemplate.Contains("{السورة}"))
            {
                return customTemplate
                    .Replace("{السورة}", surahName)
                    .Replace("{البداية}", startV.ToString(CultureInfo.InvariantCulture))
                    .Replace("{النهاية}", endLabel);
            }

            return formatStyle switch
            {
                1 => toEnd ? $"{surahName} (من {startV} إلى آخرها)" : $"{surahName} (من {startV} إلى {endV})",
                2 => toEnd ? $"{surahName} ({startV} - {endV} / آخرها)" : $"{surahName} ({startV} - {endV})",
                _ => toEnd ? $"{surahName} {startV} إلى آخرها" : $"{surahName} {startV} إلى {endV}"
            };
        }

        if (!string.IsNullOrWhiteSpace(rawPortion))
            return formatStyle == 0 ? $"{surahName} {rawPortion}" : $"{surahName} ({rawPortion})";

        return surahName;
    }

    /// <summary>
    /// استخراج أول سورة أو آخر سورة فقط من نص التسميع لعرضها في عمودي (بداية التسميع) و(نهاية التسميع).
    /// </summary>
    public static string ExtractBoundaryRecitation(
        string? rawText,
        bool wantLast,
        int formatStyle = 0,
        int printMode = 0,
        string customTemplate = "")
    {
        if (string.IsNullOrWhiteSpace(rawText)) return "-";
        string clean = StripTrailingSummaryTag(rawText).Trim();
        if (string.IsNullOrWhiteSpace(clean) || clean == "لم يُحدد" || clean == "-") return "-";

        var segs = ExtractVerseSegments(clean);
        if (segs.Count > 0)
        {
            var chosen = wantLast ? segs[^1] : segs[0];
            if (chosen.SurahIndex >= 0 && chosen.SurahIndex < Surahs.Length)
            {
                int maxV = VerseCounts[chosen.SurahIndex];
                if (chosen.StartVerse <= 1 && chosen.EndVerse >= maxV)
                    return Surahs[chosen.SurahIndex];

                return FormatSurahRange(
                    chosen.SurahIndex,
                    chosen.StartVerse,
                    chosen.EndVerse,
                    "",
                    formatStyle,
                    printMode,
                    customTemplate);
            }
        }

        var parts = clean.Split(" + ", StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 1)
            return (wantLast ? parts[^1] : parts[0]).Trim();

        return clean;
    }

    private static List<(int StartV, int EndV)> GetSurahPageSpans(int surahIdx)
    {
        var surahPages = new List<(int StartV, int EndV)>();
        if (MushafPageStarts.Length < 604 || surahIdx < 0 || surahIdx >= VerseCounts.Length)
            return surahPages;

        int maxV = VerseCounts[surahIdx];
        for (int p = 0; p < MushafPageStarts.Length; p++)
        {
            var cur = MushafPageStarts[p];
            var next = (p + 1 < MushafPageStarts.Length) ? MushafPageStarts[p + 1] : (SurahIdx: 114, Verse: 1);

            bool pageContainsSurah =
                (cur.SurahIdx < surahIdx && (next.SurahIdx > surahIdx || (next.SurahIdx == surahIdx && next.Verse > 1))) ||
                (cur.SurahIdx == surahIdx);

            if (!pageContainsSurah) continue;

            int sV = (cur.SurahIdx == surahIdx) ? cur.Verse : 1;
            int eV = (next.SurahIdx == surahIdx) ? Math.Max(sV, next.Verse - 1) : maxV;

            if (sV <= maxV && eV >= sV)
                surahPages.Add((sV, Math.Min(eV, maxV)));
        }
        return surahPages;
    }

    private static (int FaceStartOneBased, int FaceEndOneBased) TryGetSurahFaceRange(int surahIdx, int startV, int endV)
    {
        var spans = GetSurahPageSpans(surahIdx);
        if (spans.Count == 0) return (0, 0);

        int fStart = -1, fEnd = -1;
        for (int i = 0; i < spans.Count; i++)
        {
            if (fStart == -1 && spans[i].EndV >= startV)
                fStart = i + 1;
            if (spans[i].StartV <= endV)
                fEnd = i + 1;
        }
        if (fStart <= 0 || fEnd < fStart) return (0, 0);
        return (fStart, fEnd);
    }

    private static (int StartV, int EndV) TryResolveSurahFace(int surahIdx, int faceIndexZeroBased, int faceCount, bool fromEnd, int prevLastVerse)
    {
        var surahPages = GetSurahPageSpans(surahIdx);
        if (surahPages.Count == 0) return (0, 0);

        int maxV = VerseCounts[surahIdx];
        int startIdx;
        if (fromEnd)
            startIdx = Math.Max(0, surahPages.Count - faceCount);
        else if (faceIndexZeroBased >= 0)
            startIdx = Math.Clamp(faceIndexZeroBased, 0, surahPages.Count - 1);
        else if (prevLastVerse > 0 && prevLastVerse < maxV)
        {
            startIdx = surahPages.FindIndex(x => x.EndV > prevLastVerse);
            if (startIdx < 0) startIdx = surahPages.Count - 1;
        }
        else
            startIdx = 0;

        int endIdx = Math.Clamp(startIdx + Math.Max(1, faceCount) - 1, startIdx, surahPages.Count - 1);
        int finalStart = (faceIndexZeroBased < 0 && !fromEnd && prevLastVerse > 0 && prevLastVerse < surahPages[startIdx].EndV)
            ? Math.Max(surahPages[startIdx].StartV, prevLastVerse + 1)
            : surahPages[startIdx].StartV;

        return (finalStart, surahPages[endIdx].EndV);
    }

    private static List<VerseSegment> BuildSegmentsFromMushafPages(int pStart, int pEnd)
    {
        var segs = new List<VerseSegment>();
        if (MushafPageStarts.Length < 604 || pStart < 1 || pEnd > 604 || pStart > pEnd)
            return segs;

        var startAnchor = MushafPageStarts[pStart - 1];
        var nextAfterEnd = (pEnd < 604) ? MushafPageStarts[pEnd] : (SurahIdx: 114, Verse: 1);

        int lastSurah = (nextAfterEnd.Verse == 1) ? nextAfterEnd.SurahIdx - 1 : nextAfterEnd.SurahIdx;
        int lastVerse = (nextAfterEnd.Verse == 1)
            ? VerseCounts[Math.Clamp(lastSurah, 0, 113)]
            : Math.Max(1, nextAfterEnd.Verse - 1);

        if (lastSurah < startAnchor.SurahIdx) return segs;

        for (int s = startAnchor.SurahIdx; s <= lastSurah && s < Surahs.Length; s++)
        {
            int sv = (s == startAnchor.SurahIdx) ? startAnchor.Verse : 1;
            int ev = (s == lastSurah) ? Math.Min(lastVerse, VerseCounts[s]) : VerseCounts[s];
            if (sv <= ev)
                segs.Add(new VerseSegment(s, sv, ev));
        }

        return segs;
    }

    public static (string FormattedText, int LastSurahIndex, int LastVerse, int VerseCount, List<VerseSegment> Segments) TryParseAbsoluteMushafPage(
        string normRaw, int formatStyle, int printMode = 0, string customTemplate = "")
    {
        var mRange = Regex.Match(normRaw, @"(?:من\s*)?(?:ال)?(?:صفحه|صفحات|وجه|اوجه)\s*(\d{1,3})\s*(?:الي|الا|حتي|-|–|—|~|(?:[»«]\s*)+)\s*(?:ال)?(?:صفحه|وجه)?\s*(\d{1,3})\b");
        var mSingle = Regex.Match(normRaw, @"\b(?:ال)?(?:صفحه|وجه)\s*(\d{1,3})\b");

        int pStart = 0, pEnd = 0;
        if (mRange.Success)
        {
            pStart = int.Parse(mRange.Groups[1].Value, CultureInfo.InvariantCulture);
            pEnd = int.Parse(mRange.Groups[2].Value, CultureInfo.InvariantCulture);
            if (pStart > pEnd) (pStart, pEnd) = (pEnd, pStart);
        }
        else if (mSingle.Success)
        {
            pStart = pEnd = int.Parse(mSingle.Groups[1].Value, CultureInfo.InvariantCulture);
        }
        else
            return ("", -1, 0, 0, new List<VerseSegment>());

        if (pStart < 1 || pEnd > 604) return ("", -1, 0, 0, new List<VerseSegment>());

        if (MushafPageStarts.Length >= 604)
        {
            var segs = BuildSegmentsFromMushafPages(pStart, pEnd);
            if (segs.Count > 0)
            {
                int totalVerses = segs.Sum(sg => Math.Max(0, sg.EndVerse - sg.StartVerse + 1));
                var last = segs[^1];
                var formattedParts = segs
                    .Select(sg => FormatSurahRange(sg.SurahIndex, sg.StartVerse, sg.EndVerse, "", formatStyle, printMode, customTemplate))
                    .ToList();
                return (string.Join(" + ", formattedParts), last.SurahIndex, last.EndVerse, totalVerses, segs);
            }
        }

        string fallback = (pStart == pEnd) ? $"صفحة {pStart}" : $"صفحات {pStart} إلى {pEnd}";
        return (fallback, -1, 0, 0, new List<VerseSegment>());
    }

    private static int ParseOrdinalZeroBased(string ord)
    {
        if (string.IsNullOrWhiteSpace(ord)) return -1;
        string n = ArabicHelper.Normalize(ord);

        var numM = Regex.Match(n, @"\b(\d{1,2})\b");
        if (numM.Success && int.TryParse(numM.Groups[1].Value, out int dVal) && dVal >= 1 && dVal <= 60)
            return dVal - 1;

        int units = 0;
        if (n.Contains("حادي") || n.Contains("حاديه") || n.Contains("واحد")) units = 1;
        else if (n.Contains("ثاني") || n.Contains("ثانيه") || n.Contains("ثان")) units = 2;
        else if (n.Contains("ثالث")) units = 3;
        else if (n.Contains("رابع")) units = 4;
        else if (n.Contains("خامس")) units = 5;
        else if (n.Contains("سادس")) units = 6;
        else if (n.Contains("سابع")) units = 7;
        else if (n.Contains("ثامن")) units = 8;
        else if (n.Contains("تاسع")) units = 9;
        else if (n.Contains("اول")) units = 1;

        int tens = 0;
        if (n.Contains("خمسون") || n.Contains("خمسين")) tens = 50;
        else if (n.Contains("اربعون") || n.Contains("اربعين")) tens = 40;
        else if (n.Contains("ثلاثون") || n.Contains("ثلاثين")) tens = 30;
        else if (n.Contains("عشرون") || n.Contains("عشرين")) tens = 20;
        else if (n.Contains("عشر") || n.Contains("عاشر")) tens = 10;

        int total = tens + units;
        if (total >= 1 && total <= 60) return total - 1;
        return -1;
    }

    private static readonly Dictionary<string, int> Aliases = new()
    {
        { "ام الكتاب", 0 }, { "فاتحه الكتاب", 0 }, { "الحمد", 0 },
        { "ال عمران", 2 }, { "العمران", 2 }, { "عمران", 2 },
        { "النسا", 3 }, { "المايده", 4 },
        { "براءه", 8 }, { "براه", 8 },
        { "ابرهيم", 13 },
        { "الاسرا", 16 }, { "بني اسراييل", 16 }, { "بني اسرايل", 16 },
        { "طها", 19 }, { "طاها", 19 },
        { "الانبيا", 20 },
        { "المومنين", 22 }, { "مومنين", 22 },
        { "الشعرا", 25 },
        { "الم السجده", 31 },
        { "الملايكه", 34 },
        { "ياسين", 35 },
        { "صاد", 37 },
        { "المومن", 39 },
        { "حم السجده", 40 }, { "حاميم السجده", 40 },
        { "الشورا", 41 },
        { "الجاسيه", 44 }, { "جاسيه", 44 },
        { "القتال", 46 },
        { "قاف", 49 },
        { "الذريات", 50 },
        { "الرحمان", 54 }, { "رحمان", 54 },
        { "الوقعه", 55 }, { "وقعه", 55 },
        { "قد سمع", 57 },
        { "المنافقين", 62 }, { "منافقين", 62 },
        { "التحربم", 65 },
        { "تبارك", 66 },
        { "نون", 67 },
        { "الدهر", 75 }, { "هل اتي", 75 }, { "الاسان", 75 },
        { "المرسله", 76 },
        { "عم", 77 }, { "عم يتساءلون", 77 }, { "عم يتسالون", 77 }, { "عم يتسايلون", 77 },
        { "انبا", 77 }, { "النباء", 77 }, { "نباء", 77 }, { "النبي", 77 },
        { "عبسي", 79 },
        { "الافطار", 81 },
        { "التطفيف", 82 }, { "المطففون", 82 },
        { "الاشقاق", 83 },
        { "تلبروج", 84 },
        { "سبح", 86 }, { "الاعلا", 86 }, { "اعلا", 86 },
        { "العاشيه", 87 },
        { "االفجر", 88 },
        { "اليل", 91 }, { "ليل", 91 },
        { "الضحا", 92 },
        { "الانشراح", 93 }, { "الم نشرح", 93 },
        { "اقرا", 95 },
        { "لم يكن", 97 },
        { "الزلزال", 98 }, { "اذا زلزلت", 98 }, { "زلزلت", 98 },
        { "العاديه", 99 }, { "عاديه", 99 },
        { "الثكاثر", 101 }, { "ثكاثر", 101 },
        { "ايلاف قريش", 105 }, { "لايلاف قريش", 105 },
        { "ارايت", 106 },
        { "الكافرين", 108 }, { "كافرين", 108 }, { "الكفرون", 108 }, { "كفرون", 108 },
        { "اذا جاء", 109 },
        { "تبت", 110 }, { "اللهب", 110 }, { "لهب", 110 }, { "ابي لهب", 110 },
        { "التوحيد", 111 }, { "قل هو الله احد", 111 },
        { "النحم", 52 }, { "نحم", 52 }, { "الزخروف", 42 }, { "الذاريت", 50 },
        { "الحجورا", 48 }, { "الحجرت", 48 }, { "الاحقف", 45 }, { "الجاثه", 44 }, { "فصلة", 40 },
        { "الحدبد", 56 }, { "المجدله", 57 }, { "الممتحن", 59 }, { "التغبن", 63 }, { "القالم", 67 },
        { "الحقه", 68 }, { "المعرج", 69 }, { "المدسر", 73 }, { "القيمه", 74 }, { "المرسلت", 76 },
        { "النازعت", 78 }, { "التكور", 80 }, { "الانفطر", 81 }, { "المطففن", 82 }, { "الانشقق", 83 },
        { "البوج", 84 }, { "الطارق", 85 }, { "الاخلس", 111 }, { "الاخلاص", 111 }, { "المعون", 106 },
        { "الزلزله", 98 }, { "العسر", 102 }, { "القارعه", 100 }, { "الغاشيه", 87 }
    };

    private static readonly HashSet<string> StopWords = new()
    {
        "من", "الي", "الا", "حتي", "ايه", "ايات", "سوره", "سور", "يوره", "وجه", "وجهين", "اوجه",
        "صفحه", "صفحتين", "صفحات", "سطر", "اسطر", "ربع", "نصف", "ثمن", "جزء", "جز", "اجزاء",
        "حزب", "كامله", "كامل", "كلها", "بالكامل", "مع", "ثم", "تم", "تمه", "وا", "لا", "يوجد", "لايوجد",
        "اليوم", "حفظ", "تسميع", "مراجعه", "تلقين", "بدايه", "بدايتها", "نهايه", "نهايتها",
        "اخر", "اخرها", "اول", "اولها", "بقيه", "تكمله", "تتمه", "اواخر", "خواتيم",
        "كل", "في", "عن", "ما", "تيسر", "ماتيسر", "درس", "تجويد", "التجويد", "احكام",
        "الميم", "النون", "الساكنه", "المدود", "تفسير", "فقه", "عقيده", "حديث", "سيره",
        "شيخ", "الحلقه", "فرديه", "جماعيه", "جماعه", "القبول", "رزقه", "الله", "كتب", "اجره", "جزاه",
        "جديد", "ماتم", "شي", "شيء", "بدون", "مافي"
    };

    private static readonly HashSet<string> NonQuranValues = new()
    {
        "لا يوجد", "لايوجد", "ما تيسر", "ماتيسر", "لا شيء", "لا شي", "لاشيء", "لاشي",
        "بدون", "ما في", "مافي", "لا", "تم", "تمه", "نعم", "لا يوجد اليوم", "ء", "ا"
    };

    private static string StripAl(string w) =>
        w.StartsWith("ال") && w.Length > 3 ? w.Substring(2) : w;

    private static bool IsRangeConnectorSegment(string segment)
    {
        string norm = ArabicHelper.Normalize(segment);
        if (string.IsNullOrWhiteSpace(norm)) return false;
        bool hasConnector = Regex.IsMatch(norm, @"(^|\s)(الي|الا|حتي|وحتي|ل|لـ)(\s|$)|[»«]|>>|<<|-|–|—|~");
        bool hasDigits = Regex.IsMatch(norm, @"\d");
        if (!hasConnector || hasDigits) return false;

        string stripped = Regex.Replace(norm, @"(الي|الا|حتي|وحتي|سوره|سورت|من|اخر|نهايه|ل|لـ|[»«><\-–—~،,\.\(\)\s])+", "");
        return stripped.Length == 0;
    }

    private static int TryMatchSurahToken(string rawToken, int lastSurahIndex, bool allowFuzzy)
    {
        string token = Regex.Replace(ArabicHelper.Normalize(rawToken), @"[^\u0621-\u064A]", "");
        if (string.IsNullOrEmpty(token) || StopWords.Contains(token) || StopWords.Contains(StripAl(token)))
            return -1;

        if (token.StartsWith("و") && token.Length is 2 or 3)
        {
            int shortMatch = MatchSingleCandidate(token.Substring(1), lastSurahIndex, false);
            if (shortMatch != -1) return shortMatch;
        }

        if (token.StartsWith("ول") && token.Length >= 4)
        {
            string asAl = "ال" + token.Substring(2);
            int mWlExact = MatchSingleCandidate(asAl, lastSurahIndex, false);
            if (mWlExact != -1) return mWlExact;
            if (allowFuzzy)
            {
                int mWlFuzzy = MatchSingleCandidate(asAl, lastSurahIndex, true);
                if (mWlFuzzy != -1) return mWlFuzzy;
            }
        }

        string candidate = token;
        if ((candidate.StartsWith("و") || candidate.StartsWith("ب")) &&
            candidate.Length >= 4 && candidate != "الواقعه" && candidate != "واقعه" &&
            candidate != "البقره" && candidate != "بقره" && candidate != "البينه" && candidate != "بينه" &&
            candidate != "البروج" && candidate != "بروج" && candidate != "البلد" && candidate != "بلد")
        {
            string trimmed = candidate.Substring(1);
            if (!StopWords.Contains(trimmed) && !StopWords.Contains(StripAl(trimmed)))
            {
                int testExact = MatchSingleCandidate(trimmed, lastSurahIndex, false);
                if (testExact != -1) return testExact;
                if (trimmed.StartsWith("ال")) candidate = trimmed;
            }
        }

        int exact = MatchSingleCandidate(candidate, lastSurahIndex, false);
        if (exact != -1) return exact;

        if (!allowFuzzy || candidate.Length < 4) return -1;

        int fuzzyMatch = MatchSingleCandidate(candidate, lastSurahIndex, true);
        if (fuzzyMatch != -1) return fuzzyMatch;

        if (token.StartsWith("و") && token.Length >= 5)
        {
            string withoutWaw = token.Substring(1);
            if (!StopWords.Contains(withoutWaw) && !StopWords.Contains(StripAl(withoutWaw)))
                return MatchSingleCandidate(withoutWaw, lastSurahIndex, true);
        }

        return -1;
    }

    private static int MatchSingleCandidate(string candidate, int lastSurahIndex, bool fuzzy)
    {
        string noAl = StripAl(candidate);
        if (StopWords.Contains(candidate) || StopWords.Contains(noAl)) return -1;

        if (Aliases.TryGetValue(candidate, out int aliasIdx)) return aliasIdx;
        if (Aliases.TryGetValue(noAl, out int aliasIdx2)) return aliasIdx2;

        for (int i = 0; i < NormalizedSurahs.Length; i++)
        {
            if (candidate == NormalizedSurahs[i] || noAl == StrippedSurahs[i])
                return i;
        }

        if (!fuzzy) return -1;

        int bestIdx = -1;
        double bestScore = 999.0;

        for (int i = 0; i < NormalizedSurahs.Length; i++)
        {
            string sNorm = NormalizedSurahs[i];
            if (sNorm.Contains(' ')) continue;

            string sNoAl = StrippedSurahs[i];
            if (sNoAl.Length <= 2) continue;

            int maxAllowed = sNoAl.Length <= 5 ? 1 : 2;
            int dist = ArabicHelper.DamerauLevenshtein(noAl, sNoAl);

            if (dist == 2 && (noAl[0] != sNoAl[0] && noAl[^1] != sNoAl[^1]))
                continue;

            if (dist <= maxAllowed)
            {
                double score = dist;
                if (lastSurahIndex >= 0)
                {
                    int diff = Math.Abs(i - lastSurahIndex);
                    if (diff == 0) score -= 0.6;
                    else if (diff == 1) score -= 0.4;
                    else if (diff <= 3) score -= 0.2;
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }
        }

        return bestIdx;
    }

    private static readonly Regex GluedWawLamRx = new(@"(?<=[\u0621-\u064A]{3})(و+ل(?=[\u0621-\u064A]{3}))", RegexOptions.Compiled);
    private static readonly Regex GluedPrefixAlRx = new(@"(?:^|(?<=\s))(سورة|سوره|سورت|من|إلى|إلي|الى|الي|الا|حتى|حتي)(?=ال[\u0621-\u064A]{2,})", RegexOptions.Compiled);
    private static readonly Regex GluedSurahPrefixRx = new(@"(?:^|(?<=\s))(سورة|سوره|سورت)(?=[\u0621-\u064A]{2,})", RegexOptions.Compiled);
    private static readonly Regex GluedConnectorAfterWordRx = new(@"(?<=[\u0621-\u064A]{3})(إلى|إلي|الى|الي|حتى|حتي)(?=[\u0621-\u064A\d\s]|$)", RegexOptions.Compiled);
    private static readonly Regex LetterDigitBoundaryRx = new(@"(?<=[\u0621-\u064A])(?=\d)|(?<=\d)(?=[\u0621-\u064A])", RegexOptions.Compiled);
    private static readonly Regex PunctPadRx = new(@"([\(\)\[\]،,+\-/:_\.]|[»«]+)", RegexOptions.Compiled);

    private static (string[] Tokens, List<(int SurahIdx, int StartTok, int EndTok)> Found) TokenizeAndFindSurahs(
        string cleanRaw, int studentLastSurahIndex)
    {
        string unglued = GluedPrefixAlRx.Replace(cleanRaw, "$1 ");
        unglued = GluedSurahPrefixRx.Replace(unglued, "$1 ");
        unglued = GluedConnectorAfterWordRx.Replace(unglued, " $1 ");
        unglued = GluedWawLamRx.Replace(unglued, " $1");
        unglued = LetterDigitBoundaryRx.Replace(unglued, " ");
        string prepared = PunctPadRx.Replace(unglued, " $1 ");
        var tokens = prepared.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var found = new List<(int SurahIdx, int StartTok, int EndTok)>();

        for (int i = 0; i < tokens.Length; i++)
        {
            if (i > 0)
            {
                string prevNorm = ArabicHelper.Normalize(tokens[i - 1]);
                if (prevNorm == "جزء" || prevNorm == "جز" || prevNorm == "الجزء")
                    continue;
            }

            bool matchedPhrase = false;
            for (int len = 4; len >= 2; len--)
            {
                if (i + len > tokens.Length) continue;
                string phrase = ArabicHelper.Normalize(string.Join(" ", tokens[i..(i + len)]));
                phrase = Regex.Replace(phrase, @"^و\s*", "");

                if (len == 2 && (phrase == "ال عمران" || phrase == "ال عمرن" || phrase == "العمران"))
                {
                    found.Add((2, i, i + 1));
                    i += 1;
                    matchedPhrase = true;
                    break;
                }
                if (Aliases.TryGetValue(phrase, out int phraseIdx))
                {
                    found.Add((phraseIdx, i, i + len - 1));
                    i += len - 1;
                    matchedPhrase = true;
                    break;
                }
            }
            if (matchedPhrase) continue;

            int idx = TryMatchSurahToken(tokens[i], studentLastSurahIndex, allowFuzzy: true);
            if (idx != -1)
                found.Add((idx, i, i));
        }

        return (tokens, found);
    }

    private static (string PortionText, int StartVerse, int EndVerse) ExtractPortionDetails(
        string segment, int surahIdx, int prevLastVerse)
    {
        if (string.IsNullOrWhiteSpace(segment)) return ("", 0, 0);

        int maxV = (surahIdx >= 0 && surahIdx < VerseCounts.Length) ? VerseCounts[surahIdx] : 300;
        string norm = ArabicHelper.Normalize(segment);

        // 1. أولاً: نطاق الأوجه/الصفحات داخل سورة (مثل: من الوجه 1 إلى 3، صفحة 2 إلى 4، الوجه الأول إلى الثالث)
        // يُفحص قبل نطاق الآيات حتى لا تُفسّر الأرقام كآيات 1 إلى 3!
        var faceRangeNum = Regex.Match(norm,
            @"(?:من\s*)?(?:ال)?(?:وجه|اوجه|صفحه|صفحات)\s*(\d{1,2})\s*(?:الي|الا|حتي|-+|–|—|~|(?:[»«]\s*)+|(?:[><]\s*)+)\s*(?:ال)?(?:وجه|صفحه)?\s*(\d{1,2})\b");
        if (faceRangeNum.Success)
        {
            int f1 = int.Parse(faceRangeNum.Groups[1].Value, CultureInfo.InvariantCulture);
            int f2 = int.Parse(faceRangeNum.Groups[2].Value, CultureInfo.InvariantCulture);
            if (f1 > f2) (f1, f2) = (f2, f1);
            if (f1 >= 1 && f2 >= f1)
            {
                var (fs, fe) = TryResolveSurahFace(surahIdx, f1 - 1, f2 - f1 + 1, false, prevLastVerse);
                if (fs > 0 && fe >= fs)
                    return ("", fs, fe);
            }
        }

        var faceRangeOrd = Regex.Match(norm,
            @"(?:من\s*)?(?:ال)?(?:وجه|صفحه)\s+((?:ال)?(?:اول|اولي|ثاني|ثانيه|ثالث|ثالثه|رابع|رابعه|خامس|خامسه|سادس|سادسه|سابع|سابعه|ثامن|ثامنه|تاسع|تاسعه|عاشر|عاشره))\s*(?:الي|الا|حتي|-+|–|—|~)\s*(?:ال)?(?:وجه|صفحه)?\s*((?:ال)?(?:ثاني|ثانيه|ثالث|ثالثه|رابع|رابعه|خامس|خامسه|سادس|سادسه|سابع|سابعه|ثامن|ثامنه|تاسع|تاسعه|عاشر|عاشره|اخير|اخيره))");
        if (faceRangeOrd.Success)
        {
            int f1 = ParseOrdinalZeroBased(faceRangeOrd.Groups[1].Value);
            string ord2 = faceRangeOrd.Groups[2].Value;
            if (f1 >= 0)
            {
                int f2 = ord2.Contains("اخير")
                    ? Math.Max(f1, GetSurahPageSpans(surahIdx).Count - 1)
                    : ParseOrdinalZeroBased(ord2);
                if (f2 >= f1)
                {
                    var (fs, fe) = TryResolveSurahFace(surahIdx, f1, f2 - f1 + 1, false, prevLastVerse);
                    if (fs > 0 && fe >= fs)
                        return ("", fs, fe);
                }
            }
        }

        // 2. نطاق الآيات الرقمي (يدعم الأخطاء الإملائية والالتصاق مثل: 1إلى20 ، 1ال20 ، 1ل20)
        var rangeMatch = Regex.Match(norm,
            @"(?:من\s*)?(?:ايه\s*|الايه\s*|رقم\s*)?(\d{1,3})\s*(?:الي|الا|ال|حتي|للايه|لايه|(?:[»«]\s*)+|(?:[><]\s*)+|-+|–|—|~|:|ل|لـ|\.{2,})\s*(?:ايه\s*|الايه\s*|رقم\s*)?(\d{1,3})");
        if (rangeMatch.Success)
        {
            int s = Math.Clamp(int.Parse(rangeMatch.Groups[1].Value, CultureInfo.InvariantCulture), 1, maxV);
            int e = Math.Clamp(int.Parse(rangeMatch.Groups[2].Value, CultureInfo.InvariantCulture), 1, maxV);
            if (s > e) (s, e) = (e, s);
            return ("", s, e);
        }

        var toEndMatch = Regex.Match(norm,
            @"(?:من\s*)?(?:ايه\s*|الايه\s*)?(\d{1,3})\s*(?:الي|الا|حتي|ل|لـ|-+|–|—|~|(?:[»«]\s*)+|(?:[><]\s*)+)\s*(?:الي\s*)?(?:اخر|نهايه|اخرها|نهايتها|الاخر|النهايه|اخر السوره|نهايه السوره|اخرالسوره)");
        if (toEndMatch.Success)
        {
            int s = Math.Clamp(int.Parse(toEndMatch.Groups[1].Value, CultureInfo.InvariantCulture), 1, maxV);
            return ("", s, maxV);
        }

        var fromStartMatch = Regex.Match(norm,
            @"(?:من\s*)?(?:البدايه|بدايه|بدايتها|الاول|اولها|اول|بدايه السوره|اول السوره)\s*(?:الي|الا|حتي|للايه|لايه|ل|لـ|-+|~|(?:[»«]\s*)+|(?:[><]\s*)+)\s*(?:ايه\s*|الايه\s*)?(\d{1,3})");
        if (fromStartMatch.Success)
        {
            int e = Math.Clamp(int.Parse(fromStartMatch.Groups[1].Value, CultureInfo.InvariantCulture), 1, maxV);
            return ("", 1, e);
        }

        var onlyToMatch = Regex.Match(norm, @"(?:الي|الا|حتي|للايه|لايه|ل|لـ|-|–|—)\s*(?:ايه\s*|الايه\s*)?(\d{1,3})\b");
        if (onlyToMatch.Success)
        {
            int e = Math.Clamp(int.Parse(onlyToMatch.Groups[1].Value, CultureInfo.InvariantCulture), 1, maxV);
            int s = (prevLastVerse > 0 && prevLastVerse < e) ? prevLastVerse + 1 : 1;
            return ("", s, e);
        }

        if (Regex.IsMatch(norm, @"\b(بقيه|تكمله|تتمه|اواخر|خواتيم|باقي)\b"))
        {
            if (prevLastVerse > 0 && prevLastVerse < maxV)
                return ("", prevLastVerse + 1, maxV);
            return ("أواخرها", 0, 0);
        }

        var singleVerse = Regex.Match(norm, @"(?:ايه|الايه)\s*(\d{1,3})\b");
        if (singleVerse.Success)
        {
            int v = Math.Clamp(int.Parse(singleVerse.Groups[1].Value, CultureInfo.InvariantCulture), 1, maxV);
            return ("", v, v);
        }

        if (Regex.IsMatch(norm, @"\b(كامله|كامل|كلها|بالكامل)\b"))
            return ("", 1, maxV);

        var ordMatch = Regex.Match(norm,
            @"((?:ال)?(?:وجه|صفحه|ربع|نصف|ثمن|حزب)\s+(?:ال)?(?:\d{1,2}|(?:حادي|حاديه|ثاني|ثانيه|ثالث|ثالثه|رابع|رابعه|خامس|خامسه|سادس|سادسه|سابع|سابعه|ثامن|ثامنه|تاسع|تاسعه|اول|اولي|عاشر|عاشره|اخير|اخيره)(?:\s+و?\s*(?:عشر|عشره|عشرون|عشرين|ثلاثون|ثلاثين|اربعون|اربعين|خمسون|خمسين))?|(?:عشرون|عشرين|ثلاثون|ثلاثين|اربعون|اربعين|خمسون|خمسين))|(?:اول|ثاني|ثالث|رابع|خامس|اخر)\s+(?:وجهين|وجه|اوجه|صفحتين|صفحه|صفحات|ربع|نصف|ثمن|اسطر|سطر))");
        if (ordMatch.Success)
        {
            string rawOrd = ordMatch.Groups[1].Value.Trim();
            if (rawOrd.Contains("وجه") || rawOrd.Contains("صفح"))
            {
                bool isFromEnd = rawOrd.Contains("اخير") || rawOrd.Contains("اخر");
                int fCount = (rawOrd.Contains("وجهين") || rawOrd.Contains("صفحتين")) ? 2 : 1;
                int fIdx = isFromEnd ? -1 : ParseOrdinalZeroBased(rawOrd);
                var (fs, fe) = TryResolveSurahFace(surahIdx, fIdx, fCount, isFromEnd, prevLastVerse);
                if (fs > 0 && fe >= fs)
                    return ("", fs, fe);
            }

            string pretty = rawOrd
                .Replace("صفحه", "صفحة")
                .Replace("الاول", "الأول").Replace("اول", "أول")
                .Replace("الاخير", "الأخير").Replace("اخر", "آخر");
            return (pretty, 0, 0);
        }

        var descMatch = Regex.Match(norm,
            @"(نصف|ربع|ثمن|\d+\s*(?:ايات|ايه)|(?:ثلاثه|ثلاث|اربعه|اربع|خمسه|خمس|سته|ست|\d*)\s*(?:وجهين|وجه|اوجه|صفحتين|صفحه|صفحات|اسطر|سطر|اجزاء|جزء|حزب))");
        if (descMatch.Success)
        {
            string desc = descMatch.Groups[1].Value.Trim();
            if (desc.Contains("وجه") || desc.Contains("صفح"))
            {
                int fCount = (desc.Contains("وجهين") || desc.Contains("صفحتين")) ? 2 : 1;
                if (desc.Contains("ثلاث")) fCount = 3;
                else if (desc.Contains("اربع")) fCount = 4;
                else if (desc.Contains("خمس")) fCount = 5;
                else if (desc.Contains("ست")) fCount = 6;
                else
                {
                    var numM = Regex.Match(desc, @"^(\d+)");
                    if (numM.Success && int.TryParse(numM.Groups[1].Value, out int parsedC) && parsedC > 0)
                        fCount = parsedC;
                }

                var (fs, fe) = TryResolveSurahFace(surahIdx, -1, fCount, false, prevLastVerse);
                if (fs > 0 && fe >= fs)
                    return ("", fs, fe);
            }
            return (desc.Replace("صفحه", "صفحة"), 0, 0);
        }

        return ("", 0, 0);
    }

    private static (int StartV, int EndV, string Warning) ValidateRecitationRange(
        int surahIdx, int startV, int endV, int prevSurahIdx, int prevLastVerse)
    {
        if (startV <= 0 || endV < startV || prevSurahIdx != surahIdx || prevLastVerse <= 0)
            return (startV, endV, "");

        string sName = Surahs[surahIdx];

        if (startV <= prevLastVerse && endV > prevLastVerse)
            return (prevLastVerse + 1, endV, "");

        if (endV <= prevLastVerse)
        {
            string warn = $"تعارض في التسميع: سجّلت اليوم ({sName} {startV} إلى {endV}) بينما توقف تسميعك السابق عند آية {prevLastVerse} من نفس السورة.";
            return (startV, endV, warn);
        }

        if (startV > prevLastVerse + 1)
        {
            string warn = $"تجاوز في آيات التسميع: بدأ تسميع اليوم من آية {startV} من سورة {sName} بينما توقف التسميع السابق عند آية {prevLastVerse} (الآيات {prevLastVerse + 1} إلى {startV - 1} غير مسمّعة).";
            return (startV, endV, warn);
        }

        return (startV, endV, "");
    }

    /// <summary>
    /// فحص ذكي للانتقال بين السور: عدم إكمال السورة السابقة + تكرار سورة مسمّعة + عكس مسار الحفظ + تخطّي سورة أو أكثر.
    /// </summary>
    public static string ValidateCrossSurahProgression(
        int newSurahIdx,
        int prevSurahIdx,
        int prevLastVerse,
        int inferredDirection,
        HashSet<int>? previouslyRecitedSurahs)
    {
        if (newSurahIdx < 0 || newSurahIdx >= Surahs.Length ||
            prevSurahIdx < 0 || prevSurahIdx >= Surahs.Length ||
            newSurahIdx == prevSurahIdx)
            return "";

        var issues = new List<string>();
        string prevName = Surahs[prevSurahIdx];
        string newName = Surahs[newSurahIdx];
        int prevMaxV = VerseCounts[prevSurahIdx];

        // 1. عدم إكمال السورة السابقة
        if (prevLastVerse > 0 && prevLastVerse < prevMaxV)
        {
            issues.Add($"انتقلت إلى سورة {newName} قبل إكمال سورة {prevName} (توقف تسميعك السابق عند آية {prevLastVerse} من {prevMaxV}).");
        }

        // 2. تكرار سورة سبق تسميعها
        bool isRepeated = previouslyRecitedSurahs != null && previouslyRecitedSurahs.Contains(newSurahIdx);
        if (isRepeated)
        {
            issues.Add($"سورة {newName} سبق تسميعها في سجل سابق (تأكد أنك لم تكتب المراجعة في خانة التسميع).");
        }

        // 3. عكس اتجاه الحفظ المعتاد للطالب
        bool isReversed = (inferredDirection == -1 && newSurahIdx > prevSurahIdx) ||
                          (inferredDirection == 1 && newSurahIdx < prevSurahIdx);
        if (isReversed && !isRepeated)
        {
            issues.Add($"عكس مسار الحفظ: انتقلت من سورة {prevName} إلى سورة {newName} بخلاف اتجاه حفظك المعتاد.");
        }

        // 4. تخطّي سورة أو أكثر بين السورتين
        int diff = Math.Abs(newSurahIdx - prevSurahIdx);
        if (diff > 1 && !isRepeated)
        {
            int lo = Math.Min(newSurahIdx, prevSurahIdx) + 1;
            int hi = Math.Max(newSurahIdx, prevSurahIdx) - 1;
            int skippedCount = hi - lo + 1;
            string skippedLabel = skippedCount == 1
                ? $"سورة {Surahs[lo]}"
                : skippedCount <= 3
                    ? string.Join("، ", Enumerable.Range(lo, skippedCount).Select(i => Surahs[i]))
                    : $"{skippedCount} سور ({Surahs[lo]} إلى {Surahs[hi]})";

            issues.Add($"تجاوز في ترتيب السور: انتقلت من سورة {prevName} إلى سورة {newName} متجاوزاً {skippedLabel}.");
        }

        return string.Join("\n", issues);
    }

    public static string SummarizeSurahRangeText(string rawText)
    {
        string cleanRaw = ArabicHelper.StripDecorations(StripTrailingSummaryTag(rawText));
        if (string.IsNullOrWhiteSpace(cleanRaw)) return "";

        string normRaw = ArabicHelper.Normalize(cleanRaw);
        if (NonQuranValues.Contains(normRaw)) return "";

        var (tokens, found) = TokenizeAndFindSurahs(cleanRaw, -1);
        if (found.Count == 0) return "";

        var distinctSurahs = new HashSet<int>();
        bool hasRange = false;

        for (int f = 0; f < found.Count; f++)
        {
            var cur = found[f];
            if (f + 1 < found.Count)
            {
                var next = found[f + 1];
                string between = (cur.EndTok + 1 < next.StartTok)
                    ? string.Join(" ", tokens[(cur.EndTok + 1)..next.StartTok])
                    : "";

                if (IsRangeConnectorSegment(between))
                {
                    hasRange = true;
                    int lo = Math.Min(cur.SurahIdx, next.SurahIdx);
                    int hi = Math.Max(cur.SurahIdx, next.SurahIdx);
                    for (int k = lo; k <= hi; k++)
                        distinctSurahs.Add(k);
                    f++;
                    continue;
                }
            }
            distinctSurahs.Add(cur.SurahIdx);
        }

        if (hasRange || distinctSurahs.Count >= 3)
            return ArabicHelper.FormatArabicSurahCount(distinctSurahs.Count);

        return "";
    }

    public static List<VerseSegment> ExtractVerseSegments(
        string? rawText, int studentLastSurahIndex = -1, int studentLastVerse = 0)
    {
        var segments = new List<VerseSegment>();
        string cleanRaw = ArabicHelper.StripDecorations(StripTrailingSummaryTag(rawText));
        if (string.IsNullOrWhiteSpace(cleanRaw)) return segments;

        string normRaw = ArabicHelper.Normalize(cleanRaw);
        if (NonQuranValues.Contains(normRaw) || normRaw == "لم يحدد") return segments;

        var (tokens, found) = TokenizeAndFindSurahs(cleanRaw, studentLastSurahIndex);

        if (found.Count == 0)
        {
            var absPage = TryParseAbsoluteMushafPage(normRaw, 0, 0, "");
            if (absPage.Segments.Count > 0)
                return absPage.Segments;

            if (normRaw.Contains("جزء") || normRaw.Contains("تيسر")) return segments;

            if (studentLastSurahIndex >= 0 && studentLastSurahIndex < Surahs.Length)
            {
                var (_, startV, endV) = ExtractPortionDetails(cleanRaw, studentLastSurahIndex, studentLastVerse);
                if (startV > 0 && endV >= startV)
                    segments.Add(new VerseSegment(studentLastSurahIndex, startV, endV));
            }
            return segments;
        }

        if (found.Count == 1)
        {
            var only = found[0];
            string beforeSeg = only.StartTok > 0 ? string.Join(" ", tokens[..only.StartTok]) : "";
            string afterSeg = (only.EndTok + 1 < tokens.Length) ? string.Join(" ", tokens[(only.EndTok + 1)..]) : "";

            int prevV = (only.SurahIdx == studentLastSurahIndex) ? studentLastVerse : 0;
            var (portion, startV, endV) = ExtractPortionDetails(afterSeg, only.SurahIdx, prevV);
            if (startV == 0 && string.IsNullOrEmpty(portion))
                (portion, startV, endV) = ExtractPortionDetails(beforeSeg, only.SurahIdx, prevV);

            if (startV > 0 && endV >= startV)
                segments.Add(new VerseSegment(only.SurahIdx, startV, endV));
            else if (string.IsNullOrEmpty(portion))
                segments.Add(new VerseSegment(only.SurahIdx, 1, VerseCounts[only.SurahIdx]));

            return segments;
        }

        for (int f = 0; f < found.Count; f++)
        {
            var cur = found[f];
            if (f + 1 < found.Count)
            {
                var next = found[f + 1];
                string between = (cur.EndTok + 1 < next.StartTok)
                    ? string.Join(" ", tokens[(cur.EndTok + 1)..next.StartTok])
                    : "";

                if (IsRangeConnectorSegment(between))
                {
                    int afterNextStart = next.EndTok + 1;
                    int afterNextEnd = (f + 2 < found.Count) ? found[f + 2].StartTok : tokens.Length;
                    string afterNextSeg = afterNextStart < afterNextEnd ? string.Join(" ", tokens[afterNextStart..afterNextEnd]) : "";
                    var (_, tailStartV, tailEndV) = ExtractPortionDetails(afterNextSeg, next.SurahIdx, 0);

                    int step = cur.SurahIdx <= next.SurahIdx ? 1 : -1;
                    for (int k = cur.SurahIdx; ; k += step)
                    {
                        if (k == next.SurahIdx && tailStartV > 0 && tailEndV >= tailStartV)
                            segments.Add(new VerseSegment(k, tailStartV, tailEndV));
                        else
                            segments.Add(new VerseSegment(k, 1, VerseCounts[k]));
                        if (k == next.SurahIdx) break;
                    }
                    f++;
                    continue;
                }
            }

            int segStart = cur.EndTok + 1;
            int segEnd = (f + 1 < found.Count) ? found[f + 1].StartTok : tokens.Length;
            string segText = segStart < segEnd ? string.Join(" ", tokens[segStart..segEnd]) : "";

            int prevV = (cur.SurahIdx == studentLastSurahIndex) ? studentLastVerse : 0;
            var (portion, startV, endV) = ExtractPortionDetails(segText, cur.SurahIdx, prevV);

            if (startV > 0 && endV >= startV)
                segments.Add(new VerseSegment(cur.SurahIdx, startV, endV));
            else if (string.IsNullOrEmpty(portion))
                segments.Add(new VerseSegment(cur.SurahIdx, 1, VerseCounts[cur.SurahIdx]));
        }

        return segments;
    }

    public static int CalculateUniqueVerseCount(IEnumerable<string?> recitationTexts)
    {
        var seenBySurah = new Dictionary<int, HashSet<int>>();
        int lastSurah = -1;
        int lastVerse = 0;

        foreach (var entry in recitationTexts)
        {
            if (string.IsNullOrWhiteSpace(entry)) continue;
            var segs = ExtractVerseSegments(entry, lastSurah, lastVerse);
            foreach (var seg in segs)
            {
                if (seg.SurahIndex < 0 || seg.SurahIndex >= VerseCounts.Length) continue;
                int maxV = VerseCounts[seg.SurahIndex];
                int s = Math.Clamp(seg.StartVerse, 1, maxV);
                int e = Math.Clamp(seg.EndVerse, s, maxV);

                if (!seenBySurah.TryGetValue(seg.SurahIndex, out var set))
                {
                    set = new HashSet<int>();
                    seenBySurah[seg.SurahIndex] = set;
                }

                for (int v = s; v <= e; v++)
                    set.Add(v);

                lastSurah = seg.SurahIndex;
                lastVerse = e;
            }
        }

        int total = 0;
        foreach (var set in seenBySurah.Values)
            total += set.Count;
        return total;
    }

    public static (string FormattedText, int LastSurahIndex, int LastVerse, int VerseCount, string Warning) ParseQuranEntry(
        string rawText,
        int studentLastSurahIndex,
        int studentLastVerse,
        int formatStyle = 0,
        bool validateProgression = false,
        int printMode = 0,
        string customTemplate = "")
    {
        string cleanRaw = ArabicHelper.StripDecorations(StripTrailingSummaryTag(rawText));
        if (string.IsNullOrWhiteSpace(cleanRaw))
            return ("", studentLastSurahIndex, studentLastVerse, 0, "");

        string normRaw = ArabicHelper.Normalize(cleanRaw);
        if (NonQuranValues.Contains(normRaw))
            return (cleanRaw, studentLastSurahIndex, studentLastVerse, 0, "");

        var (tokens, found) = TokenizeAndFindSurahs(cleanRaw, studentLastSurahIndex);

        if (found.Count == 0)
        {
            var absPage = TryParseAbsoluteMushafPage(normRaw, formatStyle, printMode, customTemplate);
            if (!string.IsNullOrEmpty(absPage.FormattedText))
                return (absPage.FormattedText, absPage.LastSurahIndex, absPage.LastVerse, absPage.VerseCount, "");

            if (normRaw.Contains("جزء") || normRaw.Contains("تيسر"))
                return (cleanRaw, studentLastSurahIndex, studentLastVerse, 0, "");

            if (studentLastSurahIndex >= 0 && studentLastSurahIndex < Surahs.Length)
            {
                var (portion, startV, endV) = ExtractPortionDetails(cleanRaw, studentLastSurahIndex, studentLastVerse);
                if (startV > 0 || !string.IsNullOrEmpty(portion))
                {
                    string warn = "";
                    if (validateProgression && startV > 0)
                        (startV, endV, warn) = ValidateRecitationRange(studentLastSurahIndex, startV, endV, studentLastSurahIndex, studentLastVerse);

                    int updatedV = (endV > 0 && string.IsNullOrEmpty(warn)) ? Math.Max(endV, studentLastVerse) : studentLastVerse;
                    int count = (startV > 0 && endV >= startV) ? (endV - startV + 1) : 0;
                    string formatted = FormatSurahRange(studentLastSurahIndex, startV, endV, portion, formatStyle, printMode, customTemplate);
                    return (formatted, studentLastSurahIndex, updatedV, count, warn);
                }
            }
            return (cleanRaw, studentLastSurahIndex, studentLastVerse, 0, "");
        }

        if (found.Count == 1)
        {
            var only = found[0];
            string beforeSeg = only.StartTok > 0 ? string.Join(" ", tokens[..only.StartTok]) : "";
            string afterSeg = (only.EndTok + 1 < tokens.Length) ? string.Join(" ", tokens[(only.EndTok + 1)..]) : "";

            int prevVForThis = (only.SurahIdx == studentLastSurahIndex) ? studentLastVerse : 0;
            var (portion, startV, endV) = ExtractPortionDetails(afterSeg, only.SurahIdx, prevVForThis);
            if (startV == 0 && string.IsNullOrEmpty(portion))
                (portion, startV, endV) = ExtractPortionDetails(beforeSeg, only.SurahIdx, prevVForThis);

            string warn = "";
            if (validateProgression && startV > 0)
                (startV, endV, warn) = ValidateRecitationRange(only.SurahIdx, startV, endV, studentLastSurahIndex, studentLastVerse);

            string formatted = FormatSurahRange(only.SurahIdx, startV, endV, portion, formatStyle, printMode, customTemplate);

            int newLastV = endV > 0
                ? (string.IsNullOrEmpty(warn) ? endV : Math.Max(endV, prevVForThis))
                : (only.SurahIdx == studentLastSurahIndex ? studentLastVerse : VerseCounts[only.SurahIdx]);

            int verseCount = (startV > 0 && endV >= startV)
                ? (endV - startV + 1)
                : (string.IsNullOrEmpty(portion) ? VerseCounts[only.SurahIdx] : 0);

            return (formatted, only.SurahIdx, newLastV, verseCount, warn);
        }

        var parts = new List<string>();
        var warnings = new List<string>();
        int latestSurah = studentLastSurahIndex;
        int latestVerse = studentLastVerse;
        int totalVerses = 0;

        for (int f = 0; f < found.Count; f++)
        {
            var cur = found[f];
            latestSurah = cur.SurahIdx;

            if (f + 1 < found.Count)
            {
                var next = found[f + 1];
                string between = (cur.EndTok + 1 < next.StartTok)
                    ? string.Join(" ", tokens[(cur.EndTok + 1)..next.StartTok])
                    : "";

                if (IsRangeConnectorSegment(between))
                {
                    int afterNextStart = next.EndTok + 1;
                    int afterNextEnd = (f + 2 < found.Count) ? found[f + 2].StartTok : tokens.Length;
                    string afterNextSeg = afterNextStart < afterNextEnd ? string.Join(" ", tokens[afterNextStart..afterNextEnd]) : "";

                    var (tailPortion, tailStartV, tailEndV) = ExtractPortionDetails(afterNextSeg, next.SurahIdx, 0);
                    string rangeStr = $"من {Surahs[cur.SurahIdx]} إلى {Surahs[next.SurahIdx]}";
                    if (printMode != 1)
                    {
                        if (tailStartV > 0 && tailEndV >= tailStartV)
                            rangeStr += $" ({tailStartV} إلى {tailEndV})";
                        else if (!string.IsNullOrEmpty(tailPortion))
                            rangeStr += $" ({tailPortion})";
                    }

                    int lo = Math.Min(cur.SurahIdx, next.SurahIdx);
                    int hi = Math.Max(cur.SurahIdx, next.SurahIdx);
                    for (int k = lo; k <= hi; k++)
                    {
                        if (k == next.SurahIdx && tailStartV > 0 && tailEndV >= tailStartV)
                            totalVerses += (tailEndV - tailStartV + 1);
                        else
                            totalVerses += VerseCounts[k];
                    }

                    parts.Add(rangeStr);
                    latestSurah = next.SurahIdx;
                    latestVerse = tailEndV > 0 ? tailEndV : VerseCounts[next.SurahIdx];
                    f++;
                    continue;
                }
            }

            int segStart = cur.EndTok + 1;
            int segEnd = (f + 1 < found.Count) ? found[f + 1].StartTok : tokens.Length;
            string segText = segStart < segEnd ? string.Join(" ", tokens[segStart..segEnd]) : "";

            int prevV = (cur.SurahIdx == studentLastSurahIndex) ? studentLastVerse : 0;
            var (portion, startV, endV) = ExtractPortionDetails(segText, cur.SurahIdx, prevV);

            if (validateProgression && startV > 0 && cur.SurahIdx == studentLastSurahIndex)
            {
                string w;
                (startV, endV, w) = ValidateRecitationRange(cur.SurahIdx, startV, endV, studentLastSurahIndex, studentLastVerse);
                if (!string.IsNullOrEmpty(w)) warnings.Add(w);
            }

            latestVerse = endV > 0 ? endV : VerseCounts[cur.SurahIdx];

            if (startV > 0 && endV >= startV)
                totalVerses += (endV - startV + 1);
            else if (string.IsNullOrEmpty(portion))
                totalVerses += VerseCounts[cur.SurahIdx];

            parts.Add(FormatSurahRange(cur.SurahIdx, startV, endV, portion, formatStyle, printMode, customTemplate));
        }

        return (string.Join(" + ", parts), latestSurah, latestVerse, totalVerses, string.Join(" | ", warnings));
    }
}

// ============================================================
// 3. محلل البطاقات الذكي (تحصين الإملاء + فواصل مرنة + فصل شيخ الحلقة)
// ============================================================
public static class CardParser
{
    private static readonly string[] CoreCanonicalFields =
    {
        "الاسم", "اليوم", "التاريخ", "التلقين", "التسميع",
        "المراجعة الفردية", "المراجعة الجماعية", "التجويد", "شيخ الحلقة", "السبب"
    };

    private static readonly Dictionary<string, string[]> FieldSynonyms = new()
    {
        { "الاسم", new[] { "اسم الطالب", "الطالب", "اسم الطالبه", "الاسم الكامل", "الاسم الثلاثي", "الاسم الرباعي" } },
        { "اليوم", new[] { "يوم" } },
        { "التاريخ", new[] { "تاريخ اليوم", "تاريخ" } },
        { "التسميع", new[] { "الحفظ", "الحفظ الجديد", "التسميع الجديد", "تسميع اليوم" } },
        { "المراجعه الفرديه", new[] { "مراجعه فرديه", "الفرديه", "المراجعه الفردي" } },
        { "المراجعه الجماعيه", new[] { "مراجعه جماعيه", "الجماعيه", "المراجعه الجماعي", "المراجعه الجماعه" } },
        { "التلقين", new[] { "تلقين اليوم", "تلقين" } },
        { "التجويد", new[] { "درس التجويد", "احكام التجويد", "تجويد" } },
        { "شيخ الحلقه", new[] { "اسم شيخ الحلقه", "شيخ الحلقه", "اسم الشيخ", "الشيخ", "المعلم", "الاستاذ", "المحفظ", "المقري", "باشراف الشيخ" } },
        { "السبب", new[] { "سبب الاستيذان", "سبب الغياب", "سبب العذر", "العذر", "عذر الغياب" } }
    };

    private static readonly Regex InlineSheikhSplitter = new(
        @"(?<=\S)\s+(?=(?:اسم\s+)?شيخ\s+الحلق[ةه]\s*[:：\-])",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex EmbeddedSheikhCleaner = new(
        @"(?:^|[،,|]\s*|\s+)(?:اسم\s+)?شيخ\s+الحلق[ةه]\s*[:：\-]?\s*(.+)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex FlexibleSeparatorRegex = new(
        @"(:|\.{2,}|/|؟|،)",
        RegexOptions.Compiled);

    private static string StripAl(string w) =>
        w.StartsWith("ال") && w.Length > 3 ? w.Substring(2) : w;

    public static bool IsExampleTemplateCard(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return false;
        string norm = ArabicHelper.Normalize(message);
        return norm.Contains("مثلا الاظهار") || norm.Contains("الصوره الي يقول لها الشيخ");
    }

    public static bool IsReactionNotification(string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return false;
        string norm = ArabicHelper.Normalize(message);
        string lower = norm.ToLowerInvariant();

        return norm.Contains("تفاعل ب مع") || norm.Contains("تفاعلت ب مع") ||
               norm.StartsWith("تفاعل ب") || norm.StartsWith("تفاعلت ب") ||
               norm.StartsWith("اعجب ب") || norm.StartsWith("اعجبت ب") ||
               norm.Contains("ازال التفاعل") || norm.Contains("ازالت التفاعل") ||
               lower.Contains("reacted ") || lower.Contains("reacted to") ||
               lower.Contains("liked a message") || lower.Contains("removed a reaction");
    }

    private static readonly Regex StructuredHeaderLineRx = new(
        @"^(?:الاسم|اسم الطالب|الطالب|اليوم|التاريخ|التسميع|الحفظ|التلقين|المراجعه(?:\s+(?:الفرديه|الجماعيه|الجماعه))?|التجويد|درس التجويد|السبب|العذر|شيخ الحلقه|اسم الشيخ)\s*(?::|/|،|\.|-|–|$)",
        RegexOptions.Compiled);

    private static int CountStructuredCardLines(string message)
    {
        int count = 0;
        foreach (var rawLine in message.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string clean = ArabicHelper.StripDecorations(rawLine);
            if (string.IsNullOrWhiteSpace(clean)) continue;
            string norm = Regex.Replace(ArabicHelper.Normalize(clean), @"^[\)\(\[\]\{\}\-–—\.\،,•]+", "").Trim();
            if (StructuredHeaderLineRx.IsMatch(norm))
                count++;
        }
        return count;
    }

    public static bool LooksLikePotentialReport(string? message)
    {
        if (string.IsNullOrWhiteSpace(message) || IsReactionNotification(message) || IsExampleTemplateCard(message))
            return false;

        string norm = ArabicHelper.Normalize(message);
        if (norm.Length < 10) return false;

        // استبعاد الروابط والدردشة الجانبية والأسئلة والاستفسارات العامة
        if (message.Contains("http://", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("https://", StringComparison.OrdinalIgnoreCase) ||
            norm.Contains("رقم الشيخ") || norm.Contains("لمن لم يختبر") ||
            norm.Contains("بصراحه") || norm.Contains("اساله") || norm.Contains("اسئله"))
            return false;

        var lines = message.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        bool hasColon = message.Contains(':') || message.Contains('：');
        int structuredLines = CountStructuredCardLines(message);

        // 1. إذا احتوت الرسالة على سطرين فأكثر بصيغة حقول بطاقة معروفة فهي تقرير ملتبس يستحق المراجعة
        if (structuredLines >= 2)
            return true;

        // 2. إذا احتوت على عنوان بطاقة صريح ولكنها ناقصة أو غير مكتملة
        if (norm.Contains("بطاقه الحضور") || norm.Contains("بطاقه حضور") ||
            norm.Contains("بطاقه الانجاز") || norm.Contains("الانجاز اليومي") ||
            norm.Contains("بطاقه استيذان") || norm.Contains("بطاقه الاستيذان") ||
            norm.Contains("نموذج استيذان") || norm.Contains("بطاقه غياب"))
            return true;

        // 3. رسالة سطر واحد أو سطرين بها نقطتان وحقل تسميع/استئذان واضح (وليس سؤالاً طويلاً)
        if (hasColon && structuredLines >= 1 && lines.Count <= 4 && !message.Contains('؟'))
        {
            bool hasReportKey = norm.Contains("تسميع:") || norm.Contains("التسميع:") ||
                                norm.Contains("مراجعه:") || norm.Contains("المراجعه:") ||
                                norm.Contains("استيذان:") || norm.Contains("السبب:") ||
                                norm.Contains("العذر:") || norm.Contains("الاسم:");
            if (hasReportKey) return true;
        }

        // 4. سطر واحد مختصر يذكر صراحةً الاستئذان/الاعتذار عن الحلقة اليوم
        if (lines.Count <= 2 && norm.Length <= 85 && !message.Contains('؟'))
        {
            if (Regex.IsMatch(norm, @"\b(استاذن|استيذان|معتذر|اعتذر)\b.*\b(اليوم|الحلقه|عن)\b") ||
                Regex.IsMatch(norm, @"\b(غياب|غائب)\b.*\b(بعذر|اليوم)\b"))
                return true;
        }

        return false;
    }

    public static string? DetectCardType(string? message)
    {
        if (string.IsNullOrWhiteSpace(message) || IsReactionNotification(message) || IsExampleTemplateCard(message))
            return null;

        var lines = message.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();
        if (lines.Count == 0) return null;

        string norm = ArabicHelper.Normalize(message);
        bool hasColon = message.Contains(':') || message.Contains('：');
        int structuredLines = CountStructuredCardLines(message);

        bool hasExcuseKeyword = norm.Contains("بطاقه استيذان") || norm.Contains("بطاقه الاستيذان") ||
                                norm.Contains("نموذج استيذان") || norm.Contains("بطاقه غياب") ||
                                norm.Contains("استيذان") || norm.Contains("استاذن") ||
                                norm.Contains("اعتذر") || norm.Contains("معتذر");

        bool hasExplicitCardTitle =
            norm.Contains("بطاقه الحضور") || norm.Contains("بطاقه حضور") ||
            norm.Contains("بطاقه الانجاز") || norm.Contains("الانجاز اليومي") ||
            norm.Contains("تقرير الحضور") || norm.Contains("بطاقه التسميع") ||
            norm.Contains("بطاقه استيذان") || norm.Contains("بطاقه الاستيذان") ||
            norm.Contains("نموذج استيذان") || norm.Contains("بطاقه غياب");

        // استبعاد المقالات والتراجم السردية (مثل سيرة الإمام الأعمش وغيرها) مبكراً قبل أي مطابقة
        if (!hasExplicitCardTitle)
        {
            bool looksLikeBiographyOrArticle =
                norm.Contains("تاريخ الميلاد") || norm.Contains("تاريخ الوفاه") ||
                norm.Contains("مكانته العلميه") || norm.Contains("سمات شخصيته") ||
                norm.Contains("قالوا عنه") ||
                (norm.Contains("الاسم الكامل") && (norm.Contains("اللقب") || norm.Contains("الكنيه") || norm.Contains("المنشا"))) ||
                (norm.Length > 750 && structuredLines < 3);
            if (looksLikeBiographyOrArticle)
                return null;
        }

        bool hasReasonOrName = norm.Contains("السبب") || norm.Contains("العذر") || norm.Contains("الاسم") || norm.Contains("اسم الطالب");
        bool hasHifzAsHeader = Regex.IsMatch(norm, @"(?:^|\n)\s*(?:الحفظ|حفظ)\s*:");
        bool hasTasmeeOrReview = norm.Contains("التسميع") || norm.Contains("تسميع") ||
                                 norm.Contains("المراجعه") || norm.Contains("مراجعه") ||
                                 norm.Contains("التلقين") || norm.Contains("تلقين") ||
                                 hasHifzAsHeader;

        // 1. بطاقة استئذان (بصيغة رسمية أو مختصرة مع سبب/اسم أو حتى في سطر واحد منظم)
        if (norm.Contains("بطاقه استيذان") || norm.Contains("بطاقه الاستيذان") ||
            norm.Contains("نموذج استيذان") || norm.Contains("بطاقه غياب"))
            return "مستأذن";

        if (hasExcuseKeyword && !hasTasmeeOrReview && !message.Contains('؟'))
        {
            if ((hasColon && hasReasonOrName) || structuredLines >= 2)
                return "مستأذن";
            if (lines.Count <= 2 && norm.Length <= 80 &&
                Regex.IsMatch(norm, @"\b(استاذن|استيذان|معتذر|اعتذر)\b"))
                return "مستأذن";
        }

        // 2. بطاقة حضور وتسميع (تدعم البطاقات الكاملة، أو المختصرة من سطرين فأكثر بحقول مثل التسميع/المراجعة/الاسم، أو سطر واحد بنقطتين)
        if (norm.Contains("بطاقه الحضور") || norm.Contains("بطاقه حضور") ||
            norm.Contains("بطاقه الانجاز") || norm.Contains("الانجاز اليومي") ||
            norm.Contains("تقرير الحضور") || norm.Contains("بطاقه التسميع"))
            return "حاضر";

        if (hasTasmeeOrReview && !message.Contains('؟'))
        {
            if (hasColon && (norm.Contains("التجويد") || norm.Contains("المراجعه") || norm.Contains("التلقين") ||
                             norm.Contains("الاسم") || norm.Contains("اليوم") || norm.Contains("التاريخ") ||
                             norm.Contains("شيخ الحلقه")))
                return "حاضر";

            if (structuredLines >= 2)
                return "حاضر";

            // سطر واحد منسق بنقطتين مثل: "التسميع: سورة الملك 1 إلى 15"
            if (lines.Count == 1 && hasColon &&
                Regex.IsMatch(norm, @"^(?:الاسم\s*:.*)?(?:التسميع|الحفظ|المراجعه|التلقين)\s*:"))
                return "حاضر";
        }

        return null;
    }

    private static bool IsFooterOrDecorationLine(string rawLine)
    {
        string clean = ArabicHelper.StripDecorations(rawLine);
        if (string.IsNullOrWhiteSpace(clean)) return true;

        string norm = ArabicHelper.Normalize(clean);
        if (Regex.IsMatch(norm, @"^[\.\-\s_=,:;\/\\\(\)\{\}!؟?]+$")) return true;

        string[] footerPhrases = {
            "كتب الله اجره", "جزاه عنا", "رزقه الله", "الاخلاص والقبول",
            "بارك الله في", "جزاكم الله", "وفقكم الله", "حفظه الله",
            "اللهم بارك", "تقبل الله", "في ميزان حسنات", "والله ولي التوفيق",
            "وزوجه الله", "ولله الحمد", "الحمد لله", "والمنه والفضل",
            "اللهم لك الحمد", "بفضل الله ومنته"
        };
        return footerPhrases.Any(p => norm.Contains(p));
    }

    private static string ExtractRemainderAfterWords(string cleanLine, int wordCount)
    {
        var words = cleanLine.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length <= wordCount) return "";
        string rest = string.Join(" ", words[wordCount..]);
        return Regex.Replace(rest, @"^[\s:\-–—\/\.؟،]+", "").Trim();
    }

    public static Dictionary<string, string> ParseMessage(string message, List<string> dynamicFields, bool allowFuzzyHeaders = false)
    {
        var result = new Dictionary<string, string>();

        var combinedFields = new List<string>(dynamicFields);
        var existingNorms = new HashSet<string>(dynamicFields.Select(ArabicHelper.Normalize));
        foreach (var cf in CoreCanonicalFields)
        {
            if (existingNorms.Add(ArabicHelper.Normalize(cf)))
                combinedFields.Add(cf);
        }

        var primaryFields = combinedFields
            .OrderByDescending(f => f.Length)
            .Select(f => (Original: f, Norm: ArabicHelper.Normalize(f), NoAl: StripAl(ArabicHelper.Normalize(f))))
            .ToList();

        var colonLookup = new List<(string Original, string NormAlias)>();
        foreach (var pf in primaryFields)
        {
            colonLookup.Add((pf.Original, pf.Norm));
            if (pf.NoAl != pf.Norm)
                colonLookup.Add((pf.Original, pf.NoAl));

            if (FieldSynonyms.TryGetValue(pf.Norm, out var syns))
            {
                foreach (var syn in syns)
                    colonLookup.Add((pf.Original, syn));
            }
        }
        colonLookup = colonLookup.OrderByDescending(x => x.NormAlias.Length).ToList();

        var rawLines = new List<string>();
        foreach (var ln in message.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (InlineSheikhSplitter.IsMatch(ln))
            {
                foreach (var part in InlineSheikhSplitter.Split(ln))
                    if (!string.IsNullOrWhiteSpace(part)) rawLines.Add(part);
            }
            else
            {
                rawLines.Add(ln);
            }
        }

        string? currentField = null;

        foreach (var rawLine in rawLines)
        {
            if (IsFooterOrDecorationLine(rawLine))
            {
                string nCheck = ArabicHelper.Normalize(rawLine);
                if (nCheck.Contains("كتب الله") || nCheck.Contains("رزقه الله") || nCheck.Contains("جزاه") ||
                    nCheck.Contains("وزوجه الله") || rawLine.Contains("═") || rawLine.Contains("┈"))
                    currentField = null;
                continue;
            }

            string cleanLine = ArabicHelper.StripDecorations(rawLine);
            string normLine = ArabicHelper.Normalize(cleanLine);

            string? matchedFieldName = null;
            string extractedValue = "";

            var sepMatch = FlexibleSeparatorRegex.Match(cleanLine);
            if (sepMatch.Success && sepMatch.Index > 0 && sepMatch.Index <= 35)
            {
                string beforeSepNorm = Regex.Replace(ArabicHelper.Normalize(cleanLine.Substring(0, sepMatch.Index)), @"^[\)\(\[\]\{\}\-–—\.\،,•]+|[\)\(\[\]\{\}\-–—\.\،,•]+$", "").Trim();
                if (!string.IsNullOrEmpty(beforeSepNorm))
                {
                    string beforeSepNoAl = StripAl(beforeSepNorm);

                    foreach (var item in colonLookup)
                    {
                        if (beforeSepNorm == item.NormAlias ||
                            beforeSepNoAl == item.NormAlias ||
                            beforeSepNorm.EndsWith(" " + item.NormAlias))
                        {
                            matchedFieldName = item.Original;
                            extractedValue = cleanLine.Substring(sepMatch.Index + sepMatch.Length).Trim();
                            break;
                        }
                    }

                    if (matchedFieldName == null && allowFuzzyHeaders && beforeSepNorm.Length >= 4 && beforeSepNorm.Length <= 25)
                    {
                        foreach (var pf in primaryFields)
                        {
                            if (pf.Norm.Length >= 4 &&
                                (ArabicHelper.Levenshtein(beforeSepNorm, pf.Norm) <= 1 ||
                                 ArabicHelper.Levenshtein(beforeSepNoAl, pf.NoAl) <= 1))
                            {
                                matchedFieldName = pf.Original;
                                extractedValue = cleanLine.Substring(sepMatch.Index + sepMatch.Length).Trim();
                                break;
                            }
                        }
                    }
                }
            }

            if (matchedFieldName == null)
            {
                var lineWords = normLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                foreach (var pf in primaryFields)
                {
                    var fieldWords = pf.Norm.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (fieldWords.Length == 0 || lineWords.Length < fieldWords.Length) continue;

                    string leadingNorm = string.Join(" ", lineWords[..fieldWords.Length]);
                    string leadingNoAl = StripAl(leadingNorm);
                    string leadingWordsNoAl = string.Join(" ", lineWords[..fieldWords.Length].Select(StripAl));
                    string fieldWordsNoAl = string.Join(" ", fieldWords.Select(StripAl));

                    bool exactLeading = leadingNorm == pf.Norm ||
                                        (fieldWords.Length == 1 && leadingNoAl == pf.NoAl && pf.NoAl.Length >= 4) ||
                                        (fieldWords.Length >= 2 && leadingWordsNoAl == fieldWordsNoAl && fieldWordsNoAl.Length >= 6);
                    if (!exactLeading && pf.Norm == "الاسم" && lineWords.Length >= 2 &&
                        (leadingNorm == "الاسم" || leadingNorm == "اسم الطالب" || leadingNorm == "الطالب"))
                    {
                        exactLeading = true;
                    }

                    if (!exactLeading && normLine.StartsWith(pf.Norm) && normLine.Length > pf.Norm.Length)
                    {
                        matchedFieldName = pf.Original;
                        int idxEnd = Math.Min(cleanLine.Length, pf.Original.Length);
                        extractedValue = Regex.Replace(cleanLine.Substring(idxEnd), @"^[\s:\-–—\/\.؟،]+", "").Trim();
                        break;
                    }

                    bool fuzzyShortHeader = !exactLeading &&
                                            allowFuzzyHeaders &&
                                            lineWords.Length <= fieldWords.Length + 2 &&
                                            pf.Norm.Length >= 5 &&
                                            !Regex.IsMatch(normLine, @"\d") &&
                                            (ArabicHelper.Levenshtein(leadingNorm, pf.Norm) <= 1 ||
                                             ArabicHelper.Levenshtein(leadingNoAl, pf.NoAl) <= 1);

                    if (exactLeading || fuzzyShortHeader)
                    {
                        matchedFieldName = pf.Original;
                        extractedValue = ExtractRemainderAfterWords(cleanLine, fieldWords.Length);
                        break;
                    }
                }
            }

            if (matchedFieldName != null)
            {
                currentField = matchedFieldName;
                result[currentField] = CleanFieldValue(extractedValue);
            }
            else if (currentField != null)
            {
                string extra = CleanFieldValue(cleanLine);
                if (!string.IsNullOrEmpty(extra))
                {
                    if (!result.ContainsKey(currentField) || string.IsNullOrEmpty(result[currentField]))
                        result[currentField] = extra;
                    else
                        result[currentField] += " ، " + extra;
                }
            }
        }

        string[] nonSheikhFields = { "التجويد", "التلقين", "التسميع", "المراجعة الفردية", "المراجعة الجماعية" };
        foreach (var nf in nonSheikhFields)
        {
            if (result.TryGetValue(nf, out var val) && !string.IsNullOrWhiteSpace(val))
            {
                var mSheikh = EmbeddedSheikhCleaner.Match(val);
                if (mSheikh.Success)
                {
                    string extractedSheikh = CleanFieldValue(mSheikh.Groups[1].Value);
                    if (!string.IsNullOrWhiteSpace(extractedSheikh) &&
                        (!result.TryGetValue("شيخ الحلقة", out var curS) || string.IsNullOrWhiteSpace(curS)))
                    {
                        result["شيخ الحلقة"] = extractedSheikh;
                    }
                    result[nf] = CleanFieldValue(val.Substring(0, mSheikh.Index));
                }
            }
        }

        foreach (var f in dynamicFields)
        {
            if (!result.ContainsKey(f))
                result[f] = "";
        }

        return result;
    }

    private static string CleanFieldValue(string val)
    {
        if (string.IsNullOrWhiteSpace(val)) return "";
        string s = ArabicHelper.StripDecorations(val);
        s = Regex.Replace(s, @"^[\.\-\s_•,:|!؟?]+$", "");
        s = s.Replace("السورة (من»»إلى)", "").Replace("السورة (من>>إلى)", "").Trim();
        s = Regex.Replace(s, @"^[\.\-\s_،,|!؟?]+|[\.\-\s_،,|!؟?]+$", "").Trim();
        return string.IsNullOrWhiteSpace(s) ? "" : s;
    }

    private static bool ChunkHasCardBody(StringBuilder sb)
    {
        string text = sb.ToString();
        string norm = ArabicHelper.Normalize(text);
        return (text.Contains(':') || text.Contains('：') || norm.Contains("الاسم")) &&
               (norm.Contains("الاسم") || norm.Contains("اسم الطالب") ||
                norm.Contains("التسميع") || norm.Contains("السبب") || norm.Contains("التاريخ"));
    }

    public static List<(string Sender, string CardText, DateTime? Timestamp)> SplitMultipleMessages(string bulkText)
    {
        var results = new List<(string Sender, string CardText, DateTime? Timestamp)>();
        if (string.IsNullOrWhiteSpace(bulkText)) return results;

        var waHeaderRegex = new Regex(
            @"^\[?(\d{1,4}[/\-\.]\d{1,2}(?:[/\-\.]\d{1,4})?)[,،\s]+(\d{1,2}:\d{2})(?::\d{2})?(?:\s*([صمصباحمساءAPMapm\.]+))?\]?\s*[-–]?\s*([^:\r\n]{1,60}):\s*(.*)$");

        string[] lines = bulkText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        var chunks = new List<(string Sender, DateTime? Ts, StringBuilder Body)>();
        bool foundWaHeaders = false;

        foreach (var rawLine in lines)
        {
            string line = rawLine
                .Replace("\u200E", "").Replace("\u200F", "").Replace("\u200B", "").Replace("\uFEFF", "")
                .Replace("\u202A", "").Replace("\u202B", "").Replace("\u202C", "")
                .Replace('٠', '0').Replace('١', '1').Replace('٢', '2').Replace('٣', '3').Replace('٤', '4')
                .Replace('٥', '5').Replace('٦', '6').Replace('٧', '7').Replace('٨', '8').Replace('٩', '9')
                .Replace('۰', '0').Replace('۱', '1').Replace('۲', '2').Replace('۳', '3').Replace('۴', '4')
                .Replace('۵', '5').Replace('۶', '6').Replace('۷', '7').Replace('۸', '8').Replace('۹', '9');

            var m = waHeaderRegex.Match(line);
            if (m.Success)
            {
                foundWaHeaders = true;
                DateTime? ts = ParseWhatsAppHeaderTimestamp(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value);
                var sb = new StringBuilder();
                sb.AppendLine(m.Groups[5].Value);
                chunks.Add((m.Groups[4].Value.Trim(), ts, sb));
            }
            else if (foundWaHeaders && chunks.Count > 0)
            {
                chunks[^1].Body.AppendLine(rawLine);
            }
        }

        if (foundWaHeaders)
        {
            foreach (var ch in chunks)
            {
                string body = ch.Body.ToString().Trim();
                if (DetectCardType(body) != null)
                    results.Add((ch.Sender, body, ch.Ts));
            }
            return results;
        }

        var plainChunks = new List<StringBuilder>();
        foreach (var line in lines)
        {
            string norm = ArabicHelper.Normalize(line);
            bool isCardStart = norm.Contains("بطاقه الحضور") || norm.Contains("بطاقه حضور") ||
                               norm.Contains("بطاقه استيذان") || norm.Contains("بطاقه الاستيذان") ||
                               norm.Contains("بطاقه الانجاز");

            if (plainChunks.Count == 0 || (isCardStart && ChunkHasCardBody(plainChunks[^1])))
                plainChunks.Add(new StringBuilder());

            plainChunks[^1].AppendLine(line);
        }

        foreach (var sb in plainChunks)
        {
            string body = sb.ToString().Trim();
            if (DetectCardType(body) != null && ChunkHasCardBody(sb))
                results.Add(("", body, null));
        }
        return results;
    }

    public static DateTime? ParseWhatsAppHeaderTimestamp(string datePart, string timePart, string amPmPart)
    {
        try
        {
            var parsedDate = ArabicHelper.TryParseRawDate(datePart, DateTime.Now);
            if (!parsedDate.HasValue) return null;
            var dt = parsedDate.Value;

            var tp = timePart.Split(':');
            int hour = int.Parse(tp[0], CultureInfo.InvariantCulture);
            int min = int.Parse(tp[1], CultureInfo.InvariantCulture);
            string ap = ArabicHelper.Normalize(amPmPart).ToLowerInvariant();
            if ((ap.Contains("م") || ap.Contains("pm") || ap.Contains("p.m")) && hour < 12) hour += 12;
            else if ((ap.Contains("ص") || ap.Contains("am") || ap.Contains("a.m")) && hour == 12) hour = 0;

            return new DateTime(dt.Year, dt.Month, dt.Day, hour, min, 0);
        }
        catch { return null; }
    }
}

// ============================================================
// 3.5. المدقق الإملائي المحلي لخانة التجويد (يصحح الكلمات الخاطئة فقط)
// ============================================================
public static class TajweedSpellChecker
{
    private static readonly string[] BuiltInCanonicalTerms =
    {
        "أحكام", "النون", "الساكنة", "التنوين", "الميم", "المشددة",
        "الإظهار", "الحلقي", "الشفوي", "المطلق", "القمري",
        "الإدغام", "بغنة", "ناقص", "كامل", "المتماثلين", "المتجانسين", "المتقاربين", "المتباعدين",
        "الإقلاب", "القلب", "الإخفاء", "الحقيقي", "الغنة", "مراتب",
        "القلقلة", "الصغرى", "الكبرى", "المخارج", "مخارج", "الحروف",
        "الجوف", "الحلق", "اللسان", "الشفتان", "الشفتين", "الخيشوم",
        "الصفات", "صفات", "الهمس", "الجهر", "الشدة", "التوسط", "الرخاوة",
        "الاستعلاء", "الاستفال", "الإطباق", "الانفتاح", "الإذلاق", "الإصمات",
        "الصفير", "اللين", "الانحراف", "التكرير", "التفشي", "الاستطالة",
        "المد", "المدود", "الطبيعي", "الفرعي", "المتصل", "المنفصل", "البدل",
        "العوض", "الصلة", "العارض", "للسكون", "اللازم", "الكلمي", "الحرفي",
        "المثقل", "المخفف", "التمكين", "الفرق", "التفخيم", "الترقيق",
        "الراء", "الراءات", "اللام", "اللامات", "الشمسية", "القمرية",
        "الوقف", "الابتداء", "التام", "الكافي", "الحسن", "القبيح",
        "السكت", "الروم", "الإشمام", "التسهيل", "الإمالة", "النبر",
        "همزة", "الوصل", "القطع", "الاستعاذة", "البسملة", "التلاوة",
        "التحقيق", "التدوير", "الحدر", "اللحن", "الجلي", "الخفي",
        "تحفة", "الأطفال", "الجزرية", "المقدمة", "التجويد", "البرهان", "المفيد"
    };

    private static readonly Dictionary<string, string> CommonMistakes = new()
    {
        { "احكام", "أحكام" },
        { "الساكنه", "الساكنة" },
        { "ساكنه", "ساكنة" },
        { "المشدده", "المشددة" },
        { "مشدده", "مشددة" },
        { "الاضهار", "الإظهار" },
        { "اضهار", "إظهار" },
        { "الاظهار", "الإظهار" },
        { "اظهار", "إظهار" },
        { "الادقام", "الإدغام" },
        { "ادقام", "إدغام" },
        { "الادغام", "الإدغام" },
        { "ادغام", "إدغام" },
        { "الادغم", "الإدغام" },
        { "الاقلب", "الإقلاب" },
        { "اقلب", "إقلاب" },
        { "الاقلاب", "الإقلاب" },
        { "اقلاب", "إقلاب" },
        { "الاخفا", "الإخفاء" },
        { "اخفا", "إخفاء" },
        { "الاخفاء", "الإخفاء" },
        { "اخفاء", "إخفاء" },
        { "الغنه", "الغنة" },
        { "غنه", "غنة" },
        { "بغنه", "بغنة" },
        { "القلقله", "القلقلة" },
        { "قلقله", "قلقلة" },
        { "الصغري", "الصغرى" },
        { "الكبري", "الكبرى" },
        { "الاطفال", "الأطفال" },
        { "تحفه", "تحفة" },
        { "الجزريه", "الجزرية" },
        { "جزريه", "جزرية" },
        { "المقدمه", "المقدمة" },
        { "الشده", "الشدة" },
        { "الرخاوه", "الرخاوة" },
        { "الاستطاله", "الاستطالة" },
        { "الاماله", "الإمالة" },
        { "الاشمام", "الإشمام" },
        { "الاستعاذه", "الاستعاذة" },
        { "البسمله", "البسملة" },
        { "التلاوه", "التلاوة" },
        { "الهمزه", "الهمزة" },
        { "همزه", "همزة" },
        { "الصله", "الصلة" },
        { "الشمسيه", "الشمسية" },
        { "القمريه", "القمرية" },
        { "الاطباق", "الإطباق" },
        { "الاذلاق", "الإذلاق" },
        { "الاصمات", "الإصمات" },
        { "الابتدا", "الابتداء" },
        { "الابتداء", "الابتداء" },
        { "المتماثلان", "المتماثلين" },
        { "التجوبد", "التجويد" },
        { "التحويد", "التجويد" }
    };

    private static readonly (string Norm, string Canonical, bool HasAl)[] CanonicalIndex;

    static TajweedSpellChecker()
    {
        CanonicalIndex = BuiltInCanonicalTerms
            .Distinct()
            .Select(t => (Norm: ArabicHelper.Normalize(t), Canonical: t, HasAl: t.StartsWith("ال")))
            .ToArray();
    }

    public static string Correct(string? input, string? customRulesRaw = null)
    {
        if (string.IsNullOrWhiteSpace(input)) return input ?? "";

        var customExact = new Dictionary<string, string>();
        var customTerms = new List<(string Norm, string Canonical, bool HasAl)>();

        if (!string.IsNullOrWhiteSpace(customRulesRaw))
        {
            foreach (var rawLine in customRulesRaw.Split(new[] { '\r', '\n', '|', '؛' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line)) continue;
                int eq = line.IndexOf('=');
                if (eq > 0 && eq < line.Length - 1)
                {
                    string wrong = ArabicHelper.Normalize(line.Substring(0, eq));
                    string right = line.Substring(eq + 1).Trim();
                    if (!string.IsNullOrEmpty(wrong) && !string.IsNullOrEmpty(right))
                        customExact[wrong] = right;
                }
                else
                {
                    customTerms.Add((ArabicHelper.Normalize(line), line, line.StartsWith("ال")));
                }
            }
        }

        return Regex.Replace(input, @"[\u0621-\u064A\u0670]+", m =>
        {
            string word = m.Value;
            return CorrectSingleWord(word, customExact, customTerms);
        });
    }

    private static string CorrectSingleWord(
        string word,
        Dictionary<string, string> customExact,
        List<(string Norm, string Canonical, bool HasAl)> customTerms)
    {
        if (word.Length < 3) return word;
        string normFull = ArabicHelper.Normalize(word);

        if (customExact.TryGetValue(normFull, out var cHit))
            return cHit;

        if (CommonMistakes.TryGetValue(normFull, out var mHit))
            return mHit;

        string prefix = "";
        string coreNorm = normFull;

        if ((word[0] == 'و' || word[0] == 'ب' || word[0] == 'ف' || word[0] == 'ك') && word.Length >= 4)
        {
            string subNorm = ArabicHelper.Normalize(word.Substring(1));
            if (customExact.TryGetValue(subNorm, out var cSub))
                return word[0] + cSub;
            if (CommonMistakes.TryGetValue(subNorm, out var mSub))
                return word[0] + mSub;

            if (subNorm.StartsWith("ال") || CanonicalIndex.Any(t => t.Norm == subNorm))
            {
                prefix = word[0].ToString();
                coreNorm = subNorm;
            }
        }

        foreach (var t in customTerms)
            if (t.Norm == coreNorm) return prefix + t.Canonical;
        foreach (var t in CanonicalIndex)
            if (t.Norm == coreNorm) return prefix + t.Canonical;

        if (coreNorm.Length < 4) return word;

        string bestCanonical = "";
        int bestDist = 99;
        int ties = 0;

        void EvaluatePool(IEnumerable<(string Norm, string Canonical, bool HasAl)> pool)
        {
            foreach (var item in pool)
            {
                if (item.Norm.Length < 4) continue;
                if (coreNorm.StartsWith("ال") != item.Norm.StartsWith("ال")) continue;
                if (Math.Abs(coreNorm.Length - item.Norm.Length) > 1) continue;

                int maxAllowed = coreNorm.Length >= 7 ? 2 : 1;
                int dist = ArabicHelper.DamerauLevenshtein(coreNorm, item.Norm);
                if (dist == 0 || dist > maxAllowed) continue;

                if (dist == 2 && coreNorm[0] != item.Norm[0] && coreNorm[^1] != item.Norm[^1])
                    continue;

                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestCanonical = item.Canonical;
                    ties = 1;
                }
                else if (dist == bestDist && bestCanonical != item.Canonical)
                {
                    ties++;
                }
            }
        }

        EvaluatePool(customTerms);
        EvaluatePool(CanonicalIndex);

        if (ties == 1 && !string.IsNullOrEmpty(bestCanonical))
            return prefix + bestCanonical;

        return word;
    }
}
