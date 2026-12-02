#pragma warning disable CS0618, CA1416, CA1422

using Android.Content;
using Android.Content.PM;
using Android.Database.Sqlite;
using Android.Provider;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HalaqaAttendance;

// ============================================================
// 4. نماذج البيانات وقاعدة البيانات SQLite (الإصدار 8)
// ============================================================
public class StudentRecord
{
    public int Id { get; set; }
    public string Phone { get; set; } = "";
    public string Name { get; set; } = "";
    public string Aliases { get; set; } = "";
    public int LastSurahIndex { get; set; } = -1;
    public int LastVerse { get; set; } = 0;
    public string AddedDate { get; set; } = "";
    public string Category { get; set; } = "حفظ";
    public string Notes { get; set; } = "";
    public string FreezeStart { get; set; } = "";
    public string FreezeEnd { get; set; } = "";

    public string StudentKey => AppDatabase.MakeStudentKey(Phone, Name);

    public bool IsFrozenOnDate(string isoDate)
    {
        if (string.IsNullOrWhiteSpace(FreezeStart) || string.IsNullOrWhiteSpace(FreezeEnd) || string.IsNullOrWhiteSpace(isoDate))
            return false;
        string s = FreezeStart.Trim();
        string e = FreezeEnd.Trim();
        if (string.CompareOrdinal(s, e) > 0) (s, e) = (e, s);
        return string.CompareOrdinal(isoDate, s) >= 0 && string.CompareOrdinal(isoDate, e) <= 0;
    }

    public bool HasActiveFreeze(string? refIso = null)
    {
        if (string.IsNullOrWhiteSpace(FreezeStart) || string.IsNullOrWhiteSpace(FreezeEnd))
            return false;
        string today = string.IsNullOrWhiteSpace(refIso) ? DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : refIso;
        return IsFrozenOnDate(today);
    }

    public IEnumerable<string> GetAllKnownNames()
    {
        if (!string.IsNullOrWhiteSpace(Name))
            yield return Name;

        if (!string.IsNullOrWhiteSpace(Aliases))
        {
            foreach (var a in Aliases.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = a.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed))
                    yield return trimmed;
            }
        }
    }
}

public class AttendanceRecord
{
    public string StudentKey { get; set; } = "";
    public string StudentPhone { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string Status { get; set; } = "حاضر";
    public string RecordDate { get; set; } = "";
    public string HijriDate { get; set; } = "";
    public string RecordTime { get; set; } = "";
    public int RecitedVerses { get; set; } = 0;
    public Dictionary<string, string> Fields { get; set; } = new();
}

public class IgnoredMessageRecord
{
    public int Id { get; set; }
    public string Sender { get; set; } = "";
    public string MessageText { get; set; } = "";
    public string ReceivedAt { get; set; } = "";
    public long TimestampMs { get; set; }
    public string ReviewReason { get; set; } = "";
}

public class UnregisteredCandidate
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public int CardCount { get; set; } = 1;
}

public class FixedFieldConfig
{
    public string Value { get; set; } = "";
    public bool OverrideStudent { get; set; } = false;
}

public class DuplicateStudentGroup
{
    public StudentRecord SuggestedPrimary { get; set; } = null!;
    public List<StudentRecord> Members { get; set; } = new();
    public string MatchReason { get; set; } = "";
}

public class TrashStudentRecord
{
    public int Id { get; set; }
    public int OriginalStudentId { get; set; }
    public string Phone { get; set; } = "";
    public string Name { get; set; } = "";
    public string Aliases { get; set; } = "";
    public string Category { get; set; } = "حفظ";
    public string Notes { get; set; } = "";
    public string AddedDate { get; set; } = "";
    public int LastSurahIndex { get; set; } = -1;
    public int LastVerse { get; set; } = 0;
    public string AttendanceJson { get; set; } = "[]";
    public long DeletedAtMs { get; set; }
    public int RecordCount { get; set; }

    public string RemainingTimeLabel()
    {
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long remMs = Math.Max(0L, AppDatabase.TrashRetentionMs - (nowMs - DeletedAtMs));
        var ts = TimeSpan.FromMilliseconds(remMs);
        int days = (int)ts.TotalDays;
        int hours = ts.Hours;
        if (days >= 2) return $"متبقي يومان و{hours} ساعة";
        if (days == 1) return $"متبقي يوم و{hours} ساعة";
        if (hours >= 1) return $"متبقي {hours} ساعة";
        return $"متبقي {Math.Max(1, ts.Minutes)} دقيقة";
    }
}

public class CertificateTemplateRecord
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string HtmlContent { get; set; } = "";
    public bool IsDefault { get; set; }
    public bool IsBuiltIn { get; set; }
    public bool IsFavorite { get; set; }
    public string CreatedAt { get; set; } = "";
}

public class ExamRecord
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public string StudentKey { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string ExamDate { get; set; } = "";
    public string HijriDate { get; set; } = "";
    public string JuzList { get; set; } = "";
    public string ScopeLabel { get; set; } = "";
    public int AttemptNumber { get; set; } = 1;
    public double Score { get; set; }
    public double MaxScore { get; set; } = 100.0;
    public string GradeLabel { get; set; } = "";
    public int HifzMistakes { get; set; }
    public int AlertMistakes { get; set; }
    public int TajweedMistakes { get; set; }
    public string Notes { get; set; } = "";

    public int Percent => MaxScore > 0 ? Math.Clamp((int)Math.Round(Score * 100.0 / MaxScore), 0, 100) : 0;

    public List<int> ParsedJuzNumbers()
    {
        var list = new List<int>();
        if (string.IsNullOrWhiteSpace(JuzList)) return list;
        foreach (var p in JuzList.Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(p.Trim(), out int j) && j >= 1 && j <= 30 && !list.Contains(j))
                list.Add(j);
        list.Sort();
        return list;
    }
}

public class AppDatabase : SQLiteOpenHelper
{
    private const string DbName = "HalaqaDB.db";
    private const int DbVersion = 11;
    public const string WarningFieldKey = "_Warning";
    public const string AutoReplyWarningFieldKey = "_AutoReplyWarning";
    public const string RatingFieldKey = "_Rating";
    public const int MaxReviewQueueItems = 300;
    public const long TrashRetentionMs = 3L * 24 * 60 * 60 * 1000L;

    public static readonly string[] DefaultCategories = { "حفظ", "تلقين", "تثبيت" };
    public static readonly string[] RecitationRatings = { "", "ممتاز", "جيد جداً", "جيد", "يحتاج إعادة" };

    public const string DefaultAttendanceCardTemplate =
@"{وَأَوْفُوا بِالْعَهْدِ إِنَّ الْعَهْدَ كَانَ مَسْئُولًا}
*🔻بطاقة الحضور والإنجاز اليومية*
*╮━━━━🗒️━━━━╭*
 _*🌴المقرأة القرآنية العالمية*_
*📋بطاقة الحضــــور اليومـــــية*
*🕌حلقة/* {اسم_الحلقة}
*╯━━━━━━━━━╰*

🔖*الاســـم:* 

⏰ *اليوم:* {اليوم}

📅 التاريخ: {التاريخ_الميلادي}
🌙 الموافق: {التاريخ_الهجري}

~*═════ ✥.❖.✥ ═════*~
🌱*التلقين:*

📌*التسميع:* 
📖*المراجعة الفردية:* 

🍃*المراجعة الجماعية:*

*📝 درس التجويد:* 
~*═════ ✥.❖.✥ ═════*~
*_🌸 شيخ الحلقة:_* {شيخ_الحلقة}

🤲_*رزقه الله الإخلاص والقبول*_
*•┈┈•⊰•◑️♾️◑•⊱•┈┈•.:*";

    public const string DefaultExcuseCardTemplate =
@"*🟡 بطاقة استئذان عن الحلقة*
*🕌حلقة/* {اسم_الحلقة}
•┈┈┈┈• 🔏 •┈┈┈┈•
🔖 *الاســـم:* 
⏰ *اليوم:* {اليوم}
📅 *التاريخ:* {التاريخ_الميلادي}
🌙 *الموافق:* {التاريخ_الهجري}
📝 *السبب:* 
*_🌸 شيخ الحلقة:_* {شيخ_الحلقة}";

    public static readonly string[] DefaultQuranFields =
    {
        "التسميع", "المراجعة الفردية", "المراجعة الجماعية", "التلقين"
    };

    private sealed class BatchStudentHistory
    {
        public int LastSurahIdx { get; set; } = -1;
        public int LastVerse { get; set; } = 0;
        public List<int> RecentDistinctSurahs { get; } = new(); // من الأقدم إلى الأحدث
        public HashSet<int> RecitedSurahs { get; } = new();

        public int InferDirection()
        {
            int upVotes = 0, downVotes = 0;
            int n = RecentDistinctSurahs.Count;
            int start = Math.Max(0, n - 5);
            for (int i = start + 1; i < n; i++)
            {
                int d = RecentDistinctSurahs[i] - RecentDistinctSurahs[i - 1];
                if (d > 0 && d <= 5) upVotes++;
                else if (d < 0 && d >= -5) downVotes++;
            }
            return upVotes > downVotes ? 1 : (downVotes > upVotes ? -1 : 0);
        }
    }

    private static bool _indexesEnsured = false;
    private int _batchDepth = 0;
    private List<StudentRecord>? _batchStudentsCache;
    private List<string>? _batchFieldsCache;
    private Dictionary<string, BatchStudentHistory>? _batchHistoryCache;
    private Dictionary<string, Dictionary<string, AttendanceRecord>>? _batchAttendanceByDateCache;
    private Dictionary<string, Dictionary<string, int>>? _batchSenderNameCounts;
    private Dictionary<string, string>? _batchSenderDisplayNames;

    public AppDatabase(Context context) : base(context, DbName, null, DbVersion) { }

    public override void OnConfigure(SQLiteDatabase? db)
    {
        base.OnConfigure(db);
        if (db == null || db.IsReadOnly) return;
        try { db.EnableWriteAheadLogging(); } catch { }
    }

    public override void OnOpen(SQLiteDatabase? db)
    {
        base.OnOpen(db);
        if (db == null || db.IsReadOnly) return;
        try
        {
            using (var c1 = db.RawQuery("PRAGMA synchronous = NORMAL", null)) { c1?.MoveToFirst(); }
            using (var c2 = db.RawQuery("PRAGMA temp_store = MEMORY", null)) { c2?.MoveToFirst(); }
            using (var c3 = db.RawQuery("PRAGMA cache_size = -4000", null)) { c3?.MoveToFirst(); }
        }
        catch { }

        if (!_indexesEnsured)
        {
            try
            {
                db.ExecSQL("CREATE INDEX IF NOT EXISTS idx_attendance_date ON Attendance(RecordDate)");
                db.ExecSQL("CREATE INDEX IF NOT EXISTS idx_attendance_key_date ON Attendance(StudentKey, RecordDate DESC)");
                EnsureNewSchemaObjects(db);
                long cutoffMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - TrashRetentionMs;
                DeleteExpiredTrashAndExams(db, cutoffMs);
                CleanupOrphanExamsInternal(db);
                _indexesEnsured = true;
            }
            catch { }
        }
    }

    private static void EnsureNewSchemaObjects(SQLiteDatabase db)
    {
        try { db.ExecSQL("ALTER TABLE Students ADD COLUMN Category TEXT DEFAULT 'حفظ'"); } catch { }
        try { db.ExecSQL("ALTER TABLE Students ADD COLUMN Notes TEXT DEFAULT ''"); } catch { }
        try { db.ExecSQL("ALTER TABLE Students ADD COLUMN FreezeStart TEXT DEFAULT ''"); } catch { }
        try { db.ExecSQL("ALTER TABLE Students ADD COLUMN FreezeEnd TEXT DEFAULT ''"); } catch { }

        db.ExecSQL(@"CREATE TABLE IF NOT EXISTS TrashStudents (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        OriginalStudentId INTEGER DEFAULT 0,
                        Phone TEXT DEFAULT '',
                        Name TEXT NOT NULL,
                        Aliases TEXT DEFAULT '',
                        Category TEXT DEFAULT 'حفظ',
                        Notes TEXT DEFAULT '',
                        AddedDate TEXT DEFAULT '',
                        LastSurahIndex INTEGER DEFAULT -1,
                        LastVerse INTEGER DEFAULT 0,
                        AttendanceJson TEXT DEFAULT '[]',
                        DeletedAtMs INTEGER DEFAULT 0)");

        db.ExecSQL(@"CREATE TABLE IF NOT EXISTS CertificateTemplates (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Name TEXT NOT NULL,
                        HtmlContent TEXT NOT NULL,
                        IsDefault INTEGER DEFAULT 0,
                        IsBuiltIn INTEGER DEFAULT 0,
                        IsFavorite INTEGER DEFAULT 0,
                        CreatedAt TEXT DEFAULT '')");
        try { db.ExecSQL("ALTER TABLE CertificateTemplates ADD COLUMN IsFavorite INTEGER DEFAULT 0"); } catch { }

        db.ExecSQL(@"CREATE TABLE IF NOT EXISTS Exams (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        StudentId INTEGER DEFAULT 0,
                        StudentKey TEXT NOT NULL,
                        StudentName TEXT NOT NULL,
                        ExamDate TEXT NOT NULL,
                        HijriDate TEXT DEFAULT '',
                        JuzList TEXT DEFAULT '',
                        ScopeLabel TEXT NOT NULL,
                        AttemptNumber INTEGER DEFAULT 1,
                        Score REAL DEFAULT 0,
                        MaxScore REAL DEFAULT 100,
                        GradeLabel TEXT DEFAULT '',
                        HifzMistakes INTEGER DEFAULT 0,
                        AlertMistakes INTEGER DEFAULT 0,
                        TajweedMistakes INTEGER DEFAULT 0,
                        Notes TEXT DEFAULT '')");

        try
        {
            db.ExecSQL("CREATE INDEX IF NOT EXISTS idx_exams_student_date ON Exams(StudentKey, ExamDate DESC)");
            db.ExecSQL("CREATE INDEX IF NOT EXISTS idx_exams_date ON Exams(ExamDate DESC)");
        }
        catch { }
    }

    public void BeginBatchCache()
    {
        _batchDepth++;
        if (_batchDepth > 1) return;
        _batchStudentsCache = GetAllStudentsInternal();
        _batchFieldsCache = GetDynamicFieldsInternal();
        _batchHistoryCache = new Dictionary<string, BatchStudentHistory>();
        _batchAttendanceByDateCache = new Dictionary<string, Dictionary<string, AttendanceRecord>>();
        _batchSenderNameCounts = new Dictionary<string, Dictionary<string, int>>();
        _batchSenderDisplayNames = new Dictionary<string, string>();
    }

    public void EndBatchCache()
    {
        if (_batchDepth <= 0) return;
        _batchDepth--;
        if (_batchDepth > 0) return;
        _batchStudentsCache = null;
        _batchFieldsCache = null;
        _batchHistoryCache = null;
        _batchAttendanceByDateCache = null;
        _batchSenderNameCounts = null;
        _batchSenderDisplayNames = null;
    }

    public static string CleanPersonDisplayName(string? rawName)
    {
        string s = ArabicHelper.StripDecorations(rawName);
        if (string.IsNullOrWhiteSpace(s)) return "";

        s = Regex.Replace(s, @"^(?:ط|الطالب|الطالبه|الطالبة|الشيخ|ش|أ|ا|الاستاذ|الأستاذ)\s*[/\\\-:]\s*", "", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"^(?:الطالب|الطالبه|الطالبة)\s+(?=[\u0621-\u064A]{2,})", "");
        s = Regex.Replace(s, @"\s+", " ").Trim();
        return s;
    }

    private static readonly Regex GluedCommonFirstNamesRx = new(
        @"(?<=[\u0621-\u064A]{3})(محمد|احمد|علي|عمر|عثمان|خالد|سعيد|صالح|عبدالله|عبدالرحمن|عبدالعزيز|عبدالكريم|عبدالملك|عبدالاله|ابراهيم|اسماعيل|اسحاق|يعقوب|يوسف|موسي|عيسي|نوح|يحيي|زكريا|سليمان|داود|ايوب|يونس|هارون|حمزه|بلال|عمار|معاذ|انس|بشار|عايش|طالب|طارق|بكر|حسن|حسين|محسن|ناصر|منصور|فهد|فيصل|سلمان|سلطان|تركي|بندر|ماجد|وليد|هشام|هيثم|مروان|عدنان|غسان|قاسم|كريم|جمال|كمال|جلال|توفيق|سمير|منير|بشير|نذير|عادل|فاضل|صادق|امين|اسامه|حذيفه|قتيبه|عكرمه|صهيب|مصعب|جعفر|زيد|اسيد|سعد|معاويه|يزيد|مراد|عماد|فؤاد|زياد|اياد|رائد|ماهر|زاهر|طاهر|شاكر|ذاكر|صابر|عامر|تامر|ياسر|باسم|حازم|عاصم|حاتم|سالم|غانم|راشد|مرشد|مهند|مؤيد|امجد|اشرف|اكرم|انور|ايمن)(?=[\u0621-\u064A]{2,})",
        RegexOptions.Compiled);

    private static readonly Regex GluedAfterCommonFirstNameRx = new(
        @"\b(محمد|احمد|ابراهيم|اسماعيل|يوسف|سليمان|عبدالله|عبدالرحمن|عايش|بشار|خالد|سعيد|صالح|عثمان|طارق|حسين|ناصر|منصور|فيصل|سلمان|سلطان|بندر|ماجد|وليد|هشام|هيثم|عدنان|قاسم|كريم|جمال|كمال|توفيق|سمير|عادل|صادق|امين|اسامه|صهيب|مصعب|ياسر|سالم|راشد)(?=[\u0621-\u064A]{3,})",
        RegexOptions.Compiled);

    public static string NormalizePersonName(string? rawName)
    {
        string clean = CleanPersonDisplayName(rawName);
        // فصل الأسماء الملتصقة عند وجود همزة وسط الكلمة (مثل: بشارأحمدجبع -> بشار أحمدجبع)
        clean = Regex.Replace(clean, @"(?<=[\u0621-\u064A]{2})(?=[أإآ][\u0621-\u064A]{2,})", " ");
        string norm = ArabicHelper.Normalize(clean);
        if (string.IsNullOrEmpty(norm)) return "";

        norm = GluedCommonFirstNamesRx.Replace(norm, " $1");
        norm = GluedAfterCommonFirstNameRx.Replace(norm, "$1 ");
        norm = Regex.Replace(norm, @"\bعبد\s+(ال[\u0621-\u064A]{2,})", "عبد$1");
        norm = Regex.Replace(norm, @"\b(ابو|ابي|ابا)\s+(ال[\u0621-\u064A]{2,})", "$1$2");
        return Regex.Replace(norm, @"\s+", " ").Trim();
    }

    private static bool AreLikelyFamilyMembers(string? nameA, string? nameB)
    {
        var wA = NormalizePersonName(nameA).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var wB = NormalizePersonName(nameB).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (wA.Length < 2 || wB.Length < 2) return false;

        // نفس اللقب / اسم العائلة الأخير (مثل: عايش محمد جبع وبشار أحمد جبع)
        if (wA[^1].Length >= 3 && wA[^1] == wB[^1]) return true;
        // علاقة أب وابنه (مثل: عايش محمد جبع ومحمد عايش محمد)
        if (wA[0].Length >= 3 && wB.Length >= 2 && wA[0] == wB[1]) return true;
        if (wB[0].Length >= 3 && wA.Length >= 2 && wB[0] == wA[1]) return true;
        return false;
    }

    public static string NormalizePersonCompact(string? rawName) =>
        NormalizePersonName(rawName).Replace(" ", "");

    public static bool IsGroupTitleAsName(string? rawName)
    {
        string norm = ArabicHelper.Normalize(rawName);
        if (string.IsNullOrWhiteSpace(norm)) return true;
        return norm.Contains("حلقه") || norm.Contains("المقراه") ||
               norm.Contains("الدفعه") || norm.Contains("بطاقه الحضور") ||
               norm.Contains("بطاقه استيذان") || norm == "طالب غير مسجل";
    }

    public static string MakeStudentKey(string phone, string name)
    {
        string p9 = ArabicHelper.Last9Digits(phone);
        string nComp = NormalizePersonCompact(name);
        if (!string.IsNullOrEmpty(nComp))
            return string.IsNullOrEmpty(p9) ? $"NAME|{nComp}" : $"{p9}|{nComp}";
        return string.IsNullOrEmpty(p9) ? "UNKNOWN" : $"PHONE|{p9}";
    }

    public static HashSet<int> GetOffDays(ISharedPreferences prefs)
    {
        string raw = prefs.GetString("OffDays", "5") ?? "5";
        var set = new HashSet<int>();
        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(part.Trim(), out int d) && d >= 0 && d <= 6) set.Add(d);
        return set;
    }

    public static (string StartIso, string EndIso) GetVacationRange(ISharedPreferences? prefs)
    {
        string s = prefs?.GetString("VacationStart", "")?.Trim() ?? "";
        string e = prefs?.GetString("VacationEnd", "")?.Trim() ?? "";
        if (!DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dtS))
            return ("", "");
        if (!DateTime.TryParseExact(e, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dtE))
            return ("", "");
        if (dtS > dtE) (dtS, dtE) = (dtE, dtS);
        return (dtS.ToString("yyyy-MM-dd"), dtE.ToString("yyyy-MM-dd"));
    }

    public static bool IsInVacationRange(string isoDate, ISharedPreferences? prefs)
    {
        var (vStart, vEnd) = GetVacationRange(prefs);
        if (string.IsNullOrEmpty(vStart) || string.IsNullOrEmpty(vEnd)) return false;
        return string.CompareOrdinal(isoDate, vStart) >= 0 && string.CompareOrdinal(isoDate, vEnd) <= 0;
    }

    public static Dictionary<int, string> GetOffDayStartDates(ISharedPreferences? prefs)
    {
        var map = new Dictionary<int, string>();
        if (prefs == null) return map;
        string json = prefs.GetString("OffDayStartDatesJson", "") ?? "";
        if (string.IsNullOrWhiteSpace(json)) return map;
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<int, string>>(json);
            if (parsed != null) return parsed;
        }
        catch { }
        return map;
    }

    public static void SetOffDayStartDate(ISharedPreferences? prefs, int dayOfWeek, string startIso)
    {
        if (prefs == null || dayOfWeek < 0 || dayOfWeek > 6) return;
        var map = GetOffDayStartDates(prefs);
        if (string.IsNullOrWhiteSpace(startIso)) map.Remove(dayOfWeek);
        else map[dayOfWeek] = startIso.Trim();
        prefs.Edit()?.PutString("OffDayStartDatesJson", JsonSerializer.Serialize(map))?.Apply();
    }

    public static void SetOffDayEnabled(ISharedPreferences? prefs, int dayOfWeek, bool enabled, string? effectiveFromIso = null)
    {
        if (prefs == null || dayOfWeek < 0 || dayOfWeek > 6) return;
        var set = GetOffDays(prefs);
        var starts = GetOffDayStartDates(prefs);
        if (enabled)
        {
            set.Add(dayOfWeek);
            if (effectiveFromIso != null)
            {
                if (string.IsNullOrWhiteSpace(effectiveFromIso)) starts.Remove(dayOfWeek);
                else starts[dayOfWeek] = effectiveFromIso.Trim();
            }
            else if (!starts.ContainsKey(dayOfWeek))
            {
                starts[dayOfWeek] = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }
        else
        {
            set.Remove(dayOfWeek);
            starts.Remove(dayOfWeek);
        }
        prefs.Edit()?
            .PutString("OffDays", string.Join(",", set))?
            .PutString("OffDayStartDatesJson", JsonSerializer.Serialize(starts))?
            .Apply();
    }

    public static bool IsOffDay(string isoDate, HashSet<int> offDays, ISharedPreferences? prefs = null)
    {
        if (prefs != null && IsInVacationRange(isoDate, prefs)) return true;
        if (offDays.Count == 0) return false;
        if (DateTime.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            int dow = (int)dt.DayOfWeek;
            if (!offDays.Contains(dow)) return false;
            if (prefs != null)
            {
                var startDates = GetOffDayStartDates(prefs);
                if (startDates.TryGetValue(dow, out var fromIso) && !string.IsNullOrWhiteSpace(fromIso))
                    return string.CompareOrdinal(isoDate, fromIso) >= 0;
            }
            return true;
        }
        return false;
    }

    // 0: من بداية الفترة | 1: من أول حضور للطالب | 2: من تاريخ إضافة الطالب للقائمة
    public static int GetAbsenceStartMode(ISharedPreferences? prefs)
    {
        if (prefs == null) return 0;
        if (prefs.Contains("AbsenceStartMode"))
            return Math.Clamp(prefs.GetInt("AbsenceStartMode", 0), 0, 2);
        return prefs.GetBoolean("CountAbsenceFromFirstAttendance", false) ? 1 : 0;
    }

    public static string ResolveStudentEffectiveStartDate(StudentRecord st, string? firstAttendanceDate, int absenceMode)
    {
        if (absenceMode == 1)
            return firstAttendanceDate ?? "";
        if (absenceMode == 2)
            return !string.IsNullOrWhiteSpace(st.AddedDate) ? st.AddedDate.Trim() : "";
        return "";
    }

    public static int GetRecitationFormatStyle(ISharedPreferences? prefs) =>
        Math.Clamp(prefs?.GetInt("RecitationFormatStyle", 0) ?? 0, 0, 2);

    // 0: كآيات | 1: كسور | 2: كأوجه
    public static int GetRecitationPrintMode(ISharedPreferences? prefs) =>
        Math.Clamp(prefs?.GetInt("RecitationPrintMode", 0) ?? 0, 0, 2);

    public static string GetRecitationCustomTemplate(ISharedPreferences? prefs) =>
        prefs?.GetString("RecitationCustomTemplate", "")?.Trim() ?? "";

    public static HashSet<string> GetFormattedQuranFields(ISharedPreferences? prefs)
    {
        if (prefs == null || !prefs.Contains("FormattedQuranFields"))
            return new HashSet<string>(DefaultQuranFields);

        string raw = prefs.GetString("FormattedQuranFields", "") ?? "";
        var set = new HashSet<string>();
        foreach (var part in raw.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = part.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed)) set.Add(trimmed);
        }
        return set;
    }

    public static List<string> GetStudentCategories(ISharedPreferences? prefs)
    {
        if (prefs == null || !prefs.Contains("StudentCategories"))
            return new List<string>(DefaultCategories);
        string raw = prefs.GetString("StudentCategories", "") ?? "";
        var list = raw.Split('|', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => !string.IsNullOrEmpty(x))
            .Distinct()
            .ToList();
        return list.Count > 0 ? list : new List<string>(DefaultCategories);
    }

    public static void SaveStudentCategories(ISharedPreferences? prefs, IEnumerable<string> categories)
    {
        if (prefs == null) return;
        var clean = categories.Select(x => x.Trim()).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
        if (clean.Count == 0) clean.AddRange(DefaultCategories);
        prefs.Edit()?.PutString("StudentCategories", string.Join("|", clean))?.Apply();
    }

    public void RenameStudentCategoryInDb(string oldCat, string newCat)
    {
        if (string.IsNullOrWhiteSpace(oldCat) || string.IsNullOrWhiteSpace(newCat)) return;
        var v = new ContentValues();
        v.Put("Category", newCat.Trim());
        WritableDatabase!.Update("Students", v, "Category = ?", new[] { oldCat.Trim() });
        if (_batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
    }

    public static HashSet<string> GetRequiredFields(ISharedPreferences? prefs)
    {
        string raw = prefs?.GetString("RequiredFields", "") ?? "";
        var set = new HashSet<string>();
        foreach (var part in raw.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = part.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed)) set.Add(trimmed);
        }
        return set;
    }

    public static void SetFieldRequired(ISharedPreferences? prefs, string fieldKey, bool isRequired)
    {
        if (prefs == null || string.IsNullOrWhiteSpace(fieldKey)) return;
        var set = GetRequiredFields(prefs);
        if (isRequired) set.Add(fieldKey.Trim());
        else set.Remove(fieldKey.Trim());
        prefs.Edit()?.PutString("RequiredFields", string.Join("|", set))?.Apply();
    }

    public static void RenameRequiredField(ISharedPreferences? prefs, string oldKey, string newKey)
    {
        RenameFieldMetadata(prefs, oldKey, newKey);
    }

    public static HashSet<string> GetQuranFields(ISharedPreferences? prefs)
    {
        if (prefs == null || !prefs.Contains("QuranFields"))
            return new HashSet<string>(DefaultQuranFields);

        string raw = prefs.GetString("QuranFields", "") ?? "";
        var set = new HashSet<string>();
        foreach (var part in raw.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = part.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed)) set.Add(trimmed);
        }
        return set;
    }

    public static void SetFieldQuranic(ISharedPreferences? prefs, string fieldKey, bool isQuranic)
    {
        if (prefs == null || string.IsNullOrWhiteSpace(fieldKey)) return;
        string clean = fieldKey.Trim();
        var set = GetQuranFields(prefs);
        if (isQuranic) set.Add(clean);
        else set.Remove(clean);
        prefs.Edit()?.PutString("QuranFields", string.Join("|", set))?.Apply();

        // عند تحويل قسم جديد إلى قرآني يُفعَّل له توحيد الصيغة افتراضياً
        var fmtSet = GetFormattedQuranFields(prefs);
        if (isQuranic) fmtSet.Add(clean);
        else fmtSet.Remove(clean);
        prefs.Edit()?.PutString("FormattedQuranFields", string.Join("|", fmtSet))?.Apply();
    }

    public static Dictionary<string, FixedFieldConfig> GetFixedFieldConfigs(ISharedPreferences? prefs)
    {
        var map = new Dictionary<string, FixedFieldConfig>();
        if (prefs == null) return map;

        string json = prefs.GetString("FieldFixedValuesJson", "") ?? "";
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                var parsed = JsonSerializer.Deserialize<Dictionary<string, FixedFieldConfig>>(json);
                if (parsed != null) map = parsed;
            }
            catch { }
        }

        // ترحيل تلقائي لقيمة «شيخ الحلقة» القديمة إن وُجدت
        string legacySheikh = prefs.GetString("FixedSheikhName", "")?.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(legacySheikh) && !map.ContainsKey("شيخ الحلقة"))
        {
            bool legacyOverride = prefs.GetBoolean("OverrideSheikh", false);
            map["شيخ الحلقة"] = new FixedFieldConfig { Value = legacySheikh, OverrideStudent = legacyOverride };
            SaveFixedFieldConfigs(prefs, map);
        }

        return map;
    }

    private static void SaveFixedFieldConfigs(ISharedPreferences? prefs, Dictionary<string, FixedFieldConfig> map)
    {
        if (prefs == null) return;
        string json = JsonSerializer.Serialize(map);
        var editor = prefs.Edit();
        editor?.PutString("FieldFixedValuesJson", json);
        if (map.TryGetValue("شيخ الحلقة", out var shCfg) && !string.IsNullOrWhiteSpace(shCfg.Value))
        {
            editor?.PutString("FixedSheikhName", shCfg.Value);
            editor?.PutBoolean("OverrideSheikh", shCfg.OverrideStudent);
        }
        else
        {
            editor?.PutString("FixedSheikhName", "");
            editor?.PutBoolean("OverrideSheikh", false);
        }
        editor?.Apply();
    }

    public static void SetFixedFieldConfig(ISharedPreferences? prefs, string fieldKey, string value, bool overrideStudent)
    {
        if (prefs == null || string.IsNullOrWhiteSpace(fieldKey)) return;
        string key = fieldKey.Trim();
        string val = (value ?? "").Trim();
        var map = GetFixedFieldConfigs(prefs);
        if (string.IsNullOrWhiteSpace(val))
            map.Remove(key);
        else
            map[key] = new FixedFieldConfig { Value = val, OverrideStudent = overrideStudent };
        SaveFixedFieldConfigs(prefs, map);
    }

    public static void ApplyFixedFieldValues(ISharedPreferences? prefs, Dictionary<string, string> fields, string status)
    {
        var configs = GetFixedFieldConfigs(prefs);
        if (configs.Count == 0) return;

        foreach (var kv in configs)
        {
            if (string.IsNullOrWhiteSpace(kv.Value.Value)) continue;
            if (kv.Key == "السبب" && status == "حاضر") continue;

            if (kv.Value.OverrideStudent)
            {
                fields[kv.Key] = kv.Value.Value;
            }
            else
            {
                if (!fields.TryGetValue(kv.Key, out var cur) || string.IsNullOrWhiteSpace(cur) || cur == "لم يُحدد")
                    fields[kv.Key] = kv.Value.Value;
            }
        }
    }

    public static HashSet<string> GetPrintableFields(ISharedPreferences? prefs, List<string> allDynamicFields)
    {
        var eligible = allDynamicFields.Where(f => f != "الاسم" && f != "التاريخ" && f != "اليوم").ToList();
        if (prefs == null || !prefs.Contains("PrintableFields"))
            return new HashSet<string>(eligible);

        string raw = prefs.GetString("PrintableFields", "") ?? "";
        var set = new HashSet<string>();
        foreach (var part in raw.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = part.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed)) set.Add(trimmed);
        }
        return set;
    }

    public static void SetPrintableFields(ISharedPreferences? prefs, IEnumerable<string> fields)
    {
        if (prefs == null) return;
        prefs.Edit()?.PutString("PrintableFields", string.Join("|", fields.Select(f => f.Trim()).Where(f => !string.IsNullOrEmpty(f))))?.Apply();
    }

    public static bool ShouldPrintTimeColumnInExports(ISharedPreferences? prefs) =>
        prefs?.GetBoolean("PrintTimeColumnInExports", false) ?? false;

    public static bool ShouldPrintFixedFieldsInHeaderOnly(ISharedPreferences? prefs) =>
        prefs?.GetBoolean("PrintFixedFieldsInHeaderOnly", true) ?? true;

    public static void RenameFieldMetadata(ISharedPreferences? prefs, string oldKey, string newKey)
    {
        if (prefs == null || string.IsNullOrWhiteSpace(oldKey) || string.IsNullOrWhiteSpace(newKey)) return;
        string ok = oldKey.Trim();
        string nk = newKey.Trim();
        if (ok == nk) return;

        // RequiredFields
        var req = GetRequiredFields(prefs);
        if (req.Remove(ok))
        {
            req.Add(nk);
            prefs.Edit()?.PutString("RequiredFields", string.Join("|", req))?.Apply();
        }

        // QuranFields
        var qf = GetQuranFields(prefs);
        if (qf.Remove(ok))
        {
            qf.Add(nk);
            prefs.Edit()?.PutString("QuranFields", string.Join("|", qf))?.Apply();
        }

        // FormattedQuranFields
        var ff = GetFormattedQuranFields(prefs);
        if (ff.Remove(ok))
        {
            ff.Add(nk);
            prefs.Edit()?.PutString("FormattedQuranFields", string.Join("|", ff))?.Apply();
        }

        // PrintableFields
        if (prefs.Contains("PrintableFields"))
        {
            var pf = (prefs.GetString("PrintableFields", "") ?? "")
                .Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToHashSet();
            if (pf.Remove(ok))
            {
                pf.Add(nk);
                prefs.Edit()?.PutString("PrintableFields", string.Join("|", pf))?.Apply();
            }
        }

        // FixedFieldConfigs
        var fixedMap = GetFixedFieldConfigs(prefs);
        if (fixedMap.TryGetValue(ok, out var cfg))
        {
            fixedMap.Remove(ok);
            fixedMap[nk] = cfg;
            SaveFixedFieldConfigs(prefs, fixedMap);
        }
    }

    public static void DeleteFieldMetadata(ISharedPreferences? prefs, string fieldKey)
    {
        if (prefs == null || string.IsNullOrWhiteSpace(fieldKey)) return;
        string k = fieldKey.Trim();
        SetFieldRequired(prefs, k, false);
        SetFieldQuranic(prefs, k, false);
        SetFixedFieldConfig(prefs, k, "", false);
        if (prefs.Contains("PrintableFields"))
        {
            var pf = (prefs.GetString("PrintableFields", "") ?? "")
                .Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToHashSet();
            if (pf.Remove(k))
                prefs.Edit()?.PutString("PrintableFields", string.Join("|", pf))?.Apply();
        }
    }

    public static bool IsSenderAuthorizedForStudent(ISharedPreferences? prefs, string sender, string studentName)
    {
        if (prefs == null) return false;
        string sComp = NormalizePersonCompact(sender);
        string stComp = NormalizePersonCompact(studentName);
        if (string.IsNullOrEmpty(sComp) || string.IsNullOrEmpty(stComp)) return false;

        string raw = prefs.GetString("AuthorizedProxySenders", "") ?? "";
        string pair = $"{sComp}=>{stComp}";
        return raw.Split('|', StringSplitOptions.RemoveEmptyEntries).Contains(pair);
    }

    public static void AuthorizeSenderForStudent(ISharedPreferences? prefs, string sender, string studentName)
    {
        if (prefs == null) return;
        string sComp = NormalizePersonCompact(sender);
        string stComp = NormalizePersonCompact(studentName);
        if (string.IsNullOrEmpty(sComp) || string.IsNullOrEmpty(stComp)) return;

        string raw = prefs.GetString("AuthorizedProxySenders", "") ?? "";
        var list = raw.Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
        string pair = $"{sComp}=>{stComp}";
        if (!list.Contains(pair))
        {
            list.Add(pair);
            prefs.Edit()?.PutString("AuthorizedProxySenders", string.Join("|", list))?.Apply();
        }

        var dispMap = GetAuthorizedProxyDisplayMap(prefs);
        dispMap[pair] = $"{CleanPersonDisplayName(sender)} ← {CleanPersonDisplayName(studentName)}";
        prefs.Edit()?.PutString("AuthorizedProxyDisplayJson", JsonSerializer.Serialize(dispMap))?.Apply();
    }

    private static Dictionary<string, string> GetAuthorizedProxyDisplayMap(ISharedPreferences? prefs)
    {
        if (prefs == null) return new();
        string json = prefs.GetString("AuthorizedProxyDisplayJson", "") ?? "";
        if (string.IsNullOrWhiteSpace(json)) return new();
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new(); }
        catch { return new(); }
    }

    public static List<(string RawPair, string DisplayLabel)> GetAuthorizedProxySenders(ISharedPreferences? prefs)
    {
        var result = new List<(string, string)>();
        if (prefs == null) return result;
        string raw = prefs.GetString("AuthorizedProxySenders", "") ?? "";
        var dispMap = GetAuthorizedProxyDisplayMap(prefs);
        foreach (var pair in raw.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            string label = dispMap.TryGetValue(pair, out var d) && !string.IsNullOrWhiteSpace(d)
                ? d
                : pair.Replace("=>", " ← ");
            result.Add((pair, label));
        }
        return result;
    }

    public static void RemoveAuthorizedProxySender(ISharedPreferences? prefs, string rawPair)
    {
        if (prefs == null || string.IsNullOrWhiteSpace(rawPair)) return;
        string raw = prefs.GetString("AuthorizedProxySenders", "") ?? "";
        var list = raw.Split('|', StringSplitOptions.RemoveEmptyEntries).Where(x => x != rawPair).ToList();
        var dispMap = GetAuthorizedProxyDisplayMap(prefs);
        dispMap.Remove(rawPair);
        prefs.Edit()?
            .PutString("AuthorizedProxySenders", string.Join("|", list))?
            .PutString("AuthorizedProxyDisplayJson", JsonSerializer.Serialize(dispMap))?
            .Apply();
    }

    private sealed class TypedPrefEntry
    {
        public string Type { get; set; } = "string";
        public string Value { get; set; } = "";
    }

    public static string ExportSettingsJson(ISharedPreferences prefs)
    {
        var all = prefs.All;
        var payload = new Dictionary<string, TypedPrefEntry>();
        if (all != null)
        {
            foreach (var kv in all)
            {
                if (kv.Key == "LastListenerSeen" || kv.Key == "LastAutoCapture") continue;
                object? val = kv.Value;
                if (val == null) continue;
                if (val is bool b)
                    payload[kv.Key] = new TypedPrefEntry { Type = "bool", Value = b ? "true" : "false" };
                else if (val is Java.Lang.Boolean jb)
                    payload[kv.Key] = new TypedPrefEntry { Type = "bool", Value = jb.BooleanValue() ? "true" : "false" };
                else if (val is int i)
                    payload[kv.Key] = new TypedPrefEntry { Type = "int", Value = i.ToString(CultureInfo.InvariantCulture) };
                else if (val is Java.Lang.Integer ji)
                    payload[kv.Key] = new TypedPrefEntry { Type = "int", Value = ji.IntValue().ToString(CultureInfo.InvariantCulture) };
                else if (val is long l)
                    payload[kv.Key] = new TypedPrefEntry { Type = "long", Value = l.ToString(CultureInfo.InvariantCulture) };
                else if (val is Java.Lang.Long jl)
                    payload[kv.Key] = new TypedPrefEntry { Type = "long", Value = jl.LongValue().ToString(CultureInfo.InvariantCulture) };
                else if (val is float fl)
                    payload[kv.Key] = new TypedPrefEntry { Type = "float", Value = fl.ToString(CultureInfo.InvariantCulture) };
                else if (val is Java.Lang.Float jf)
                    payload[kv.Key] = new TypedPrefEntry { Type = "float", Value = jf.FloatValue().ToString(CultureInfo.InvariantCulture) };
                else
                    payload[kv.Key] = new TypedPrefEntry { Type = "string", Value = val.ToString() ?? "" };
            }
        }
        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
    }

    public static (bool Success, int Count, string Message) ImportSettingsJson(ISharedPreferences prefs, string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return (false, 0, "ملف الإعدادات فارغ.");
        try
        {
            var payload = JsonSerializer.Deserialize<Dictionary<string, TypedPrefEntry>>(json);
            if (payload == null || payload.Count == 0)
                return (false, 0, "ملف الإعدادات لا يحتوي على بيانات صالحة.");

            var editor = prefs.Edit();
            if (editor == null) return (false, 0, "تعذر فتح محرر الإعدادات.");

            int count = 0;
            foreach (var kv in payload)
            {
                string t = (kv.Value.Type ?? "string").ToLowerInvariant();
                string v = kv.Value.Value ?? "";
                switch (t)
                {
                    case "bool":
                        editor.PutBoolean(kv.Key, v == "true" || v == "1");
                        count++;
                        break;
                    case "int":
                        if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int iv))
                        {
                            editor.PutInt(kv.Key, iv);
                            count++;
                        }
                        break;
                    case "long":
                        if (long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out long lv))
                        {
                            editor.PutLong(kv.Key, lv);
                            count++;
                        }
                        break;
                    case "float":
                        if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float fv))
                        {
                            editor.PutFloat(kv.Key, fv);
                            count++;
                        }
                        break;
                    default:
                        editor.PutString(kv.Key, v);
                        count++;
                        break;
                }
            }
            editor.Apply();
            ArabicHelper.SyncHijriOffset(prefs);
            return (true, count, $"✅ تم استرداد {count} إعداداً بنجاح.");
        }
        catch (Exception ex)
        {
            return (false, 0, $"فشل قراءة ملف الإعدادات: {ex.Message}");
        }
    }

    public static void RecordBackupNow(ISharedPreferences? prefs)
    {
        prefs?.Edit()?.PutString("LastBackupIso", DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))?.Apply();
    }

    public static (string Label, bool IsOverdue) GetLastBackupInfo(ISharedPreferences? prefs)
    {
        string raw = prefs?.GetString("LastBackupIso", "")?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(raw))
            return ("⚠️ لم يتم أخذ نسخة احتياطية بعد — يُنصح بحفظ نسخة لحماية السجلات", true);

        if (DateTime.TryParseExact(raw, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            double days = (DateTime.Now - dt).TotalDays;
            if (days >= 7.0)
                return ($"⚠️ آخر نسخة احتياطية: {raw} (قبل {(int)days} يوم — يُنصح بتحديثها)", true);
            return ($"✅ آخر نسخة احتياطية: {raw}", false);
        }

        return ($"آخر نسخة احتياطية: {raw}", false);
    }

    public override void OnCreate(SQLiteDatabase? db)
    {
        if (db == null) return;

        db.ExecSQL(@"CREATE TABLE IF NOT EXISTS Students (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Phone TEXT DEFAULT '',
                        Name TEXT NOT NULL,
                        Aliases TEXT DEFAULT '',
                        LastSurahIndex INTEGER DEFAULT -1,
                        LastVerse INTEGER DEFAULT 0,
                        AddedDate TEXT DEFAULT '',
                        Category TEXT DEFAULT 'حفظ',
                        Notes TEXT DEFAULT '',
                        FreezeStart TEXT DEFAULT '',
                        FreezeEnd TEXT DEFAULT '',
                        UNIQUE(Phone, Name))");

        db.ExecSQL(@"CREATE TABLE IF NOT EXISTS DynamicFields (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        FieldKey TEXT UNIQUE,
                        SortOrder INTEGER DEFAULT 0)");

        db.ExecSQL(@"CREATE TABLE IF NOT EXISTS Attendance (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        StudentKey TEXT NOT NULL,
                        StudentPhone TEXT DEFAULT '',
                        StudentName TEXT NOT NULL,
                        Status TEXT NOT NULL,
                        RecordDate TEXT NOT NULL,
                        HijriDate TEXT DEFAULT '',
                        RecordTime TEXT DEFAULT '',
                        FieldsJson TEXT DEFAULT '{}',
                        RecitedVerses INTEGER DEFAULT 0,
                        UNIQUE(StudentKey, RecordDate))");

        db.ExecSQL(@"CREATE TABLE IF NOT EXISTS IgnoredMessages (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        Sender TEXT DEFAULT '',
                        MessageText TEXT NOT NULL,
                        ReceivedAt TEXT NOT NULL,
                        TimestampMs INTEGER DEFAULT 0,
                        ReviewReason TEXT DEFAULT '')");

        string[] defaultFields = {
            "الاسم", "اليوم", "التاريخ", "التلقين", "التسميع",
            "المراجعة الفردية", "المراجعة الجماعية", "التجويد", "شيخ الحلقة", "السبب"
        };

        for (int idx = 0; idx < defaultFields.Length; idx++)
        {
            var values = new ContentValues();
            values.Put("FieldKey", defaultFields[idx]);
            values.Put("SortOrder", idx + 1);
            db.InsertWithOnConflict("DynamicFields", null, values, Conflict.Ignore);
        }

        EnsureNewSchemaObjects(db);

        try
        {
            db.ExecSQL("CREATE INDEX IF NOT EXISTS idx_attendance_date ON Attendance(RecordDate)");
            db.ExecSQL("CREATE INDEX IF NOT EXISTS idx_attendance_key_date ON Attendance(StudentKey, RecordDate DESC)");
        }
        catch { }
    }

    public override void OnUpgrade(SQLiteDatabase? db, int oldVersion, int newVersion)
    {
        if (db == null) return;
        if (oldVersion < 4)
        {
            try
            {
                db.ExecSQL(@"CREATE TABLE IF NOT EXISTS Students_v4 (
                                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                                Phone TEXT DEFAULT '',
                                Name TEXT NOT NULL,
                                Aliases TEXT DEFAULT '',
                                LastSurahIndex INTEGER DEFAULT -1,
                                LastVerse INTEGER DEFAULT 0,
                                AddedDate TEXT DEFAULT '',
                                UNIQUE(Phone, Name))");

                try
                {
                    db.ExecSQL(@"INSERT OR IGNORE INTO Students_v4 (Phone, Name, LastSurahIndex, LastVerse)
                                 SELECT COALESCE(Phone,''), COALESCE(Name,''), COALESCE(LastSurahIndex,-1), 0 FROM Students");
                }
                catch
                {
                    db.ExecSQL(@"INSERT OR IGNORE INTO Students_v4 (Phone, Name)
                                 SELECT COALESCE(Phone,''), COALESCE(Name,'') FROM Students");
                }
                db.ExecSQL("DROP TABLE IF EXISTS Students");
                db.ExecSQL("ALTER TABLE Students_v4 RENAME TO Students");

                db.ExecSQL(@"CREATE TABLE IF NOT EXISTS Attendance_v4 (
                                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                                StudentKey TEXT NOT NULL,
                                StudentPhone TEXT DEFAULT '',
                                StudentName TEXT NOT NULL,
                                Status TEXT NOT NULL,
                                RecordDate TEXT NOT NULL,
                                HijriDate TEXT DEFAULT '',
                                RecordTime TEXT DEFAULT '',
                                FieldsJson TEXT DEFAULT '{}',
                                RecitedVerses INTEGER DEFAULT 0,
                                UNIQUE(StudentKey, RecordDate))");

                using (var c = db.RawQuery("SELECT StudentPhone, StudentName, Status, RecordDate, RecordTime, FieldsJson FROM Attendance", null))
                {
                    while (c != null && c.MoveToNext())
                    {
                        string sp = c.GetString(0) ?? "";
                        string sn = c.GetString(1) ?? "";
                        string st = c.GetString(2) ?? "حاضر";
                        string rd = c.GetString(3) ?? "";
                        string rt = c.GetString(4) ?? "";
                        string fj = c.GetString(5) ?? "{}";

                        var v = new ContentValues();
                        v.Put("StudentKey", MakeStudentKey(sp, sn));
                        v.Put("StudentPhone", sp);
                        v.Put("StudentName", sn);
                        v.Put("Status", st);
                        v.Put("RecordDate", rd);
                        v.Put("HijriDate", ArabicHelper.ToHijriFromIso(rd));
                        v.Put("RecordTime", rt);
                        v.Put("FieldsJson", fj);
                        v.Put("RecitedVerses", 0);
                        db.InsertWithOnConflict("Attendance_v4", null, v, Conflict.Replace);
                    }
                }
                db.ExecSQL("DROP TABLE IF EXISTS Attendance");
                db.ExecSQL("ALTER TABLE Attendance_v4 RENAME TO Attendance");
            }
            catch { OnCreate(db); }
        }

        if (oldVersion < 5)
        {
            try { db.ExecSQL("ALTER TABLE Attendance ADD COLUMN RecitedVerses INTEGER DEFAULT 0"); } catch { }
            db.ExecSQL(@"CREATE TABLE IF NOT EXISTS IgnoredMessages (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            Sender TEXT DEFAULT '',
                            MessageText TEXT NOT NULL,
                            ReceivedAt TEXT NOT NULL,
                            TimestampMs INTEGER DEFAULT 0,
                            ReviewReason TEXT DEFAULT '')");
        }

        if (oldVersion < 6)
        {
            try { db.ExecSQL("ALTER TABLE Students ADD COLUMN Aliases TEXT DEFAULT ''"); } catch { }
        }

        if (oldVersion < 7)
        {
            try { db.ExecSQL("ALTER TABLE IgnoredMessages ADD COLUMN ReviewReason TEXT DEFAULT ''"); } catch { }
            try { db.ExecSQL("DELETE FROM Students WHERE Name = 'طالب غير مسجل'"); } catch { }
            try { db.ExecSQL("DELETE FROM Attendance WHERE StudentName = 'طالب غير مسجل'"); } catch { }
        }

        if (oldVersion < 8)
        {
            try { db.ExecSQL("ALTER TABLE Students ADD COLUMN AddedDate TEXT DEFAULT ''"); } catch { }
        }

        if (oldVersion < 9)
        {
            try { db.ExecSQL("ALTER TABLE DynamicFields ADD COLUMN SortOrder INTEGER DEFAULT 0"); } catch { }
            try { db.ExecSQL("UPDATE DynamicFields SET SortOrder = Id WHERE SortOrder IS NULL OR SortOrder = 0"); } catch { }
        }

        if (oldVersion < 11)
        {
            EnsureNewSchemaObjects(db);
        }
    }

    public (bool Success, string Summary) MergeExternalDatabaseBytes(byte[] extData)
    {
        if (extData == null || extData.Length < 16 || Encoding.ASCII.GetString(extData, 0, 15) != "SQLite format 3")
            return (false, "الملف المختار ليس قاعدة بيانات SQLite صالحة.");

        string tempPath = Path.Combine(Path.GetTempPath(), $"merge_ext_{Guid.NewGuid():N}.db");
        SQLiteDatabase? extDb = null;

        try
        {
            File.WriteAllBytes(tempPath, extData);
            extDb = SQLiteDatabase.OpenDatabase(tempPath, null, DatabaseOpenFlags.OpenReadonly);
            if (extDb == null)
                return (false, "تعذر فتح قاعدة البيانات الخارجية للقراءة.");

            int addedFields = 0;
            int addedStudents = 0;
            int mergedStudents = 0;
            int mergedAttendance = 0;
            int addedIgnored = 0;

            var wDb = WritableDatabase!;
            wDb.BeginTransaction();
            BeginBatchCache();

            try
            {
                // 1. دمج الحقول الديناميكية
                try
                {
                    using var cFields = extDb.RawQuery("SELECT FieldKey FROM DynamicFields", null);
                    while (cFields != null && cFields.MoveToNext())
                    {
                        string fk = cFields.GetString(0) ?? "";
                        if (!string.IsNullOrWhiteSpace(fk) && AddDynamicField(fk))
                            addedFields++;
                    }
                }
                catch { }

                // 2. دمج الطلاب (مع دعم قواعد البيانات القديمة والجديدة بعمود AddedDate)
                var currentStudents = GetAllStudentsInternal();
                var extStudents = new List<StudentRecord>();
                bool hasAddedDateCol = false;
                try
                {
                    using var cInfo = extDb.RawQuery("PRAGMA table_info(Students)", null);
                    while (cInfo != null && cInfo.MoveToNext())
                    {
                        if (string.Equals(cInfo.GetString(1), "AddedDate", StringComparison.OrdinalIgnoreCase))
                            hasAddedDateCol = true;
                    }
                }
                catch { }

                try
                {
                    string stQuery = hasAddedDateCol
                        ? "SELECT Phone, Name, Aliases, LastSurahIndex, LastVerse, AddedDate FROM Students"
                        : "SELECT Phone, Name, Aliases, LastSurahIndex, LastVerse FROM Students";
                    using var cSt = extDb.RawQuery(stQuery, null);
                    while (cSt != null && cSt.MoveToNext())
                    {
                        extStudents.Add(new StudentRecord
                        {
                            Phone = cSt.GetString(0) ?? "",
                            Name = cSt.GetString(1) ?? "",
                            Aliases = cSt.IsNull(2) ? "" : (cSt.GetString(2) ?? ""),
                            LastSurahIndex = cSt.IsNull(3) ? -1 : cSt.GetInt(3),
                            LastVerse = cSt.IsNull(4) ? 0 : cSt.GetInt(4),
                            AddedDate = (hasAddedDateCol && !cSt.IsNull(5)) ? (cSt.GetString(5) ?? "") : ""
                        });
                    }
                }
                catch { }

                foreach (var es in extStudents)
                {
                    string cleanName = CleanPersonDisplayName(es.Name);
                    if (string.IsNullOrWhiteSpace(cleanName) || IsGroupTitleAsName(cleanName))
                        continue;

                    string comp = NormalizePersonCompact(cleanName);
                    var existing = currentStudents.FirstOrDefault(s =>
                        s.GetAllKnownNames().Any(kn => NormalizePersonCompact(kn) == comp));

                    if (existing == null)
                    {
                        var v = new ContentValues();
                        v.Put("Phone", ArabicHelper.CleanPhone(es.Phone));
                        v.Put("Name", cleanName);
                        v.Put("Aliases", es.Aliases ?? "");
                        v.Put("LastSurahIndex", es.LastSurahIndex);
                        v.Put("LastVerse", es.LastVerse);
                        v.Put("AddedDate", !string.IsNullOrWhiteSpace(es.AddedDate) ? es.AddedDate : DateTime.Now.ToString("yyyy-MM-dd"));
                        if (wDb.InsertWithOnConflict("Students", null, v, Conflict.Ignore) != -1)
                            addedStudents++;
                    }
                    else
                    {
                        mergedStudents++;
                        var upd = new ContentValues();
                        bool needsUpdate = false;
                        if (string.IsNullOrEmpty(existing.Phone) && !string.IsNullOrEmpty(es.Phone))
                        {
                            upd.Put("Phone", ArabicHelper.CleanPhone(es.Phone));
                            needsUpdate = true;
                        }
                        if (!string.IsNullOrWhiteSpace(es.AddedDate) &&
                            (string.IsNullOrWhiteSpace(existing.AddedDate) || string.CompareOrdinal(es.AddedDate, existing.AddedDate) < 0))
                        {
                            upd.Put("AddedDate", es.AddedDate);
                            needsUpdate = true;
                        }
                        if (needsUpdate)
                            wDb.Update("Students", upd, "Id = ?", new[] { existing.Id.ToString() });

                        foreach (var kn in es.GetAllKnownNames())
                            AddStudentAlias(existing.Id, kn);
                    }
                }

                currentStudents = GetAllStudentsInternal();

                // 3. دمج سجلات الحضور والإنجاز
                try
                {
                    using var cAtt = extDb.RawQuery(
                        "SELECT StudentPhone, StudentName, Status, RecordDate, HijriDate, RecordTime, FieldsJson, RecitedVerses FROM Attendance",
                        null);

                    while (cAtt != null && cAtt.MoveToNext())
                    {
                        string rawPhone = cAtt.GetString(0) ?? "";
                        string rawName = cAtt.GetString(1) ?? "";
                        string cleanName = CleanPersonDisplayName(rawName);
                        if (string.IsNullOrWhiteSpace(cleanName) || IsGroupTitleAsName(cleanName))
                            continue;

                        string status = cAtt.GetString(2) ?? "حاضر";
                        string recDate = cAtt.GetString(3) ?? "";
                        if (string.IsNullOrWhiteSpace(recDate)) continue;

                        string hijri = cAtt.IsNull(4) || string.IsNullOrEmpty(cAtt.GetString(4))
                            ? ArabicHelper.ToHijriFromIso(recDate)
                            : cAtt.GetString(4)!;
                        string recTime = cAtt.GetString(5) ?? "";
                        var extFields = JsonSerializer.Deserialize<Dictionary<string, string>>(cAtt.GetString(6) ?? "{}") ?? new();
                        int extVerses = cAtt.IsNull(7) ? 0 : cAtt.GetInt(7);

                        string comp = NormalizePersonCompact(cleanName);
                        var matchedStudent = currentStudents.FirstOrDefault(s =>
                            s.GetAllKnownNames().Any(kn => NormalizePersonCompact(kn) == comp));

                        string finalPhone = matchedStudent?.Phone ?? ArabicHelper.CleanPhone(rawPhone);
                        string finalName = matchedStudent?.Name ?? cleanName;
                        string finalKey = MakeStudentKey(finalPhone, finalName);

                        var existingDayMap = GetAttendanceByDate(recDate);
                        if (existingDayMap.TryGetValue(finalKey, out var curRec))
                        {
                            string mergedStatus = (curRec.Status != "حاضر" && status == "حاضر") ? "حاضر" : curRec.Status;
                            var mergedFields = new Dictionary<string, string>(curRec.Fields);
                            foreach (var kv in extFields)
                            {
                                if (!string.IsNullOrWhiteSpace(kv.Value) && kv.Value != "لم يُحدد" &&
                                    (!mergedFields.TryGetValue(kv.Key, out var cv) || string.IsNullOrWhiteSpace(cv) || cv == "لم يُحدد"))
                                {
                                    mergedFields[kv.Key] = kv.Value;
                                }
                            }
                            mergedFields["الاسم"] = finalName;
                            if (mergedStatus == "حاضر") mergedFields["السبب"] = "";

                            int mergedVerses = Math.Max(ComputeRecordVerses(curRec), extVerses);
                            string mHijri = !string.IsNullOrEmpty(curRec.HijriDate) ? curRec.HijriDate : hijri;
                            string mTime = !string.IsNullOrEmpty(curRec.RecordTime) ? curRec.RecordTime : recTime;

                            SaveAttendanceRow(finalKey, finalPhone, finalName, mergedStatus, recDate, mHijri, mTime, mergedFields, mergedVerses);
                        }
                        else
                        {
                            extFields["الاسم"] = finalName;
                            if (status == "حاضر") extFields["السبب"] = "";
                            SaveAttendanceRow(finalKey, finalPhone, finalName, status, recDate, hijri, recTime, extFields, extVerses);
                        }

                        mergedAttendance++;
                    }
                }
                catch { }

                // 4. دمج رسائل المراجعة غير المكررة
                try
                {
                    var existingIgnored = new HashSet<string>(
                        GetIgnoredMessages().Select(x => $"{x.ReceivedAt}|{ArabicHelper.NormalizeCompact(x.MessageText)}"));

                    using var cIg = extDb.RawQuery("SELECT Sender, MessageText, ReceivedAt, TimestampMs, ReviewReason FROM IgnoredMessages", null);
                    while (cIg != null && cIg.MoveToNext())
                    {
                        string snd = cIg.GetString(0) ?? "";
                        string txt = cIg.GetString(1) ?? "";
                        string rAt = cIg.GetString(2) ?? "";
                        long tsMs = cIg.IsNull(3) ? 0 : cIg.GetLong(3);
                        string rsn = cIg.IsNull(4) ? "" : (cIg.GetString(4) ?? "");

                        string sig = $"{rAt}|{ArabicHelper.NormalizeCompact(txt)}";
                        if (!string.IsNullOrWhiteSpace(txt) && existingIgnored.Add(sig))
                        {
                            var iv = new ContentValues();
                            iv.Put("Sender", snd);
                            iv.Put("MessageText", txt);
                            iv.Put("ReceivedAt", rAt);
                            iv.Put("TimestampMs", tsMs);
                            iv.Put("ReviewReason", rsn);
                            wDb.Insert("IgnoredMessages", null, iv);
                            addedIgnored++;
                        }
                    }
                    TrimIgnoredMessages();
                }
                catch { }

                wDb.SetTransactionSuccessful();
            }
            finally
            {
                EndBatchCache();
                wDb.EndTransaction();
            }

            foreach (var st in GetAllStudents())
            {
                try { RecalculateStudentProgress(st.StudentKey, st.Name); } catch { }
            }

            var sb = new StringBuilder();
            sb.AppendLine("✅ تم دمج قاعدة البيانات بنجاح:");
            sb.AppendLine($"• طلاب جدد مضافون: {addedStudents} | طلاب مدموجون: {mergedStudents}");
            sb.AppendLine($"• سجلات حضور/إنجاز مدموجة: {mergedAttendance}");
            if (addedFields > 0) sb.AppendLine($"• حقول جديدة مضافة: {addedFields}");
            if (addedIgnored > 0) sb.AppendLine($"• رسائل مراجعة مضافة: {addedIgnored}");

            return (true, sb.ToString().TrimEnd());
        }
        catch (Exception ex)
        {
            return (false, $"حدث خطأ أثناء الدمج: {ex.Message}");
        }
        finally
        {
            try { extDb?.Close(); } catch { }
            try { extDb?.Dispose(); } catch { }
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    public void AddIgnoredMessage(string sender, string text, DateTime ts, string reviewReason = "")
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string cleanSender = CleanPersonDisplayName(sender);
        string cleanText = text.Trim();
        string normCompact = ArabicHelper.NormalizeCompact(cleanText);
        long tsMs = new DateTimeOffset(ts).ToUnixTimeMilliseconds();

        var db = WritableDatabase!;
        try
        {
            using var c = db.RawQuery(
                "SELECT Id, Sender, MessageText, TimestampMs FROM IgnoredMessages ORDER BY Id DESC LIMIT 25",
                null);
            while (c != null && c.MoveToNext())
            {
                string prevSender = c.GetString(1) ?? "";
                string prevText = c.GetString(2) ?? "";
                long prevMs = c.IsNull(3) ? 0L : c.GetLong(3);
                if (Math.Abs(tsMs - prevMs) <= 15 * 60 * 1000L &&
                    NormalizePersonCompact(prevSender) == NormalizePersonCompact(cleanSender) &&
                    ArabicHelper.NormalizeCompact(prevText) == normCompact)
                {
                    return;
                }
            }
        }
        catch { }

        var v = new ContentValues();
        v.Put("Sender", cleanSender);
        v.Put("MessageText", cleanText);
        v.Put("ReceivedAt", ts.ToString("yyyy-MM-dd HH:mm"));
        v.Put("TimestampMs", tsMs);
        v.Put("ReviewReason", reviewReason ?? "");
        db.Insert("IgnoredMessages", null, v);
        if (_batchStudentsCache == null)
            TrimIgnoredMessages();
    }

    public void TrimIgnoredMessages()
    {
        WritableDatabase!.ExecSQL(
            $"DELETE FROM IgnoredMessages WHERE Id NOT IN (SELECT Id FROM IgnoredMessages ORDER BY Id DESC LIMIT {MaxReviewQueueItems})");
    }

    public List<IgnoredMessageRecord> GetIgnoredMessages()
    {
        var list = new List<IgnoredMessageRecord>();
        var db = ReadableDatabase!;
        using var c = db.RawQuery("SELECT Id, Sender, MessageText, ReceivedAt, TimestampMs, ReviewReason FROM IgnoredMessages ORDER BY Id DESC", null);
        while (c != null && c.MoveToNext())
        {
            list.Add(new IgnoredMessageRecord
            {
                Id = c.GetInt(0),
                Sender = c.GetString(1) ?? "",
                MessageText = c.GetString(2) ?? "",
                ReceivedAt = c.GetString(3) ?? "",
                TimestampMs = c.GetLong(4),
                ReviewReason = c.IsNull(5) ? "" : (c.GetString(5) ?? "")
            });
        }
        return list;
    }

    public static string GetReviewCategory(string? reason)
    {
        string r = (reason ?? "").Trim();
        if (string.IsNullOrEmpty(r)) return "بدون سبب محدد";
        if (r.Contains("نطاق آيات غير مكتمل")) return "⚠️ نطاق آيات غير مكتمل";
        if (r.Contains("نص غير معروف")) return "⚠️ نص غير معروف في الأقسام القرآنية";
        if (r.Contains("تعارض اليوم")) return "⚠️ تعارض اليوم مع التاريخ";
        if (r.Contains("اختلاف الاسم")) return "⚠️ اختلاف اسم البطاقة عن المرسل";
        if (r.Contains("خانة التجويد")) return "⚠️ سور أو (سورت) داخل خانة التجويد";
        if (r.Contains("بطاقة ليومين")) return "⚠️ بطاقة ليومين بسورة واحدة";
        if (r.Contains("قسم إجباري ناقص")) return "⚠️ قسم إجباري ناقص";
        if (r.Contains("أقدم من 3 أيام")) return "⚠️ تاريخ بطاقة قديم (> 3 أيام)";
        if (r.Contains("قفزة كبيرة")) return "⚠️ قفزة كبيرة بين السور";
        if (r.Contains("بدون اسم طالب")) return "⚠️ بطاقة بدون اسم طالب";
        if (r.Contains("صيغة رسالة غير مطابقة")) return "❓ صيغة رسالة غير مطابقة";
        return r;
    }

    public List<(string Category, int Count)> GetIgnoredMessageCategoriesWithCounts()
    {
        return GetIgnoredMessages()
            .GroupBy(m => GetReviewCategory(m.ReviewReason))
            .Select(g => (Category: g.Key, Count: g.Count()))
            .OrderByDescending(x => x.Count)
            .ToList();
    }

    public int DeleteIgnoredMessagesByCategory(string category)
    {
        var ids = GetIgnoredMessages()
            .Where(m => GetReviewCategory(m.ReviewReason) == category)
            .Select(m => m.Id)
            .ToList();
        int deleted = 0;
        var wDb = WritableDatabase!;
        wDb.BeginTransaction();
        try
        {
            foreach (int id in ids)
                deleted += wDb.Delete("IgnoredMessages", "Id = ?", new[] { id.ToString() });
            wDb.SetTransactionSuccessful();
        }
        finally
        {
            wDb.EndTransaction();
        }
        return deleted;
    }

    public List<(string Reason, int Count)> GetIgnoredMessageReasonsWithCounts()
    {
        var list = new List<(string, int)>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT COALESCE(NULLIF(TRIM(ReviewReason), ''), 'بدون سبب محدد') AS R, COUNT(*) AS C FROM IgnoredMessages GROUP BY R ORDER BY C DESC",
            null);
        while (c != null && c.MoveToNext())
            list.Add((c.GetString(0) ?? "", c.GetInt(1)));
        return list;
    }

    public int DeleteIgnoredMessagesByReason(string reason)
    {
        if (reason == "بدون سبب محدد")
            return WritableDatabase!.Delete("IgnoredMessages", "ReviewReason IS NULL OR TRIM(ReviewReason) = ''", null);
        return WritableDatabase!.Delete("IgnoredMessages", "TRIM(ReviewReason) = ?", new[] { reason.Trim() });
    }

    public void UpdateIgnoredMessage(int id, string newSender, string newText)
    {
        var values = new ContentValues();
        values.Put("Sender", newSender);
        values.Put("MessageText", newText);
        WritableDatabase!.Update("IgnoredMessages", values, "Id = ?", new[] { id.ToString() });
    }

    public int GetIgnoredMessagesCount()
    {
        var db = ReadableDatabase!;
        using var c = db.RawQuery("SELECT COUNT(*) FROM IgnoredMessages", null);
        return (c != null && c.MoveToFirst()) ? c.GetInt(0) : 0;
    }

    public void DeleteIgnoredMessage(int id)
    {
        WritableDatabase!.Delete("IgnoredMessages", "Id = ?", new[] { id.ToString() });
    }

    public void ClearIgnoredMessages()
    {
        WritableDatabase!.Delete("IgnoredMessages", null, null);
    }

    public static bool AreSimilarStudentNames(string? nameA, string? nameB)
    {
        string normA = NormalizePersonName(nameA);
        string normB = NormalizePersonName(nameB);
        if (string.IsNullOrEmpty(normA) || string.IsNullOrEmpty(normB)) return false;

        string compA = normA.Replace(" ", "");
        string compB = normB.Replace(" ", "");
        if (compA == compB) return true;

        var wordsA = normA.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var wordsB = normB.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (wordsA.Length == 0 || wordsB.Length == 0) return false;

        // يشترط تطابق الاسم الأول (أو فرق حرف واحد للأسماء >= 4 حروف)
        bool firstMatches = wordsA[0] == wordsB[0] ||
                            (wordsA[0].Length >= 4 && wordsB[0].Length >= 4 && ArabicHelper.Levenshtein(wordsA[0], wordsB[0]) <= 1);
        if (!firstMatches) return false;

        // تشابه إملائي بحرف واحد على كامل الاسم (مثل: علي حسين ازين / علي حسين زين)
        if (wordsA.Length >= 2 && wordsB.Length >= 2 && Math.Min(compA.Length, compB.Length) >= 7 &&
            ArabicHelper.Levenshtein(compA, compB) <= 1)
            return true;

        // تطابق الاسم المختصر داخل الكامل بالترتيب (أنس حيدر محفل داخل أنس حيدر أحمد حسن محفل، لؤي الروحاني داخل لؤي كمال محمد الروحاني، بندر مكين أنس داخل بندر مكين أنس الاهدل)
        var shorter = wordsA.Length <= wordsB.Length ? wordsA : wordsB;
        var longer = wordsA.Length <= wordsB.Length ? wordsB : wordsA;
        if (shorter.Length < 2) return false;

        int j = 0;
        for (int i = 0; i < shorter.Length; i++)
        {
            bool foundWord = false;
            while (j < longer.Length)
            {
                string sw = shorter[i];
                string lw = longer[j];
                j++;
                if (sw == lw || (sw.Length >= 4 && lw.Length >= 4 && ArabicHelper.Levenshtein(sw, lw) <= 1))
                {
                    foundWord = true;
                    break;
                }
            }
            if (!foundWord) return false;
        }

        // إذا كان القصير كلمتين فقط، يشترط أن يتطابق اللقب الأخير أيضاً (لتفادي دمج اسمين ثنائيين مختلفين العائلة)
        if (shorter.Length == 2)
        {
            string sLast = shorter[^1];
            string lLast = longer[^1];
            bool lastMatches = sLast == lLast ||
                               (sLast.Length >= 4 && lLast.Length >= 4 && ArabicHelper.Levenshtein(sLast, lLast) <= 1);
            return lastMatches;
        }

        // إذا كان القصير 3 كلمات فأكثر وكلها موجودة بالترتيب داخل الاسم الأطول
        return true;
    }

    public bool AddStudent(string phone, string name, string category = "حفظ")
    {
        string cleanName = CleanPersonDisplayName(name);
        string cleanPhone = ArabicHelper.CleanPhone(phone);
        if (string.IsNullOrWhiteSpace(cleanName) || IsGroupTitleAsName(cleanName)) return false;

        string targetComp = NormalizePersonCompact(cleanName);
        string cleanLast9 = ArabicHelper.Last9Digits(cleanPhone);
        var allStudents = GetAllStudents();

        // 1. تطابق حرفي كامل
        var existing = allStudents.FirstOrDefault(s =>
            s.GetAllKnownNames().Any(kn => NormalizePersonCompact(kn) == targetComp));

        // 2. تطابق ذكي (نفس الرقم + نفس الاسم الأول، أو تداخل/تشابه إملائي بدون تعارض رقم)
        if (existing == null)
        {
            var newWords = NormalizePersonName(cleanName).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            existing = allStudents.FirstOrDefault(s =>
            {
                string sLast9 = ArabicHelper.Last9Digits(s.Phone);
                bool samePhone = cleanLast9.Length >= 7 && sLast9.Length >= 7 && cleanLast9 == sLast9;
                bool conflictingPhone = cleanLast9.Length >= 7 && sLast9.Length >= 7 && cleanLast9 != sLast9;
                if (conflictingPhone) return false;

                if (samePhone && newWords.Length > 0)
                {
                    bool firstMatch = s.GetAllKnownNames().Any(kn =>
                    {
                        var sw = NormalizePersonName(kn).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        return sw.Length > 0 && (sw[0] == newWords[0] ||
                            (sw[0].Length >= 4 && newWords[0].Length >= 4 && ArabicHelper.Levenshtein(sw[0], newWords[0]) <= 1));
                    });
                    if (firstMatch) return true;
                }

                return s.GetAllKnownNames().Any(kn => AreSimilarStudentNames(kn, cleanName));
            });
        }

        if (existing != null)
        {
            if (string.IsNullOrEmpty(existing.Phone) && !string.IsNullOrEmpty(cleanPhone))
                UpdateStudent(existing.Id, existing.Phone, existing.Name, cleanPhone, existing.Name);
            AddStudentAlias(existing.Id, cleanName);
            return true;
        }

        var db = WritableDatabase!;
        var values = new ContentValues();
        values.Put("Phone", cleanPhone);
        values.Put("Name", cleanName);
        values.Put("Aliases", "");
        values.Put("AddedDate", DateTime.Now.ToString("yyyy-MM-dd"));
        values.Put("Category", string.IsNullOrWhiteSpace(category) ? "حفظ" : category.Trim());
        values.Put("Notes", "");
        values.Put("FreezeStart", "");
        values.Put("FreezeEnd", "");
        bool inserted = db.InsertWithOnConflict("Students", null, values, Conflict.Ignore) != -1;
        if (inserted && _batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
        return inserted;
    }

    public void UpdateStudentAddedDate(int studentId, string isoDate)
    {
        if (studentId <= 0) return;
        var v = new ContentValues();
        v.Put("AddedDate", (isoDate ?? "").Trim());
        WritableDatabase!.Update("Students", v, "Id = ?", new[] { studentId.ToString() });
        if (_batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
    }

    public int SetAddedDateForAllStudents(string isoDate, bool onlyEmpty)
    {
        string clean = (isoDate ?? "").Trim();
        var v = new ContentValues();
        v.Put("AddedDate", clean);
        int affected = onlyEmpty
            ? WritableDatabase!.Update("Students", v, "AddedDate IS NULL OR TRIM(AddedDate) = ''", null)
            : WritableDatabase!.Update("Students", v, null, null);
        if (_batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
        return affected;
    }

    public List<DuplicateStudentGroup> FindPotentialDuplicateGroups()
    {
        var students = GetAllStudents();
        int n = students.Count;
        var groups = new List<DuplicateStudentGroup>();
        if (n < 2) return groups;

        int[] parent = Enumerable.Range(0, n).ToArray();
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        void Union(int a, int b) { int ra = Find(a), rb = Find(b); if (ra != rb) parent[rb] = ra; }

        var reasonsByRoot = new Dictionary<int, string>();

        for (int i = 0; i < n; i++)
        {
            string pI = ArabicHelper.Last9Digits(students[i].Phone);
            var wI = NormalizePersonName(students[i].Name).Split(' ', StringSplitOptions.RemoveEmptyEntries);

            for (int j = i + 1; j < n; j++)
            {
                string pJ = ArabicHelper.Last9Digits(students[j].Phone);
                bool samePhone = pI.Length >= 7 && pJ.Length >= 7 && pI == pJ;
                bool conflictingPhone = pI.Length >= 7 && pJ.Length >= 7 && pI != pJ;
                if (conflictingPhone) continue;

                string reason = "";
                if (samePhone && wI.Length > 0)
                {
                    var wJ = NormalizePersonName(students[j].Name).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (wJ.Length > 0 && (wI[0] == wJ[0] ||
                        (wI[0].Length >= 4 && wJ[0].Length >= 4 && ArabicHelper.Levenshtein(wI[0], wJ[0]) <= 1)))
                    {
                        reason = "نفس رقم الهاتف وتشابه الاسم";
                    }
                }

                if (string.IsNullOrEmpty(reason) &&
                    students[i].GetAllKnownNames().Any(a => students[j].GetAllKnownNames().Any(b => AreSimilarStudentNames(a, b))))
                {
                    reason = "تداخل أو تشابه إملائي في الاسم";
                }

                if (!string.IsNullOrEmpty(reason))
                {
                    Union(i, j);
                    int r = Find(i);
                    if (!reasonsByRoot.ContainsKey(r)) reasonsByRoot[r] = reason;
                }
            }
        }

        var buckets = new Dictionary<int, List<StudentRecord>>();
        for (int i = 0; i < n; i++)
        {
            int r = Find(i);
            if (!buckets.TryGetValue(r, out var list))
            {
                list = new List<StudentRecord>();
                buckets[r] = list;
            }
            list.Add(students[i]);
        }

        foreach (var kv in buckets)
        {
            if (kv.Value.Count < 2) continue;
            // اقتراح الاسم الأطول والأكمل (مع تفضيل من لديه رقم هاتف) كملف رئيسي
            var primary = kv.Value
                .OrderByDescending(s => !string.IsNullOrEmpty(s.Phone) ? 1 : 0)
                .ThenByDescending(s => s.Name.Length)
                .First();

            groups.Add(new DuplicateStudentGroup
            {
                SuggestedPrimary = primary,
                Members = kv.Value,
                MatchReason = reasonsByRoot.TryGetValue(kv.Key, out var mr) ? mr : "تشابه في الاسم"
            });
        }

        return groups.OrderBy(g => g.SuggestedPrimary.Name).ToList();
    }

    public void AddStudentAlias(int studentId, string aliasName)
    {
        string cleanAlias = CleanPersonDisplayName(aliasName);
        if (studentId <= 0 || string.IsNullOrWhiteSpace(cleanAlias) || IsGroupTitleAsName(cleanAlias)) return;

        var student = GetAllStudents().FirstOrDefault(s => s.Id == studentId);
        if (student == null) return;

        string aliasComp = NormalizePersonCompact(cleanAlias);
        if (student.GetAllKnownNames().Any(kn => NormalizePersonCompact(kn) == aliasComp))
            return;

        var list = student.Aliases.Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
        list.Add(cleanAlias);
        string updatedAliases = string.Join("|", list);

        var v = new ContentValues();
        v.Put("Aliases", updatedAliases);
        WritableDatabase!.Update("Students", v, "Id = ?", new[] { studentId.ToString() });
        if (_batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
    }

    public void UpdateStudent(int id, string oldPhone, string oldName, string newPhone, string newName)
    {
        string cleanNewPhone = ArabicHelper.CleanPhone(newPhone);
        string cleanNewName = CleanPersonDisplayName(newName);
        if (string.IsNullOrWhiteSpace(cleanNewName) || IsGroupTitleAsName(cleanNewName)) return;

        string oldKey = MakeStudentKey(oldPhone, oldName);
        string newKey = MakeStudentKey(cleanNewPhone, cleanNewName);

        var db = WritableDatabase!;
        var v = new ContentValues();
        v.Put("Phone", cleanNewPhone);
        v.Put("Name", cleanNewName);
        db.Update("Students", v, "Id = ?", new[] { id.ToString() });

        var av = new ContentValues();
        av.Put("StudentKey", newKey);
        av.Put("StudentPhone", cleanNewPhone);
        av.Put("StudentName", cleanNewName);
        db.UpdateWithOnConflict("Attendance", av, "StudentKey = ?", new[] { oldKey }, Conflict.Replace);

        var ev = new ContentValues();
        ev.Put("StudentKey", newKey);
        ev.Put("StudentName", cleanNewName);
        db.Update("Exams", ev, "StudentKey = ?", new[] { oldKey });

        if (NormalizePersonCompact(oldName) != NormalizePersonCompact(cleanNewName))
            AddStudentAlias(id, oldName);

        if (_batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
    }

    public void MergeStudents(StudentRecord source, StudentRecord target)
    {
        if (source.Id == target.Id) return;

        string srcKey = source.StudentKey;
        string tgtKey = target.StudentKey;
        string finalPhone = !string.IsNullOrEmpty(target.Phone) ? target.Phone : source.Phone;
        string newTgtKey = MakeStudentKey(finalPhone, target.Name);

        string mergedAddedDate = target.AddedDate;
        if (!string.IsNullOrWhiteSpace(source.AddedDate) &&
            (string.IsNullOrWhiteSpace(mergedAddedDate) || string.CompareOrdinal(source.AddedDate, mergedAddedDate) < 0))
        {
            mergedAddedDate = source.AddedDate;
        }

        var knownComp = new HashSet<string> { NormalizePersonCompact(target.Name) };
        var aliasList = new List<string>();
        foreach (var a in target.Aliases.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            string clean = CleanPersonDisplayName(a);
            string comp = NormalizePersonCompact(clean);
            if (!string.IsNullOrWhiteSpace(clean) && knownComp.Add(comp))
                aliasList.Add(clean);
        }
        foreach (var a in source.GetAllKnownNames())
        {
            string clean = CleanPersonDisplayName(a);
            string comp = NormalizePersonCompact(clean);
            if (!string.IsNullOrWhiteSpace(clean) && knownComp.Add(comp))
                aliasList.Add(clean);
        }
        string mergedAliases = string.Join("|", aliasList);

        var srcHistory = GetStudentAttendanceHistory(srcKey, 5000);
        var tgtHistory = GetStudentAttendanceHistory(tgtKey, 5000);
        var tgtHistoryByDate = new Dictionary<string, AttendanceRecord>();
        foreach (var r in tgtHistory)
            tgtHistoryByDate[r.RecordDate] = r;

        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            var stVals = new ContentValues();
            stVals.Put("Phone", finalPhone);
            stVals.Put("Aliases", mergedAliases);
            stVals.Put("AddedDate", mergedAddedDate ?? "");
            if (target.LastSurahIndex < 0 && source.LastSurahIndex >= 0)
            {
                stVals.Put("LastSurahIndex", source.LastSurahIndex);
                stVals.Put("LastVerse", source.LastVerse);
            }
            db.Update("Students", stVals, "Id = ?", new[] { target.Id.ToString() });

            if (newTgtKey != tgtKey)
            {
                var tgtAttVals = new ContentValues();
                tgtAttVals.Put("StudentKey", newTgtKey);
                tgtAttVals.Put("StudentPhone", finalPhone);
                tgtAttVals.Put("StudentName", target.Name);
                db.UpdateWithOnConflict("Attendance", tgtAttVals, "StudentKey = ?", new[] { tgtKey }, Conflict.Replace);
            }

            foreach (var sr in srcHistory)
            {
                string finalStatus;
                string finalHijri;
                string finalTime;
                Dictionary<string, string> finalFields;
                int finalVerses;

                if (tgtHistoryByDate.TryGetValue(sr.RecordDate, out var tr))
                {
                    finalStatus = (tr.Status != "حاضر" && sr.Status == "حاضر") ? "حاضر" : tr.Status;
                    finalHijri = !string.IsNullOrEmpty(tr.HijriDate) ? tr.HijriDate : sr.HijriDate;
                    finalTime = !string.IsNullOrEmpty(tr.RecordTime) ? tr.RecordTime : sr.RecordTime;
                    finalFields = new Dictionary<string, string>(tr.Fields);

                    foreach (var kv in sr.Fields)
                    {
                        if (!string.IsNullOrWhiteSpace(kv.Value) && kv.Value != "لم يُحدد" &&
                            (!finalFields.TryGetValue(kv.Key, out var tv) || string.IsNullOrWhiteSpace(tv) || tv == "لم يُحدد"))
                        {
                            finalFields[kv.Key] = kv.Value;
                        }
                    }
                    finalVerses = Math.Max(ComputeRecordVerses(tr), ComputeRecordVerses(sr));
                }
                else
                {
                    finalStatus = sr.Status;
                    finalHijri = sr.HijriDate;
                    finalTime = sr.RecordTime;
                    finalFields = new Dictionary<string, string>(sr.Fields);
                    finalVerses = ComputeRecordVerses(sr);
                }

                finalFields["الاسم"] = target.Name;
                if (finalStatus == "حاضر") finalFields["السبب"] = "";

                var rowVals = new ContentValues();
                rowVals.Put("StudentKey", newTgtKey);
                rowVals.Put("StudentPhone", finalPhone);
                rowVals.Put("StudentName", target.Name);
                rowVals.Put("Status", finalStatus);
                rowVals.Put("RecordDate", sr.RecordDate);
                rowVals.Put("HijriDate", finalHijri);
                rowVals.Put("RecordTime", finalTime);
                rowVals.Put("FieldsJson", JsonSerializer.Serialize(finalFields));
                rowVals.Put("RecitedVerses", finalVerses);

                db.InsertWithOnConflict("Attendance", null, rowVals, Conflict.Replace);
            }

            if (srcKey != newTgtKey)
                db.Delete("Attendance", "StudentKey = ?", new[] { srcKey });

            var exMove = new ContentValues();
            exMove.Put("StudentId", target.Id);
            exMove.Put("StudentKey", newTgtKey);
            exMove.Put("StudentName", target.Name);
            db.Update("Exams", exMove, "StudentKey = ? OR StudentKey = ?", new[] { srcKey, tgtKey });

            db.Delete("Students", "Id = ?", new[] { source.Id.ToString() });
            db.SetTransactionSuccessful();
        }
        finally
        {
            db.EndTransaction();
        }
        RecalculateStudentProgress(newTgtKey, target.Name);
    }

    public void UpdateStudentProgress(int studentId, int surahIdx, int lastVerse)
    {
        if (studentId <= 0 || surahIdx < 0) return;
        var v = new ContentValues();
        v.Put("LastSurahIndex", surahIdx);
        v.Put("LastVerse", lastVerse);
        WritableDatabase!.Update("Students", v, "Id = ?", new[] { studentId.ToString() });
    }

    public (int PrevSurahIdx, int PrevLastVerse, int InferredDirection, HashSet<int> RecitedSurahs)
        GetStudentRecitationHistoryInfo(string studentKey, string studentName, string beforeDateIso)
    {
        string targetComp = NormalizePersonCompact(studentName);

        // مسار سريع جداً في الذاكرة أثناء الاستيراد الجماعي (استعلام مفهرس واحد فقط لكل طالب ثم O(1) لبقية بطاقاته)
        if (_batchHistoryCache != null && !string.IsNullOrEmpty(targetComp))
        {
            if (_batchHistoryCache.TryGetValue(targetComp, out var cached))
                return (cached.LastSurahIdx, cached.LastVerse, cached.InferDirection(), cached.RecitedSurahs);

            var seeded = new BatchStudentHistory();
            int sPrev = -1, sVerse = 0;
            var sRecited = new HashSet<int>();
            var sRecent = new List<int>();
            using (var cSeed = ReadableDatabase!.RawQuery(
                "SELECT FieldsJson FROM Attendance WHERE StudentKey = ? AND Status = 'حاضر' AND RecordDate < ? ORDER BY RecordDate DESC, Id DESC LIMIT 20",
                new[] { studentKey, beforeDateIso }))
            {
                while (cSeed != null && cSeed.MoveToNext())
                    AccumulateHistoryRow(cSeed.GetString(0), ref sPrev, ref sVerse, sRecited, sRecent);
            }
            seeded.LastSurahIdx = sPrev;
            seeded.LastVerse = sVerse;
            foreach (var sr in sRecited) seeded.RecitedSurahs.Add(sr);
            for (int i = sRecent.Count - 1; i >= 0; i--)
                seeded.RecentDistinctSurahs.Add(sRecent[i]);

            _batchHistoryCache[targetComp] = seeded;
            return (seeded.LastSurahIdx, seeded.LastVerse, seeded.InferDirection(), seeded.RecitedSurahs);
        }

        int prevSurah = -1;
        int prevVerse = 0;
        var recitedSurahs = new HashSet<int>();
        var recentDistinctSurahs = new List<int>(); // من الأحدث إلى الأقدم

        // استعلام مفهرس مباشرة على StudentKey أولاً (أسرع بعشرات الأضعاف من المسح الكامل)
        using (var c = ReadableDatabase!.RawQuery(
            "SELECT FieldsJson FROM Attendance WHERE StudentKey = ? AND Status = 'حاضر' AND RecordDate < ? ORDER BY RecordDate DESC, Id DESC LIMIT 35",
            new[] { studentKey, beforeDateIso }))
        {
            while (c != null && c.MoveToNext())
                AccumulateHistoryRow(c.GetString(0), ref prevSurah, ref prevVerse, recitedSurahs, recentDistinctSurahs);
        }

        // احتياطي عند اختلاف StudentKey (مثلاً تغيّر رقم الهاتف)
        if (prevSurah < 0 && !string.IsNullOrEmpty(targetComp))
        {
            using var c2 = ReadableDatabase!.RawQuery(
                "SELECT StudentName, FieldsJson FROM Attendance WHERE Status = 'حاضر' AND RecordDate < ? ORDER BY RecordDate DESC, Id DESC LIMIT 60",
                new[] { beforeDateIso });
            while (c2 != null && c2.MoveToNext())
            {
                if (NormalizePersonCompact(c2.GetString(0) ?? "") != targetComp) continue;
                AccumulateHistoryRow(c2.GetString(1), ref prevSurah, ref prevVerse, recitedSurahs, recentDistinctSurahs);
                if (recentDistinctSurahs.Count >= 6) break;
            }
        }

        // استنتاج اتجاه الحفظ من آخر 4 سور متتالية مختلفة (+1: من البقرة إلى الناس | -1: من الناس إلى البقرة)
        int upVotes = 0, downVotes = 0;
        int checkCount = Math.Min(recentDistinctSurahs.Count - 1, 4);
        for (int i = 0; i < checkCount; i++)
        {
            int newer = recentDistinctSurahs[i];
            int older = recentDistinctSurahs[i + 1];
            int d = newer - older;
            if (d > 0 && d <= 5) upVotes++;
            else if (d < 0 && d >= -5) downVotes++;
        }

        int direction = upVotes > downVotes ? 1 : (downVotes > upVotes ? -1 : 0);
        return (prevSurah, prevVerse, direction, recitedSurahs);
    }

    private static void AccumulateHistoryRow(
        string? fieldsJson,
        ref int prevSurah,
        ref int prevVerse,
        HashSet<int> recitedSurahs,
        List<int> recentDistinctSurahs)
    {
        if (string.IsNullOrWhiteSpace(fieldsJson)) return;
        Dictionary<string, string>? fields;
        try { fields = JsonSerializer.Deserialize<Dictionary<string, string>>(fieldsJson); }
        catch { return; }

        if (fields != null && fields.TryGetValue("التسميع", out var tas) && !string.IsNullOrWhiteSpace(tas) && tas != "لم يُحدد")
        {
            var segs = QuranParser.ExtractVerseSegments(tas);
            if (segs.Count > 0)
            {
                var lastSeg = segs[^1];
                if (prevSurah < 0)
                {
                    prevSurah = lastSeg.SurahIndex;
                    prevVerse = lastSeg.EndVerse;
                }
                foreach (var sg in segs)
                    recitedSurahs.Add(sg.SurahIndex);
                if (recentDistinctSurahs.Count == 0 || recentDistinctSurahs[^1] != lastSeg.SurahIndex)
                    recentDistinctSurahs.Add(lastSeg.SurahIndex);
            }
            else
            {
                var parsed = QuranParser.ParseQuranEntry(tas, -1, 0, 0, false);
                if (parsed.LastSurahIndex >= 0)
                {
                    if (prevSurah < 0)
                    {
                        prevSurah = parsed.LastSurahIndex;
                        prevVerse = parsed.LastVerse;
                    }
                    recitedSurahs.Add(parsed.LastSurahIndex);
                    if (recentDistinctSurahs.Count == 0 || recentDistinctSurahs[^1] != parsed.LastSurahIndex)
                        recentDistinctSurahs.Add(parsed.LastSurahIndex);
                }
            }
        }
    }

    private void UpdateBatchHistory(string studentName, int detSurah, int detVerse, string cleanTasmee)
    {
        if (_batchHistoryCache == null || detSurah < 0) return;
        string comp = NormalizePersonCompact(studentName);
        if (string.IsNullOrEmpty(comp)) return;

        if (!_batchHistoryCache.TryGetValue(comp, out var h))
        {
            h = new BatchStudentHistory();
            _batchHistoryCache[comp] = h;
        }

        h.LastSurahIdx = detSurah;
        h.LastVerse = detVerse;
        h.RecitedSurahs.Add(detSurah);
        if (h.RecentDistinctSurahs.Count == 0 || h.RecentDistinctSurahs[^1] != detSurah)
            h.RecentDistinctSurahs.Add(detSurah);

        if (!string.IsNullOrWhiteSpace(cleanTasmee) && (cleanTasmee.Contains('+') || cleanTasmee.Contains("إلى") || cleanTasmee.Contains("الى")))
        {
            foreach (var sg in QuranParser.ExtractVerseSegments(cleanTasmee, detSurah, detVerse))
                h.RecitedSurahs.Add(sg.SurahIndex);
        }
    }

    public (int SurahIdx, int LastVerse) GetLastRecitationBeforeDate(string studentKey, string studentName, string beforeDateIso)
    {
        // يتوقف فوراً عند أول سجل تسميع صالح بدلاً من فحص عشرات السجلات
        using (var c = ReadableDatabase!.RawQuery(
            "SELECT FieldsJson FROM Attendance WHERE StudentKey = ? AND Status = 'حاضر' AND RecordDate < ? ORDER BY RecordDate DESC, Id DESC LIMIT 20",
            new[] { studentKey, beforeDateIso }))
        {
            while (c != null && c.MoveToNext())
            {
                var found = TryExtractLastFromJson(c.GetString(0));
                if (found.SurahIdx >= 0) return found;
            }
        }

        string targetComp = NormalizePersonCompact(studentName);
        if (!string.IsNullOrEmpty(targetComp))
        {
            using var c2 = ReadableDatabase!.RawQuery(
                "SELECT StudentName, FieldsJson FROM Attendance WHERE Status = 'حاضر' AND RecordDate < ? ORDER BY RecordDate DESC, Id DESC LIMIT 40",
                new[] { beforeDateIso });
            while (c2 != null && c2.MoveToNext())
            {
                if (NormalizePersonCompact(c2.GetString(0) ?? "") != targetComp) continue;
                var found = TryExtractLastFromJson(c2.GetString(1));
                if (found.SurahIdx >= 0) return found;
            }
        }

        return (-1, 0);
    }

    private static (int SurahIdx, int LastVerse) TryExtractLastFromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return (-1, 0);
        try
        {
            var fields = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (fields != null && fields.TryGetValue("التسميع", out var tas) && !string.IsNullOrWhiteSpace(tas) && tas != "لم يُحدد")
            {
                var parsed = QuranParser.ParseQuranEntry(tas, -1, 0, 0, false);
                if (parsed.LastSurahIndex >= 0)
                    return (parsed.LastSurahIndex, parsed.LastVerse);
            }
        }
        catch { }
        return (-1, 0);
    }

    public void RecalculateStudentProgress(string studentKey, string studentName)
    {
        var latest = GetLastRecitationBeforeDate(studentKey, studentName, "9999-12-31");
        string targetComp = NormalizePersonCompact(studentName);
        var student = GetAllStudents().FirstOrDefault(s =>
            s.StudentKey == studentKey || NormalizePersonCompact(s.Name) == targetComp);

        if (student != null)
        {
            var v = new ContentValues();
            v.Put("LastSurahIndex", latest.SurahIdx);
            v.Put("LastVerse", latest.LastVerse);
            WritableDatabase!.Update("Students", v, "Id = ?", new[] { student.Id.ToString() });
        }
    }

    public int ReformatAllAttendanceRecords(Context ctx)
    {
        var prefs = ctx.GetSharedPreferences("HalaqaPrefs", FileCreationMode.Private);
        ArabicHelper.SyncHijriOffset(prefs);
        int formatStyle = GetRecitationFormatStyle(prefs);
        int printMode = GetRecitationPrintMode(prefs);
        string customTemplate = GetRecitationCustomTemplate(prefs);
        var formattedFields = GetFormattedQuranFields(prefs);
        var quranFields = GetQuranFields(prefs);

        var allRows = new List<AttendanceRecord>();
        using (var c = ReadableDatabase!.RawQuery(
            "SELECT StudentKey, StudentPhone, StudentName, Status, RecordDate, HijriDate, RecordTime, FieldsJson, RecitedVerses FROM Attendance ORDER BY RecordDate ASC, Id ASC",
            null))
        {
            while (c != null && c.MoveToNext())
            {
                string rd = c.GetString(4) ?? "";
                allRows.Add(new AttendanceRecord
                {
                    StudentKey = c.GetString(0) ?? "",
                    StudentPhone = c.GetString(1) ?? "",
                    StudentName = c.GetString(2) ?? "",
                    Status = c.GetString(3) ?? "حاضر",
                    RecordDate = rd,
                    HijriDate = c.IsNull(5) || string.IsNullOrEmpty(c.GetString(5)) ? ArabicHelper.ToHijriFromIso(rd) : c.GetString(5)!,
                    RecordTime = c.GetString(6) ?? "",
                    Fields = JsonSerializer.Deserialize<Dictionary<string, string>>(c.GetString(7) ?? "{}") ?? new(),
                    RecitedVerses = c.IsNull(8) ? 0 : c.GetInt(8)
                });
            }
        }

        int updated = 0;
        var wDb = WritableDatabase!;
        wDb.BeginTransaction();
        BeginBatchCache();
        try
        {
            var lastProgressByKey = new Dictionary<string, (int SurahIdx, int LastVerse)>();

            foreach (var rec in allRows)
            {
                var fields = new Dictionary<string, string>(rec.Fields);
                int verses = rec.RecitedVerses;

                if (rec.Status == "حاضر")
                {
                    lastProgressByKey.TryGetValue(rec.StudentKey, out var prev);
                    if (!lastProgressByKey.ContainsKey(rec.StudentKey)) prev = (-1, 0);

                    foreach (var qf in quranFields)
                    {
                        if (!fields.TryGetValue(qf, out var rawVal) || string.IsNullOrWhiteSpace(rawVal) || rawVal == "لم يُحدد")
                            continue;

                        string cleanInput = QuranParser.StripTrailingSummaryTag(rawVal);
                        bool isTasmee = (qf == "التسميع");
                        var parsed = QuranParser.ParseQuranEntry(
                            cleanInput,
                            prev.SurahIdx,
                            prev.LastVerse,
                            formatStyle,
                            validateProgression: false,
                            printMode: printMode,
                            customTemplate: customTemplate);

                        if (formattedFields.Contains(qf))
                        {
                            string formatted = parsed.FormattedText;
                            if (qf == "المراجعة الفردية" || qf == "المراجعة الجماعية")
                            {
                                string tag = QuranParser.SummarizeSurahRangeText(cleanInput);
                                if (!string.IsNullOrEmpty(tag) && !formatted.Contains(tag))
                                    formatted = $"{formatted} [{tag}]";
                            }
                            fields[qf] = formatted;
                        }

                        if (isTasmee)
                        {
                            verses = parsed.VerseCount;
                            if (parsed.LastSurahIndex >= 0)
                                lastProgressByKey[rec.StudentKey] = (parsed.LastSurahIndex, parsed.LastVerse);
                        }
                    }
                }

                if ((prefs?.GetBoolean("DevTajweedSpellCheck", true) ?? true) &&
                    fields.TryGetValue("التجويد", out var rTaj) && !string.IsNullOrWhiteSpace(rTaj))
                {
                    fields["التجويد"] = TajweedSpellChecker.Correct(rTaj, prefs?.GetString("CustomTajweedDict", "") ?? "");
                }

                ApplyFixedFieldValues(prefs, fields, rec.Status);

                SaveAttendanceRow(rec.StudentKey, rec.StudentPhone, rec.StudentName, rec.Status, rec.RecordDate, rec.HijriDate, rec.RecordTime, fields, verses);
                updated++;
            }

            wDb.SetTransactionSuccessful();
        }
        finally
        {
            EndBatchCache();
            wDb.EndTransaction();
        }

        foreach (var st in GetAllStudents())
        {
            try { RecalculateStudentProgress(st.StudentKey, st.Name); } catch { }
        }

        return updated;
    }

    public void UpdateStudentExtended(
        int id, string oldPhone, string oldName,
        string newPhone, string newName,
        string category, string notes, string freezeStart, string freezeEnd)
    {
        UpdateStudent(id, oldPhone, oldName, newPhone, newName);
        var v = new ContentValues();
        v.Put("Category", string.IsNullOrWhiteSpace(category) ? "حفظ" : category.Trim());
        v.Put("Notes", (notes ?? "").Trim());
        v.Put("FreezeStart", (freezeStart ?? "").Trim());
        v.Put("FreezeEnd", (freezeEnd ?? "").Trim());
        WritableDatabase!.Update("Students", v, "Id = ?", new[] { id.ToString() });
        if (_batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
    }

    public void UpdateStudentNotesAndFreeze(int id, string notes, string freezeStart, string freezeEnd)
    {
        if (id <= 0) return;
        var v = new ContentValues();
        v.Put("Notes", (notes ?? "").Trim());
        v.Put("FreezeStart", (freezeStart ?? "").Trim());
        v.Put("FreezeEnd", (freezeEnd ?? "").Trim());
        WritableDatabase!.Update("Students", v, "Id = ?", new[] { id.ToString() });
        if (_batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
    }

    public void MoveStudentToTrash(int id, string phone, string name)
    {
        var student = GetAllStudents().FirstOrDefault(s => s.Id == id);
        string key = MakeStudentKey(student?.Phone ?? phone, student?.Name ?? name);
        var history = GetStudentAttendanceHistory(key, 5000);

        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            var tv = new ContentValues();
            tv.Put("OriginalStudentId", id);
            tv.Put("Phone", student?.Phone ?? phone ?? "");
            tv.Put("Name", student?.Name ?? name ?? "");
            tv.Put("Aliases", student?.Aliases ?? "");
            tv.Put("Category", student?.Category ?? "حفظ");
            tv.Put("Notes", student?.Notes ?? "");
            tv.Put("AddedDate", student?.AddedDate ?? "");
            tv.Put("LastSurahIndex", student?.LastSurahIndex ?? -1);
            tv.Put("LastVerse", student?.LastVerse ?? 0);
            tv.Put("AttendanceJson", JsonSerializer.Serialize(history));
            tv.Put("DeletedAtMs", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            db.Insert("TrashStudents", null, tv);

            db.Delete("Students", "Id = ?", new[] { id.ToString() });
            db.Delete("Attendance", "StudentKey = ?", new[] { key });
            db.SetTransactionSuccessful();
        }
        finally
        {
            db.EndTransaction();
        }

        if (_batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
    }

    private static void DeleteExpiredTrashAndExams(SQLiteDatabase db, long cutoffMs)
    {
        try
        {
            var expiredKeys = new List<(string Key, int OrigId)>();
            using (var c = db.RawQuery(
                "SELECT Phone, Name, OriginalStudentId FROM TrashStudents WHERE DeletedAtMs <= ?",
                new[] { cutoffMs.ToString(CultureInfo.InvariantCulture) }))
            {
                while (c != null && c.MoveToNext())
                {
                    string ph = c.GetString(0) ?? "";
                    string nm = c.GetString(1) ?? "";
                    int oid = c.IsNull(2) ? 0 : c.GetInt(2);
                    expiredKeys.Add((MakeStudentKey(ph, nm), oid));
                }
            }
            foreach (var item in expiredKeys)
            {
                db.Delete("Exams", "StudentKey = ?", new[] { item.Key });
                if (item.OrigId > 0)
                    db.Delete("Exams", "StudentId = ?", new[] { item.OrigId.ToString(CultureInfo.InvariantCulture) });
            }
            db.Delete("TrashStudents", "DeletedAtMs <= ?", new[] { cutoffMs.ToString(CultureInfo.InvariantCulture) });
        }
        catch { }
    }

    private static int CleanupOrphanExamsInternal(SQLiteDatabase db)
    {
        int removed = 0;
        try
        {
            var validKeys = new HashSet<string>(StringComparer.Ordinal);
            using (var cs = db.RawQuery("SELECT Phone, Name FROM Students", null))
            {
                while (cs != null && cs.MoveToNext())
                    validKeys.Add(MakeStudentKey(cs.GetString(0) ?? "", cs.GetString(1) ?? ""));
            }
            using (var ct = db.RawQuery("SELECT Phone, Name FROM TrashStudents", null))
            {
                while (ct != null && ct.MoveToNext())
                    validKeys.Add(MakeStudentKey(ct.GetString(0) ?? "", ct.GetString(1) ?? ""));
            }

            var orphanIds = new List<int>();
            using (var ce = db.RawQuery("SELECT Id, StudentKey FROM Exams", null))
            {
                while (ce != null && ce.MoveToNext())
                {
                    int exId = ce.GetInt(0);
                    string exKey = ce.GetString(1) ?? "";
                    if (!validKeys.Contains(exKey))
                        orphanIds.Add(exId);
                }
            }
            foreach (int id in orphanIds)
                removed += db.Delete("Exams", "Id = ?", new[] { id.ToString(CultureInfo.InvariantCulture) });
        }
        catch { }
        return removed;
    }

    public int CleanupOrphanExams() => CleanupOrphanExamsInternal(WritableDatabase!);

    public void PurgeExpiredTrashStudents()
    {
        try
        {
            long cutoffMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - TrashRetentionMs;
            DeleteExpiredTrashAndExams(WritableDatabase!, cutoffMs);
        }
        catch { }
    }

    public int GetTrashStudentsCount()
    {
        PurgeExpiredTrashStudents();
        try
        {
            using var c = ReadableDatabase!.RawQuery("SELECT COUNT(*) FROM TrashStudents", null);
            return (c != null && c.MoveToFirst()) ? c.GetInt(0) : 0;
        }
        catch { return 0; }
    }

    public List<TrashStudentRecord> GetTrashStudents()
    {
        PurgeExpiredTrashStudents();
        var list = new List<TrashStudentRecord>();
        try
        {
            using var c = ReadableDatabase!.RawQuery(
                "SELECT Id, OriginalStudentId, Phone, Name, Aliases, Category, Notes, AddedDate, LastSurahIndex, LastVerse, AttendanceJson, DeletedAtMs FROM TrashStudents ORDER BY DeletedAtMs DESC",
                null);
            while (c != null && c.MoveToNext())
            {
                string attJson = c.IsNull(10) ? "[]" : (c.GetString(10) ?? "[]");
                int recCnt = 0;
                try { recCnt = (JsonSerializer.Deserialize<List<AttendanceRecord>>(attJson) ?? new()).Count; } catch { }
                list.Add(new TrashStudentRecord
                {
                    Id = c.GetInt(0),
                    OriginalStudentId = c.GetInt(1),
                    Phone = c.GetString(2) ?? "",
                    Name = c.GetString(3) ?? "",
                    Aliases = c.GetString(4) ?? "",
                    Category = c.IsNull(5) ? "حفظ" : (c.GetString(5) ?? "حفظ"),
                    Notes = c.IsNull(6) ? "" : (c.GetString(6) ?? ""),
                    AddedDate = c.IsNull(7) ? "" : (c.GetString(7) ?? ""),
                    LastSurahIndex = c.IsNull(8) ? -1 : c.GetInt(8),
                    LastVerse = c.IsNull(9) ? 0 : c.GetInt(9),
                    AttendanceJson = attJson,
                    DeletedAtMs = c.GetLong(11),
                    RecordCount = recCnt
                });
            }
        }
        catch { }
        return list;
    }

    public bool RestoreTrashStudent(int trashId)
    {
        var item = GetTrashStudents().FirstOrDefault(x => x.Id == trashId);
        if (item == null) return false;

        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            var sv = new ContentValues();
            sv.Put("Phone", item.Phone);
            sv.Put("Name", item.Name);
            sv.Put("Aliases", item.Aliases);
            sv.Put("Category", string.IsNullOrWhiteSpace(item.Category) ? "حفظ" : item.Category);
            sv.Put("Notes", item.Notes);
            sv.Put("AddedDate", item.AddedDate);
            sv.Put("LastSurahIndex", item.LastSurahIndex);
            sv.Put("LastVerse", item.LastVerse);
            sv.Put("FreezeStart", "");
            sv.Put("FreezeEnd", "");
            db.InsertWithOnConflict("Students", null, sv, Conflict.Replace);

            var records = JsonSerializer.Deserialize<List<AttendanceRecord>>(item.AttendanceJson) ?? new();
            string restoredKey = MakeStudentKey(item.Phone, item.Name);
            foreach (var rec in records)
            {
                var av = new ContentValues();
                av.Put("StudentKey", restoredKey);
                av.Put("StudentPhone", item.Phone);
                av.Put("StudentName", item.Name);
                av.Put("Status", rec.Status);
                av.Put("RecordDate", rec.RecordDate);
                av.Put("HijriDate", rec.HijriDate);
                av.Put("RecordTime", rec.RecordTime);
                av.Put("FieldsJson", JsonSerializer.Serialize(rec.Fields ?? new()));
                av.Put("RecitedVerses", rec.RecitedVerses);
                db.InsertWithOnConflict("Attendance", null, av, Conflict.Replace);
            }

            db.Delete("TrashStudents", "Id = ?", new[] { trashId.ToString() });
            db.SetTransactionSuccessful();
        }
        finally
        {
            db.EndTransaction();
        }

        if (_batchStudentsCache != null)
            _batchStudentsCache = GetAllStudentsInternal();
        return true;
    }

    public void DeleteTrashStudentPermanently(int trashId)
    {
        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            using (var c = db.RawQuery(
                "SELECT Phone, Name, OriginalStudentId FROM TrashStudents WHERE Id = ? LIMIT 1",
                new[] { trashId.ToString(CultureInfo.InvariantCulture) }))
            {
                if (c != null && c.MoveToFirst())
                {
                    string key = MakeStudentKey(c.GetString(0) ?? "", c.GetString(1) ?? "");
                    int origId = c.IsNull(2) ? 0 : c.GetInt(2);
                    db.Delete("Exams", "StudentKey = ?", new[] { key });
                    if (origId > 0)
                        db.Delete("Exams", "StudentId = ?", new[] { origId.ToString(CultureInfo.InvariantCulture) });
                }
            }
            db.Delete("TrashStudents", "Id = ?", new[] { trashId.ToString(CultureInfo.InvariantCulture) });
            db.SetTransactionSuccessful();
        }
        finally
        {
            db.EndTransaction();
        }
    }

    public void EmptyTrash()
    {
        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            var keysToRemove = new List<(string Key, int OrigId)>();
            using (var c = db.RawQuery("SELECT Phone, Name, OriginalStudentId FROM TrashStudents", null))
            {
                while (c != null && c.MoveToNext())
                {
                    keysToRemove.Add((MakeStudentKey(c.GetString(0) ?? "", c.GetString(1) ?? ""), c.IsNull(2) ? 0 : c.GetInt(2)));
                }
            }
            foreach (var item in keysToRemove)
            {
                db.Delete("Exams", "StudentKey = ?", new[] { item.Key });
                if (item.OrigId > 0)
                    db.Delete("Exams", "StudentId = ?", new[] { item.OrigId.ToString(CultureInfo.InvariantCulture) });
            }
            db.Delete("TrashStudents", null, null);
            CleanupOrphanExamsInternal(db);
            db.SetTransactionSuccessful();
        }
        finally
        {
            db.EndTransaction();
        }
    }

    public void DeleteStudent(int id, string phone, string name)
    {
        MoveStudentToTrash(id, phone, name);
    }

    // ==================== قوالب الشهادات الخارجية (HTML -> PDF) ====================
    public void EnsureDefaultCertificateTemplate()
    {
        try
        {
            using var c = ReadableDatabase!.RawQuery("SELECT COUNT(*) FROM CertificateTemplates", null);
            if (c != null && c.MoveToFirst() && c.GetInt(0) > 0) return;

            var v = new ContentValues();
            v.Put("Name", CertificatePdfGenerator.DefaultTemplateName);
            v.Put("HtmlContent", CertificatePdfGenerator.DefaultHtmlTemplate);
            v.Put("IsDefault", 1);
            v.Put("IsBuiltIn", 1);
            v.Put("CreatedAt", DateTime.Now.ToString("yyyy-MM-dd"));
            WritableDatabase!.Insert("CertificateTemplates", null, v);
        }
        catch { }
    }

    public List<CertificateTemplateRecord> GetCertificateTemplates()
    {
        EnsureDefaultCertificateTemplate();
        var list = new List<CertificateTemplateRecord>();
        try
        {
            using var c = ReadableDatabase!.RawQuery(
                "SELECT Id, Name, HtmlContent, IsDefault, IsBuiltIn, IsFavorite, CreatedAt FROM CertificateTemplates ORDER BY IsDefault DESC, IsFavorite DESC, IsBuiltIn DESC, Id DESC",
                null);
            while (c != null && c.MoveToNext())
            {
                list.Add(new CertificateTemplateRecord
                {
                    Id = c.GetInt(0),
                    Name = c.GetString(1) ?? "",
                    HtmlContent = c.GetString(2) ?? "",
                    IsDefault = c.GetInt(3) == 1,
                    IsBuiltIn = c.GetInt(4) == 1,
                    IsFavorite = !c.IsNull(5) && c.GetInt(5) == 1,
                    CreatedAt = c.GetString(6) ?? ""
                });
            }
        }
        catch { }
        return list;
    }

    public List<CertificateTemplateRecord> GetCertificateTemplateSummaries(bool favoritesOnly = false)
    {
        EnsureDefaultCertificateTemplate();
        var list = new List<CertificateTemplateRecord>();
        try
        {
            string where = favoritesOnly ? "WHERE IsFavorite = 1 " : "";
            using var c = ReadableDatabase!.RawQuery(
                $"SELECT Id, Name, IsDefault, IsBuiltIn, IsFavorite, CreatedAt FROM CertificateTemplates {where}ORDER BY IsDefault DESC, IsFavorite DESC, IsBuiltIn DESC, Id DESC",
                null);
            while (c != null && c.MoveToNext())
            {
                list.Add(new CertificateTemplateRecord
                {
                    Id = c.GetInt(0),
                    Name = c.GetString(1) ?? "",
                    HtmlContent = "",
                    IsDefault = c.GetInt(2) == 1,
                    IsBuiltIn = c.GetInt(3) == 1,
                    IsFavorite = !c.IsNull(4) && c.GetInt(4) == 1,
                    CreatedAt = c.GetString(5) ?? ""
                });
            }
        }
        catch { }
        return list;
    }

    public CertificateTemplateRecord? GetCertificateTemplateById(int id)
    {
        try
        {
            using var c = ReadableDatabase!.RawQuery(
                "SELECT Id, Name, HtmlContent, IsDefault, IsBuiltIn, IsFavorite, CreatedAt FROM CertificateTemplates WHERE Id = ? LIMIT 1",
                new[] { id.ToString() });
            if (c != null && c.MoveToFirst())
            {
                return new CertificateTemplateRecord
                {
                    Id = c.GetInt(0),
                    Name = c.GetString(1) ?? "",
                    HtmlContent = c.GetString(2) ?? "",
                    IsDefault = c.GetInt(3) == 1,
                    IsBuiltIn = c.GetInt(4) == 1,
                    IsFavorite = !c.IsNull(5) && c.GetInt(5) == 1,
                    CreatedAt = c.GetString(6) ?? ""
                };
            }
        }
        catch { }
        return null;
    }

    public void ToggleFavoriteCertificateTemplate(int id, bool isFavorite)
    {
        var v = new ContentValues();
        v.Put("IsFavorite", isFavorite ? 1 : 0);
        WritableDatabase!.Update("CertificateTemplates", v, "Id = ?", new[] { id.ToString() });
    }

    public CertificateTemplateRecord GetActiveCertificateTemplate()
    {
        var all = GetCertificateTemplates();
        return all.FirstOrDefault(x => x.IsDefault) ?? all.FirstOrDefault() ?? new CertificateTemplateRecord
        {
            Name = CertificatePdfGenerator.DefaultTemplateName,
            HtmlContent = CertificatePdfGenerator.DefaultHtmlTemplate,
            IsDefault = true,
            IsBuiltIn = true
        };
    }

    public int ImportCertificateTemplate(string name, string htmlContent)
    {
        EnsureDefaultCertificateTemplate();
        string cleanName = string.IsNullOrWhiteSpace(name) ? $"قالب شهادة ({DateTime.Now:MM-dd HH:mm})" : name.Trim();
        var v = new ContentValues();
        v.Put("Name", cleanName);
        v.Put("HtmlContent", htmlContent);
        v.Put("IsDefault", 0);
        v.Put("IsBuiltIn", 0);
        v.Put("IsFavorite", 0);
        v.Put("CreatedAt", DateTime.Now.ToString("yyyy-MM-dd"));
        return (int)WritableDatabase!.Insert("CertificateTemplates", null, v);
    }

    public (int AddedCount, int SkippedCount, int LastInsertedId) ImportCertificateTemplatesBatch(List<(string Name, string Html)> items)
    {
        EnsureDefaultCertificateTemplate();
        if (items == null || items.Count == 0) return (0, 0, 0);

        var existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var c = ReadableDatabase!.RawQuery("SELECT Name FROM CertificateTemplates", null);
            while (c != null && c.MoveToNext())
                existingNames.Add((c.GetString(0) ?? "").Trim());
        }
        catch { }

        int added = 0;
        int skipped = 0;
        int lastId = 0;
        string today = DateTime.Now.ToString("yyyy-MM-dd");

        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            foreach (var (rawName, html) in items)
            {
                if (string.IsNullOrWhiteSpace(html)) { skipped++; continue; }
                string cleanName = string.IsNullOrWhiteSpace(rawName) ? $"قالب شهادة ({DateTime.Now:MM-dd HH:mm})" : rawName.Trim();
                if (existingNames.Contains(cleanName))
                {
                    skipped++;
                    continue;
                }
                var v = new ContentValues();
                v.Put("Name", cleanName);
                v.Put("HtmlContent", html);
                v.Put("IsDefault", 0);
                v.Put("IsBuiltIn", 0);
                v.Put("IsFavorite", 0);
                v.Put("CreatedAt", today);
                lastId = (int)db.Insert("CertificateTemplates", null, v);
                existingNames.Add(cleanName);
                added++;
            }
            db.SetTransactionSuccessful();
        }
        finally
        {
            db.EndTransaction();
        }

        return (added, skipped, lastId);
    }

    public void SetDefaultCertificateTemplate(int id)
    {
        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            var reset = new ContentValues();
            reset.Put("IsDefault", 0);
            db.Update("CertificateTemplates", reset, null, null);

            var setDef = new ContentValues();
            setDef.Put("IsDefault", 1);
            db.Update("CertificateTemplates", setDef, "Id = ?", new[] { id.ToString() });
            db.SetTransactionSuccessful();
        }
        finally
        {
            db.EndTransaction();
        }
    }

    public void UpdateCertificateTemplate(int id, string name, string htmlContent)
    {
        var v = new ContentValues();
        v.Put("Name", name.Trim());
        v.Put("HtmlContent", htmlContent);
        WritableDatabase!.Update("CertificateTemplates", v, "Id = ?", new[] { id.ToString() });
    }

    public void DeleteCertificateTemplate(int id)
    {
        WritableDatabase!.Delete("CertificateTemplates", "Id = ? AND IsBuiltIn = 0", new[] { id.ToString() });
        var all = GetCertificateTemplateSummaries();
        if (all.Count > 0 && !all.Any(x => x.IsDefault))
            SetDefaultCertificateTemplate(all[0].Id);
    }

    // ==================== نقل السجل + التحضير الجماعي السريع ====================
    public void TransferAttendanceRecord(AttendanceRecord sourceRec, StudentRecord targetStudent)
    {
        if (sourceRec == null || targetStudent == null) return;
        string targetKey = targetStudent.StudentKey;
        var fields = new Dictionary<string, string>(sourceRec.Fields)
        {
            ["الاسم"] = targetStudent.Name
        };

        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            db.Delete("Attendance", "StudentKey = ? AND RecordDate = ?", new[] { sourceRec.StudentKey, sourceRec.RecordDate });
            SaveAttendanceRow(targetKey, targetStudent.Phone, targetStudent.Name, sourceRec.Status,
                sourceRec.RecordDate, sourceRec.HijriDate, sourceRec.RecordTime, fields, sourceRec.RecitedVerses);
            db.SetTransactionSuccessful();
        }
        finally
        {
            db.EndTransaction();
        }

        RecalculateStudentProgress(sourceRec.StudentKey, sourceRec.StudentName);
        RecalculateStudentProgress(targetKey, targetStudent.Name);
    }

    public int BulkMarkAttendance(List<StudentRecord> students, string targetDate, string status)
    {
        if (students == null || students.Count == 0) return 0;
        string hijri = ArabicHelper.ToHijriFromIso(targetDate);
        string dayName = DateTime.TryParseExact(targetDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
            ? ArabicHelper.GetArabicDayName(dt) : "";
        string nowTime = DateTime.Now.ToString("HH:mm");
        var existingDay = GetAttendanceByDate(targetDate);

        int count = 0;
        var db = WritableDatabase!;
        db.BeginTransaction();
        try
        {
            foreach (var st in students)
            {
                Dictionary<string, string> fields;
                int verses = 0;
                if (existingDay.TryGetValue(st.StudentKey, out var exRec))
                {
                    fields = new Dictionary<string, string>(exRec.Fields);
                    verses = exRec.RecitedVerses;
                }
                else
                {
                    fields = new Dictionary<string, string>();
                }
                fields["الاسم"] = st.Name;
                fields["اليوم"] = dayName;
                fields["التاريخ"] = $"{targetDate} ({hijri})";
                if (status == "حاضر") fields["السبب"] = "";

                SaveAttendanceRow(st.StudentKey, st.Phone, st.Name, status, targetDate, hijri, nowTime, fields, verses);
                count++;
            }
            db.SetTransactionSuccessful();
        }
        finally
        {
            db.EndTransaction();
        }
        return count;
    }

    public void DeleteAttendanceForDate(string targetDate)
    {
        WritableDatabase!.Delete("Attendance", "RecordDate = ?", new[] { targetDate });
        foreach (var st in GetAllStudents())
            RecalculateStudentProgress(st.StudentKey, st.Name);
    }

    public bool AddDynamicField(string fieldKey)
    {
        string cleanKey = fieldKey.Replace(":", "").Replace("*", "").Replace("_", "").Trim();
        if (string.IsNullOrWhiteSpace(cleanKey)) return false;

        int nextOrder = 1;
        try
        {
            using var c = ReadableDatabase!.RawQuery("SELECT COALESCE(MAX(SortOrder), 0) + 1 FROM DynamicFields", null);
            if (c != null && c.MoveToFirst()) nextOrder = Math.Max(1, c.GetInt(0));
        }
        catch { }

        var values = new ContentValues();
        values.Put("FieldKey", cleanKey);
        values.Put("SortOrder", nextOrder);
        bool inserted = WritableDatabase!.InsertWithOnConflict("DynamicFields", null, values, Conflict.Ignore) != -1;
        if (inserted && _batchFieldsCache != null)
            _batchFieldsCache = GetDynamicFieldsInternal();
        return inserted;
    }

    public void UpdateDynamicField(string oldKey, string newKey)
    {
        string cleanNew = newKey.Replace(":", "").Replace("*", "").Replace("_", "").Trim();
        if (string.IsNullOrWhiteSpace(cleanNew)) return;
        var v = new ContentValues();
        v.Put("FieldKey", cleanNew);
        WritableDatabase!.Update("DynamicFields", v, "FieldKey = ?", new[] { oldKey });
        if (_batchFieldsCache != null)
            _batchFieldsCache = GetDynamicFieldsInternal();
    }

    public bool MoveDynamicField(string fieldKey, int direction)
    {
        var ordered = new List<(int Id, string Key)>();
        using (var c = ReadableDatabase!.RawQuery(
            "SELECT Id, FieldKey FROM DynamicFields ORDER BY COALESCE(NULLIF(SortOrder, 0), Id) ASC, Id ASC", null))
        {
            while (c != null && c.MoveToNext())
                ordered.Add((c.GetInt(0), c.GetString(1) ?? ""));
        }

        int idx = ordered.FindIndex(x => x.Key == fieldKey);
        int targetIdx = idx + direction;
        if (idx < 0 || targetIdx < 0 || targetIdx >= ordered.Count) return false;

        var temp = ordered[idx];
        ordered[idx] = ordered[targetIdx];
        ordered[targetIdx] = temp;

        var wDb = WritableDatabase!;
        wDb.BeginTransaction();
        try
        {
            for (int i = 0; i < ordered.Count; i++)
            {
                var v = new ContentValues();
                v.Put("SortOrder", i + 1);
                wDb.Update("DynamicFields", v, "Id = ?", new[] { ordered[i].Id.ToString() });
            }
            wDb.SetTransactionSuccessful();
        }
        finally
        {
            wDb.EndTransaction();
        }
        if (_batchFieldsCache != null)
            _batchFieldsCache = GetDynamicFieldsInternal();
        return true;
    }

    public void DeleteDynamicField(string fieldKey)
    {
        WritableDatabase!.Delete("DynamicFields", "FieldKey = ?", new[] { fieldKey });
        if (_batchFieldsCache != null)
            _batchFieldsCache = GetDynamicFieldsInternal();
    }

    private List<string> GetDynamicFieldsInternal()
    {
        var list = new List<string>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT FieldKey FROM DynamicFields ORDER BY COALESCE(NULLIF(SortOrder, 0), Id) ASC, Id ASC", null);
        while (c != null && c.MoveToNext()) list.Add(c.GetString(0)!);
        return list;
    }

    public List<string> GetDynamicFields() => _batchFieldsCache ?? GetDynamicFieldsInternal();

    private List<StudentRecord> GetAllStudentsInternal()
    {
        var list = new List<StudentRecord>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT Id, Phone, Name, Aliases, LastSurahIndex, LastVerse, AddedDate, Category, Notes, FreezeStart, FreezeEnd FROM Students ORDER BY Name ASC",
            null);
        while (c != null && c.MoveToNext())
        {
            list.Add(new StudentRecord
            {
                Id = c.GetInt(0),
                Phone = c.GetString(1) ?? "",
                Name = c.GetString(2) ?? "",
                Aliases = c.IsNull(3) ? "" : (c.GetString(3) ?? ""),
                LastSurahIndex = c.IsNull(4) ? -1 : c.GetInt(4),
                LastVerse = c.IsNull(5) ? 0 : c.GetInt(5),
                AddedDate = c.IsNull(6) ? "" : (c.GetString(6) ?? ""),
                Category = c.IsNull(7) || string.IsNullOrWhiteSpace(c.GetString(7)) ? "حفظ" : c.GetString(7)!,
                Notes = c.IsNull(8) ? "" : (c.GetString(8) ?? ""),
                FreezeStart = c.IsNull(9) ? "" : (c.GetString(9) ?? ""),
                FreezeEnd = c.IsNull(10) ? "" : (c.GetString(10) ?? "")
            });
        }
        return list;
    }

    public List<StudentRecord> GetAllStudents() => _batchStudentsCache ?? GetAllStudentsInternal();

    public int AutoLinkStudentsWithContacts(Context ctx)
    {
        var contacts = ContactsHelper.LoadAllContacts(ctx);
        if (contacts.Count == 0) return 0;

        // تجهيز فهرس سريع لجهات الاتصال مرة واحدة قبل الحلقة
        var preparedContacts = contacts
            .Select(c => (c.Name, c.Phone, Norm: NormalizePersonName(c.Name), Comp: NormalizePersonCompact(c.Name)))
            .Where(c => !string.IsNullOrEmpty(c.Comp) && !string.IsNullOrEmpty(c.Phone))
            .ToList();
        if (preparedContacts.Count == 0) return 0;

        var contactByCompact = new Dictionary<string, string>();
        foreach (var pc in preparedContacts)
        {
            if (!contactByCompact.ContainsKey(pc.Comp))
                contactByCompact[pc.Comp] = pc.Phone;
        }

        var students = GetAllStudentsInternal();
        int linked = 0;

        var wDb = WritableDatabase!;
        wDb.BeginTransaction();
        try
        {
            foreach (var st in students)
            {
                if (!string.IsNullOrEmpty(st.Phone)) continue;

                string foundPhone = "";
                foreach (var kn in st.GetAllKnownNames())
                {
                    string stc = NormalizePersonCompact(kn);
                    if (string.IsNullOrEmpty(stc)) continue;
                    if (contactByCompact.TryGetValue(stc, out var exactPhone))
                    {
                        foundPhone = exactPhone;
                        break;
                    }
                }

                if (string.IsNullOrEmpty(foundPhone))
                {
                    var match = preparedContacts.FirstOrDefault(c =>
                        st.GetAllKnownNames().Any(kn =>
                        {
                            string stn = NormalizePersonName(kn);
                            return !string.IsNullOrEmpty(stn) &&
                                   (c.Norm.Contains(stn) || stn.Contains(c.Norm) || AreSimilarStudentNames(c.Name, kn));
                        }));
                    foundPhone = match.Phone ?? "";
                }

                if (!string.IsNullOrEmpty(foundPhone))
                {
                    string cleanNewPhone = ArabicHelper.CleanPhone(foundPhone);
                    string oldKey = MakeStudentKey(st.Phone, st.Name);
                    string newKey = MakeStudentKey(cleanNewPhone, st.Name);

                    var v = new ContentValues();
                    v.Put("Phone", cleanNewPhone);
                    wDb.Update("Students", v, "Id = ?", new[] { st.Id.ToString() });

                    var av = new ContentValues();
                    av.Put("StudentKey", newKey);
                    av.Put("StudentPhone", cleanNewPhone);
                    wDb.UpdateWithOnConflict("Attendance", av, "StudentKey = ?", new[] { oldKey }, Conflict.Replace);
                    linked++;
                }
            }
            wDb.SetTransactionSuccessful();
        }
        finally
        {
            wDb.EndTransaction();
        }

        return linked;
    }

    public StudentRecord? FindMatchingStudent(Context ctx, string rawSender, string cardName, bool allowContactLookup = true)
    {
        var students = GetAllStudents();
        string senderPhone = ArabicHelper.CleanPhone(rawSender);
        if (allowContactLookup && senderPhone.Length < 7 && !string.IsNullOrWhiteSpace(rawSender))
            senderPhone = ContactsHelper.FindPhoneByContactName(ctx, rawSender) ?? "";
        string senderLast9 = ArabicHelper.Last9Digits(senderPhone);

        var phoneMatches = senderLast9.Length >= 7
            ? students.Where(s => ArabicHelper.Last9Digits(s.Phone) == senderLast9).ToList()
            : new List<StudentRecord>();

        bool hasCardName = !string.IsNullOrWhiteSpace(cardName) && !IsGroupTitleAsName(cardName);

        if (hasCardName)
        {
            var matchAmongSamePhone = MatchByNameInList(phoneMatches, cardName);
            if (matchAmongSamePhone != null) return matchAmongSamePhone;

            var firstNameOnSamePhone = MatchByFirstNameInList(phoneMatches, cardName);
            if (firstNameOnSamePhone != null) return firstNameOnSamePhone;

            var matchInAll = MatchByNameInList(students, cardName);
            if (matchInAll != null) return matchInAll;

            return null;
        }

        if (phoneMatches.Count == 1) return phoneMatches[0];
        if (!string.IsNullOrWhiteSpace(rawSender) && !IsGroupTitleAsName(rawSender))
            return MatchByNameInList(students, rawSender);

        return null;
    }

    private static StudentRecord? MatchByNameInList(List<StudentRecord> pool, string queryName)
    {
        if (pool.Count == 0) return null;
        string normQ = NormalizePersonName(queryName);
        string compQ = NormalizePersonCompact(queryName);
        if (string.IsNullOrEmpty(compQ)) return null;

        var exact = pool.FirstOrDefault(s =>
            s.GetAllKnownNames().Any(kn =>
            {
                string sn = NormalizePersonName(kn);
                string sc = NormalizePersonCompact(kn);
                return !string.IsNullOrEmpty(sc) &&
                       (sc == compQ || sn == normQ || sn.Contains(normQ) || normQ.Contains(sn) ||
                        AreSimilarStudentNames(kn, queryName));
            }));
        if (exact != null) return exact;

        var qWords = normQ.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        StudentRecord? best = null;
        int bestScore = 0;

        foreach (var s in pool)
        {
            foreach (var kn in s.GetAllKnownNames())
            {
                var sWords = NormalizePersonName(kn).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                int hits = 0;
                foreach (var qw in qWords)
                {
                    if (sWords.Any(sw => sw == qw || (qw.Length >= 3 && ArabicHelper.Levenshtein(qw, sw) <= 1)))
                        hits++;
                }

                if (hits >= 2 || (qWords.Length == 1 && hits == 1 && qWords[0].Length >= 4))
                {
                    if (hits > bestScore) { bestScore = hits; best = s; }
                }
            }
        }
        return best;
    }

    private static StudentRecord? MatchByFirstNameInList(List<StudentRecord> pool, string queryName)
    {
        if (pool.Count == 0) return null;
        var qWords = NormalizePersonName(queryName).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (qWords.Length == 0) return null;
        string qFirst = qWords[0];

        var matches = pool.Where(s =>
            s.GetAllKnownNames().Any(kn =>
            {
                var sWords = NormalizePersonName(kn).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (sWords.Length == 0) return false;
                string sFirst = sWords[0];
                return sFirst == qFirst || (qFirst.Length >= 4 && ArabicHelper.Levenshtein(qFirst, sFirst) <= 1);
            })).ToList();

        return matches.Count == 1 ? matches[0] : null;
    }

    public static int ComputeRecordVerses(AttendanceRecord rec)
    {
        if (rec.RecitedVerses > 0) return rec.RecitedVerses;
        if (rec.Status == "حاضر" && rec.Fields.TryGetValue("التسميع", out var t) && !string.IsNullOrWhiteSpace(t) && t != "لم يُحدد")
            return QuranParser.ParseQuranEntry(t, -1, 0).VerseCount;
        return 0;
    }

    public static int ComputeUniqueVersesForRecords(IEnumerable<AttendanceRecord> records)
    {
        var tasmeeTexts = records
            .Where(r => r.Status == "حاضر")
            .OrderBy(r => r.RecordDate)
            .Select(r => r.Fields.TryGetValue("التسميع", out var t) ? t : "")
            .Where(t => !string.IsNullOrWhiteSpace(t) && t != "لم يُحدد");

        return QuranParser.CalculateUniqueVerseCount(tasmeeTexts);
    }

    private static List<string> ExtractMultipleDaysFromRaw(string? rawDay)
    {
        var days = new List<string>();
        if (string.IsNullOrWhiteSpace(rawDay)) return days;

        string norm = ArabicHelper.Normalize(rawDay);
        string[] tokens = Regex.Split(norm, @"[\s،,\-/]+|\bو\b");
        foreach (var tok in tokens)
        {
            string t = tok.Trim();
            if (t.StartsWith("و") && t.Length >= 4) t = t.Substring(1);
            int dow = ArabicHelper.ParseArabicDayOfWeek(t);
            if (dow != -1)
            {
                string dName = ArabicHelper.GetArabicDayName(dow);
                if (!days.Contains(dName)) days.Add(dName);
            }
        }
        return days;
    }

    private static (string Part1, string Part2, bool CanSplit) SplitTasmeeForTwoDays(string rawTasmee)
    {
        string clean = ArabicHelper.StripDecorations(rawTasmee);
        if (string.IsNullOrWhiteSpace(clean)) return ("", "", false);

        string norm = ArabicHelper.Normalize(clean);
        var mRange = Regex.Match(norm,
            @"^([\u0621-\u064A\s]{1,25}?)\s*\(?\s*(?:من\s*)?(?:ايه\s*|الايه\s*)?(\d{1,3})\s*(?:الي|الا|حتي|(?:[»«]\s*)+|(?:[><]\s*)+|-|–|—|~|:)\s*(?:ايه\s*|الايه\s*)?(\d{1,3})\s*\)?$");
        if (mRange.Success)
        {
            string sPart = mRange.Groups[1].Value.Trim();
            int v1 = int.Parse(mRange.Groups[2].Value, CultureInfo.InvariantCulture);
            int v2 = int.Parse(mRange.Groups[3].Value, CultureInfo.InvariantCulture);
            if (v1 > v2) (v1, v2) = (v2, v1);
            if (v2 - v1 >= 1)
            {
                int mid = v1 + (v2 - v1) / 2;
                return ($"{sPart} {v1} إلى {mid}", $"{sPart} {mid + 1} إلى {v2}", true);
            }
        }

        var parsed = QuranParser.ParseQuranEntry(clean, -1, 0, 0, false);
        var parts = parsed.FormattedText.Split(" + ", StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
        {
            int half = (int)Math.Ceiling(parts.Length / 2.0);
            string p1 = string.Join(" + ", parts.Take(half));
            string p2 = string.Join(" + ", parts.Skip(half));
            return (p1, p2, true);
        }

        return (clean, clean, false);
    }

    private static bool ContainsSurahsInTajweed(string? val)
    {
        if (string.IsNullOrWhiteSpace(val)) return false;
        if (QuranParser.ContainsOpenTaSurah(val)) return true;

        string norm = ArabicHelper.Normalize(val);
        if (Regex.IsMatch(norm, @"\bمن\s+(?:سوره|سورت)?\s*[\u0621-\u064A]{2,}\s+(?:الي|الا|حتي)\s+"))
            return true;

        var parsed = QuranParser.ParseQuranEntry(val, -1, 0, 0, false);
        return parsed.VerseCount > 0;
    }

    private bool IsSharedPhoneAuthorized(Context ctx, string rawSender, string cardName, StudentRecord? matchedTarget, bool allowContactLookup)
    {
        string senderPhone = ArabicHelper.CleanPhone(rawSender);
        if (allowContactLookup && senderPhone.Length < 7 && !string.IsNullOrWhiteSpace(rawSender))
            senderPhone = ContactsHelper.FindPhoneByContactName(ctx, rawSender) ?? "";

        string last9 = ArabicHelper.Last9Digits(senderPhone);
        if (last9.Length < 7 && matchedTarget != null)
            last9 = ArabicHelper.Last9Digits(matchedTarget.Phone);

        if (last9.Length < 7) return false;

        var samePhoneStudents = GetAllStudents()
            .Where(s => ArabicHelper.Last9Digits(s.Phone) == last9)
            .ToList();

        if (samePhoneStudents.Count < 2) return false;

        string cardComp = NormalizePersonCompact(cardName);
        if (matchedTarget != null && samePhoneStudents.Any(s => s.Id == matchedTarget.Id))
            return true;

        return samePhoneStudents.Any(s =>
            s.GetAllKnownNames().Any(kn => NormalizePersonCompact(kn) == cardComp));
    }

    public (string StudentName, string Status, string DateIso, string HijriDate, Dictionary<string, string> ProcessedFields)
        ProcessAndRecordCard(Context ctx, string rawSender, string messageText, DateTime? messageTimestamp = null,
                             string? forcedStatus = null, bool bypassReviewQueue = false, bool isFromChatExport = false)
    {
        string? status = forcedStatus ?? CardParser.DetectCardType(messageText);
        if (status == null) return ("", "", "", "", new());

        var prefs = ctx.GetSharedPreferences("HalaqaPrefs", FileCreationMode.Private);
        int formatStyle = GetRecitationFormatStyle(prefs);
        int printMode = GetRecitationPrintMode(prefs);
        string customTemplate = GetRecitationCustomTemplate(prefs);
        var formattedFields = GetFormattedQuranFields(prefs);
        bool allowFuzzyHeaders = prefs?.GetBoolean("DevFuzzyHeaders", false) ?? false;
        DateTime tsAnchor = messageTimestamp ?? DateTime.Now;

        var dynamicFields = GetDynamicFields();
        var extracted = CardParser.ParseMessage(messageText, dynamicFields, allowFuzzyHeaders);

        string cardName = extracted.ContainsKey("الاسم") ? CleanPersonDisplayName(extracted["الاسم"]) : "";
        if (IsGroupTitleAsName(cardName)) cardName = "";

        bool hasAnyContent = extracted.Any(kv =>
            kv.Key != "الاسم" && kv.Key != "اليوم" && kv.Key != "التاريخ" && kv.Key != "شيخ الحلقة" &&
            !string.IsNullOrWhiteSpace(kv.Value));

        if (string.IsNullOrWhiteSpace(cardName) && !hasAnyContent)
            return ("", "", "", "", new());

        var matched = FindMatchingStudent(ctx, rawSender, cardName, allowContactLookup: !isFromChatExport);

        if (!bypassReviewQueue && forcedStatus == null)
        {
            if (string.IsNullOrWhiteSpace(cardName) && matched == null)
            {
                AddIgnoredMessage(rawSender, messageText, tsAnchor, "⚠️ بطاقة بدون اسم طالب");
                return ("", "", "", "", new());
            }

            bool strictOldDate = prefs?.GetBoolean("DevStrictOldCardDate", false) ?? false;
            if (strictOldDate && !isFromChatExport && extracted.TryGetValue("التاريخ", out var rawCardDate) &&
                ArabicHelper.IsCardDateOlderThanThreeDays(rawCardDate, tsAnchor))
            {
                AddIgnoredMessage(rawSender, messageText, tsAnchor, $"⚠️ تاريخ البطاقة ({rawCardDate}) أقدم من 3 أيام عن تاريخ الإرسال");
                return ("", "", "", "", new());
            }

            bool checkSenderMismatch = prefs?.GetBoolean("DevCheckSenderMismatch", false) ?? false;
            if (!string.IsNullOrWhiteSpace(rawSender) && !IsGroupTitleAsName(rawSender) && !string.IsNullOrWhiteSpace(cardName))
            {
                string senderClean = CleanPersonDisplayName(rawSender);
                var senderStudent = FindMatchingStudent(ctx, rawSender, "", allowContactLookup: !isFromChatExport);
                string senderKeyNorm = ArabicHelper.Last9Digits(rawSender);
                if (senderKeyNorm.Length < 7) senderKeyNorm = NormalizePersonCompact(senderClean);

                string dominantSenderName = "";
                if (isFromChatExport && _batchSenderNameCounts != null && !string.IsNullOrEmpty(senderKeyNorm) &&
                    _batchSenderNameCounts.TryGetValue(senderKeyNorm, out var sHistMap) && sHistMap.Count > 0)
                {
                    var topEntry = sHistMap.OrderByDescending(kv => kv.Value).First();
                    if (topEntry.Value >= 2 && _batchSenderDisplayNames != null &&
                        _batchSenderDisplayNames.TryGetValue(topEntry.Key, out var domDisp))
                    {
                        dominantSenderName = domDisp;
                    }
                }

                string senderCanonical = senderStudent?.Name
                    ?? (!string.IsNullOrWhiteSpace(dominantSenderName) ? dominantSenderName : senderClean);
                string targetCanonical = matched?.Name ?? cardName;

                bool samePerson = NormalizePersonCompact(senderCanonical) == NormalizePersonCompact(targetCanonical) ||
                                  AreSimilarStudentNames(senderCanonical, targetCanonical);
                bool authorizedProxy = IsSenderAuthorizedForStudent(prefs, senderCanonical, targetCanonical) ||
                                       IsSenderAuthorizedForStudent(prefs, senderClean, targetCanonical);
                bool sharedPhoneMatch = IsSharedPhoneAuthorized(ctx, rawSender, cardName, matched, !isFromChatExport);
                bool familyProxyMatch = AreLikelyFamilyMembers(senderCanonical, targetCanonical) ||
                                        AreLikelyFamilyMembers(senderClean, targetCanonical);

                bool hasStrongExportConflict = isFromChatExport &&
                    (senderStudent != null || !string.IsNullOrWhiteSpace(dominantSenderName)) &&
                    !samePerson && !authorizedProxy && !sharedPhoneMatch && !familyProxyMatch;

                if ((checkSenderMismatch || hasStrongExportConflict) &&
                    !string.IsNullOrWhiteSpace(senderCanonical) && !samePerson && !authorizedProxy && !sharedPhoneMatch && !familyProxyMatch)
                {
                    AddIgnoredMessage(rawSender, messageText, tsAnchor,
                        $"⚠️ اختلاف الاسم ({targetCanonical}) عن المرسل ({senderCanonical}) — احتمال نسيان تعديل الاسم بعد النسخ");
                    return ("", "", "", "", new());
                }

                // تسجيل الهوية المعتادة لهذا المرسل أثناء الاستيراد الجماعي
                if (_batchSenderNameCounts != null && !string.IsNullOrEmpty(senderKeyNorm))
                {
                    string tComp = NormalizePersonCompact(targetCanonical);
                    if (!string.IsNullOrEmpty(tComp))
                    {
                        if (!_batchSenderNameCounts.TryGetValue(senderKeyNorm, out var cntMap))
                        {
                            cntMap = new Dictionary<string, int>();
                            _batchSenderNameCounts[senderKeyNorm] = cntMap;
                        }
                        cntMap[tComp] = cntMap.TryGetValue(tComp, out var curC) ? curC + 1 : 1;
                        if (_batchSenderDisplayNames != null && !_batchSenderDisplayNames.ContainsKey(tComp))
                            _batchSenderDisplayNames[tComp] = targetCanonical;
                    }
                }
            }

            var reqFields = GetRequiredFields(prefs);
            if (reqFields.Count > 0 && status == "حاضر")
            {
                var missing = reqFields.Where(rf =>
                    !extracted.TryGetValue(rf, out var v) || string.IsNullOrWhiteSpace(v)).ToList();
                if (missing.Count > 0)
                {
                    AddIgnoredMessage(rawSender, messageText, tsAnchor, $"⚠️ قسم إجباري ناقص: {string.Join("، ", missing)}");
                    return ("", "", "", "", new());
                }
            }

            if (extracted.TryGetValue("التجويد", out var tajVal) && ContainsSurahsInTajweed(tajVal))
            {
                AddIgnoredMessage(rawSender, messageText, tsAnchor, "⚠️ سور أو صيغة (سورت) داخل خانة التجويد");
                return ("", "", "", "", new());
            }

            if (status == "حاضر")
            {
                bool checkIncompleteRange = prefs?.GetBoolean("DevCheckIncompleteRange", true) ?? true;
                var qCheckFields = GetQuranFields(prefs).Where(f => f != "التلقين").ToList();
                foreach (var qcf in qCheckFields)
                {
                    if (extracted.TryGetValue(qcf, out var qVal) && !string.IsNullOrWhiteSpace(qVal))
                    {
                        if (checkIncompleteRange && QuranParser.HasIncompleteVerseRange(qVal))
                        {
                            AddIgnoredMessage(rawSender, messageText, tsAnchor, $"⚠️ نطاق آيات غير مكتمل في ({qcf}): {qVal}");
                            return ("", "", "", "", new());
                        }
                        if (QuranParser.IsUnrecognizedQuranFieldValue(qVal))
                        {
                            AddIgnoredMessage(rawSender, messageText, tsAnchor, $"⚠️ نص غير معروف في ({qcf}): {qVal}");
                            return ("", "", "", "", new());
                        }
                    }
                }
            }
        }

        string phoneValue;
        string displayName;
        int studentId = 0;

        if (matched != null)
        {
            studentId = matched.Id;
            phoneValue = matched.Phone;
            displayName = matched.Name;
        }
        else
        {
            string cPhone = ArabicHelper.CleanPhone(rawSender);
            if (!isFromChatExport && cPhone.Length < 7 && !string.IsNullOrWhiteSpace(rawSender))
                cPhone = ContactsHelper.FindPhoneByContactName(ctx, rawSender) ?? "";

            displayName = !string.IsNullOrWhiteSpace(cardName) ? cardName : CleanPersonDisplayName(rawSender);
            if (string.IsNullOrWhiteSpace(displayName) || IsGroupTitleAsName(displayName))
                return ("", "", "", "", new());
            phoneValue = cPhone;
        }

        string studentKey = MakeStudentKey(phoneValue, displayName);

        extracted.TryGetValue("اليوم", out string? rawDay);
        var multiDays = ExtractMultipleDaysFromRaw(rawDay);
        if (multiDays.Count == 2 && status == "حاضر")
        {
            extracted.TryGetValue("التسميع", out string? rawTas);
            var splitTas = SplitTasmeeForTwoDays(rawTas ?? "");
            if (!splitTas.CanSplit && !bypassReviewQueue && forcedStatus == null)
            {
                AddIgnoredMessage(rawSender, messageText, tsAnchor, "⚠️ بطاقة ليومين بسورة واحدة (تحتاج مراجعة)");
                return ("", "", "", "", new());
            }

            extracted.TryGetValue("التاريخ", out string? rawDatePair);
            var datePair = ArabicHelper.TryExtractTwoDatesFromRaw(rawDatePair);

            var fDay1 = new Dictionary<string, string>(extracted)
            {
                ["اليوم"] = multiDays[0],
                ["التاريخ"] = datePair.FoundPair ? datePair.Date1Raw : "",
                ["التسميع"] = splitTas.Part1
            };
            var fDay2 = new Dictionary<string, string>(extracted)
            {
                ["اليوم"] = multiDays[1],
                ["التاريخ"] = datePair.FoundPair ? datePair.Date2Raw : "",
                ["التسميع"] = splitTas.Part2
            };

            RecordSingleDayCard(ctx, prefs, studentId, studentKey, phoneValue, displayName, status, fDay1, tsAnchor, formatStyle, printMode, customTemplate, formattedFields, bypassReviewQueue, forcedStatus, rawSender, messageText, isFromChatExport);
            return RecordSingleDayCard(ctx, prefs, studentId, studentKey, phoneValue, displayName, status, fDay2, tsAnchor, formatStyle, printMode, customTemplate, formattedFields, bypassReviewQueue, forcedStatus, rawSender, messageText, isFromChatExport);
        }

        return RecordSingleDayCard(ctx, prefs, studentId, studentKey, phoneValue, displayName, status, extracted, tsAnchor, formatStyle, printMode, customTemplate, formattedFields, bypassReviewQueue, forcedStatus, rawSender, messageText, isFromChatExport);
    }

    private (string StudentName, string Status, string DateIso, string HijriDate, Dictionary<string, string> ProcessedFields)
        RecordSingleDayCard(Context ctx, ISharedPreferences? prefs, int studentId, string studentKey, string phoneValue,
                            string displayName, string status, Dictionary<string, string> extracted, DateTime tsAnchor,
                            int formatStyle, int printMode, string customTemplate, HashSet<string> formattedFields,
                            bool bypassReviewQueue, string? forcedStatus, string rawSender, string messageText,
                            bool isFromChatExport = false)
    {
        extracted.TryGetValue("التاريخ", out string? rawDate);
        extracted.TryGetValue("اليوم", out string? rawDay);
        var dateRes = ArabicHelper.ResolveSmartDateDetailed(rawDate, rawDay, tsAnchor);

        string gregIso = dateRes.HasDayDateMismatch ? tsAnchor.ToString("yyyy-MM-dd") : dateRes.GregIso;
        string hijriText = dateRes.HasDayDateMismatch ? ArabicHelper.ToHijriFull(tsAnchor) : dateRes.HijriText;
        string resolvedDayName = dateRes.HasDayDateMismatch ? ArabicHelper.GetArabicDayName(tsAnchor) : dateRes.DayName;

        if (dateRes.HasDayDateMismatch && !bypassReviewQueue && forcedStatus == null)
        {
            AddIgnoredMessage(rawSender, messageText, tsAnchor, $"⚠️ تعارض اليوم ({rawDay}) مع التاريخ ({rawDate}) — سُجّلت بتاريخ الإرسال");
        }

        var hist = GetStudentRecitationHistoryInfo(studentKey, displayName, gregIso);
        int prevSurah = hist.PrevSurahIdx;
        int prevVerse = hist.PrevLastVerse;

        int recitedVerses = 0;
        var warningParts = new List<string>();
        var autoReplyParts = new List<string>();
        bool checkSurahSequence = prefs?.GetBoolean("DevCheckSurahSequence", true) ?? true;
        bool autoReplyGeneral = prefs?.GetBoolean("AutoReplyRecitationErrors", false) ?? false;
        bool autoReplySeq = checkSurahSequence && (prefs?.GetBoolean("AutoReplySurahSequence", false) ?? false);
        var quranFields = GetQuranFields(prefs);

        foreach (var qf in quranFields)
        {
            if (extracted.TryGetValue(qf, out string? rawVal) && !string.IsNullOrWhiteSpace(rawVal))
            {
                string cleanVal = QuranParser.StripTrailingSummaryTag(rawVal);
                bool isTasmee = (qf == "التسميع");
                var (formatted, detSurah, detVerse, vCount, warn) = QuranParser.ParseQuranEntry(
                    cleanVal,
                    prevSurah,
                    prevVerse,
                    formatStyle,
                    validateProgression: isTasmee,
                    printMode: printMode,
                    customTemplate: customTemplate);

                bool checkSurahJump = prefs?.GetBoolean("DevCheckSurahJump", false) ?? false;
                if (isTasmee && checkSurahJump && !bypassReviewQueue && forcedStatus == null &&
                    prevSurah >= 0 && detSurah >= 0 && Math.Abs(detSurah - prevSurah) > 5)
                {
                    AddIgnoredMessage(rawSender, messageText, tsAnchor,
                        $"⚠️ قفزة كبيرة في السور ({QuranParser.Surahs[prevSurah]} ← {QuranParser.Surahs[detSurah]})");
                    return ("", "", "", "", new());
                }

                if (formattedFields.Contains(qf))
                {
                    if (qf == "المراجعة الفردية" || qf == "المراجعة الجماعية")
                    {
                        string summaryTag = QuranParser.SummarizeSurahRangeText(cleanVal);
                        if (!string.IsNullOrEmpty(summaryTag) && !formatted.Contains(summaryTag))
                            formatted = $"{formatted} [{summaryTag}]";
                    }
                    extracted[qf] = formatted;
                }

                if (isTasmee)
                {
                    recitedVerses = vCount;
                    if (!string.IsNullOrWhiteSpace(warn))
                    {
                        warningParts.Add(warn);
                        if (autoReplyGeneral) autoReplyParts.Add(warn);
                    }

                    if (checkSurahSequence && prevSurah >= 0 && detSurah >= 0)
                    {
                        var segsToday = QuranParser.ExtractVerseSegments(cleanVal, prevSurah, prevVerse);
                        int firstSurahToday = segsToday.Count > 0 ? segsToday[0].SurahIndex : detSurah;
                        if (firstSurahToday != prevSurah)
                        {
                            string crossWarn = QuranParser.ValidateCrossSurahProgression(
                                firstSurahToday,
                                prevSurah,
                                prevVerse,
                                hist.InferredDirection,
                                hist.RecitedSurahs);
                            if (!string.IsNullOrWhiteSpace(crossWarn))
                            {
                                warningParts.Add(crossWarn);
                                if (autoReplySeq) autoReplyParts.Add(crossWarn);
                            }
                        }
                    }

                    if (detSurah >= 0)
                        UpdateBatchHistory(displayName, detSurah, detVerse, cleanVal);
                }
            }
        }

        string recitationWarning = string.Join("\n", warningParts.Where(w => !string.IsNullOrWhiteSpace(w)));
        string autoReplyWarning = string.Join("\n", autoReplyParts.Where(w => !string.IsNullOrWhiteSpace(w)));

        bool spellCheckTajweed = prefs?.GetBoolean("DevTajweedSpellCheck", true) ?? true;
        if (spellCheckTajweed && extracted.TryGetValue("التجويد", out var rawTajweedVal) && !string.IsNullOrWhiteSpace(rawTajweedVal))
        {
            string customTajDict = prefs?.GetString("CustomTajweedDict", "") ?? "";
            extracted["التجويد"] = TajweedSpellChecker.Correct(rawTajweedVal, customTajDict);
        }

        ApplyFixedFieldValues(prefs, extracted, status);

        if (status == "حاضر")
            extracted["السبب"] = "";

        if (!string.IsNullOrWhiteSpace(recitationWarning))
            extracted[WarningFieldKey] = recitationWarning;
        else
            extracted.Remove(WarningFieldKey);

        if (!string.IsNullOrWhiteSpace(autoReplyWarning))
            extracted[AutoReplyWarningFieldKey] = autoReplyWarning;
        else
            extracted.Remove(AutoReplyWarningFieldKey);

        extracted["التاريخ"] = $"{gregIso} ({hijriText})";
        extracted["اليوم"] = resolvedDayName;
        extracted["الاسم"] = displayName;

        string recordTime = tsAnchor.ToString("HH:mm");

        var existingToday = GetAttendanceByDate(gregIso).Values
            .FirstOrDefault(r => NormalizePersonCompact(r.StudentName) == NormalizePersonCompact(displayName));
        if (existingToday != null)
        {
            studentKey = existingToday.StudentKey;
            if (string.IsNullOrEmpty(phoneValue)) phoneValue = existingToday.StudentPhone;
            if (!string.IsNullOrEmpty(existingToday.RecordTime)) recordTime = existingToday.RecordTime;

            if (existingToday.Status == status)
            {
                foreach (var oldKv in existingToday.Fields)
                {
                    if (oldKv.Key == WarningFieldKey || oldKv.Key == AutoReplyWarningFieldKey) continue;
                    if (!string.IsNullOrWhiteSpace(oldKv.Value) && oldKv.Value != "لم يُحدد" &&
                        (!extracted.TryGetValue(oldKv.Key, out var newVal) || string.IsNullOrWhiteSpace(newVal)))
                    {
                        extracted[oldKv.Key] = oldKv.Value;
                    }
                }
                if (recitedVerses == 0 && existingToday.RecitedVerses > 0)
                    recitedVerses = existingToday.RecitedVerses;
            }
        }

        SaveAttendanceRow(studentKey, phoneValue, displayName, status, gregIso, hijriText, recordTime, extracted, recitedVerses);
        if (!isFromChatExport)
            RecalculateStudentProgress(studentKey, displayName);
        return (displayName, status, gregIso, hijriText, extracted);
    }

    public void SaveAttendanceRow(string studentKey, string phone, string name, string status,
        string dateIso, string hijriDate, string timeStr, Dictionary<string, string> fields, int recitedVerses = 0)
    {
        if (status == "حاضر") fields["السبب"] = "";

        var values = new ContentValues();
        values.Put("StudentKey", studentKey);
        values.Put("StudentPhone", phone);
        values.Put("StudentName", name);
        values.Put("Status", status);
        values.Put("RecordDate", dateIso);
        values.Put("HijriDate", hijriDate);
        values.Put("RecordTime", timeStr);
        values.Put("FieldsJson", JsonSerializer.Serialize(fields));
        values.Put("RecitedVerses", recitedVerses);

        WritableDatabase!.InsertWithOnConflict("Attendance", null, values, Conflict.Replace);

        if (_batchAttendanceByDateCache != null)
        {
            if (!_batchAttendanceByDateCache.TryGetValue(dateIso, out var dayMap))
            {
                dayMap = new Dictionary<string, AttendanceRecord>();
                _batchAttendanceByDateCache[dateIso] = dayMap;
            }
            dayMap[studentKey] = new AttendanceRecord
            {
                StudentKey = studentKey,
                StudentPhone = phone,
                StudentName = name,
                Status = status,
                RecordDate = dateIso,
                HijriDate = hijriDate,
                RecordTime = timeStr,
                RecitedVerses = recitedVerses,
                Fields = new Dictionary<string, string>(fields)
            };
        }
    }

    public void ManualUpdateAttendance(string studentKey, string phone, string name, string targetDate,
        string newStatus, Dictionary<string, string> customFields)
    {
        if (newStatus == "غائب" && (!customFields.TryGetValue("السبب", out var absReason) || string.IsNullOrWhiteSpace(absReason)))
        {
            WritableDatabase!.Delete("Attendance", "StudentKey = ? AND RecordDate = ?", new[] { studentKey, targetDate });
            RecalculateStudentProgress(studentKey, name);
            return;
        }

        string hijri = ArabicHelper.ToHijriFromIso(targetDate);
        customFields["الاسم"] = name;
        customFields["التاريخ"] = $"{targetDate} ({hijri})";
        customFields.Remove(WarningFieldKey);
        customFields.Remove(AutoReplyWarningFieldKey);
        if (newStatus == "حاضر") customFields["السبب"] = "";

        int verses = 0;
        if (newStatus == "حاضر" && customFields.TryGetValue("التسميع", out var t) && !string.IsNullOrWhiteSpace(t))
            verses = QuranParser.ParseQuranEntry(t, -1, 0).VerseCount;

        SaveAttendanceRow(studentKey, phone, name, newStatus, targetDate, hijri, DateTime.Now.ToString("HH:mm"), customFields, verses);
        RecalculateStudentProgress(studentKey, name);
    }

    public Dictionary<string, AttendanceRecord> GetAttendanceByDate(string targetDate)
    {
        if (_batchAttendanceByDateCache != null && _batchAttendanceByDateCache.TryGetValue(targetDate, out var cachedDay))
            return cachedDay;

        var result = new Dictionary<string, AttendanceRecord>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT StudentKey, StudentPhone, StudentName, Status, RecordDate, HijriDate, RecordTime, FieldsJson, RecitedVerses FROM Attendance WHERE RecordDate = ?",
            new[] { targetDate });

        while (c != null && c.MoveToNext())
        {
            string key = c.GetString(0)!;
            var rec = new AttendanceRecord
            {
                StudentKey = key,
                StudentPhone = c.GetString(1) ?? "",
                StudentName = c.GetString(2) ?? "",
                Status = c.GetString(3) ?? "حاضر",
                RecordDate = c.GetString(4) ?? targetDate,
                HijriDate = c.IsNull(5) || string.IsNullOrEmpty(c.GetString(5)) ? ArabicHelper.ToHijriFromIso(targetDate) : c.GetString(5)!,
                RecordTime = c.GetString(6) ?? "",
                Fields = JsonSerializer.Deserialize<Dictionary<string, string>>(c.GetString(7) ?? "{}") ?? new(),
                RecitedVerses = c.IsNull(8) ? 0 : c.GetInt(8)
            };
            result[key] = rec;
        }

        if (_batchAttendanceByDateCache != null)
            _batchAttendanceByDateCache[targetDate] = result;

        return result;
    }

    public List<AttendanceRecord> GetStudentAttendanceHistory(string studentKey, int limit = 60)
    {
        var list = new List<AttendanceRecord>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT StudentKey, StudentPhone, StudentName, Status, RecordDate, HijriDate, RecordTime, FieldsJson, RecitedVerses FROM Attendance WHERE StudentKey = ? ORDER BY RecordDate DESC LIMIT ?",
            new[] { studentKey, limit.ToString() });

        while (c != null && c.MoveToNext())
        {
            string rd = c.GetString(4) ?? "";
            list.Add(new AttendanceRecord
            {
                StudentKey = c.GetString(0)!,
                StudentPhone = c.GetString(1) ?? "",
                StudentName = c.GetString(2) ?? "",
                Status = c.GetString(3) ?? "حاضر",
                RecordDate = rd,
                HijriDate = c.IsNull(5) || string.IsNullOrEmpty(c.GetString(5)) ? ArabicHelper.ToHijriFromIso(rd) : c.GetString(5)!,
                RecordTime = c.GetString(6) ?? "",
                Fields = JsonSerializer.Deserialize<Dictionary<string, string>>(c.GetString(7) ?? "{}") ?? new(),
                RecitedVerses = c.IsNull(8) ? 0 : c.GetInt(8)
            });
        }
        return list;
    }

    public List<AttendanceRecord> GetStudentAttendanceInRange(StudentRecord student, string startDate, string endDate)
    {
        string targetKey = student.StudentKey;
        string targetComp = NormalizePersonCompact(student.Name);
        var aliasComps = student.GetAllKnownNames().Select(NormalizePersonCompact).ToHashSet();

        var list = new List<AttendanceRecord>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT StudentKey, StudentPhone, StudentName, Status, RecordDate, HijriDate, RecordTime, FieldsJson, RecitedVerses FROM Attendance WHERE RecordDate >= ? AND RecordDate <= ? ORDER BY RecordDate ASC",
            new[] { startDate, endDate });

        while (c != null && c.MoveToNext())
        {
            string rKey = c.GetString(0) ?? "";
            string rName = c.GetString(2) ?? "";
            string rComp = NormalizePersonCompact(rName);

            if (rKey != targetKey && rComp != targetComp && !aliasComps.Contains(rComp))
                continue;

            string rd = c.GetString(4) ?? "";
            list.Add(new AttendanceRecord
            {
                StudentKey = rKey,
                StudentPhone = c.GetString(1) ?? "",
                StudentName = rName,
                Status = c.GetString(3) ?? "حاضر",
                RecordDate = rd,
                HijriDate = c.IsNull(5) || string.IsNullOrEmpty(c.GetString(5)) ? ArabicHelper.ToHijriFromIso(rd) : c.GetString(5)!,
                RecordTime = c.GetString(6) ?? "",
                Fields = JsonSerializer.Deserialize<Dictionary<string, string>>(c.GetString(7) ?? "{}") ?? new(),
                RecitedVerses = c.IsNull(8) ? 0 : c.GetInt(8)
            });
        }
        return list;
    }

    public string GetStudentFirstAttendanceDate(StudentRecord student)
    {
        string targetKey = student.StudentKey;
        using var c = ReadableDatabase!.RawQuery(
            "SELECT MIN(RecordDate) FROM Attendance WHERE StudentKey = ?",
            new[] { targetKey });
        if (c != null && c.MoveToFirst() && !c.IsNull(0))
            return c.GetString(0) ?? "";
        return "";
    }

    public Dictionary<string, string> GetAllStudentsFirstAttendanceDates()
    {
        var map = new Dictionary<string, string>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT StudentKey, MIN(RecordDate) FROM Attendance GROUP BY StudentKey",
            null);
        while (c != null && c.MoveToNext())
        {
            string key = c.GetString(0) ?? "";
            string minDate = c.IsNull(1) ? "" : (c.GetString(1) ?? "");
            if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(minDate))
                map[key] = minDate;
        }
        return map;
    }

    public List<string> GetActiveDatesInRange(string startDate, string endDate, HashSet<int>? offDays = null, ISharedPreferences? prefs = null)
    {
        var dates = new List<string>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT DISTINCT RecordDate FROM Attendance WHERE RecordDate >= ? AND RecordDate <= ? ORDER BY RecordDate ASC",
            new[] { startDate, endDate });
        while (c != null && c.MoveToNext())
        {
            string d = c.GetString(0)!;
            if (!IsOffDay(d, offDays ?? new HashSet<int>(), prefs))
                dates.Add(d);
        }
        return dates;
    }

    public List<string> GetAllActiveDatesDescending(HashSet<int>? offDays = null, ISharedPreferences? prefs = null, int limit = 120)
    {
        var dates = new List<string>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT DISTINCT RecordDate FROM Attendance ORDER BY RecordDate DESC LIMIT ?",
            new[] { (limit * 2).ToString() });
        while (c != null && c.MoveToNext())
        {
            string d = c.GetString(0)!;
            if (!IsOffDay(d, offDays ?? new HashSet<int>(), prefs))
            {
                dates.Add(d);
                if (dates.Count >= limit) break;
            }
        }
        return dates;
    }

    public Dictionary<string, Dictionary<string, AttendanceRecord>> GetAttendanceInRangeGroupedByDate(string startDate, string endDate)
    {
        var map = new Dictionary<string, Dictionary<string, AttendanceRecord>>();
        using var c = ReadableDatabase!.RawQuery(
            "SELECT StudentKey, StudentPhone, StudentName, Status, RecordDate, HijriDate, RecordTime, FieldsJson, RecitedVerses FROM Attendance WHERE RecordDate >= ? AND RecordDate <= ?",
            new[] { startDate, endDate });

        while (c != null && c.MoveToNext())
        {
            string key = c.GetString(0) ?? "";
            string rd = c.GetString(4) ?? "";
            if (string.IsNullOrEmpty(rd)) continue;
            if (!map.TryGetValue(rd, out var dayDict))
            {
                dayDict = new Dictionary<string, AttendanceRecord>();
                map[rd] = dayDict;
            }
            dayDict[key] = new AttendanceRecord
            {
                StudentKey = key,
                StudentPhone = c.GetString(1) ?? "",
                StudentName = c.GetString(2) ?? "",
                Status = c.GetString(3) ?? "حاضر",
                RecordDate = rd,
                HijriDate = c.IsNull(5) || string.IsNullOrEmpty(c.GetString(5)) ? ArabicHelper.ToHijriFromIso(rd) : c.GetString(5)!,
                RecordTime = c.GetString(6) ?? "",
                Fields = JsonSerializer.Deserialize<Dictionary<string, string>>(c.GetString(7) ?? "{}") ?? new(),
                RecitedVerses = c.IsNull(8) ? 0 : c.GetInt(8)
            };
        }
        return map;
    }

    public int SpellCheckAllTajweedRecords(Context ctx)
    {
        var prefs = ctx.GetSharedPreferences("HalaqaPrefs", FileCreationMode.Private);
        string customDict = prefs?.GetString("CustomTajweedDict", "") ?? "";
        int fixedCount = 0;

        var toUpdate = new List<(int Id, string NewJson)>();
        using (var c = ReadableDatabase!.RawQuery("SELECT Id, FieldsJson FROM Attendance WHERE Status = 'حاضر'", null))
        {
            while (c != null && c.MoveToNext())
            {
                int id = c.GetInt(0);
                string rawJson = c.GetString(1) ?? "{}";
                if (!rawJson.Contains("التجويد")) continue;
                try
                {
                    var fields = JsonSerializer.Deserialize<Dictionary<string, string>>(rawJson);
                    if (fields != null && fields.TryGetValue("التجويد", out var oldVal) && !string.IsNullOrWhiteSpace(oldVal))
                    {
                        string newVal = TajweedSpellChecker.Correct(oldVal, customDict);
                        if (newVal != oldVal)
                        {
                            fields["التجويد"] = newVal;
                            toUpdate.Add((id, JsonSerializer.Serialize(fields)));
                        }
                    }
                }
                catch { }
            }
        }

        if (toUpdate.Count == 0) return 0;

        var wDb = WritableDatabase!;
        wDb.BeginTransaction();
        try
        {
            foreach (var item in toUpdate)
            {
                var v = new ContentValues();
                v.Put("FieldsJson", item.NewJson);
                wDb.Update("Attendance", v, "Id = ?", new[] { item.Id.ToString() });
                fixedCount++;
            }
            wDb.SetTransactionSuccessful();
        }
        finally
        {
            wDb.EndTransaction();
        }
        return fixedCount;
    }

    // ==================== نظام اختبارات الأجزاء ====================
    public static string ComputeExamGrade(double score, double maxScore)
    {
        if (maxScore <= 0) return "ممتاز";
        double pct = (score * 100.0) / maxScore;
        if (pct >= 90.0) return "ممتاز";
        if (pct >= 80.0) return "جيد جداً";
        if (pct >= 70.0) return "جيد";
        if (pct >= 60.0) return "مقبول";
        return "يحتاج إعادة";
    }

    public static string FormatJuzScopeLabel(List<int> juzList, string customScope = "")
    {
        if (!string.IsNullOrWhiteSpace(customScope)) return customScope.Trim();
        var sorted = juzList.Where(j => j >= 1 && j <= 30).Distinct().OrderBy(j => j).ToList();
        if (sorted.Count == 0) return "اختبار عام";
        if (sorted.Count == 30) return "القرآن الكريم كاملاً (30 جزءاً)";
        if (sorted.Count == 1) return $"{QuranParser.GetArabicJuzName(sorted[0])} ({sorted[0]})";

        bool contiguous = sorted[^1] - sorted[0] + 1 == sorted.Count;
        if (contiguous)
            return $"الأجزاء ({sorted[0]} إلى {sorted[^1]}) — {sorted.Count} أجزاء";

        return $"الأجزاء: {string.Join("، ", sorted)} ({sorted.Count} أجزاء)";
    }

    public int GetNextExamAttemptNumber(string studentKey, string scopeLabel)
    {
        try
        {
            using var c = ReadableDatabase!.RawQuery(
                "SELECT COALESCE(MAX(AttemptNumber), 0) + 1 FROM Exams WHERE StudentKey = ? AND ScopeLabel = ?",
                new[] { studentKey, scopeLabel });
            if (c != null && c.MoveToFirst()) return Math.Max(1, c.GetInt(0));
        }
        catch { }
        return 1;
    }

    public int AddExam(ExamRecord exam)
    {
        if (string.IsNullOrWhiteSpace(exam.ExamDate))
            exam.ExamDate = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(exam.HijriDate))
            exam.HijriDate = ArabicHelper.ToHijriFromIso(exam.ExamDate);
        if (string.IsNullOrWhiteSpace(exam.GradeLabel))
            exam.GradeLabel = ComputeExamGrade(exam.Score, exam.MaxScore);
        if (exam.AttemptNumber <= 0)
            exam.AttemptNumber = GetNextExamAttemptNumber(exam.StudentKey, exam.ScopeLabel);

        var v = new ContentValues();
        v.Put("StudentId", exam.StudentId);
        v.Put("StudentKey", exam.StudentKey);
        v.Put("StudentName", exam.StudentName);
        v.Put("ExamDate", exam.ExamDate);
        v.Put("HijriDate", exam.HijriDate);
        v.Put("JuzList", exam.JuzList);
        v.Put("ScopeLabel", exam.ScopeLabel);
        v.Put("AttemptNumber", exam.AttemptNumber);
        v.Put("Score", exam.Score);
        v.Put("MaxScore", exam.MaxScore);
        v.Put("GradeLabel", exam.GradeLabel);
        v.Put("HifzMistakes", exam.HifzMistakes);
        v.Put("AlertMistakes", exam.AlertMistakes);
        v.Put("TajweedMistakes", exam.TajweedMistakes);
        v.Put("Notes", exam.Notes ?? "");
        return (int)WritableDatabase!.Insert("Exams", null, v);
    }

    public void UpdateExam(ExamRecord exam)
    {
        if (exam.Id <= 0) return;
        exam.GradeLabel = ComputeExamGrade(exam.Score, exam.MaxScore);
        var v = new ContentValues();
        v.Put("ExamDate", exam.ExamDate);
        v.Put("HijriDate", string.IsNullOrWhiteSpace(exam.HijriDate) ? ArabicHelper.ToHijriFromIso(exam.ExamDate) : exam.HijriDate);
        v.Put("JuzList", exam.JuzList);
        v.Put("ScopeLabel", exam.ScopeLabel);
        v.Put("AttemptNumber", exam.AttemptNumber);
        v.Put("Score", exam.Score);
        v.Put("MaxScore", exam.MaxScore);
        v.Put("GradeLabel", exam.GradeLabel);
        v.Put("HifzMistakes", exam.HifzMistakes);
        v.Put("AlertMistakes", exam.AlertMistakes);
        v.Put("TajweedMistakes", exam.TajweedMistakes);
        v.Put("Notes", exam.Notes ?? "");
        WritableDatabase!.Update("Exams", v, "Id = ?", new[] { exam.Id.ToString() });
    }

    public void DeleteExam(int examId)
    {
        WritableDatabase!.Delete("Exams", "Id = ?", new[] { examId.ToString() });
    }

    public List<ExamRecord> GetAllExams(string? studentKey = null, int filterJuz = 0, string? startDate = null, string? endDate = null)
    {
        var list = new List<ExamRecord>();
        var whereParts = new List<string>();
        var args = new List<string>();

        if (!string.IsNullOrWhiteSpace(studentKey))
        {
            whereParts.Add("StudentKey = ?");
            args.Add(studentKey);
        }
        if (!string.IsNullOrWhiteSpace(startDate))
        {
            whereParts.Add("ExamDate >= ?");
            args.Add(startDate);
        }
        if (!string.IsNullOrWhiteSpace(endDate))
        {
            whereParts.Add("ExamDate <= ?");
            args.Add(endDate);
        }

        string whereSql = whereParts.Count > 0 ? ("WHERE " + string.Join(" AND ", whereParts)) : "";
        using var c = ReadableDatabase!.RawQuery(
            $"SELECT Id, StudentId, StudentKey, StudentName, ExamDate, HijriDate, JuzList, ScopeLabel, AttemptNumber, Score, MaxScore, GradeLabel, HifzMistakes, AlertMistakes, TajweedMistakes, Notes FROM Exams {whereSql} ORDER BY ExamDate DESC, Id DESC",
            args.Count > 0 ? args.ToArray() : null);

        while (c != null && c.MoveToNext())
        {
            var rec = new ExamRecord
            {
                Id = c.GetInt(0),
                StudentId = c.GetInt(1),
                StudentKey = c.GetString(2) ?? "",
                StudentName = c.GetString(3) ?? "",
                ExamDate = c.GetString(4) ?? "",
                HijriDate = c.GetString(5) ?? "",
                JuzList = c.GetString(6) ?? "",
                ScopeLabel = c.GetString(7) ?? "",
                AttemptNumber = c.GetInt(8),
                Score = c.GetDouble(9),
                MaxScore = c.GetDouble(10),
                GradeLabel = c.GetString(11) ?? "",
                HifzMistakes = c.GetInt(12),
                AlertMistakes = c.GetInt(13),
                TajweedMistakes = c.GetInt(14),
                Notes = c.IsNull(15) ? "" : (c.GetString(15) ?? "")
            };
            if (filterJuz >= 1 && filterJuz <= 30 && !rec.ParsedJuzNumbers().Contains(filterJuz))
                continue;
            list.Add(rec);
        }
        return list;
    }

    public HashSet<int> GetTestedJuzSetForStudent(string studentKey)
    {
        var set = new HashSet<int>();
        foreach (var ex in GetAllExams(studentKey: studentKey))
        {
            foreach (int j in ex.ParsedJuzNumbers()) set.Add(j);
        }
        return set;
    }

    public (List<int> MemorizedJuz, HashSet<int> TestedJuz, int Direction) GetStudentSmartExamJuzInfo(StudentRecord student)
    {
        var tested = GetTestedJuzSetForStudent(student.StudentKey);
        var records = GetStudentAttendanceInRange(student, "1900-01-01", "2999-12-31");
        var datedTasmee = records
            .Where(r => r.Status == "حاضر" && r.Fields.TryGetValue("التسميع", out var t) && !string.IsNullOrWhiteSpace(t) && t != "لم يُحدد")
            .OrderBy(r => r.RecordDate)
            .Select(r => (r.RecordDate, r.Fields["التسميع"]))
            .ToList();

        var mushaf = QuranParser.ComputeDetailedMushafJuzProgress(datedTasmee);
        var memorized = mushaf.Details
            .Where(d => d.State >= 1)
            .Select(d => d.JuzNumber)
            .OrderBy(j => j)
            .ToList();

        if (memorized.Count == 0 && student.LastSurahIndex >= 0)
        {
            int page = QuranParser.GetMushafPageForVerse(student.LastSurahIndex, Math.Max(1, student.LastVerse));
            int juzIdx = QuranParser.GetJuzFromPage(page);
            if (juzIdx >= 0 && juzIdx < 30)
            {
                int jNum = juzIdx + 1;
                if (jNum >= 15)
                {
                    for (int j = jNum; j <= 30; j++) memorized.Add(j);
                }
                else
                {
                    for (int j = 1; j <= jNum; j++) memorized.Add(j);
                }
            }
        }

        var hist = GetStudentRecitationHistoryInfo(student.StudentKey, student.Name, "9999-12-31");
        return (memorized, tested, hist.InferredDirection);
    }

    public (int AttendanceCount, int ExamsCount) GetArchiveCandidateStats(string cutoffIsoDate)
    {
        int attCnt = 0;
        int exCnt = 0;
        try
        {
            using var c1 = ReadableDatabase!.RawQuery("SELECT COUNT(*) FROM Attendance WHERE RecordDate < ?", new[] { cutoffIsoDate });
            if (c1 != null && c1.MoveToFirst()) attCnt = c1.GetInt(0);
            using var c2 = ReadableDatabase!.RawQuery("SELECT COUNT(*) FROM Exams WHERE ExamDate < ?", new[] { cutoffIsoDate });
            if (c2 != null && c2.MoveToFirst()) exCnt = c2.GetInt(0);
        }
        catch { }
        return (attCnt, exCnt);
    }

    public (byte[] ZipBytes, int ArchivedAttendance, int ArchivedExams) ArchiveOldRecordsBefore(string cutoffIsoDate, bool includeExams = true)
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"halaqa_archive_{Guid.NewGuid():N}.db");
        int archAtt = 0;
        int archEx = 0;
        byte[] dbBytes;

        SQLiteDatabase? archDb = null;
        try
        {
            archDb = SQLiteDatabase.OpenOrCreateDatabase(tempPath, null);
            OnCreate(archDb);

            archDb.BeginTransaction();
            try
            {
                using (var cs = ReadableDatabase!.RawQuery(
                    "SELECT Phone, Name, Aliases, LastSurahIndex, LastVerse, AddedDate, Category, Notes, FreezeStart, FreezeEnd FROM Students", null))
                {
                    while (cs != null && cs.MoveToNext())
                    {
                        var v = new ContentValues();
                        v.Put("Phone", cs.GetString(0) ?? "");
                        v.Put("Name", cs.GetString(1) ?? "");
                        v.Put("Aliases", cs.IsNull(2) ? "" : (cs.GetString(2) ?? ""));
                        v.Put("LastSurahIndex", cs.IsNull(3) ? -1 : cs.GetInt(3));
                        v.Put("LastVerse", cs.IsNull(4) ? 0 : cs.GetInt(4));
                        v.Put("AddedDate", cs.IsNull(5) ? "" : (cs.GetString(5) ?? ""));
                        v.Put("Category", cs.IsNull(6) ? "حفظ" : (cs.GetString(6) ?? "حفظ"));
                        v.Put("Notes", cs.IsNull(7) ? "" : (cs.GetString(7) ?? ""));
                        v.Put("FreezeStart", cs.IsNull(8) ? "" : (cs.GetString(8) ?? ""));
                        v.Put("FreezeEnd", cs.IsNull(9) ? "" : (cs.GetString(9) ?? ""));
                        archDb.InsertWithOnConflict("Students", null, v, Conflict.Ignore);
                    }
                }

                using (var ca = ReadableDatabase!.RawQuery(
                    "SELECT StudentKey, StudentPhone, StudentName, Status, RecordDate, HijriDate, RecordTime, FieldsJson, RecitedVerses FROM Attendance WHERE RecordDate < ?",
                    new[] { cutoffIsoDate }))
                {
                    while (ca != null && ca.MoveToNext())
                    {
                        var v = new ContentValues();
                        v.Put("StudentKey", ca.GetString(0) ?? "");
                        v.Put("StudentPhone", ca.GetString(1) ?? "");
                        v.Put("StudentName", ca.GetString(2) ?? "");
                        v.Put("Status", ca.GetString(3) ?? "حاضر");
                        v.Put("RecordDate", ca.GetString(4) ?? "");
                        v.Put("HijriDate", ca.IsNull(5) ? "" : (ca.GetString(5) ?? ""));
                        v.Put("RecordTime", ca.GetString(6) ?? "");
                        v.Put("FieldsJson", ca.GetString(7) ?? "{}");
                        v.Put("RecitedVerses", ca.IsNull(8) ? 0 : ca.GetInt(8));
                        archDb.InsertWithOnConflict("Attendance", null, v, Conflict.Replace);
                        archAtt++;
                    }
                }

                if (includeExams)
                {
                    using var ce = ReadableDatabase!.RawQuery(
                        "SELECT StudentId, StudentKey, StudentName, ExamDate, HijriDate, JuzList, ScopeLabel, AttemptNumber, Score, MaxScore, GradeLabel, HifzMistakes, AlertMistakes, TajweedMistakes, Notes FROM Exams WHERE ExamDate < ?",
                        new[] { cutoffIsoDate });
                    while (ce != null && ce.MoveToNext())
                    {
                        var v = new ContentValues();
                        v.Put("StudentId", ce.GetInt(0));
                        v.Put("StudentKey", ce.GetString(1) ?? "");
                        v.Put("StudentName", ce.GetString(2) ?? "");
                        v.Put("ExamDate", ce.GetString(3) ?? "");
                        v.Put("HijriDate", ce.IsNull(4) ? "" : (ce.GetString(4) ?? ""));
                        v.Put("JuzList", ce.IsNull(5) ? "" : (ce.GetString(5) ?? ""));
                        v.Put("ScopeLabel", ce.GetString(6) ?? "");
                        v.Put("AttemptNumber", ce.GetInt(7));
                        v.Put("Score", ce.GetDouble(8));
                        v.Put("MaxScore", ce.GetDouble(9));
                        v.Put("GradeLabel", ce.IsNull(10) ? "" : (ce.GetString(10) ?? ""));
                        v.Put("HifzMistakes", ce.GetInt(11));
                        v.Put("AlertMistakes", ce.GetInt(12));
                        v.Put("TajweedMistakes", ce.GetInt(13));
                        v.Put("Notes", ce.IsNull(14) ? "" : (ce.GetString(14) ?? ""));
                        archDb.Insert("Exams", null, v);
                        archEx++;
                    }
                }

                archDb.SetTransactionSuccessful();
            }
            finally
            {
                archDb.EndTransaction();
            }

            archDb.Close();
            archDb.Dispose();
            archDb = null;

            dbBytes = File.ReadAllBytes(tempPath);
        }
        finally
        {
            try { archDb?.Close(); } catch { }
            try { archDb?.Dispose(); } catch { }
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }

        var wDb = WritableDatabase!;
        wDb.BeginTransaction();
        try
        {
            wDb.Delete("Attendance", "RecordDate < ?", new[] { cutoffIsoDate });
            if (includeExams)
                wDb.Delete("Exams", "ExamDate < ?", new[] { cutoffIsoDate });
            wDb.SetTransactionSuccessful();
        }
        finally
        {
            wDb.EndTransaction();
        }

        try
        {
            using var ck = wDb.RawQuery("PRAGMA wal_checkpoint(TRUNCATE)", null);
            ck?.MoveToFirst();
            wDb.ExecSQL("VACUUM");
        }
        catch { }

        string readme = $"أرشيف محضر الحلقة القرآنية\nتاريخ الأرشفة: {DateTime.Now:yyyy-MM-dd HH:mm}\nالسجلات الأقدم من: {cutoffIsoDate}\nسجلات الحضور المؤرشفة: {archAtt}\nسجلات الاختبارات المؤرشفة: {archEx}\nيمكنك دمج ملف قاعدة البيانات المرفق لاحقاً من الإعدادات عند الحاجة.";
        byte[] readmeBytes = Encoding.UTF8.GetBytes(readme);

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var eDb = zip.CreateEntry($"HalaqaArchive_Before_{cutoffIsoDate}.db", CompressionLevel.Optimal);
            using (var s = eDb.Open()) s.Write(dbBytes, 0, dbBytes.Length);

            var eTxt = zip.CreateEntry("ArchiveInfo.txt", CompressionLevel.Optimal);
            using (var s = eTxt.Open()) s.Write(readmeBytes, 0, readmeBytes.Length);
        }
        return (ms.ToArray(), archAtt, archEx);
    }

    public static string GetSecurityPin(ISharedPreferences? prefs) =>
        prefs?.GetString("SecurityPinCode", "")?.Trim() ?? "";

    public static void SetSecurityPin(ISharedPreferences? prefs, string pin)
    {
        if (prefs == null) return;
        string clean = (pin ?? "").Trim();
        var ed = prefs.Edit();
        ed?.PutString("SecurityPinCode", clean);
        if (string.IsNullOrEmpty(clean))
        {
            ed?.PutBoolean("PinLockEditMode", false);
            ed?.PutBoolean("PinLockFullApp", false);
        }
        ed?.Apply();
    }

    public static bool HasSecurityPin(ISharedPreferences? prefs) =>
        GetSecurityPin(prefs).Length >= 4;

    public static bool IsPinLockEditEnabled(ISharedPreferences? prefs) =>
        HasSecurityPin(prefs) && (prefs?.GetBoolean("PinLockEditMode", false) ?? false);

    public static bool IsPinLockAppEnabled(ISharedPreferences? prefs) =>
        HasSecurityPin(prefs) && (prefs?.GetBoolean("PinLockFullApp", false) ?? false);

    public static bool VerifySecurityPin(ISharedPreferences? prefs, string? input)
    {
        string saved = GetSecurityPin(prefs);
        return !string.IsNullOrEmpty(saved) && string.Equals(saved, (input ?? "").Trim(), StringComparison.Ordinal);
    }

    public Dictionary<string, int> ComputeConsecutiveAbsencesUpTo(string targetDate, List<StudentRecord> students, HashSet<int> offDays, ISharedPreferences? prefs = null)
    {
        var result = new Dictionary<string, int>();
        var activeDates = new List<string>();
        using (var c = ReadableDatabase!.RawQuery(
            "SELECT DISTINCT RecordDate FROM Attendance WHERE RecordDate <= ? ORDER BY RecordDate DESC",
            new[] { targetDate }))
        {
            while (c != null && c.MoveToNext())
            {
                string d = c.GetString(0)!;
                if (!IsOffDay(d, offDays, prefs)) activeDates.Add(d);
            }
        }

        if (activeDates.Count < 2) return result;

        int absenceMode = GetAbsenceStartMode(prefs);
        var firstDatesMap = absenceMode > 0 ? GetAllStudentsFirstAttendanceDates() : new Dictionary<string, string>();

        var lastAttendedMap = new Dictionary<string, string>();
        using (var cLast = ReadableDatabase!.RawQuery(
            "SELECT StudentKey, MAX(RecordDate) FROM Attendance WHERE RecordDate <= ? AND (Status = 'حاضر' OR Status = 'مستأذن') GROUP BY StudentKey",
            new[] { targetDate }))
        {
            while (cLast != null && cLast.MoveToNext())
            {
                string k = cLast.GetString(0) ?? "";
                string d = cLast.IsNull(1) ? "" : (cLast.GetString(1) ?? "");
                if (!string.IsNullOrEmpty(k) && !string.IsNullOrEmpty(d))
                    lastAttendedMap[k] = d;
            }
        }

        foreach (var st in students)
        {
            firstDatesMap.TryGetValue(st.StudentKey, out var firstAtt);
            string effStart = ResolveStudentEffectiveStartDate(st, firstAtt, absenceMode);
            lastAttendedMap.TryGetValue(st.StudentKey, out var lastAtt);

            int streak = 0;
            foreach (var d in activeDates)
            {
                if (!string.IsNullOrEmpty(lastAtt) && string.CompareOrdinal(d, lastAtt) <= 0)
                    break;
                if (!string.IsNullOrEmpty(effStart) && string.CompareOrdinal(d, effStart) < 0)
                    break;
                if (st.IsFrozenOnDate(d))
                    continue;
                streak++;
            }
            if (streak >= 2) result[st.StudentKey] = streak;
        }
        return result;
    }

    public int ComputeConsecutiveAbsenceForStudent(StudentRecord st, string upToDate, HashSet<int> offDays, ISharedPreferences? prefs = null)
    {
        var map = ComputeConsecutiveAbsencesUpTo(upToDate, new List<StudentRecord> { st }, offDays, prefs);
        return map.TryGetValue(st.StudentKey, out var streak) ? streak : 0;
    }

    public byte[] ExportRawDatabaseBytes()
    {
        var db = WritableDatabase!;
        try
        {
            using var c = db.RawQuery("PRAGMA wal_checkpoint(TRUNCATE)", null);
            c?.MoveToFirst();
        }
        catch { }

        string dbPath = db.Path!;
        return File.ReadAllBytes(dbPath);
    }

    public bool RestoreRawDatabaseBytes(byte[] data)
    {
        if (data.Length < 16 || Encoding.ASCII.GetString(data, 0, 15) != "SQLite format 3")
            return false;
        string dbPath = WritableDatabase!.Path!;
        Close();
        try { if (File.Exists(dbPath + "-wal")) File.Delete(dbPath + "-wal"); } catch { }
        try { if (File.Exists(dbPath + "-shm")) File.Delete(dbPath + "-shm"); } catch { }
        File.WriteAllBytes(dbPath, data);
        return true;
    }

    public byte[] ExportFullBackupZipBytes(ISharedPreferences prefs)
    {
        byte[] dbBytes = ExportRawDatabaseBytes();
        string settingsJson = ExportSettingsJson(prefs);
        byte[] settingsBytes = Encoding.UTF8.GetBytes(settingsJson);

        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var dbEntry = zip.CreateEntry("HalaqaDB.db", CompressionLevel.Optimal);
            using (var s = dbEntry.Open()) s.Write(dbBytes, 0, dbBytes.Length);

            var setEntry = zip.CreateEntry("HalaqaSettings.json", CompressionLevel.Optimal);
            using (var s = setEntry.Open()) s.Write(settingsBytes, 0, settingsBytes.Length);
        }
        return ms.ToArray();
    }

    public (bool Success, string Summary) RestoreFullBackupZipBytes(ISharedPreferences prefs, byte[] zipBytes)
    {
        try
        {
            using var ms = new MemoryStream(zipBytes);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);

            var dbEntry = zip.GetEntry("HalaqaDB.db") ?? zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".db", StringComparison.OrdinalIgnoreCase));
            var setEntry = zip.GetEntry("HalaqaSettings.json") ?? zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase));

            if (dbEntry == null && setEntry == null)
                return (false, "ملف الأرشيف لا يحتوي على قاعدة بيانات أو إعدادات.");

            var parts = new List<string>();
            if (dbEntry != null)
            {
                using var dbs = dbEntry.Open();
                using var dbMs = new MemoryStream();
                dbs.CopyTo(dbMs);
                bool okDb = RestoreRawDatabaseBytes(dbMs.ToArray());
                parts.Add(okDb ? "✅ تمت استعادة قاعدة البيانات (الطلاب والسجلات)" : "⚠️ تعذرت استعادة قاعدة البيانات");
            }

            if (setEntry != null)
            {
                using var sr = new StreamReader(setEntry.Open(), Encoding.UTF8);
                string json = sr.ReadToEnd();
                var (okS, cntS, msgS) = ImportSettingsJson(prefs, json);
                parts.Add(okS ? $"✅ تمت استعادة الإعدادات والقوالب ({cntS} إعداداً)" : $"⚠️ {msgS}");
            }

            return (true, string.Join("\n", parts));
        }
        catch (Exception ex)
        {
            return (false, $"حدث خطأ أثناء استعادة النسخة الشاملة: {ex.Message}");
        }
    }
}

// ============================================================
// 5. أداة جهات الاتصال
// ============================================================
public static class ContactsHelper
{
    public static bool HasPermission(Context ctx) =>
        ctx.CheckSelfPermission(Android.Manifest.Permission.ReadContacts) == Permission.Granted;

    public static List<(string Name, string Phone)> LoadAllContacts(Context ctx)
    {
        var map = new Dictionary<string, (string Name, string Phone)>();
        if (!HasPermission(ctx)) return new();

        try
        {
            using var cursor = ctx.ContentResolver?.Query(
                ContactsContract.CommonDataKinds.Phone.ContentUri!,
                new[] { "display_name", "data1" },
                null, null, "display_name ASC");

            while (cursor != null && cursor.MoveToNext())
            {
                string name = AppDatabase.CleanPersonDisplayName(cursor.GetString(0));
                string cleanPhone = ArabicHelper.CleanPhone(cursor.GetString(1));
                string key = ArabicHelper.Last9Digits(cleanPhone);

                if (!string.IsNullOrWhiteSpace(name) && key.Length >= 7 && !map.ContainsKey(key))
                    map[key] = (name, cleanPhone);
            }
        }
        catch { }

        return map.Values.OrderBy(x => x.Name).ToList();
    }

    private static readonly object ContactsCacheLock = new();
    private static Dictionary<string, string>? _normNameToPhoneCache;
    private static long _contactsCacheLoadedMs = 0;

    public static string? FindPhoneByContactName(Context ctx, string contactName)
    {
        if (!HasPermission(ctx) || string.IsNullOrWhiteSpace(contactName)) return null;
        string targetNorm = AppDatabase.NormalizePersonName(contactName);
        if (string.IsNullOrEmpty(targetNorm)) return null;

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Dictionary<string, string> cache;
        lock (ContactsCacheLock)
        {
            if (_normNameToPhoneCache == null || (nowMs - _contactsCacheLoadedMs) > 5 * 60 * 1000L)
            {
                var fresh = new Dictionary<string, string>();
                try
                {
                    using var cursor = ctx.ContentResolver?.Query(
                        ContactsContract.CommonDataKinds.Phone.ContentUri!,
                        new[] { "display_name", "data1" },
                        null, null, null);

                    while (cursor != null && cursor.MoveToNext())
                    {
                        string norm = AppDatabase.NormalizePersonName(cursor.GetString(0));
                        string phone = ArabicHelper.CleanPhone(cursor.GetString(1));
                        if (!string.IsNullOrEmpty(norm) && phone.Length >= 7 && !fresh.ContainsKey(norm))
                            fresh[norm] = phone;
                    }
                }
                catch { }
                _normNameToPhoneCache = fresh;
                _contactsCacheLoadedMs = nowMs;
            }
            cache = _normNameToPhoneCache;
        }

        return cache.TryGetValue(targetNorm, out var found) ? found : null;
    }
}
