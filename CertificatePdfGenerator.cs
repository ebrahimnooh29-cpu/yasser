#pragma warning disable CS0618, CA1416, CA1422

using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Pdf;
using Android.OS;
using Android.Print;
using Android.Views;
using Android.Webkit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace HalaqaAttendance;

public sealed class CertificateData
{
    public string StudentName { get; set; } = "";
    public string StudentPhone { get; set; } = "";
    public string StudentLevel { get; set; } = "";
    public string StudentNotes { get; set; } = "";
    public string HalaqaName { get; set; } = "";
    public string SheikhName { get; set; } = "";
    public string RankTitle { get; set; } = "🥇 المركز الأول";
    public string BodyText { get; set; } = "";
    public string PeriodText { get; set; } = "";
    public string PeriodStart { get; set; } = "";
    public string PeriodEnd { get; set; } = "";
    public string VersesText { get; set; } = "";
    public string VersesCountText { get; set; } = "";
    public string PagesCountText { get; set; } = "";
    public string JuzCountText { get; set; } = "";
    public string LastSurahText { get; set; } = "";
    public string LastVerseText { get; set; } = "";
    public string StartRecitation { get; set; } = "-";
    public string EndRecitation { get; set; } = "-";
    public string TalqeenText { get; set; } = "";
    public string TasmeeText { get; set; } = "";
    public string IndivReviewText { get; set; } = "";
    public string GroupReviewText { get; set; } = "";
    public string TajweedText { get; set; } = "";
    public string AttendanceText { get; set; } = "";
    public string AttendanceRateText { get; set; } = "";
    public string PresentDaysText { get; set; } = "";
    public string TotalDaysText { get; set; } = "";
    public string AbsentDaysText { get; set; } = "";
    public string DayName { get; set; } = "";
    public string HijriDate { get; set; } = "";
    public string HijriDateText { get; set; } = "";
    public string GregorianDate { get; set; } = "";
    public string CurrentTimeText { get; set; } = "";
    public string CompletedSurah { get; set; } = "";
    public string CompletedJuz { get; set; } = "";
    public string ExamScoreText { get; set; } = "";
    public string ExamGradeText { get; set; } = "";
    public string ExamScopeText { get; set; } = "";
    public string LogoDataUri { get; set; } = "";
    public string SignatureDataUri { get; set; } = "";
    public string StampDataUri { get; set; } = "";
    public bool ShowLogo { get; set; } = true;
    public bool ShowSignature { get; set; } = true;
    public bool ShowStamp { get; set; } = true;
    public bool WhiteBackground { get; set; } = false;
    public bool ShowPeriod { get; set; } = true;
    public bool ShowVerses { get; set; } = true;
    public bool ShowAttendance { get; set; } = true;
    public bool EnableDecoration { get; set; } = true;
    public bool ShowTashkeel { get; set; } = true;
    public string HeaderFontKey { get; set; } = "template";
    public string StudentFontKey { get; set; } = "template";
    public string BodyFontKey { get; set; } = "template";
    public string FooterFontKey { get; set; } = "template";
}

public sealed class CertificateFontOption
{
    public string Key { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string CssFamily { get; init; } = "";
    public string AssetFileName { get; init; } = "";
}

public sealed class CertificateVisualConfig
{
    public int ThemeIndex { get; set; } = 0; // 0: أخضر وذهبي | 1: كحلي وذهبي | 2: بني تراثي | 3: بنفسجي وذهبي
    public string TopVerse { get; set; } = "«خَيْرُكُمْ مَنْ تَعَلَّمَ الْقُرْآنَ وَعَلَّمَهُ»";
    public string MainTitle { get; set; } = "شهادة شكر وتقدير";
    public string IntroLine { get; set; } = "تتقدّم إدارة الحلقة بخالص الشكر والتقدير للطالب المتميّز:";
    public string SealLine1 { get; set; } = "حفظ ومراجعة";
    public string SealLine2 { get; set; } = "★ ★ ★";
    public string SealLine3 { get; set; } = "إتقان";
    public string TeacherLabel { get; set; } = "معلم / شيخ الحلقة";
    public string DateLabel { get; set; } = "تاريخ الإصدار";
    public bool ShowHalaqaPill { get; set; } = true;
    public bool ShowStatsStrip { get; set; } = true;
    public bool ShowSeal { get; set; } = true;
    public bool ShowFooter { get; set; } = true;
}

public static class CertificatePdfGenerator
{
    public const string DefaultTemplateName = "القالب الافتراضي (الأخضر والذهبي)";
    public const string AssetBaseUrl = "file:///android_asset/";
    public const string FontKeyTemplate = "template";
    public const string FontKeySystem = "system";
    public const string AssetLogoFile = "cert_logo.png";
    public const string AssetSignatureFile = "cert_signature.png";
    public const string AssetStampFile = "cert_stamp.png";

    private static string GetAssetPath(Context ctx, string fileName)
    {
        string dir = System.IO.Path.Combine(ctx.FilesDir!.AbsolutePath, "cert_assets");
        Directory.CreateDirectory(dir);
        return System.IO.Path.Combine(dir, fileName);
    }

    public static bool HasCertAsset(Context ctx, string fileName)
    {
        try { return File.Exists(GetAssetPath(ctx, fileName)); }
        catch { return false; }
    }

    public static string LoadCertAssetDataUri(Context ctx, string fileName)
    {
        try
        {
            string p = GetAssetPath(ctx, fileName);
            if (!File.Exists(p)) return "";
            byte[] bytes = File.ReadAllBytes(p);
            if (bytes.Length == 0) return "";
            return "data:image/png;base64," + Convert.ToBase64String(bytes);
        }
        catch { return ""; }
    }

    public static bool SaveResizedCertAssetPng(Context ctx, Android.Net.Uri uri, string fileName, int maxDim = 360)
    {
        try
        {
            using var s = ctx.ContentResolver?.OpenInputStream(uri);
            if (s == null) return false;
            using var orig = BitmapFactory.DecodeStream(s);
            if (orig == null) return false;

            int w = orig.Width;
            int h = orig.Height;
            Bitmap toSave = orig;
            bool createdScaled = false;
            if (w > maxDim || h > maxDim)
            {
                float ratio = Math.Min((float)maxDim / w, (float)maxDim / h);
                int nw = Math.Max(1, (int)Math.Round(w * ratio));
                int nh = Math.Max(1, (int)Math.Round(h * ratio));
                toSave = Bitmap.CreateScaledBitmap(orig, nw, nh, true)!;
                createdScaled = true;
            }
            try
            {
                using var ms = new MemoryStream();
                toSave.Compress(Bitmap.CompressFormat.Png!, 95, ms);
                File.WriteAllBytes(GetAssetPath(ctx, fileName), ms.ToArray());
                return true;
            }
            finally
            {
                if (createdScaled) toSave.Dispose();
            }
        }
        catch { return false; }
    }

    public static void DeleteCertAsset(Context ctx, string fileName)
    {
        try
        {
            string p = GetAssetPath(ctx, fileName);
            if (File.Exists(p)) File.Delete(p);
        }
        catch { }
    }

    private static readonly CertificateFontOption[] KnownEmbeddedFonts =
    {
        new() { Key = "amiri", DisplayName = "الأميري — نسخ تراثي مشكّل (Amiri)", CssFamily = "Amiri", AssetFileName = "amiri.ttf" },
        new() { Key = "aref_ruqaa", DisplayName = "عارف رقعة — رقعة مزخرف (Aref Ruqaa)", CssFamily = "Aref Ruqaa", AssetFileName = "aref_ruqaa.ttf" },
        new() { Key = "reem_kufi", DisplayName = "ريم كوفي — كوفي هندسي (Reem Kufi)", CssFamily = "Reem Kufi", AssetFileName = "reem_kufi.ttf" },
        new() { Key = "cairo", DisplayName = "القاهرة — هندسي عصري (Cairo)", CssFamily = "Cairo", AssetFileName = "cairo.ttf" },
        new() { Key = "tajawal", DisplayName = "تجوّل — عصري ناعم (Tajawal)", CssFamily = "Tajawal", AssetFileName = "tajawal.ttf" },
        new() { Key = "rakkas", DisplayName = "رقّاص — عنوان زخرفي بارز (Rakkas)", CssFamily = "Rakkas", AssetFileName = "rakkas.ttf" },
        new() { Key = "marhey", DisplayName = "مرحي — احتفائي ودود (Marhey)", CssFamily = "Marhey", AssetFileName = "marhey.ttf" },
        new() { Key = "scheherazade", DisplayName = "شهرزاد — نسخ مصحفي (Scheherazade)", CssFamily = "Scheherazade New", AssetFileName = "scheherazade.ttf" },
        new() { Key = "lateef", DisplayName = "لطيف — نسخ هادئ (Lateef)", CssFamily = "Lateef", AssetFileName = "lateef.ttf" },
        new() { Key = "almarai", DisplayName = "المراعي — رسمي واضح (Almarai)", CssFamily = "Almarai", AssetFileName = "almarai.ttf" },
        new() { Key = "noto_nastaliq", DisplayName = "نستعليق — خط فني مزخرف (Noto Nastaliq)", CssFamily = "Noto Nastaliq Urdu", AssetFileName = "noto_nastaliq.ttf" },
        new() { Key = "noto_naskh", DisplayName = "نوتو نسخ — نسخ واضح (Noto Naskh)", CssFamily = "Noto Naskh Arabic", AssetFileName = "noto_naskh.ttf" },
        new() { Key = "noto_kufi", DisplayName = "نوتو كوفي — كوفي حديث (Noto Kufi)", CssFamily = "Noto Kufi Arabic", AssetFileName = "noto_kufi.ttf" },
        new() { Key = "noto_sans", DisplayName = "نوتو عصري — بسيط وواضح (Noto Sans)", CssFamily = "Noto Sans Arabic", AssetFileName = "noto_sans.ttf" }
    };

    private static List<CertificateFontOption>? _cachedAvailableFonts;
    private static readonly Regex TashkeelRegex = new Regex("[\u064B-\u065F\u0670]", RegexOptions.Compiled);

    public static List<CertificateFontOption> GetAvailableFonts(Context? context)
    {
        if (_cachedAvailableFonts != null) return _cachedAvailableFonts;

        var result = new List<CertificateFontOption>
        {
            new() { Key = FontKeyTemplate, DisplayName = "✨ خط القالب الافتراضي", CssFamily = "", AssetFileName = "" }
        };

        var presentFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var listed = context?.Assets?.List("fonts");
            if (listed != null)
            {
                foreach (var fn in listed)
                    if (!string.IsNullOrWhiteSpace(fn)) presentFiles.Add(fn.Trim());
            }
        }
        catch { }

        var matchedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var opt in KnownEmbeddedFonts)
        {
            if (presentFiles.Count == 0 || presentFiles.Contains(opt.AssetFileName))
            {
                if (presentFiles.Contains(opt.AssetFileName))
                {
                    result.Add(opt);
                    matchedFiles.Add(opt.AssetFileName);
                }
            }
        }

        // دعم تلقائي لأي خط عربي إضافي يضعه المستخدم لاحقاً في Assets/fonts
        foreach (var fn in presentFiles.OrderBy(x => x))
        {
            if (matchedFiles.Contains(fn)) continue;
            if (!fn.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) &&
                !fn.EndsWith(".otf", StringComparison.OrdinalIgnoreCase)) continue;
            string stem = System.IO.Path.GetFileNameWithoutExtension(fn);
            string safeKey = "custom_" + Regex.Replace(stem.ToLowerInvariant(), "[^a-z0-9_]", "_");
            result.Add(new CertificateFontOption
            {
                Key = safeKey,
                DisplayName = $"🖋️ خط مدمج ({stem})",
                CssFamily = stem,
                AssetFileName = fn
            });
        }

        result.Add(new CertificateFontOption
        {
            Key = FontKeySystem,
            DisplayName = "📱 خط النظام العادي",
            CssFamily = "sans-serif",
            AssetFileName = ""
        });

        if (context != null)
            _cachedAvailableFonts = result;

        return result;
    }

    public static string GetFontDisplayName(Context? context, string? key)
    {
        string k = string.IsNullOrWhiteSpace(key) ? FontKeyTemplate : key.Trim();
        var list = GetAvailableFonts(context);
        return list.FirstOrDefault(f => f.Key == k)?.DisplayName ?? "✨ خط القالب الافتراضي";
    }

    private static string ResolveCssFamily(List<CertificateFontOption> available, string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key == FontKeyTemplate) return "";
        if (key == FontKeySystem) return "\"Segoe UI\", Tahoma, Arial, sans-serif";
        var found = available.FirstOrDefault(f => f.Key == key);
        if (found == null || string.IsNullOrWhiteSpace(found.CssFamily)) return "";
        return $"\"{found.CssFamily}\", \"Amiri\", \"Noto Naskh Arabic\", serif";
    }

    private static string BuildEmbeddedFontsCss(CertificateData data, Context? context)
    {
        var available = GetAvailableFonts(context);
        var sb = new StringBuilder();
        sb.AppendLine("<style id=\"halaqa-embedded-fonts\">");

        foreach (var opt in available)
        {
            if (string.IsNullOrWhiteSpace(opt.AssetFileName) || string.IsNullOrWhiteSpace(opt.CssFamily)) continue;
            string fmt = opt.AssetFileName.EndsWith(".otf", StringComparison.OrdinalIgnoreCase) ? "opentype" : "truetype";
            sb.AppendLine($"@font-face {{ font-family: \"{opt.CssFamily}\"; src: url(\"fonts/{opt.AssetFileName}\") format(\"{fmt}\"); font-weight: 100 900; font-style: normal; font-display: swap; }}");
        }

        string hFam = ResolveCssFamily(available, data.HeaderFontKey);
        string sFam = ResolveCssFamily(available, data.StudentFontKey);
        string bFam = ResolveCssFamily(available, data.BodyFontKey);
        string fFam = ResolveCssFamily(available, data.FooterFontKey);

        if (!string.IsNullOrEmpty(hFam))
        {
            sb.AppendLine($"h1, .main-title, .cert-title, .title, .doc-h1, .big-title, .top-verse, .top-basmalah, .arch-top, .verse, .vrs, .sky-vrs, .hb-vrs, .kicker, .eyebrow, .halaqa-pill, .halaqa-badge, .halaqa-ribbon, .halaqa-lbl, .hero-halaqa, .hlq, .hlq-name, .hlq-pill, .hb-hlq, .sky-hlq, .hlq-banner, .meta-hlq, .hq-f-header {{ font-family: {hFam} !important; }}");
        }
        if (!string.IsNullOrEmpty(sFam))
        {
            sb.AppendLine($".student-name, .student, .st-name, .hq-f-student {{ font-family: {sFam} !important; }}");
        }
        if (!string.IsNullOrEmpty(bFam))
        {
            sb.AppendLine($".body-text, .body-txt, .body-p, .body-copy, .desc, .intro-line, .intro, .pre, .rank-badge, .rank-pill, .rank-tag, .rank, .rank-bar, .hq-f-body {{ font-family: {bFam} !important; }}");
        }
        if (!string.IsNullOrEmpty(fFam))
        {
            sb.AppendLine($".stats-strip, .stats-strip *, .cert-footer, .cert-footer *, .footer, .footer *, .foot, .foot *, .sig-row, .sig-row *, .hero-dates, .hero-dates *, .seal, .seal *, .hq-f-footer {{ font-family: {fFam} !important; }}");
        }

        sb.AppendLine("</style>");
        return sb.ToString();
    }

    private static string StripTashkeelFromBodyText(string html)
    {
        int bodyIdx = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
        if (bodyIdx < 0) return TashkeelRegex.Replace(html, "");
        string headPart = html.Substring(0, bodyIdx);
        string bodyPart = html.Substring(bodyIdx);
        // حذف التشكيل فقط داخل النصوص الظاهرة بين الوسوم دون المساس بالوسوم أو الخصائص
        string cleanedBody = Regex.Replace(bodyPart, ">([^<]+)<", m =>
        {
            string inner = m.Groups[1].Value;
            return ">" + TashkeelRegex.Replace(inner, "") + "<";
        });
        return headPart + cleanedBody;
    }

    public static readonly string[] ThemeNames =
    {
        "الأخضر والذهبي (الكلاسيكي)",
        "الكحلي والذهبي (الرسمي)",
        "البني التراثي والذهبي",
        "البنفسجي الملكي والذهبي"
    };

    private static readonly (string Primary, string Accent, string SoftBg, string CreamBg)[] Themes =
    {
        ("#1B5E20", "#C5A059", "rgba(27, 94, 32, 0.06)", "#FCF9F2"),
        ("#1A365D", "#C5A059", "rgba(26, 54, 93, 0.06)", "#F8FAFC"),
        ("#5D4037", "#C5A059", "rgba(93, 64, 55, 0.06)", "#FBF8F3"),
        ("#4A148C", "#C5A059", "rgba(74, 20, 140, 0.06)", "#FAF7FC")
    };

    public static string DefaultHtmlTemplate => BuildHtmlFromVisualConfig(new CertificateVisualConfig());
    private static readonly (string Dark1, string Dark2, string Dark3, string Mid, string Accent, string Accent2, string SoftBg, string CreamBg, string ChipBg, string ChipFg)[] CustomTemplatePalettes =
    {
        ("#14532D", "#1B5E20", "#064E3B", "#15803D", "#C5A059", "#D97706", "#F0FDF4", "#FCF9F2", "#FEF3C7", "#92400E"),
        ("#0F172A", "#1E3A8A", "#172554", "#1D4ED8", "#D4AF37", "#B45309", "#EFF6FF", "#F8FAFC", "#FEF3C7", "#78350F"),
        ("#451A03", "#5D4037", "#78350F", "#92400E", "#C5A059", "#D97706", "#FFFBEB", "#FBF8F3", "#FEF3C7", "#78350F"),
        ("#2E1065", "#4C1D95", "#3B0764", "#6D28D9", "#D4AF37", "#C084FC", "#FAF5FF", "#FAF7FC", "#F3E8FF", "#3B0764")
    };

    private static readonly string[] PrimaryHexPaletteTokens =
    {
        "#14532D", "#1B5E20", "#064E3B", "#022C22", "#065F46", "#134E4A", "#042F2E", "#115E59", "#0D9488", "#0F766E",
        "#0F172A", "#1E3A8A", "#172554", "#09152E", "#1E40AF", "#0C4A6E", "#1E3A5F", "#0F2540", "#1E1B4B",
        "#451A03", "#5D4037", "#78350F", "#7C2D12", "#92400E", "#365314",
        "#2E1065", "#4C1D95", "#3B0764", "#6D28D9", "#581C2F", "#881337", "#9D174D", "#6B21A8", "#4A148C"
    };

    private static readonly string[] AccentHexPaletteTokens =
    {
        "#C5A059", "#D4AF37", "#D97706", "#B45309", "#F59E0B", "#CA8A04", "#A16207", "#E5A97C", "#C084FC", "#F3D98B", "#9A6B26"
    };

    private static readonly Regex HexColorTokenRegex = new(
        @"#(?:14532D|1B5E20|064E3B|022C22|065F46|134E4A|042F2E|115E59|0D9488|0F766E|0F172A|1E3A8A|172554|09152E|1E40AF|0C4A6E|1E3A5F|0F2540|1E1B4B|451A03|5D4037|78350F|7C2D12|92400E|365314|2E1065|4C1D95|3B0764|6D28D9|581C2F|881337|9D174D|6B21A8|4A148C|C5A059|D4AF37|D97706|B45309|F59E0B|CA8A04|A16207|E5A97C|C084FC|F3D98B|9A6B26)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string ApplyThemePaletteToTemplateHtml(string html, int themeIndex)
    {
        if (string.IsNullOrWhiteSpace(html)) return html;
        int ti = Math.Clamp(themeIndex, 0, CustomTemplatePalettes.Length - 1);
        var pal = CustomTemplatePalettes[ti];

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < PrimaryHexPaletteTokens.Length; i++)
        {
            string target = (i % 3) switch
            {
                0 => pal.Dark1,
                1 => pal.Dark2,
                _ => pal.Mid
            };
            map[PrimaryHexPaletteTokens[i]] = target;
        }
        for (int i = 0; i < AccentHexPaletteTokens.Length; i++)
        {
            map[AccentHexPaletteTokens[i]] = (i % 2 == 0) ? pal.Accent : pal.Accent2;
        }

        string updated = HexColorTokenRegex.Replace(html, m => map.TryGetValue(m.Value, out var rep) ? rep : m.Value);
        var cfg = ExtractVisualConfig(updated);
        cfg.ThemeIndex = ti;
        string cfgJson = JsonSerializer.Serialize(cfg).Replace("-->", "");
        string commentTag = $"<!--CERT_CFG:{cfgJson}-->";

        if (Regex.IsMatch(updated, @"<!--CERT_CFG:.*?-->", RegexOptions.Singleline))
            updated = Regex.Replace(updated, @"<!--CERT_CFG:.*?-->", commentTag, RegexOptions.Singleline);
        else
            updated = commentTag + "\n" + updated;

        return updated;
    }

    public static CertificateVisualConfig ExtractVisualConfig(string? html)
    {
        if (!string.IsNullOrWhiteSpace(html))
        {
            var m = Regex.Match(html, @"<!--CERT_CFG:(.*?)-->", RegexOptions.Singleline);
            if (m.Success)
            {
                try
                {
                    var cfg = JsonSerializer.Deserialize<CertificateVisualConfig>(m.Groups[1].Value.Trim());
                    if (cfg != null) return cfg;
                }
                catch { }
            }
        }
        return new CertificateVisualConfig();
    }

    public static string BuildHtmlFromVisualConfig(CertificateVisualConfig cfg)
    {
        int ti = Math.Clamp(cfg.ThemeIndex, 0, Themes.Length - 1);
        var th = Themes[ti];
        string Enc(string? s) => WebUtility.HtmlEncode(s ?? "");
        string cfgJson = JsonSerializer.Serialize(cfg).Replace("-->", "");

        string halaqaHtml = cfg.ShowHalaqaPill ? "<div class=\"halaqa-pill\">{اسم_الحلقة}</div>" : "";
        string statsHtml = cfg.ShowStatsStrip ? "{شريط_الإحصائيات}" : "";
        string sealHtml = cfg.ShowSeal
            ? $"<div class=\"seal-slot\">{{ختم_الحلقة}}<div class=\"seal\"><span>{Enc(cfg.SealLine1)}</span><span>{Enc(cfg.SealLine2)}</span><span>{Enc(cfg.SealLine3)}</span></div></div>"
            : "<div class=\"seal-slot\">{ختم_الحلقة}</div>";
        string footerHtml = cfg.ShowFooter
            ? $@"<div class=""cert-footer"">
        <div class=""sig-block"">
          <div class=""sig-label"">{Enc(cfg.TeacherLabel)}</div>
          {{توقيع_الشيخ}}
          <div class=""sig-val"">{{شيخ_الحلقة}}</div>
          <div class=""sig-line""></div>
        </div>
        {sealHtml}
        <div class=""sig-block"">
          <div class=""sig-label"">{Enc(cfg.DateLabel)}</div>
          <div class=""sig-val"">{{التاريخ_الهجري}}</div>
          <div class=""sig-line""></div>
        </div>
      </div>"
            : "";

        return $@"<!--CERT_CFG:{cfgJson}-->
<!DOCTYPE html>
<html lang=""ar"" dir=""rtl"">
<head>
<meta charset=""UTF-8"">
<meta name=""viewport"" content=""width=842, initial-scale=1.0"">
<style>
  @page {{ size: A4 landscape; margin: 0; }}
  * {{ box-sizing: border-box; }}
  html, body {{
    margin: 0;
    padding: 0;
    width: 842px;
    height: 595px;
    overflow: hidden;
    font-family: ""Amiri"", ""Traditional Arabic"", ""Sakkal Majalla"", ""Segoe UI"", Tahoma, Arial, sans-serif;
    background: {{لون_الخلفية}};
    color: #1E293B;
  }}
  .cert-page {{
    width: 842px;
    height: 595px;
    background: {{لون_الخلفية}};
    position: relative;
    padding: 22px;
    display: flex;
    flex-direction: column;
    justify-content: space-between;
  }}
  .outer-frame {{
    position: absolute;
    top: 14px; left: 14px; right: 14px; bottom: 14px;
    border: 3.5px solid {th.Primary};
  }}
  .inner-frame {{
    position: absolute;
    top: 21px; left: 21px; right: 21px; bottom: 21px;
    border: 1.5px solid {th.Accent};
  }}
  .corner {{
    position: absolute;
    width: 26px;
    height: 26px;
    border: 3px solid {th.Accent};
  }}
  .corner.tl {{ top: 18px; left: 18px; border-right: none; border-bottom: none; }}
  .corner.tr {{ top: 18px; right: 18px; border-left: none; border-bottom: none; }}
  .corner.bl {{ bottom: 18px; left: 18px; border-right: none; border-top: none; }}
  .corner.br {{ bottom: 18px; right: 18px; border-left: none; border-top: none; }}
  .watermark {{
    position: absolute;
    top: 50%;
    left: 50%;
    width: 250px;
    height: 250px;
    transform: translate(-50%, -50%) rotate(45deg);
    border: 16px solid {th.SoftBg};
  }}
  .cert-inner {{
    position: relative;
    z-index: 2;
    height: 100%;
    padding: 14px 34px 12px;
    display: flex;
    flex-direction: column;
    justify-content: space-between;
    text-align: center;
  }}
  .top-verse {{
    font-size: 16px;
    font-weight: 700;
    color: {th.Primary};
  }}
  .halaqa-pill {{
    display: inline-block;
    margin-top: 6px;
    padding: 3px 18px;
    border-radius: 99px;
    background: {th.SoftBg};
    border: 1px solid {th.Accent};
    color: {th.Primary};
    font-size: 15px;
    font-weight: 700;
  }}
  .main-title {{
    font-size: 34px;
    font-weight: 800;
    color: {th.Primary};
    margin: 4px 0 0 0;
    line-height: 1.2;
  }}
  .gold-divider {{
    display: flex;
    align-items: center;
    justify-content: center;
    gap: 10px;
    margin-top: 4px;
    color: {th.Accent};
    font-size: 13px;
  }}
  .gold-divider span.line {{
    width: 130px;
    height: 1.5px;
    background: {th.Accent};
  }}
  .intro-line {{
    font-size: 16.5px;
    color: #334155;
    margin: 4px 0 2px;
  }}
  .student-name {{
    font-size: 30px;
    font-weight: 800;
    color: #0F172A;
    margin: 2px 0 6px;
    padding: 2px 24px;
    display: inline-block;
    border-bottom: 2px solid {th.Accent};
  }}
  .rank-badge {{
    display: inline-block;
    background: {th.Primary};
    color: #FFFDF7;
    padding: 4px 20px;
    border-radius: 99px;
    font-size: 14.5px;
    font-weight: 700;
    border: 1px solid {th.Accent};
    margin-bottom: 6px;
  }}
  .body-text {{
    font-size: 16px;
    line-height: 1.65;
    color: #334155;
    max-width: 670px;
    margin: 0 auto;
  }}
  .stats-strip {{
    display: flex;
    justify-content: space-around;
    align-items: center;
    background: {th.SoftBg};
    border: 1px solid {th.Accent};
    border-radius: 10px;
    padding: 9px 14px;
    margin: 6px 12px;
  }}
  .stat-cell {{
    flex: 1;
    text-align: center;
    border-left: 1px solid rgba(197, 160, 89, 0.4);
    padding: 0 8px;
  }}
  .stat-cell:last-child {{ border-left: none; }}
  .stat-k {{ font-size: 11.5px; color: #64748B; display: block; }}
  .stat-v {{ font-size: 14px; font-weight: 700; color: {th.Primary}; margin-top: 2px; display: block; }}
  .cert-footer {{
    display: flex;
    justify-content: space-between;
    align-items: center;
    padding: 2px 24px 0;
  }}
  .sig-block {{ width: 220px; text-align: center; }}
  .sig-label {{ font-size: 13px; color: #64748B; }}
  .sig-val {{ font-size: 16px; font-weight: 700; color: #1E293B; margin-top: 3px; }}
  .sig-line {{ width: 150px; height: 1px; background: #94A3B8; margin: 6px auto 0; }}
  .seal {{
    width: 74px;
    height: 74px;
    border-radius: 50%;
    border: 2px double {th.Accent};
    background: rgba(197, 160, 89, 0.08);
    display: flex;
    flex-direction: column;
    align-items: center;
    justify-content: center;
    color: #9E7628;
    font-size: 11px;
    font-weight: 700;
    line-height: 1.3;
  }}
</style>
</head>
<body>
  <div class=""cert-page"">
    {{شعار_المقرأة}}
    <div class=""outer-frame""></div>
    <div class=""inner-frame""></div>
    <div class=""corner tl""></div>
    <div class=""corner tr""></div>
    <div class=""corner bl""></div>
    <div class=""corner br""></div>
    <div class=""watermark""></div>
    <div class=""cert-inner"">
      <div>
        <div class=""top-verse"">{Enc(cfg.TopVerse)}</div>
        {halaqaHtml}
        <h1 class=""main-title"">{Enc(cfg.MainTitle)}</h1>
        <div class=""gold-divider cert-ornament""><span class=""line""></span><span>❖ ۞ ❖</span><span class=""line""></span></div>
      </div>
      <div>
        <div class=""intro-line"">{Enc(cfg.IntroLine)}</div>
        <div class=""student-name"">{{اسم_الطالب}}</div><br>
        <div class=""rank-badge"">{{اللقب}}</div>
        <p class=""body-text"">{{نص_التكريم}}</p>
      </div>
      {statsHtml}
      {footerHtml}
    </div>
  </div>
</body>
</html>";
    }

    public static string ExpandTextVariables(string text, CertificateData data)
    {
        if (string.IsNullOrEmpty(text)) return "";
        string halaqaDisplay = string.IsNullOrWhiteSpace(data.HalaqaName) ? "الحلقة القرآنية" : data.HalaqaName;
        string sheikhDisplay = string.IsNullOrWhiteSpace(data.SheikhName) ? "شيخ الحلقة" : data.SheikhName;
        string periodVal = data.ShowPeriod && !string.IsNullOrWhiteSpace(data.PeriodText) ? data.PeriodText : "-";
        string achVal = data.ShowVerses && !string.IsNullOrWhiteSpace(data.VersesText) ? data.VersesText : "-";
        string attVal = data.ShowAttendance && !string.IsNullOrWhiteSpace(data.AttendanceText) ? data.AttendanceText : "-";

        return text
            .Replace("{اسم_الطالب}", data.StudentName ?? "")
            .Replace("{اسم الطالب}", data.StudentName ?? "")
            .Replace("{رقم_الطالب}", data.StudentPhone ?? "")
            .Replace("{مستوى_الطالب}", data.StudentLevel ?? "")
            .Replace("{ملاحظات_الطالب}", data.StudentNotes ?? "")
            .Replace("{اسم_الحلقة}", halaqaDisplay)
            .Replace("{اسم الحلقة}", halaqaDisplay)
            .Replace("{شيخ_الحلقة}", sheikhDisplay)
            .Replace("{شيخ الحلقة}", sheikhDisplay)
            .Replace("{اسم_الشيخ}", sheikhDisplay)
            .Replace("{اسم الشيخ}", sheikhDisplay)
            .Replace("{اللقب}", data.RankTitle ?? "")
            .Replace("{الفترة_الزمنية}", periodVal)
            .Replace("{الفترة}", periodVal)
            .Replace("{بداية_الفترة}", data.PeriodStart ?? "")
            .Replace("{نهاية_الفترة}", data.PeriodEnd ?? "")
            .Replace("{مقدار_الإنجاز}", achVal)
            .Replace("{عدد_الآيات}", string.IsNullOrWhiteSpace(data.VersesCountText) ? achVal : data.VersesCountText)
            .Replace("{عدد_الصفحات}", data.PagesCountText ?? "")
            .Replace("{عدد_الأجزاء}", data.JuzCountText ?? "")
            .Replace("{آخر_سورة}", data.LastSurahText ?? "")
            .Replace("{آخر_آية}", data.LastVerseText ?? "")
            .Replace("{بداية_التسميع}", string.IsNullOrWhiteSpace(data.StartRecitation) ? "-" : data.StartRecitation)
            .Replace("{نهاية_التسميع}", string.IsNullOrWhiteSpace(data.EndRecitation) ? "-" : data.EndRecitation)
            .Replace("{السورة_المتممة}", data.CompletedSurah ?? "")
            .Replace("{الجزء_المتمم}", data.CompletedJuz ?? "")
            .Replace("{التلقين}", data.TalqeenText ?? "")
            .Replace("{التسميع}", data.TasmeeText ?? "")
            .Replace("{المراجعة_الفردية}", data.IndivReviewText ?? "")
            .Replace("{المراجعة_الجماعية}", data.GroupReviewText ?? "")
            .Replace("{درس_التجويد}", data.TajweedText ?? "")
            .Replace("{المواظبة_والحضور}", attVal)
            .Replace("{نسبة_الحضور}", string.IsNullOrWhiteSpace(data.AttendanceRateText) ? attVal : data.AttendanceRateText)
            .Replace("{أيام_الحضور}", data.PresentDaysText ?? "")
            .Replace("{إجمالي_الأيام}", data.TotalDaysText ?? "")
            .Replace("{أيام_الغياب}", data.AbsentDaysText ?? "")
            .Replace("{درجة_الاختبار}", data.ExamScoreText ?? "")
            .Replace("{تقدير_الاختبار}", data.ExamGradeText ?? "")
            .Replace("{نطاق_الاختبار}", data.ExamScopeText ?? "")
            .Replace("{اليوم}", data.DayName ?? "")
            .Replace("{التاريخ_الهجري}", data.HijriDate ?? "")
            .Replace("{التاريخ_الهجري_نص}", string.IsNullOrWhiteSpace(data.HijriDateText) ? (data.HijriDate ?? "") : data.HijriDateText)
            .Replace("{التاريخ_الميلادي}", data.GregorianDate ?? "")
            .Replace("{الوقت_الحالي}", data.CurrentTimeText ?? "");
    }

    public static string RenderHtml(string templateHtml, CertificateData data, Context? context = null)
    {
        string html = string.IsNullOrWhiteSpace(templateHtml) ? DefaultHtmlTemplate : templateHtml;
        var cfg = ExtractVisualConfig(html);
        int clampedTi = Math.Clamp(cfg.ThemeIndex, 0, Themes.Length - 1);
        var th = Themes[clampedTi];
        string bgHex = data.WhiteBackground ? "#FFFFFF" : th.CreamBg;

        string rawBody = string.IsNullOrWhiteSpace(data.BodyText)
            ? "وذلك نظير اجتهاده المبارك، وتفوّقه في مقدار الحفظ والمراجعة وإتقان التلاوة خلال الفترة المحددة، سائلين الله له دوام التوفيق وأن يجعل القرآن العظيم ربيع قلبه ونور صدره."
            : data.BodyText;
        string body = ExpandTextVariables(rawBody, data);
        string expandedRank = ExpandTextVariables(data.RankTitle ?? "", data);

        string Enc(string? v) => WebUtility.HtmlEncode(v ?? "");

        var cells = new List<string>();
        if (data.ShowPeriod && !string.IsNullOrWhiteSpace(data.PeriodText))
            cells.Add($"<div class=\"stat-cell\"><span class=\"stat-k\">📅 الفترة الزمنية</span><span class=\"stat-v\">{Enc(data.PeriodText)}</span></div>");
        if (data.ShowVerses && !string.IsNullOrWhiteSpace(data.VersesText))
            cells.Add($"<div class=\"stat-cell\"><span class=\"stat-k\">📖 مقدار الإنجاز</span><span class=\"stat-v\">{Enc(data.VersesText)}</span></div>");
        if (data.ShowAttendance && !string.IsNullOrWhiteSpace(data.AttendanceText))
            cells.Add($"<div class=\"stat-cell\"><span class=\"stat-k\">✅ المواظبة والحضور</span><span class=\"stat-v\">{Enc(data.AttendanceText)}</span></div>");

        string statsStripHtml = cells.Count > 0
            ? $"<div class=\"stats-strip\">{string.Join("", cells)}</div>"
            : "";

        string ornamentSvg = data.EnableDecoration
            ? $"<div class=\"cert-ornament\" style=\"text-align:center;margin:2px auto 4px;line-height:1;\"><svg width=\"260\" height=\"18\" viewBox=\"0 0 260 18\" xmlns=\"http://www.w3.org/2000/svg\"><path d=\"M8 9 H104 M156 9 H252\" stroke=\"{th.Accent}\" stroke-width=\"1.2\" stroke-linecap=\"round\"/><path d=\"M114 9 Q122 2 130 9 Q138 16 146 9 Q138 2 130 9 Q122 16 114 9 Z\" fill=\"none\" stroke=\"{th.Accent}\" stroke-width=\"1.3\"/><circle cx=\"130\" cy=\"9\" r=\"2.4\" fill=\"{th.Primary}\"/><circle cx=\"106\" cy=\"9\" r=\"1.6\" fill=\"{th.Accent}\"/><circle cx=\"154\" cy=\"9\" r=\"1.6\" fill=\"{th.Accent}\"/></svg></div>"
            : "";

        string logoHtml = (data.ShowLogo && !string.IsNullOrWhiteSpace(data.LogoDataUri))
            ? $"<div class=\"hq-cert-logo\" style=\"position:absolute;top:28px;left:34px;z-index:12;background:rgba(255,255,255,0.88);border:1px solid {th.Accent};border-radius:10px;padding:4px 6px;\"><img src=\"{data.LogoDataUri}\" style=\"max-height:66px;max-width:118px;display:block;object-fit:contain;\"/></div>"
            : "";
        string sigHtml = (data.ShowSignature && !string.IsNullOrWhiteSpace(data.SignatureDataUri))
            ? $"<img class=\"hq-cert-sig\" src=\"{data.SignatureDataUri}\" style=\"max-height:38px;max-width:130px;display:block;margin:2px auto;object-fit:contain;\"/>"
            : "";
        bool hasCustomStamp = data.ShowStamp && !string.IsNullOrWhiteSpace(data.StampDataUri);
        string stampHtml = hasCustomStamp
            ? $"<img class=\"hq-cert-stamp\" src=\"{data.StampDataUri}\" style=\"max-height:76px;max-width:76px;display:block;margin:0 auto;object-fit:contain;opacity:0.93;\"/>"
            : "";

        bool templateHasLogoTag = html.Contains("{شعار_المقرأة}");
        bool templateHasSigTag = html.Contains("{توقيع_الشيخ}");
        bool templateHasStampTag = html.Contains("{ختم_الحلقة}");

        string Wrap(string cls, string? val) => $"<span class=\"{cls}\">{Enc(val)}</span>";
        string halaqaDisplay = string.IsNullOrWhiteSpace(data.HalaqaName) ? "الحلقة القرآنية" : data.HalaqaName;
        string sheikhDisplay = string.IsNullOrWhiteSpace(data.SheikhName) ? "شيخ الحلقة" : data.SheikhName;

        string rendered = html
            .Replace("{شريط_الإحصائيات}", statsStripHtml)
            .Replace("{زخرفة_فاصلة}", ornamentSvg)
            .Replace("{لون_الخلفية}", bgHex)
            .Replace("{شعار_المقرأة}", logoHtml)
            .Replace("{توقيع_الشيخ}", sigHtml)
            .Replace("{ختم_الحلقة}", stampHtml)
            .Replace("{اسم_الطالب}", Wrap("hq-f-student", data.StudentName))
            .Replace("{اسم الطالب}", Wrap("hq-f-student", data.StudentName))
            .Replace("{رقم_الطالب}", Enc(data.StudentPhone))
            .Replace("{مستوى_الطالب}", Enc(data.StudentLevel))
            .Replace("{ملاحظات_الطالب}", Enc(data.StudentNotes))
            .Replace("{اسم_الحلقة}", Wrap("hq-f-header", halaqaDisplay))
            .Replace("{اسم الحلقة}", Wrap("hq-f-header", halaqaDisplay))
            .Replace("{شيخ_الحلقة}", Wrap("hq-f-footer", sheikhDisplay))
            .Replace("{شيخ الحلقة}", Wrap("hq-f-footer", sheikhDisplay))
            .Replace("{اسم_الشيخ}", Wrap("hq-f-footer", sheikhDisplay))
            .Replace("{اسم الشيخ}", Wrap("hq-f-footer", sheikhDisplay))
            .Replace("{اللقب}", Wrap("hq-f-body", expandedRank))
            .Replace("{نص_التكريم}", Wrap("hq-f-body", body))
            .Replace("{الفترة_الزمنية}", Enc(data.ShowPeriod ? data.PeriodText : "-"))
            .Replace("{الفترة}", Enc(data.ShowPeriod ? data.PeriodText : "-"))
            .Replace("{بداية_الفترة}", Enc(data.PeriodStart))
            .Replace("{نهاية_الفترة}", Enc(data.PeriodEnd))
            .Replace("{مقدار_الإنجاز}", Enc(data.ShowVerses ? data.VersesText : "-"))
            .Replace("{عدد_الآيات}", Enc(data.ShowVerses ? (string.IsNullOrWhiteSpace(data.VersesCountText) ? data.VersesText : data.VersesCountText) : "-"))
            .Replace("{عدد_الصفحات}", Enc(data.PagesCountText))
            .Replace("{عدد_الأجزاء}", Enc(data.JuzCountText))
            .Replace("{آخر_سورة}", Enc(data.LastSurahText))
            .Replace("{آخر_آية}", Enc(data.LastVerseText))
            .Replace("{بداية_التسميع}", Enc(string.IsNullOrWhiteSpace(data.StartRecitation) ? "-" : data.StartRecitation))
            .Replace("{نهاية_التسميع}", Enc(string.IsNullOrWhiteSpace(data.EndRecitation) ? "-" : data.EndRecitation))
            .Replace("{التلقين}", Enc(data.TalqeenText))
            .Replace("{التسميع}", Enc(data.TasmeeText))
            .Replace("{المراجعة_الفردية}", Enc(data.IndivReviewText))
            .Replace("{المراجعة_الجماعية}", Enc(data.GroupReviewText))
            .Replace("{درس_التجويد}", Enc(data.TajweedText))
            .Replace("{المواظبة_والحضور}", Enc(data.ShowAttendance ? data.AttendanceText : "-"))
            .Replace("{نسبة_الحضور}", Enc(data.ShowAttendance ? (string.IsNullOrWhiteSpace(data.AttendanceRateText) ? data.AttendanceText : data.AttendanceRateText) : "-"))
            .Replace("{أيام_الحضور}", Enc(data.PresentDaysText))
            .Replace("{إجمالي_الأيام}", Enc(data.TotalDaysText))
            .Replace("{أيام_الغياب}", Enc(data.AbsentDaysText))
            .Replace("{اليوم}", Wrap("hq-f-footer", data.DayName))
            .Replace("{التاريخ_الهجري}", Wrap("hq-f-footer", data.HijriDate))
            .Replace("{التاريخ_الهجري_نص}", Wrap("hq-f-footer", string.IsNullOrWhiteSpace(data.HijriDateText) ? data.HijriDate : data.HijriDateText))
            .Replace("{التاريخ_الميلادي}", Wrap("hq-f-footer", data.GregorianDate))
            .Replace("{الوقت_الحالي}", Enc(data.CurrentTimeText))
            .Replace("{السورة_المتممة}", Enc(data.CompletedSurah))
            .Replace("{الجزء_المتمم}", Enc(data.CompletedJuz))
            .Replace("{درجة_الاختبار}", Enc(data.ExamScoreText))
            .Replace("{تقدير_الاختبار}", Enc(data.ExamGradeText))
            .Replace("{نطاق_الاختبار}", Enc(data.ExamScopeText));

        if (hasCustomStamp && rendered.Contains("</head>", StringComparison.OrdinalIgnoreCase))
        {
            const string hideFallbackSeal = "<style id=\"halaqa-custom-stamp-style\">.seal-slot .seal{display:none!important;}</style>\n</head>";
            rendered = new Regex("</head>", RegexOptions.IgnoreCase).Replace(rendered, _ => hideFallbackSeal, 1);
        }

        var autoOverlay = new StringBuilder();
        if (!templateHasLogoTag && !string.IsNullOrEmpty(logoHtml))
            autoOverlay.AppendLine(logoHtml);
        if (!templateHasSigTag && !string.IsNullOrEmpty(sigHtml))
            autoOverlay.AppendLine($"<div class=\"hq-auto-sig\" style=\"position:absolute;bottom:62px;right:76px;z-index:12;\">{sigHtml}</div>");
        if (!templateHasStampTag && !string.IsNullOrEmpty(stampHtml))
            autoOverlay.AppendLine($"<div class=\"hq-auto-stamp\" style=\"position:absolute;bottom:28px;left:50%;transform:translateX(-50%);z-index:12;\">{stampHtml}</div>");
        if (autoOverlay.Length > 0 && rendered.Contains("</body>", StringComparison.OrdinalIgnoreCase))
        {
            string overlayStr = autoOverlay.ToString();
            rendered = new Regex("</body>", RegexOptions.IgnoreCase).Replace(rendered, _ => overlayStr + "</body>", 1);
        }

        if (!rendered.Contains("name=\"viewport\"", StringComparison.OrdinalIgnoreCase) &&
            rendered.Contains("<head>", StringComparison.OrdinalIgnoreCase))
        {
            rendered = new Regex("<head>", RegexOptions.IgnoreCase).Replace(
                rendered, _ => "<head>\n<meta name=\"viewport\" content=\"width=842, initial-scale=1.0\">", 1);
        }

        if (data.EnableDecoration)
        {
            if (!rendered.Contains("cert-ornament", StringComparison.OrdinalIgnoreCase) &&
                rendered.Contains("</h1>", StringComparison.OrdinalIgnoreCase))
            {
                rendered = new Regex("</h1>", RegexOptions.IgnoreCase).Replace(
                    rendered, _ => "</h1>\n" + ornamentSvg, 1);
            }
        }
        else if (rendered.Contains("</head>", StringComparison.OrdinalIgnoreCase))
        {
            const string noDecoStyle = "<style id=\"halaqa-no-deco\">.inner-frame,.corner,.corner-orn,.watermark,.gold-divider,.sub-orn,.border-inner,.border-mid,.geo-bg,.inner-round,.gold-edge-tr,.gold-edge-bl,.corner-tri-tr,.corner-tri-bl,.cert-ornament{display:none!important;}</style>\n</head>";
            rendered = new Regex("</head>", RegexOptions.IgnoreCase).Replace(
                rendered, _ => noDecoStyle, 1);
        }

        string fontsCss = BuildEmbeddedFontsCss(data, context);
        if (rendered.Contains("</head>", StringComparison.OrdinalIgnoreCase))
        {
            rendered = new Regex("</head>", RegexOptions.IgnoreCase).Replace(
                rendered, _ => fontsCss + "</head>", 1);
        }
        else
        {
            rendered = fontsCss + rendered;
        }

        if (!data.ShowTashkeel)
            rendered = StripTashkeelFromBodyText(rendered);

        return rendered;
    }

    public static string PreparePreviewHtml(string renderedHtml)
    {
        if (string.IsNullOrWhiteSpace(renderedHtml)) return renderedHtml;
        if (Regex.IsMatch(renderedHtml, "<meta[^>]+name=\"?viewport\"?[^>]*>", RegexOptions.IgnoreCase))
        {
            return Regex.Replace(
                renderedHtml,
                "<meta[^>]+name=\"?viewport\"?[^>]*>",
                "<meta name=\"viewport\" content=\"width=842\">",
                RegexOptions.IgnoreCase);
        }
        return renderedHtml;
    }

    private static void RenderOffscreenWebView(
        Activity activity,
        string renderedHtml,
        Action<WebView, int, int> onReady,
        Action<string> onError)
    {
        try { WebView.EnableSlowWholeDocumentDraw(); } catch { }

        const float cssW = 842f;
        const float cssH = 595f;
        float density = Math.Max(1f, activity.Resources?.DisplayMetrics?.Density ?? 1f);
        int physW = (int)Math.Round(cssW * density);
        int physH = (int)Math.Round(cssH * density);

        var webView = new WebView(activity);
        webView.SetLayerType(LayerType.Software, null);
        webView.SetBackgroundColor(Color.White);
        webView.Settings.JavaScriptEnabled = false;
        webView.Settings.AllowFileAccess = true;
        webView.Settings.UseWideViewPort = true;
        webView.Settings.LoadWithOverviewMode = true;
        webView.Settings.TextZoom = 100;
        webView.SetInitialScale(0);

        var decor = activity.Window?.DecorView as ViewGroup;
        Android.Widget.FrameLayout? host = null;
        if (decor != null)
        {
            host = new Android.Widget.FrameLayout(activity)
            {
                LayoutParameters = new ViewGroup.LayoutParams(physW, physH)
            };
            host.TranslationX = -10000f;
            host.Alpha = 0.01f;
            host.AddView(webView, new Android.Widget.FrameLayout.LayoutParams(physW, physH));
            decor.AddView(host);
        }

        int wSpec = View.MeasureSpec.MakeMeasureSpec(physW, MeasureSpecMode.Exactly);
        int hSpec = View.MeasureSpec.MakeMeasureSpec(physH, MeasureSpecMode.Exactly);
        webView.Measure(wSpec, hSpec);
        webView.Layout(0, 0, physW, physH);

        void Cleanup()
        {
            try { if (host != null && decor != null) decor.RemoveView(host); } catch { }
            try { webView.Destroy(); } catch { }
        }

        bool completed = false;
        webView.SetWebViewClient(new CertRenderClient(() =>
        {
            if (completed) return;
            completed = true;
            new Handler(Looper.MainLooper!).PostDelayed(() =>
            {
                try
                {
                    webView.Measure(wSpec, hSpec);
                    webView.Layout(0, 0, physW, physH);
                    onReady(webView, physW, physH);
                    Cleanup();
                }
                catch (Exception ex)
                {
                    Cleanup();
                    onError(ex.Message);
                }
            }, 460);
        }));

        webView.LoadDataWithBaseURL(AssetBaseUrl, renderedHtml, "text/html", "UTF-8", null);
    }

    public static void GeneratePdfBytesFromHtml(
        Activity activity,
        string renderedHtml,
        string studentName,
        Action<byte[], string> onSuccess,
        Action<string> onError)
    {
        RenderOffscreenWebView(activity, renderedHtml, (webView, physW, physH) =>
        {
            const int pdfW = 842;
            const int pdfH = 595;
            using var doc = new PdfDocument();
            var pageInfo = new PdfDocument.PageInfo.Builder(pdfW, pdfH, 1).Create();
            var page = doc.StartPage(pageInfo);
            var canvas = page.Canvas!;
            canvas.DrawColor(Color.White);
            canvas.Save();
            canvas.Scale(pdfW / (float)physW, pdfH / (float)physH);
            webView.Draw(canvas);
            canvas.Restore();
            doc.FinishPage(page);

            using var ms = new MemoryStream();
            doc.WriteTo(ms);
            byte[] pdfBytes = ms.ToArray();

            string safeName = string.Concat((studentName ?? "Student").Select(ch => char.IsLetterOrDigit(ch) ? ch : '_'));
            string fileName = $"Halaqa_Cert_{safeName}_{DateTime.Now:yyyy-MM-dd}.pdf";
            onSuccess(pdfBytes, fileName);
        }, onError);
    }

    public static void GeneratePngBytesFromHtml(
        Activity activity,
        string renderedHtml,
        string studentName,
        Action<byte[], string> onSuccess,
        Action<string> onError)
    {
        RenderOffscreenWebView(activity, renderedHtml, (webView, physW, physH) =>
        {
            const int imgW = 1684;
            const int imgH = 1190;
            using var bmp = Bitmap.CreateBitmap(imgW, imgH, Bitmap.Config.Argb8888!)!;
            using var canvas = new Canvas(bmp);
            canvas.DrawColor(Color.White);
            canvas.Save();
            canvas.Scale(imgW / (float)physW, imgH / (float)physH);
            webView.Draw(canvas);
            canvas.Restore();

            using var ms = new MemoryStream();
            bmp.Compress(Bitmap.CompressFormat.Png!, 100, ms);
            byte[] pngBytes = ms.ToArray();

            string safeName = string.Concat((studentName ?? "Student").Select(ch => char.IsLetterOrDigit(ch) ? ch : '_'));
            string fileName = $"Halaqa_Cert_{safeName}_{DateTime.Now:yyyy-MM-dd}.png";
            onSuccess(pngBytes, fileName);
        }, onError);
    }

    public static void GeneratePdfFromHtml(
        Activity activity,
        string renderedHtml,
        string studentName,
        Action<Android.Net.Uri?, string> onSuccess,
        Action<string> onError)
    {
        GeneratePdfBytesFromHtml(activity, renderedHtml, studentName, (pdfBytes, fileName) =>
        {
            var (uri, displayPath) = FileExportHelper.SaveToDownloads(activity, fileName, "application/pdf", pdfBytes, FileExportHelper.FolderCertificates);
            onSuccess(uri, displayPath);
        }, onError);
    }

    public static void GeneratePngFromHtml(
        Activity activity,
        string renderedHtml,
        string studentName,
        Action<Android.Net.Uri?, string> onSuccess,
        Action<string> onError)
    {
        GeneratePngBytesFromHtml(activity, renderedHtml, studentName, (pngBytes, fileName) =>
        {
            var (uri, displayPath) = FileExportHelper.SaveToDownloads(activity, fileName, "image/png", pngBytes, FileExportHelper.FolderCertificates);
            onSuccess(uri, displayPath);
        }, onError);
    }

    public static void PrintHtmlWithAndroidPrintManager(Activity activity, string renderedHtml, string studentName)
    {
        try
        {
            var printMgr = activity.GetSystemService(Context.PrintService) as PrintManager;
            if (printMgr == null) return;

            const int cssW = 842;
            const int cssH = 595;

            var printWebView = new WebView(activity);
            printWebView.SetBackgroundColor(Color.White);
            printWebView.Settings.JavaScriptEnabled = false;
            printWebView.Settings.AllowFileAccess = true;
            printWebView.Settings.UseWideViewPort = true;
            printWebView.Settings.LoadWithOverviewMode = false;
            printWebView.Settings.TextZoom = 100;
            printWebView.SetInitialScale(100);

            var decor = activity.Window?.DecorView as ViewGroup;
            Android.Widget.FrameLayout? host = null;
            if (decor != null)
            {
                host = new Android.Widget.FrameLayout(activity)
                {
                    LayoutParameters = new ViewGroup.LayoutParams(cssW, cssH)
                };
                host.TranslationX = -10000f;
                host.Alpha = 0.01f;
                host.AddView(printWebView, new Android.Widget.FrameLayout.LayoutParams(cssW, cssH));
                decor.AddView(host);
            }

            int wSpec = View.MeasureSpec.MakeMeasureSpec(cssW, MeasureSpecMode.Exactly);
            int hSpec = View.MeasureSpec.MakeMeasureSpec(cssH, MeasureSpecMode.Exactly);
            printWebView.Measure(wSpec, hSpec);
            printWebView.Layout(0, 0, cssW, cssH);

            bool started = false;
            printWebView.SetWebViewClient(new CertRenderClient(() =>
            {
                if (started) return;
                started = true;
                new Handler(Looper.MainLooper!).PostDelayed(() =>
                {
                    try
                    {
                        printWebView.Measure(wSpec, hSpec);
                        printWebView.Layout(0, 0, cssW, cssH);
                        string jobName = $"شهادة_{studentName}";
                        var adapter = printWebView.CreatePrintDocumentAdapter(jobName);
                        var attrs = new PrintAttributes.Builder()
                            .SetMediaSize(PrintAttributes.MediaSize.IsoA4!.AsLandscape()!)
                            .SetMinMargins(PrintAttributes.Margins.NoMargins!)
                            .Build();
                        printMgr.Print(jobName, adapter, attrs);
                    }
                    catch { }
                    finally
                    {
                        new Handler(Looper.MainLooper!).PostDelayed(() =>
                        {
                            try { if (host != null && decor != null) decor.RemoveView(host); } catch { }
                            try { printWebView.Destroy(); } catch { }
                        }, 60000);
                    }
                }, 450);
            }));

            printWebView.LoadDataWithBaseURL(AssetBaseUrl, renderedHtml, "text/html", "UTF-8", null);
        }
        catch { }
    }

    public static void PrintWithAndroidPrintManager(Activity activity, WebView loadedWebView, string studentName)
    {
        try
        {
            var printMgr = activity.GetSystemService(Context.PrintService) as PrintManager;
            if (printMgr == null) return;
            string jobName = $"شهادة_{studentName}";
            var adapter = loadedWebView.CreatePrintDocumentAdapter(jobName);
            var attrs = new PrintAttributes.Builder()
                .SetMediaSize(PrintAttributes.MediaSize.IsoA4!.AsLandscape()!)
                .SetMinMargins(PrintAttributes.Margins.NoMargins!)
                .Build();
            printMgr.Print(jobName, adapter, attrs);
        }
        catch { }
    }

    private sealed class CertRenderClient : WebViewClient
    {
        private readonly Action _onFinished;
        public CertRenderClient(Action onFinished) => _onFinished = onFinished;

        public override void OnPageFinished(WebView? view, string? url)
        {
            base.OnPageFinished(view, url);
            _onFinished();
        }
    }
}
