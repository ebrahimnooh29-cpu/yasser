#pragma warning disable CS0618, CA1416, CA1422

using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Provider;
using Android.Text;
using Android.Text.Method;
using Android.Views;
using Android.Widget;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HalaqaAttendance;

[Activity(Label = "محضر الحلقة", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask)]
[IntentFilter(new[] { Intent.ActionSend }, Categories = new[] { Intent.CategoryDefault }, DataMimeType = "text/plain")]
public partial class MainActivity : Activity
{
    private const int RequestPickMergeDb = 2099;
    private const int RequestPickImportSettingsJson = 2100;
    private const int RequestPickImportCertHtml = 2101;
    private const int RequestPickCertLogo = 2102;
    private const int RequestPickCertSignature = 2103;
    private const int RequestPickCertStamp = 2104;

    private const int ReqContactsImportCode = 101;
    private const int ReqContactsAutoLinkCode = 102;
    private const int ReqImportFileCode = 103;
    private const int ReqPostNotificationsCode = 104;

    private AppDatabase _db = null!;
    private ISharedPreferences _prefs = null!;

    private ScrollView[] _tabViews = new ScrollView[4];
    private Button[] _tabButtons = new Button[4];
    private int _currentTab = 0;

    // الترويسة العلوية
    private TextView _tvHeaderDates = null!;
    private TextView _tvHeaderPrivacyBadge = null!;

    // تبويب 1: الكشف اليومي
    private Button _btnDatePicker = null!;
    private LinearLayout _statCardPresent = null!;
    private LinearLayout _statCardExcused = null!;
    private LinearLayout _statCardAbsent = null!;
    private TextView _tvStatPresent = null!;
    private TextView _tvStatExcused = null!;
    private TextView _tvStatAbsent = null!;
    private TextView _tvDailyFilterHint = null!;
    private ProgressBar _pbDailyProgress = null!;
    private TextView _tvDailyProgressLabel = null!;
    private TextView _tvLiveStatus = null!;
    private EditText _edtDailySearch = null!;
    private Button _btnIgnoredShortcut = null!;
    private Button _btnSortMode = null!;
    private Button _btnCategoryFilter = null!;
    private string _statusFilter = "الكل"; // الكل | حاضر | مستأذن | غائب
    private string _categoryFilter = "الكل";
    private int _sortMode = 0; // 0: الحالة والاسم | 1: الوقت | 2: عدد الآيات | 3: الاسم أبجدياً
    private static readonly string[] SortModeLabels =
    {
        "الترتيب: الحالة والاسم",
        "الترتيب: الأسبق إرسالاً",
        "الترتيب: الأحدث إرسالاً",
        "الترتيب: الأكثر آيات",
        "الترتيب: الاسم (أ - ي)"
    };
    private LinearLayout _dailyCardsContainer = null!;
    private string _selectedDate = DateTime.Now.ToString("yyyy-MM-dd");

    // ذاكرة تخزين مؤقت وتأخير بحث لتسريع الأداء وتقليل الاستعلامات المتكررة
    private readonly Handler _uiDebounceHandler = new Handler(Looper.MainLooper!);
    private Java.Lang.Runnable? _dailySearchRunnable;
    private Java.Lang.Runnable? _studentSearchRunnable;
    private string? _cachedDailyDate;
    private List<StudentRecord>? _cachedDailyStudents;
    private Dictionary<string, AttendanceRecord>? _cachedDailyAttendance;
    private List<string>? _cachedDailyFields;
    private Dictionary<string, int>? _cachedDailyStreaks;
    private bool _dailyCacheDirty = true;
    private List<StudentRecord>? _cachedStudentsList;
    private bool _studentsCacheDirty = true;

    // تبويب 2: الطلاب
    private EditText _edtStudentSearch = null!;
    private Button[] _studentFilterButtons = new Button[4];
    private int _studentFilterMode = 0; // 0: الكل | 1: بدون رقم | 2: بديلة | 3: مجمد
    private LinearLayout _studentsListContainer = null!;

    // تبويب 3: التقارير
    private Button _btnRangeStart = null!;
    private Button _btnRangeEnd = null!;
    private Button _btnReportCategoryFilter = null!;
    private string _reportCategoryFilter = "الكل";
    private TextView _tvRangePreview = null!;
    private string _rangeStart = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).ToString("yyyy-MM-dd");
    private string _rangeEnd = DateTime.Now.ToString("yyyy-MM-dd");

    // تبويب 4: الإعدادات والإجازات والمختبر
    private TextView _tvPermStatus = null!;
    private TextView _tvBackupStatus = null!;
    private Button _btnReviewIgnored = null!;
    private Button? _btnTrashBin;
    private Button? _btnReminderTime;
    private Button _btnVacStart = null!;
    private Button _btnVacEnd = null!;
    private TextView _tvVacStatus = null!;
    private LinearLayout? _weeklyDaysContainer;
    private TextView _tvTestResult = null!;
    private LinearLayout? _qcTileDark;
    private LinearLayout? _qcTilePrivacy;
    private LinearLayout? _qcTileEdit;
    private LinearLayout? _qcTileReminder;
    private TextView? _qcDarkState;
    private TextView? _qcPrivState;
    private TextView? _qcEditState;
    private TextView? _qcRemState;
    private TextView? _tvWaAccSub;
    private TextView? _tvVacAccSub;
    private TextView? _tvBackupAccSub;
    private bool _pinUnlockedSession = false;
    private bool _pinDialogVisible = false;
    private bool _suppressPinOnNextResume = false;

    private static readonly string[] OfficialFormatStyleLabels =
    {
        "{السورة} {البداية} إلى {النهاية}",
        "{السورة} (من {البداية} إلى {النهاية})",
        "{السورة} ({البداية} - {النهاية})"
    };

    private static readonly string[] PrintModeLabels =
    {
        "كآيات (الافتراضي)",
        "كسور فقط",
        "كأوجه (حسب المصحف)"
    };

    private static readonly string[] AbsenceStartModeLabels =
    {
        "من بداية الفترة المحددة",
        "من أول حضور للطالب",
        "من تاريخ إضافة الطالب للقائمة"
    };

    private int Dp(int dp) => (int)(dp * (Resources?.DisplayMetrics?.Density ?? 1f));
    private bool IsEditMode => _prefs.GetBoolean("EnableDbEdit", false);
    private bool IsDark => _prefs.GetBoolean("DarkMode", false);
    private bool IsPrivacyMode => _prefs.GetBoolean("PrivacyMode", false);

    private string MaskPhoneForDisplay(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return "غير مرتبط برقم";
        string p = phone.Trim();
        if (!IsPrivacyMode) return "\u2066" + p + "\u2069";
        if (p.Length <= 5) return "\u2066•••••\u2069";
        return "\u2066" + p.Substring(0, 3) + "••••••" + p.Substring(p.Length - 2) + "\u2069";
    }

    // ألوان الثيم (فاتح / داكن)
    private string ColBg => IsDark ? "#0F1117" : "#F4F6F8";
    private string ColCard => IsDark ? "#191C26" : "#FFFFFF";
    private string ColCardBorder => IsDark ? "#2A2E3D" : "#E0E0E0";
    private string ColText => IsDark ? "#ECEFF4" : "#212121";
    private string ColTextSub => IsDark ? "#A6B0C3" : "#455A64";
    private string ColAccentTitle => IsDark ? "#81C784" : "#1B5E20";
    private string ColHeaderBg => IsDark ? "#133A18" : "#1B5E20";
    private string ColNavBg => IsDark ? "#151821" : "#FFFFFF";
    private string ColTabActiveBg => IsDark ? "#1F3B26" : "#E8F5E9";
    private string ColTabActiveTxt => IsDark ? "#81C784" : "#1B5E20";
    private string ColTabIdleTxt => IsDark ? "#8B95A8" : "#616161";
    private string ColStudentItemBg => IsDark ? "#202432" : "#F9FBE7";
    private string ColStudentItemBorder => IsDark ? "#31374B" : "#DCEDC8";
    private string ColInputBg => IsDark ? "#232736" : "#FAFAFA";
    private string ColInputHint => IsDark ? "#7F889B" : "#757575";

    private static string DisplayStatusLabel(string? status) =>
        status == "حاضر" ? "حاضر" : (status == "مستأذن" || status == "غائب بعذر") ? "غائب بعذر" : "غائب";

    private AlertDialog.Builder NewDialog() =>
        new AlertDialog.Builder(this, IsDark
            ? Android.Resource.Style.ThemeDeviceDefaultDialogAlert
            : Android.Resource.Style.ThemeDeviceDefaultLightDialogAlert);

    private Toast? _activeToast;
    private void ShowToast(string msg, ToastLength length = ToastLength.Short)
    {
        try
        {
            _activeToast?.Cancel();
            _activeToast = Toast.MakeText(this, msg, length);
            _activeToast?.Show();
        }
        catch { }
    }

    private void ConfirmCriticalAction(string title, string message, string confirmLabel, Action onConfirmed)
    {
        NewDialog()
            .SetTitle($"⚠️ {title}")
            .SetMessage(message)
            .SetPositiveButton(confirmLabel, (s, e) => onConfirmed())
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _db = new AppDatabase(this);
        _prefs = GetSharedPreferences("HalaqaPrefs", FileCreationMode.Private)!;
        ArabicHelper.SyncHijriOffset(_prefs);
        _db.PurgeExpiredTrashStudents();
        _db.EnsureDefaultCertificateTemplate();
        DailyReminderReceiver.ScheduleIfEnabled(this);

        if (Window?.DecorView != null)
            Window.DecorView.LayoutDirection = LayoutDirection.Rtl;
        Window?.SetStatusBarColor(Color.ParseColor(IsDark ? "#0B240E" : "#144A18"));

        var root = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            LayoutParameters = new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent)
        };
        root.SetBackgroundColor(Color.ParseColor(ColBg));

        root.AddView(BuildTopHeader());

        var contentHost = new FrameLayout(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f)
        };

        _tabViews[0] = BuildDailyTab();
        _tabViews[1] = BuildStudentsTab();
        _tabViews[2] = BuildReportsTab();
        _tabViews[3] = BuildSettingsTab();

        for (int i = 0; i < 4; i++)
        {
            _tabViews[i].Visibility = i == 0 ? ViewStates.Visible : ViewStates.Gone;
            contentHost.AddView(_tabViews[i]);
        }
        root.AddView(contentHost);
        root.AddView(BuildBottomNavBar());

        SetContentView(root);
        SwitchTab(0);
        HandleIncomingShareIntent(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Intent = intent;
        HandleIncomingShareIntent(intent);
    }

    protected override void OnResume()
    {
        base.OnResume();
        _dailyCacheDirty = true;
        _studentsCacheDirty = true;
        if (_suppressPinOnNextResume)
        {
            _suppressPinOnNextResume = false;
            _pinUnlockedSession = true;
        }
        PromptFullAppPinUnlockIfNeeded();
        RefreshCurrentTab();
        if (_currentTab != 3)
        {
            UpdatePermissionBadge();
            UpdateBackupBadge();
        }
    }

    protected override void OnStop()
    {
        base.OnStop();
        if (!IsChangingConfigurations && !_suppressPinOnNextResume)
            _pinUnlockedSession = false;
    }

    private void VerifyPinIfRequired(bool requirePin, string title, Action onVerified)
    {
        if (!requirePin || !AppDatabase.HasSecurityPin(_prefs))
        {
            onVerified();
            return;
        }

        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(18), Dp(10), Dp(18), Dp(10));
        var edtPin = MakeEditText("أدخل رمز PIN", "", InputTypes.ClassNumber | InputTypes.NumberVariationPassword);
        box.AddView(edtPin);

        NewDialog()
            .SetTitle($"🔐 {title}")
            .SetView(box)
            .SetPositiveButton("تحقق", (s, e) =>
            {
                if (AppDatabase.VerifySecurityPin(_prefs, edtPin.Text))
                    onVerified();
                else
                    ShowToast("❌ رمز PIN غير صحيح");
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void PromptFullAppPinUnlockIfNeeded()
    {
        if (!AppDatabase.IsPinLockAppEnabled(_prefs) || _pinUnlockedSession || _pinDialogVisible)
            return;

        _pinDialogVisible = true;
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(18), Dp(10), Dp(18), Dp(10));
        var tvMsg = new TextView(this) { Text = "التطبيق محمي برمز PIN — أدخل الرمز للمتابعة:", TextSize = 13 };
        tvMsg.SetTextColor(Color.ParseColor(ColTextSub));
        var edtPin = MakeEditText("رمز PIN", "", InputTypes.ClassNumber | InputTypes.NumberVariationPassword);
        var tvErr = new TextView(this) { Text = "", TextSize = 12 };
        tvErr.SetTextColor(Color.ParseColor("#EF5350"));
        box.AddView(tvMsg);
        box.AddView(edtPin);
        box.AddView(tvErr);

        var dlg = NewDialog()
            .SetTitle("🔒 قفل التطبيق")
            .SetView(box)
            .SetCancelable(false)
            .SetPositiveButton("فتح", (EventHandler<DialogClickEventArgs>?)null)
            .SetNegativeButton("خروج", (s, e) => { _pinDialogVisible = false; Finish(); })
            .Create();

        dlg.Show();
        var posBtn = dlg.GetButton((int)DialogButtonType.Positive);
        if (posBtn != null)
        {
            posBtn.Click += (s, e) =>
            {
                if (AppDatabase.VerifySecurityPin(_prefs, edtPin.Text))
                {
                    _pinUnlockedSession = true;
                    _pinDialogVisible = false;
                    dlg.Dismiss();
                }
                else
                {
                    tvErr.Text = "❌ رمز PIN غير صحيح، حاول مرة أخرى";
                    edtPin.Text = "";
                }
            };
        }
    }

    protected override void OnDestroy()
    {
        try
        {
            if (_dailySearchRunnable != null) _uiDebounceHandler.RemoveCallbacks(_dailySearchRunnable);
            if (_studentSearchRunnable != null) _uiDebounceHandler.RemoveCallbacks(_studentSearchRunnable);
        }
        catch { }
        base.OnDestroy();
    }

    private void HandleIncomingShareIntent(Intent? intent)
    {
        if (intent?.Action == Intent.ActionSend && intent.Type == "text/plain")
        {
            string sharedText = intent.GetStringExtra(Intent.ExtraText) ?? "";
            intent.SetAction(null);
            if (!string.IsNullOrWhiteSpace(sharedText))
                ImportBulkTextAndNotify(sharedText, "مشاركة من واتساب");
        }
    }

    private void ImportBulkTextAndNotify(string rawText, string dialogTitle)
    {
        var cards = CardParser.SplitMultipleMessages(rawText);
        if (cards.Count == 0)
        {
            ShowToast("لم يتم العثور على بطاقة حضور أو استئذان صالحة في النص", ToastLength.Long);
            return;
        }

        ShowToast("⏳ جاري معالجة البطاقات في الخلفية...", ToastLength.Short);
        Task.Run(() =>
        {
            var summary = new StringBuilder();
            int count = 0;
            int failed = 0;
            string lastDateIso = _selectedDate;

            var wDb = _db.WritableDatabase!;
            wDb.BeginTransaction();
            _db.BeginBatchCache();
            try
            {
                foreach (var card in cards)
                {
                    try
                    {
                        var res = _db.ProcessAndRecordCard(this, card.Sender, card.CardText, card.Timestamp);
                        if (!string.IsNullOrEmpty(res.Status))
                        {
                            count++;
                            lastDateIso = res.DateIso;
                            if (count <= 35)
                            {
                                string warnTag = res.ProcessedFields.ContainsKey(AppDatabase.WarningFieldKey) ? " ⚠️" : "";
                                summary.AppendLine($"• {res.StudentName} ({DisplayStatusLabel(res.Status)}) - {res.DateIso}{warnTag}");
                            }
                        }
                    }
                    catch
                    {
                        failed++;
                    }
                }
                _db.TrimIgnoredMessages();
                wDb.SetTransactionSuccessful();
            }
            finally
            {
                _db.EndBatchCache();
                wDb.EndTransaction();
            }

            int queued = _db.GetIgnoredMessagesCount();
            string queuedNote = queued > 0 ? $"\n\n📥 توجد {queued} رسالة في صندوق المراجعة." : "";
            string failNote = failed > 0 ? $"\n⚠️ تم تجاوز {failed} بطاقة متعذرة بأمان." : "";
            string bodyMsg = count > 35
                ? $"تم تسجيل {count} بطاقة بنجاح.{failNote}{queuedNote}"
                : (summary.ToString().TrimEnd() + failNote + queuedNote);

            RunOnUiThread(() =>
            {
                _selectedDate = lastDateIso;
                SwitchTab(0);
                NewDialog()
                    .SetTitle($"{dialogTitle} (تم تسجيل {count})")
                    .SetMessage(bodyMsg)
                    .SetPositiveButton("حسناً", (s, e) => { })
                    .Show();
            });
        });
    }

    private void PasteFromClipboardAndImport()
    {
        var clipboard = GetSystemService(ClipboardService) as Android.Content.ClipboardManager;
        var primaryClip = clipboard?.PrimaryClip;
        string clipText = (primaryClip != null && primaryClip.ItemCount > 0)
            ? (primaryClip.GetItemAt(0)?.CoerceToText(this) ?? "")
            : "";

        if (string.IsNullOrWhiteSpace(clipText))
        {
            ShowToast("الحافظة فارغة — انسخ رسالة أو أكثر أولاً", ToastLength.Long);
            return;
        }

        ImportBulkTextAndNotify(clipText, "التسجيل من الحافظة");
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        bool granted = grantResults.Length > 0 && grantResults[0] == Permission.Granted;
        if (requestCode == ReqPostNotificationsCode)
        {
            if (granted) DailyReminderReceiver.ScheduleIfEnabled(this);
            else ShowToast("لم يتم منح صلاحية الإشعارات للتذكير اليومي");
            return;
        }
        if (!granted)
        {
            ShowToast("يجب منح صلاحية جهات الاتصال لتنفيذ هذه الميزة");
            return;
        }

        if (requestCode == ReqContactsImportCode) OpenContactsImportDialog();
        else if (requestCode == ReqContactsAutoLinkCode) RunAutoLinkContacts();
    }

    private bool IsSqliteDatabaseUri(Android.Net.Uri uri)
    {
        try
        {
            using var s = ContentResolver?.OpenInputStream(uri);
            if (s == null) return false;
            byte[] buf = new byte[16];
            int n = s.Read(buf, 0, buf.Length);
            return n >= 15 && Encoding.ASCII.GetString(buf, 0, 15) == "SQLite format 3";
        }
        catch { return false; }
    }

    private bool IsFullBackupZipUri(Android.Net.Uri uri)
    {
        try
        {
            using var s = ContentResolver?.OpenInputStream(uri);
            if (s == null) return false;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            byte[] data = ms.ToArray();
            if (data.Length < 4 || data[0] != 0x50 || data[1] != 0x4B) return false;
            ms.Position = 0;
            using var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Read);
            return zip.GetEntry("HalaqaDB.db") != null || zip.GetEntry("HalaqaSettings.json") != null;
        }
        catch { return false; }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        var fileUri = data?.Data;
        if (requestCode == RequestPickCertLogo && resultCode == Result.Ok && fileUri != null)
        {
            HandleCertAssetPicked(fileUri, CertificatePdfGenerator.AssetLogoFile, "شعار المقرأة");
            return;
        }
        if (requestCode == RequestPickCertSignature && resultCode == Result.Ok && fileUri != null)
        {
            HandleCertAssetPicked(fileUri, CertificatePdfGenerator.AssetSignatureFile, "توقيع الشيخ");
            return;
        }
        if (requestCode == RequestPickCertStamp && resultCode == Result.Ok && fileUri != null)
        {
            HandleCertAssetPicked(fileUri, CertificatePdfGenerator.AssetStampFile, "ختم الحلقة");
            return;
        }
        if (requestCode == RequestPickImportSettingsJson && resultCode == Result.Ok && fileUri != null)
        {
            HandleSettingsJsonImportUri(fileUri);
            return;
        }
        if (requestCode == RequestPickImportCertHtml && resultCode == Result.Ok && data != null)
        {
            var pickedUris = new List<Android.Net.Uri>();
            if (data.ClipData != null && data.ClipData.ItemCount > 0)
            {
                for (int ci = 0; ci < data.ClipData.ItemCount; ci++)
                {
                    var u = data.ClipData.GetItemAt(ci)?.Uri;
                    if (u != null) pickedUris.Add(u);
                }
            }
            else if (fileUri != null)
            {
                pickedUris.Add(fileUri);
            }
            if (pickedUris.Count > 0)
                HandleCertTemplateImportUris(pickedUris);
            return;
        }
        if (requestCode == ReqImportFileCode && resultCode == Result.Ok && fileUri != null)
        {
            if (IsSqliteDatabaseUri(fileUri) || IsFullBackupZipUri(fileUri))
            {
                ConfirmCriticalAction(
                    "تأكيد استعادة النسخة الاحتياطية",
                    "الملف المختار هو نسخة احتياطية كاملة.\nسيتم استبدال البيانات الحالية بمحتوى هذه النسخة.\n\nهل تريد المتابعة؟",
                    "نعم، استبدل واستعد",
                    () => ProcessSelectedImportFile(fileUri));
                return;
            }

            ProcessSelectedImportFile(fileUri);
        }
        else if (requestCode == RequestPickMergeDb && resultCode == Result.Ok && fileUri != null)
        {
            try
            {
                using var stream = ContentResolver?.OpenInputStream(fileUri);
                if (stream == null)
                {
                    ShowToast("تعذر قراءة الملف المختار");
                    return;
                }

                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                var (ok, summary) = _db.MergeExternalDatabaseBytes(ms.ToArray());

                if (ok)
                {
                    RefreshCurrentTab();
                    NewDialog()
                        .SetTitle("نتيجة الدمج")
                        .SetMessage(summary)
                        .SetPositiveButton("حسناً", (d, w) => { })
                        .Show();
                }
                else
                {
                    ShowToast(summary, ToastLength.Long);
                }
            }
            catch (Exception ex)
            {
                ShowToast($"خطأ: {ex.Message}", ToastLength.Long);
            }
        }
    }

    private AlertDialog ShowLoadingDialog(string message)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        box.SetGravity(GravityFlags.CenterVertical);
        box.SetPadding(Dp(20), Dp(18), Dp(20), Dp(18));

        var pb = new ProgressBar(this) { Indeterminate = true };
        var tv = new TextView(this) { Text = message, TextSize = 14 };
        tv.SetTextColor(Color.ParseColor(ColText));
        tv.SetPadding(Dp(14), 0, Dp(14), 0);

        box.AddView(pb);
        box.AddView(tv);

        var dlg = NewDialog()
            .SetView(box)
            .SetCancelable(false)
            .Create();
        dlg.Show();
        return dlg;
    }

    private void ProcessSelectedImportFile(Android.Net.Uri fileUri)
    {
        var loading = ShowLoadingDialog("⏳ جاري قراءة وتحليل الملف...");
        Task.Run(() =>
        {
            ExcelImporter.PreparedImportPayload? payload = null;
            Exception? error = null;
            try
            {
                payload = ExcelImporter.AnalyzeUriForImport(this, _db, fileUri, _selectedDate);
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                _db.EndBatchCache();
            }

            RunOnUiThread(() =>
            {
                try { loading.Dismiss(); } catch { }

                if (error != null || payload == null)
                {
                    NewDialog()
                        .SetTitle("⚠️ تعذر تحليل الملف")
                        .SetMessage(error?.Message ?? "حدث خطأ غير متوقع أثناء قراءة الملف.")
                        .SetPositiveButton("حسناً", (s, e) => { })
                        .Show();
                    return;
                }

                if (payload.IsHandledDirectly)
                {
                    RefreshCurrentTab();
                    NewDialog()
                        .SetTitle("نتيجة الاستيراد")
                        .SetMessage(payload.DirectMessage)
                        .SetPositiveButton("حسناً", (s, e) => { })
                        .Show();
                    return;
                }

                if (payload.IsWhatsAppChat && payload.UnregisteredStudents.Count > 0)
                {
                    ShowUnregisteredStudentsSelectionDialog(payload.WaCards, payload.UnregisteredStudents);
                }
                else
                {
                    RunWhatsAppCardsBatchInBackground(payload.WaCards, new List<UnregisteredCandidate>());
                }
            });
        });
    }

    private void ShowUnregisteredStudentsSelectionDialog(
        List<WhatsAppChatImporter.ExtractedChatCard> waCards,
        List<UnregisteredCandidate> candidates)
    {
        var selectedNames = new HashSet<string>(candidates.Select(c => c.Name));
        var checkBoxes = new List<(CheckBox Cb, string Name)>();

        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(14), Dp(10), Dp(14), Dp(10));

        var tvHint = new TextView(this)
        {
            Text = $"تم العثور على {candidates.Count} اسم غير مسجّل في قائمة الطلاب ضمن المحادثة. حدّد من تريد إضافته:",
            TextSize = 13
        };
        tvHint.SetTextColor(Color.ParseColor(ColTextSub));
        root.AddView(tvHint);

        var actionRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        actionRow.SetPadding(0, Dp(6), 0, Dp(6));

        var btnAll = MakeSmallBtn("تحديد الكل", IsDark ? "#1F3B26" : "#E8F5E9", ColAccentTitle);
        btnAll.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };

        var btnNone = MakeSmallBtn("إلغاء الكل", IsDark ? "#2A2E3D" : "#ECEFF1", ColText);
        btnNone.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };

        actionRow.AddView(btnAll);
        actionRow.AddView(btnNone);
        root.AddView(actionRow);

        var listScroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(320))
        };
        var checkBoxHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        listScroll.AddView(checkBoxHost);

        foreach (var cand in candidates)
        {
            var cb = new CheckBox(this)
            {
                Text = $"{cand.Name}  ({cand.CardCount} بطاقة)",
                Checked = true,
                TextSize = 14
            };
            cb.SetTextColor(Color.ParseColor(ColText));
            cb.SetPadding(0, Dp(4), 0, Dp(4));
            cb.CheckedChange += (s, e) =>
            {
                if (e.IsChecked) selectedNames.Add(cand.Name);
                else selectedNames.Remove(cand.Name);
            };
            checkBoxes.Add((cb, cand.Name));
            checkBoxHost.AddView(cb);
        }

        btnAll.Click += (s, e) =>
        {
            selectedNames.Clear();
            foreach (var item in checkBoxes)
            {
                item.Cb.Checked = true;
                selectedNames.Add(item.Name);
            }
        };

        btnNone.Click += (s, e) =>
        {
            selectedNames.Clear();
            foreach (var item in checkBoxes)
                item.Cb.Checked = false;
        };

        root.AddView(listScroll);

        NewDialog()
            .SetTitle("👥 إضافة غير المسجلين إلى الطلاب")
            .SetView(root)
            .SetPositiveButton("اعتماد وإضافة المحددين", (s, e) =>
            {
                var chosen = candidates.Where(c => selectedNames.Contains(c.Name)).ToList();
                RunWhatsAppCardsBatchInBackground(waCards, chosen);
            })
            .SetNeutralButton("تسجيل البطاقات دون إضافة", (s, e) =>
            {
                RunWhatsAppCardsBatchInBackground(waCards, new List<UnregisteredCandidate>());
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void RunWhatsAppCardsBatchInBackground(
        List<WhatsAppChatImporter.ExtractedChatCard> waCards,
        List<UnregisteredCandidate> studentsToAdd)
    {
        var loading = ShowLoadingDialog($"⏳ جاري استيراد {waCards.Count} بطاقة...");
        Task.Run(() =>
        {
            string summaryMsg = "";
            Exception? error = null;
            _db.BeginBatchCache();
            try
            {
                var (_, _, _, msg) = WhatsAppChatImporter.ImportCardsBatch(this, _db, waCards, studentsToAdd);
                summaryMsg = msg;
            }
            catch (Exception ex)
            {
                error = ex;
            }

            RunOnUiThread(() =>
            {
                try { loading.Dismiss(); } catch { }
                RefreshCurrentTab();

                if (error != null)
                {
                    NewDialog()
                        .SetTitle("⚠️ خطأ أثناء استيراد المحادثة")
                        .SetMessage($"{error.Message}\n\n{error.GetType().Name}")
                        .SetPositiveButton("حسناً", (s, e) => { })
                        .Show();
                }
                else
                {
                    NewDialog()
                        .SetTitle("نتيجة استيراد المحادثة")
                        .SetMessage(summaryMsg)
                        .SetPositiveButton("حسناً", (s, e) => { })
                        .Show();
                }
            });
        });
    }

    private void LaunchFileImportPicker()
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        intent.PutExtra(Intent.ExtraMimeTypes, new[]
        {
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "text/csv",
            "text/comma-separated-values",
            "text/plain",
            "application/x-sqlite3",
            "application/zip",
            "application/octet-stream"
        });
        _suppressPinOnNextResume = true;
        StartActivityForResult(intent, ReqImportFileCode);
    }

    private View BuildTopHeader()
    {
        var header = new LinearLayout(this) { Orientation = Orientation.Vertical };
        header.SetBackgroundColor(Color.ParseColor(ColHeaderBg));
        header.SetPadding(Dp(16), Dp(14), Dp(16), Dp(12));

        var topRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        topRow.SetGravity(GravityFlags.CenterVertical);

        var tvTitle = new TextView(this)
        {
            Text = "🕌 محضر الحلقة القرآنية المتكامل",
            TextSize = 17,
            LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
        };
        tvTitle.SetTextColor(Color.White);
        tvTitle.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);

        _tvHeaderPrivacyBadge = new TextView(this)
        {
            Text = IsPrivacyMode ? "🔒 خصوصية مفعّلة" : "🔓 خصوصية",
            TextSize = 11,
            Visibility = ViewStates.Visible
        };
        _tvHeaderPrivacyBadge.SetTextColor(Color.White);
        _tvHeaderPrivacyBadge.SetPadding(Dp(10), Dp(4), Dp(10), Dp(4));
        _tvHeaderPrivacyBadge.Click += (s, e) => TogglePrivacyModeQuick();

        topRow.AddView(tvTitle);
        topRow.AddView(_tvHeaderPrivacyBadge);

        _tvHeaderDates = new TextView(this) { TextSize = 12 };
        _tvHeaderDates.SetTextColor(Color.ParseColor("#C8E6C9"));
        _tvHeaderDates.SetPadding(0, Dp(4), 0, 0);

        header.AddView(topRow);
        header.AddView(_tvHeaderDates);
        UpdateHeaderDisplays();
        return header;
    }

    private void UpdateHeaderDisplays()
    {
        if (_tvHeaderDates != null)
        {
            DateTime now = DateTime.Now;
            _tvHeaderDates.Text = $"📅 {ArabicHelper.GetArabicDayName(now)}، {ArabicHelper.ToHijriFull(now)}  |  {now:yyyy/MM/dd} م";
        }
        if (_tvHeaderPrivacyBadge != null)
        {
            _tvHeaderPrivacyBadge.Visibility = ViewStates.Visible;
            _tvHeaderPrivacyBadge.Text = IsPrivacyMode ? "🔒 خصوصية مفعّلة" : "🔓 خصوصية";
            var pBg = new GradientDrawable();
            pBg.SetCornerRadius(Dp(14));
            pBg.SetColor(Color.ParseColor(IsPrivacyMode ? "#EF6C00" : "#33FFFFFF"));
            _tvHeaderPrivacyBadge.Background = pBg;
        }
    }

    private View BuildBottomNavBar()
    {
        var nav = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        nav.SetBackgroundColor(Color.ParseColor(ColNavBg));
        nav.Elevation = Dp(8);
        nav.SetPadding(Dp(4), Dp(4), Dp(4), Dp(4));

        string[] labels = { "📋\nالكشف", "👥\nالطلاب", "📊\nالتقارير", "⚙️\nالإعدادات" };
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            var btn = new Button(this)
            {
                Text = labels[i],
                TextSize = 12,
                LayoutParameters = new LinearLayout.LayoutParams(0, Dp(56), 1f)
            };
            btn.SetAllCaps(false);
            btn.SetPadding(0, Dp(4), 0, Dp(4));
            btn.Click += (s, e) => SwitchTab(idx);
            _tabButtons[i] = btn;
            nav.AddView(btn);
        }
        return nav;
    }

    private void SwitchTab(int index)
    {
        _currentTab = index;
        for (int i = 0; i < 4; i++)
        {
            _tabViews[i].Visibility = i == index ? ViewStates.Visible : ViewStates.Gone;
            bool active = i == index;
            var bg = new GradientDrawable();
            bg.SetCornerRadius(Dp(10));
            bg.SetColor(active ? Color.ParseColor(ColTabActiveBg) : Color.Transparent);
            _tabButtons[i].Background = bg;
            _tabButtons[i].SetTextColor(Color.ParseColor(active ? ColTabActiveTxt : ColTabIdleTxt));
            _tabButtons[i].SetTypeface(null, active ? TypefaceStyle.Bold : TypefaceStyle.Normal);
        }
        RefreshCurrentTab();
    }

    private void RefreshCurrentTab()
    {
        ArabicHelper.SyncHijriOffset(_prefs);
        UpdateHeaderDisplays();
        UpdateIgnoredBadges();
        if (_currentTab == 0) RefreshDailySheet();
        else if (_currentTab == 1) RefreshStudentsList();
        else if (_currentTab == 2) { }
        else if (_currentTab == 3)
        {
            UpdatePermissionBadge();
            UpdateBackupBadge();
            UpdateTrashBinButton();
            UpdateVacationStatusLabel();
            RenderWeeklyHolidaysList();
        }
    }

    // ============================================================
    // التبويب 1: الكشف اليومي المضغوط + بطاقات الإحصائيات وشريط التقدم + بحث سريع + أدوات اليوم
    // ============================================================
    private ScrollView BuildDailyTab()
    {
        var scroll = new ScrollView(this);
        var container = MakePageLayout();

        var dateCard = MakeCard();
        var navRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };

        var btnPrev = MakeSmallBtn("◀ السابق", IsDark ? "#2A2E3D" : "#E0E0E0", ColText);
        btnPrev.Click += (s, e) => ShiftSelectedDate(-1);

        _btnDatePicker = MakeSmallBtn("", "#1B5E20", "#FFFFFF");
        _btnDatePicker.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(6), RightMargin = Dp(6) };
        _btnDatePicker.Click += (s, e) => ShowDatePicker(_selectedDate, d => { _selectedDate = d; RefreshDailySheet(); });

        var btnNext = MakeSmallBtn("التالي ▶", IsDark ? "#2A2E3D" : "#E0E0E0", ColText);
        btnNext.Click += (s, e) => ShiftSelectedDate(1);

        navRow.AddView(btnPrev);
        navRow.AddView(_btnDatePicker);
        navRow.AddView(btnNext);
        dateCard.AddView(navRow);

        // صف واحد مضغوط لأزرار اليوم السريعة بدلاً من 4 صفوف
        var quickRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        quickRow.SetPadding(0, Dp(6), 0, 0);

        var btnToday = MakeSmallBtn("📅 اليوم", "#388E3C", "#FFFFFF");
        btnToday.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 0.9f) { LeftMargin = Dp(3) };
        btnToday.Click += (s, e) => { _selectedDate = DateTime.Now.ToString("yyyy-MM-dd"); RefreshDailySheet(); };

        var btnAfterHalaqa = MakeSmallBtn("📋 ما بعد الحلقة", "#6A1B9A", "#FFFFFF");
        btnAfterHalaqa.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.25f) { LeftMargin = Dp(3), RightMargin = Dp(3) };
        btnAfterHalaqa.Click += (s, e) => OpenAfterHalaqaSummaryDialog();

        var btnDayTools = MakeSmallBtn("⚡ أدوات اليوم", "#0277BD", "#FFFFFF");
        btnDayTools.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.15f) { RightMargin = Dp(3) };
        btnDayTools.Click += (s, e) => OpenDailyToolsDialog();

        quickRow.AddView(btnToday);
        quickRow.AddView(btnAfterHalaqa);
        quickRow.AddView(btnDayTools);
        dateCard.AddView(quickRow);

        // 3 بطاقات إحصائيات ملوّنة (حاضر / بعذر / غائب)
        var statsRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        statsRow.SetPadding(0, Dp(10), 0, Dp(6));

        var (cardPresent, tvPresVal) = BuildMiniStatCard("✅ حاضر", IsDark ? "#1B3322" : "#E8F5E9", IsDark ? "#81C784" : "#2E7D32");
        var (cardExcused, tvExcVal) = BuildMiniStatCard("🟡 بعذر", IsDark ? "#332A14" : "#FFF8E1", IsDark ? "#FFD54F" : "#F57F17");
        var (cardAbsent, tvAbsVal) = BuildMiniStatCard("❌ غائب", IsDark ? "#381B1E" : "#FFEBEE", IsDark ? "#EF9A9A" : "#C62828");

        _statCardPresent = cardPresent;
        _statCardExcused = cardExcused;
        _statCardAbsent = cardAbsent;
        _tvStatPresent = tvPresVal;
        _tvStatExcused = tvExcVal;
        _tvStatAbsent = tvAbsVal;

        cardPresent.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };
        cardExcused.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4), RightMargin = Dp(4) };
        cardAbsent.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };

        cardPresent.Click += (s, e) => { _statusFilter = _statusFilter == "حاضر" ? "الكل" : "حاضر"; UpdateFilterButtonsStyle(); RefreshDailySheetCore(forceReload: false); };
        cardExcused.Click += (s, e) => { _statusFilter = _statusFilter == "مستأذن" ? "الكل" : "مستأذن"; UpdateFilterButtonsStyle(); RefreshDailySheetCore(forceReload: false); };
        cardAbsent.Click += (s, e) => { _statusFilter = _statusFilter == "غائب" ? "الكل" : "غائب"; UpdateFilterButtonsStyle(); RefreshDailySheetCore(forceReload: false); };

        statsRow.AddView(cardPresent);
        statsRow.AddView(cardExcused);
        statsRow.AddView(cardAbsent);
        dateCard.AddView(statsRow);

        _tvDailyFilterHint = new TextView(this) { Text = "العرض: الكل (اضغط على أي بطاقة للتصفية)", TextSize = 11 };
        _tvDailyFilterHint.SetTextColor(Color.ParseColor(ColTextSub));
        _tvDailyFilterHint.SetPadding(0, 0, 0, Dp(2));
        dateCard.AddView(_tvDailyFilterHint);

        // شريط التقدم اليومي
        _pbDailyProgress = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal)
        {
            Max = 100,
            Progress = 0,
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(8)) { TopMargin = Dp(2) }
        };
        if (_pbDailyProgress.ProgressDrawable != null)
            _pbDailyProgress.ProgressDrawable.SetColorFilter(Color.ParseColor(IsDark ? "#66BB6A" : "#2E7D32"), PorterDuff.Mode.SrcIn!);
        dateCard.AddView(_pbDailyProgress);

        _tvDailyProgressLabel = new TextView(this) { TextSize = 12 };
        _tvDailyProgressLabel.SetPadding(0, Dp(4), 0, 0);
        _tvDailyProgressLabel.SetTextColor(Color.ParseColor(ColTextSub));
        dateCard.AddView(_tvDailyProgressLabel);

        _tvLiveStatus = new TextView(this) { TextSize = 11 };
        _tvLiveStatus.SetPadding(0, Dp(2), 0, 0);
        _tvLiveStatus.SetTextColor(Color.ParseColor(ColTextSub));
        dateCard.AddView(_tvLiveStatus);

        // شريط بحث سريع داخل الكشف اليومي (مع تأخير ذكي لمنع التقطيع أثناء الكتابة)
        _edtDailySearch = MakeEditText("🔍 بحث سريع عن طالب في كشف اليوم...");
        _edtDailySearch.TextChanged += (s, e) =>
        {
            if (_dailySearchRunnable != null) _uiDebounceHandler.RemoveCallbacks(_dailySearchRunnable);
            _dailySearchRunnable = new Java.Lang.Runnable(() => RefreshDailySheetCore(forceReload: false));
            _uiDebounceHandler.PostDelayed(_dailySearchRunnable, 180);
        };
        dateCard.AddView(_edtDailySearch);

        var sortCatRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        sortCatRow.SetPadding(0, Dp(6), 0, 0);

        _btnSortMode = MakeSmallBtn(SortModeLabels[_sortMode], IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        _btnSortMode.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.4f) { LeftMargin = Dp(4) };
        _btnSortMode.Click += (s, e) =>
        {
            _sortMode = (_sortMode + 1) % SortModeLabels.Length;
            _btnSortMode.Text = SortModeLabels[_sortMode];
            RefreshDailySheetCore(forceReload: false);
        };

        _btnCategoryFilter = MakeSmallBtn($"المستوى: {_categoryFilter}", IsDark ? "#232736" : "#ECEFF1", ColText);
        _btnCategoryFilter.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };
        _btnCategoryFilter.Click += (s, e) =>
        {
            var opts = new List<string> { "الكل" };
            opts.AddRange(AppDatabase.GetStudentCategories(_prefs));
            int nextIdx = (opts.IndexOf(_categoryFilter) + 1) % opts.Count;
            _categoryFilter = opts[nextIdx];
            _btnCategoryFilter.Text = $"المستوى: {_categoryFilter}";
            RefreshDailySheetCore(forceReload: false);
        };

        sortCatRow.AddView(_btnSortMode);
        sortCatRow.AddView(_btnCategoryFilter);
        dateCard.AddView(sortCatRow);

        UpdateFilterButtonsStyle();

        _btnIgnoredShortcut = MakeActionBtn("", "#6A1B9A");
        _btnIgnoredShortcut.Visibility = ViewStates.Gone;
        _btnIgnoredShortcut.Click += (s, e) => OpenIgnoredMessagesDialog();
        dateCard.AddView(_btnIgnoredShortcut);

        container.AddView(dateCard);

        _dailyCardsContainer = new LinearLayout(this) { Orientation = Orientation.Vertical };
        container.AddView(_dailyCardsContainer);

        scroll.AddView(container);
        return scroll;
    }

    private (LinearLayout Card, TextView ValueView) BuildMiniStatCard(string label, string bgHex, string fgHex)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetGravity(GravityFlags.Center);
        box.SetPadding(Dp(6), Dp(8), Dp(6), Dp(8));
        var bg = new GradientDrawable();
        bg.SetCornerRadius(Dp(10));
        bg.SetColor(Color.ParseColor(bgHex));
        bg.SetStroke(1, Color.ParseColor(fgHex));
        box.Background = bg;

        var tvVal = new TextView(this) { Text = "0", TextSize = 18, Gravity = GravityFlags.Center };
        tvVal.SetTextColor(Color.ParseColor(fgHex));
        tvVal.SetTypeface(null, TypefaceStyle.Bold);

        var tvLbl = new TextView(this) { Text = label, TextSize = 11, Gravity = GravityFlags.Center };
        tvLbl.SetTextColor(Color.ParseColor(fgHex));

        box.AddView(tvVal);
        box.AddView(tvLbl);
        return (box, tvVal);
    }

    private void OpenDailyToolsDialog()
    {
        var actions = new List<(string Label, Action Handler)>();
        if (IsEditMode)
            actions.Add(("✅ تحضير جماعي سريع (حاضر / بعذر)", OpenBulkAttendanceDialog));

        actions.Add(("📋 ملخص ما بعد الحلقة (الغائبون والمتمّون)", OpenAfterHalaqaSummaryDialog));
        actions.Add(("📅 الانتقال إلى آخر يوم مسجّل", JumpToLatestRecordedDate));
        actions.Add(("📋 نسخ نموذج البطاقة الجاهز (حضور / استئذان)", OpenChooseBlankCardTemplateDialog));
        actions.Add(("📝 نسخ ملخص اليوم للواتساب", CopyDailySummaryToClipboard));
        actions.Add(("📥 لصق وتسجيل تقارير من الحافظة", PasteFromClipboardAndImport));
        actions.Add(("📢 تذكير الطلاب المتأخرين", ShareLateStudentsReminder));
        actions.Add(("🔄 إعادة تنسيق وربط سجلات اليوم", ReanalyzeSelectedDayRecords));

        if (IsEditMode)
        {
            actions.Add(("🗑️ مسح سجلات هذا اليوم", () =>
            {
                ConfirmCriticalAction(
                    "تأكيد مسح سجلات اليوم",
                    $"هل أنت متأكد من حذف جميع سجلات التحضير ليوم {_selectedDate} نهائياً؟",
                    "نعم، احذف سجلات اليوم",
                    () =>
                    {
                        _db.DeleteAttendanceForDate(_selectedDate);
                        RefreshDailySheet();
                        ShowToast("تم مسح سجلات اليوم المحدد");
                    });
            }));
        }

        NewDialog()
            .SetTitle($"⚡ أدوات يوم {_selectedDate}")
            .SetItems(actions.Select(a => a.Label).ToArray(), (s, args) =>
            {
                if (args.Which >= 0 && args.Which < actions.Count)
                    actions[args.Which].Handler();
            })
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Show();
    }

    private void JumpToLatestRecordedDate()
    {
        var dates = _db.GetAllActiveDatesDescending(limit: 1);
        if (dates.Count == 0)
        {
            ShowToast("لا توجد سجلات محفوظة بعد");
            return;
        }
        _selectedDate = dates[0];
        RefreshDailySheet();
        ShowToast($"📅 تم الانتقال إلى آخر يوم مسجّل: {_selectedDate}");
    }

    private void CopyBlankCardTemplateToClipboard() => OpenChooseBlankCardTemplateDialog();

    private void ReanalyzeSelectedDayRecords()
    {
        var dayRecords = _db.GetAttendanceByDate(_selectedDate).Values.ToList();
        if (dayRecords.Count == 0)
        {
            ShowToast("لا توجد سجلات في اليوم المحدد لإعادة تنسيقها");
            return;
        }

        int formatStyle = AppDatabase.GetRecitationFormatStyle(_prefs);
        int printMode = AppDatabase.GetRecitationPrintMode(_prefs);
        string customTemplate = AppDatabase.GetRecitationCustomTemplate(_prefs);
        var formattedFields = AppDatabase.GetFormattedQuranFields(_prefs);
        var quranFields = AppDatabase.GetQuranFields(_prefs);
        bool checkSurahSequence = _prefs.GetBoolean("DevCheckSurahSequence", true);

        int updated = 0;
        foreach (var rec in dayRecords)
        {
            var matched = _db.FindMatchingStudent(this, rec.StudentPhone, rec.StudentName);
            string finalName = matched?.Name ?? rec.StudentName;
            string finalPhone = (matched != null && !string.IsNullOrEmpty(matched.Phone)) ? matched.Phone : rec.StudentPhone;
            string newKey = AppDatabase.MakeStudentKey(finalPhone, finalName);

            var hist = _db.GetStudentRecitationHistoryInfo(newKey, finalName, _selectedDate);
            var fields = new Dictionary<string, string>(rec.Fields)
            {
                ["الاسم"] = finalName
            };

            int verses = rec.RecitedVerses;
            var warnings = new List<string>();

            if (rec.Status == "حاضر")
            {
                foreach (var qf in quranFields)
                {
                    if (fields.TryGetValue(qf, out var rawVal) && !string.IsNullOrWhiteSpace(rawVal) && rawVal != "لم يُحدد")
                    {
                        string cleanInput = QuranParser.StripTrailingSummaryTag(rawVal);
                        bool isTasmee = (qf == "التسميع");
                        var parsed = QuranParser.ParseQuranEntry(
                            cleanInput,
                            hist.PrevSurahIdx,
                            hist.PrevLastVerse,
                            formatStyle,
                            validateProgression: isTasmee,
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
                            if (!string.IsNullOrWhiteSpace(parsed.Warning))
                                warnings.Add(parsed.Warning);

                            if (checkSurahSequence && hist.PrevSurahIdx >= 0 && parsed.LastSurahIndex >= 0)
                            {
                                var segsToday = QuranParser.ExtractVerseSegments(cleanInput, hist.PrevSurahIdx, hist.PrevLastVerse);
                                int firstSurahToday = segsToday.Count > 0 ? segsToday[0].SurahIndex : parsed.LastSurahIndex;
                                if (firstSurahToday != hist.PrevSurahIdx)
                                {
                                    string crossWarn = QuranParser.ValidateCrossSurahProgression(
                                        firstSurahToday,
                                        hist.PrevSurahIdx,
                                        hist.PrevLastVerse,
                                        hist.InferredDirection,
                                        hist.RecitedSurahs);
                                    if (!string.IsNullOrWhiteSpace(crossWarn))
                                        warnings.Add(crossWarn);
                                }
                            }
                        }
                    }
                }

                string combinedWarn = string.Join("\n", warnings.Where(w => !string.IsNullOrWhiteSpace(w)));
                if (!string.IsNullOrWhiteSpace(combinedWarn))
                    fields[AppDatabase.WarningFieldKey] = combinedWarn;
                else
                    fields.Remove(AppDatabase.WarningFieldKey);
            }

            if (_prefs.GetBoolean("DevTajweedSpellCheck", true) &&
                fields.TryGetValue("التجويد", out var dayTaj) && !string.IsNullOrWhiteSpace(dayTaj))
            {
                fields["التجويد"] = TajweedSpellChecker.Correct(dayTaj, _prefs.GetString("CustomTajweedDict", "") ?? "");
            }

            AppDatabase.ApplyFixedFieldValues(_prefs, fields, rec.Status);

            if (newKey != rec.StudentKey)
                _db.WritableDatabase!.Delete("Attendance", "StudentKey = ? AND RecordDate = ?", new[] { rec.StudentKey, _selectedDate });

            _db.SaveAttendanceRow(newKey, finalPhone, finalName, rec.Status, _selectedDate, rec.HijriDate, rec.RecordTime, fields, verses);
            _db.RecalculateStudentProgress(newKey, finalName);
            updated++;
        }

        RefreshDailySheet();
        ShowToast($"✅ تم تحديث وإعادة تنسيق {updated} سجل لليوم المحدد", ToastLength.Long);
    }

    private void UpdateFilterButtonsStyle()
    {
        void StyleCard(LinearLayout? card, bool selected, string bgHex, string fgHex)
        {
            if (card == null) return;
            var bg = new GradientDrawable();
            bg.SetCornerRadius(Dp(10));
            bg.SetColor(Color.ParseColor(bgHex));
            bg.SetStroke(selected ? Dp(3) : 1, Color.ParseColor(fgHex));
            card.Background = bg;
        }

        StyleCard(_statCardPresent, _statusFilter == "حاضر", IsDark ? "#1B3322" : "#E8F5E9", IsDark ? "#81C784" : "#2E7D32");
        StyleCard(_statCardExcused, _statusFilter == "مستأذن", IsDark ? "#332A14" : "#FFF8E1", IsDark ? "#FFD54F" : "#F57F17");
        StyleCard(_statCardAbsent, _statusFilter == "غائب", IsDark ? "#381B1E" : "#FFEBEE", IsDark ? "#EF9A9A" : "#C62828");

        if (_tvDailyFilterHint != null)
        {
            _tvDailyFilterHint.Text = _statusFilter == "الكل"
                ? "العرض: الكل (اضغط على أي بطاقة للتصفية)"
                : $"مصفّى على: [{DisplayStatusLabel(_statusFilter)}] — اضغط مجدداً لعرض الكل";
        }
    }

    private (List<string> RowFields, List<(string Key, string Value)> HeaderFixedFields) ResolveExportPrintableFields()
    {
        var allOrdered = _db.GetDynamicFields().Where(f => f != "الاسم" && f != "التاريخ" && f != "اليوم").ToList();
        var printableSet = AppDatabase.GetPrintableFields(_prefs, allOrdered);
        var printableOrdered = allOrdered.Where(f => printableSet.Contains(f)).ToList();

        bool headerOnly = AppDatabase.ShouldPrintFixedFieldsInHeaderOnly(_prefs);
        var fixedMap = AppDatabase.GetFixedFieldConfigs(_prefs);

        var rowFields = new List<string>();
        var headerFixed = new List<(string Key, string Value)>();

        foreach (var f in printableOrdered)
        {
            if (headerOnly && fixedMap.TryGetValue(f, out var cfg) && cfg.OverrideStudent && !string.IsNullOrWhiteSpace(cfg.Value))
                headerFixed.Add((f, cfg.Value));
            else
                rowFields.Add(f);
        }

        return (rowFields, headerFixed);
    }

    private string BuildDailyWhatsAppSummary(string targetDate)
    {
        var students = _db.GetAllStudents();
        var attendance = _db.GetAttendanceByDate(targetDate);
        var (fields, headerFixed) = ResolveExportPrintableFields();
        string hijri = ArabicHelper.ToHijriFromIso(targetDate);

        var sb = new StringBuilder();
        sb.AppendLine("📊 *كشف الحضور والإنجاز اليومي*");
        sb.AppendLine($"📅 *{hijri}*  |  ({targetDate})");
        foreach (var hf in headerFixed)
            sb.AppendLine($"🏷️ {hf.Key}: *{hf.Value}*");
        sb.AppendLine("•┈┈┈┈• 🔏 ♾️ 🔏 •┈┈┈┈•\n");

        sb.AppendLine("✅ *الحاضرون وإنجازاتهم:*");
        var presentList = attendance.Values.Where(r => r.Status == "حاضر").OrderBy(r => r.StudentName).ToList();
        int c = 0;
        foreach (var rec in presentList)
        {
            c++;
            sb.AppendLine($"{c}. *{rec.StudentName}*");
            foreach (var f in fields.Where(x => x != "السبب"))
            {
                if (rec.Fields.TryGetValue(f, out var val) && !string.IsNullOrWhiteSpace(val) && val != "لم يُحدد")
                    sb.AppendLine($"   ▫ {f}: {val}");
            }
            if (c < presentList.Count)
                sb.AppendLine("──────────");
        }
        if (c == 0) sb.AppendLine("لا يوجد حضور مسجل.");

        sb.AppendLine("\n🟡 *الغائبون بعذر:*");
        int ex = 0;
        foreach (var rec in attendance.Values.Where(r => r.Status == "مستأذن").OrderBy(r => r.StudentName))
        {
            ex++;
            string reason = rec.Fields.TryGetValue("السبب", out var r) && !string.IsNullOrWhiteSpace(r) ? $" | السبب: {r}" : "";
            sb.AppendLine($"{ex}. *{rec.StudentName}*{reason}");
        }
        if (ex == 0) sb.AppendLine("لا يوجد غائبون بعذر.");

        sb.AppendLine("\n❌ *الغائبون:*");
        int ab = 0;
        foreach (var rec in attendance.Values.Where(r => r.Status == "غائب").OrderBy(r => r.StudentName))
        {
            ab++;
            string reason = rec.Fields.TryGetValue("السبب", out var r) && !string.IsNullOrWhiteSpace(r) ? $" | السبب: {r}" : "";
            sb.AppendLine($"{ab}. {rec.StudentName}{reason}");
        }
        foreach (var st in students.Where(s => !attendance.ContainsKey(s.StudentKey)))
        {
            ab++;
            sb.AppendLine($"{ab}. {st.Name}");
        }
        if (ab == 0) sb.AppendLine("لا يوجد غياب ولله الحمد.");

        return sb.ToString().TrimEnd();
    }

    private void CopyDailySummaryToClipboard()
    {
        string summary = BuildDailyWhatsAppSummary(_selectedDate);
        var clip = GetSystemService(ClipboardService) as Android.Content.ClipboardManager;
        if (clip != null)
        {
            clip.PrimaryClip = ClipData.NewPlainText("DailySummary", summary);
            ShowToast("✅ تم نسخ ملخص اليوم — الصقه مباشرة في الواتساب", ToastLength.Long);
        }
    }

    private void OpenWhatsAppChatWithPhone(string phone, string messageText, string fallbackChooserTitle)
    {
        string cleanPhone = ArabicHelper.CleanPhone(phone);
        if (cleanPhone.Length >= 9)
        {
            try
            {
                string encoded = Android.Net.Uri.Encode(messageText) ?? "";
                var waIntent = new Intent(Intent.ActionView, Android.Net.Uri.Parse($"https://wa.me/{cleanPhone}?text={encoded}"));
                StartActivity(waIntent);
                return;
            }
            catch { }
        }

        var sendIntent = new Intent(Intent.ActionSend);
        sendIntent.SetType("text/plain");
        sendIntent.PutExtra(Intent.ExtraText, messageText);
        StartActivity(Intent.CreateChooser(sendIntent, fallbackChooserTitle));
    }

    private void SendRecitationWarningToStudent(string studentName, string phone, string warningText)
    {
        string msg = $"السلام عليكم أخي {studentName}،\n⚠️ {warningText}\nيرجى المراجعة والتصحيح، جزاك الله خيراً.";
        OpenWhatsAppChatWithPhone(phone, msg, "إرسال تنبيه التسميع");
    }

    private void ShareLateStudentsReminder()
    {
        var students = _db.GetAllStudents();
        var attendance = _db.GetAttendanceByDate(_selectedDate);
        var late = students.Where(s => !s.IsFrozenOnDate(_selectedDate) && !attendance.ContainsKey(s.StudentKey)).ToList();

        if (late.Count == 0)
        {
            ShowToast("جميع الطلاب المسجلين أرسلوا تقاريرهم اليوم بحمد الله", ToastLength.Long);
            return;
        }

        string hijri = ArabicHelper.ToHijriFromIso(_selectedDate);
        var sb = new StringBuilder();
        sb.AppendLine("تنبيه قبل إغلاق كشف اليوم");
        sb.AppendLine($"التاريخ: {hijri} ({_selectedDate})");
        sb.AppendLine("\nالطلاب الذين لم تصل تقاريرهم حتى الآن:");
        for (int i = 0; i < late.Count; i++)
            sb.AppendLine($"{i + 1}. {late[i].Name}");
        sb.AppendLine("\nيرجى المبادرة بإرسال بطاقة الحضور أو الاستئذان.");

        string msg = sb.ToString();
        var clip = GetSystemService(ClipboardService) as Android.Content.ClipboardManager;
        if (clip != null)
            clip.PrimaryClip = ClipData.NewPlainText("LateReminder", msg);

        var sendIntent = new Intent(Intent.ActionSend);
        sendIntent.SetType("text/plain");
        sendIntent.PutExtra(Intent.ExtraText, msg);
        StartActivity(Intent.CreateChooser(sendIntent, "إرسال تذكير المتأخرين"));
    }

    private void ShiftSelectedDate(int days)
    {
        if (DateTime.TryParseExact(_selectedDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
        {
            _selectedDate = dt.AddDays(days).ToString("yyyy-MM-dd");
            RefreshDailySheet();
        }
    }

    private class DailyDisplayRow
    {
        public string Key { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Name { get; set; } = "";
        public string Category { get; set; } = "حفظ";
        public bool IsFrozen { get; set; }
        public string FreezeRange { get; set; } = "";
        public StudentRecord? Student { get; set; }
        public string Status { get; set; } = "غائب";
        public string Time { get; set; } = "";
        public int Verses { get; set; } = 0;
        public AttendanceRecord? Record { get; set; }
    }

    private void RefreshDailySheet() => RefreshDailySheetCore(forceReload: true);

    private void RefreshDailySheetCore(bool forceReload)
    {
        string hijri = ArabicHelper.ToHijriFromIso(_selectedDate);
        var offDays = AppDatabase.GetOffDays(_prefs);
        bool isOff = AppDatabase.IsOffDay(_selectedDate, offDays, _prefs);
        string dayName = DateTime.TryParseExact(_selectedDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
            ? ArabicHelper.GetArabicDayName(dt) : "";
        _btnDatePicker.Text = $"{dayName}{(isOff ? " (إجازة)" : "")} - {hijri}\n({_selectedDate})";

        bool needDbLoad = forceReload || _dailyCacheDirty || _cachedDailyDate != _selectedDate
            || _cachedDailyStudents == null || _cachedDailyAttendance == null
            || _cachedDailyFields == null || _cachedDailyStreaks == null;

        if (needDbLoad)
        {
            _cachedDailyStudents = _db.GetAllStudents();
            _cachedDailyAttendance = _db.GetAttendanceByDate(_selectedDate);
            _cachedDailyFields = _db.GetDynamicFields();
            _cachedDailyStreaks = _db.ComputeConsecutiveAbsencesUpTo(_selectedDate, _cachedDailyStudents, offDays, _prefs);
            _cachedDailyDate = _selectedDate;
            _dailyCacheDirty = false;
        }

        var students = _cachedDailyStudents!;
        var attendance = _cachedDailyAttendance!;
        var fields = _cachedDailyFields!;
        var absenceStreaks = _cachedDailyStreaks!;

        var studentByKey = students.GroupBy(s => s.StudentKey).ToDictionary(g => g.Key, g => g.First());
        int present = attendance.Values.Count(r => r.Status == "حاضر");
        int excused = attendance.Values.Count(r => r.Status == "مستأذن");
        int absent = students.Count(s => !s.IsFrozenOnDate(_selectedDate) && !attendance.ContainsKey(s.StudentKey))
                   + attendance.Values.Count(r => r.Status == "غائب");
        int dayVerses = attendance.Values.Where(r => r.Status == "حاضر").Sum(AppDatabase.ComputeRecordVerses);
        int totalTracked = present + excused + absent;
        int pct = totalTracked > 0 ? (int)Math.Round((present + excused) * 100.0 / totalTracked) : 0;

        _tvStatPresent.Text = present.ToString();
        _tvStatExcused.Text = excused.ToString();
        _tvStatAbsent.Text = absent.ToString();
        _pbDailyProgress.Progress = pct;
        _tvDailyProgressLabel.Text = $"📊 اكتمال التحضير: {pct}% ({present + excused}/{totalTracked})" +
                                     (dayVerses > 0 ? $"  |  📖 {dayVerses} آية مسمّعة" : "");

        string enabled = Settings.Secure.GetString(ContentResolver, "enabled_notification_listeners") ?? "";
        bool permOk = enabled.Contains(PackageName ?? "halaqaattendance");
        string lastAuto = _prefs.GetString("LastAutoCapture", "") ?? "";
        string lastSeen = _prefs.GetString("LastListenerSeen", "") ?? "";

        if (!permOk)
            _tvLiveStatus.Text = "⚠️ صلاحية قراءة الإشعارات غير مفعّلة — فعّلها من الإعدادات";
        else if (!string.IsNullOrEmpty(lastAuto))
            _tvLiveStatus.Text = $"📡 الرصد التلقائي نشط | آخر التقاط: {lastAuto}";
        else if (!string.IsNullOrEmpty(lastSeen))
            _tvLiveStatus.Text = $"📡 الرصد التلقائي نشط | آخر إشعار واتساب: {lastSeen}";
        else
            _tvLiveStatus.Text = "📡 الرصد التلقائي جاهز بانتظار الإشعارات";

        _dailyCardsContainer.RemoveAllViews();

        var allRows = new List<DailyDisplayRow>();
        var seenKeys = new HashSet<string>();

        foreach (var rec in attendance.Values)
        {
            seenKeys.Add(rec.StudentKey);
            studentByKey.TryGetValue(rec.StudentKey, out var stObj);
            allRows.Add(new DailyDisplayRow
            {
                Key = rec.StudentKey,
                Phone = rec.StudentPhone,
                Name = rec.StudentName,
                Category = stObj?.Category ?? "حفظ",
                IsFrozen = false,
                Student = stObj,
                Status = rec.Status,
                Time = rec.RecordTime,
                Verses = AppDatabase.ComputeRecordVerses(rec),
                Record = rec
            });
        }

        foreach (var st in students.Where(s => !seenKeys.Contains(s.StudentKey)))
        {
            bool frozen = st.IsFrozenOnDate(_selectedDate);
            allRows.Add(new DailyDisplayRow
            {
                Key = st.StudentKey,
                Phone = st.Phone,
                Name = st.Name,
                Category = st.Category,
                IsFrozen = frozen,
                FreezeRange = frozen ? $"{st.FreezeStart} إلى {st.FreezeEnd}" : "",
                Student = st,
                Status = frozen ? "مجمد" : "غائب",
                Time = "",
                Verses = 0,
                Record = null
            });
        }

        if (_statusFilter != "الكل")
            allRows = allRows.Where(r => r.Status == _statusFilter).ToList();

        if (_categoryFilter != "الكل")
            allRows = allRows.Where(r => r.Category == _categoryFilter).ToList();

        string dailyQueryNorm = AppDatabase.NormalizePersonName(_edtDailySearch?.Text);
        string dailyQueryRaw = (_edtDailySearch?.Text ?? "").Trim();
        if (!string.IsNullOrEmpty(dailyQueryNorm) || !string.IsNullOrEmpty(dailyQueryRaw))
        {
            allRows = allRows.Where(r =>
                AppDatabase.NormalizePersonName(r.Name).Contains(dailyQueryNorm) ||
                (!string.IsNullOrEmpty(dailyQueryRaw) && r.Phone.Contains(dailyQueryRaw))).ToList();
        }

        static int GetLogicalSendOrderMinutes(string? timeStr)
        {
            if (string.IsNullOrWhiteSpace(timeStr)) return -1;
            var parts = timeStr.Trim().Split(':');
            if (parts.Length < 2) return -1;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int h) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int m))
                return -1;
            h = Math.Clamp(h, 0, 23);
            m = Math.Clamp(m, 0, 59);
            // الساعات بعد منتصف الليل (00:00 إلى 05:59) تُعدّ امتداداً متأخراً لليوم (24:00 إلى 29:59) فلا تسبق مرسلي المساء
            int logicalHour = h < 6 ? (h + 24) : h;
            return logicalHour * 60 + m;
        }

        allRows = _sortMode switch
        {
            1 => allRows.OrderBy(r => { int m = GetLogicalSendOrderMinutes(r.Time); return m < 0 ? int.MaxValue : m; }).ThenBy(r => r.Name).ToList(),
            2 => allRows.OrderByDescending(r => GetLogicalSendOrderMinutes(r.Time)).ThenBy(r => r.Name).ToList(),
            3 => allRows.OrderByDescending(r => r.Verses).ThenBy(r => r.Name).ToList(),
            4 => allRows.OrderBy(r => r.Name).ToList(),
            _ => allRows.OrderBy(r => r.Status == "حاضر" ? 0 : r.Status == "مستأذن" ? 1 : 2).ThenBy(r => r.Name).ToList()
        };

        if (allRows.Count == 0)
        {
            var empty = MakeCard();
            var tvE = new TextView(this)
            {
                Text = !string.IsNullOrEmpty(dailyQueryRaw)
                    ? "لا توجد نتائج مطابقة للبحث في هذا اليوم."
                    : (_statusFilter == "الكل" ? "لا يوجد طلاب أو سجلات حالياً." : $"لا يوجد طلاب بحالة ({DisplayStatusLabel(_statusFilter)}) في هذا اليوم."),
                TextSize = 14
            };
            tvE.SetTextColor(Color.ParseColor(ColTextSub));
            empty.AddView(tvE);
            _dailyCardsContainer.AddView(empty);
            return;
        }

        string defaultCat = AppDatabase.GetStudentCategories(_prefs)[0];
        bool showAbsenceFollowUp = _prefs.GetBoolean("ShowAbsenceFollowUpBtn", true);
        bool showSurahCongrats = _prefs.GetBoolean("ShowSurahCongratsBox", true);
        int minVersesForCongrats = _prefs.GetInt("SurahCongratsMinVerses", 0);

        foreach (var row in allRows)
        {
            int streak = absenceStreaks.TryGetValue(row.Key, out var stVal) ? stVal : 0;
            _dailyCardsContainer.AddView(BuildStudentAttendanceCard(row, fields, streak, defaultCat, showAbsenceFollowUp, showSurahCongrats, minVersesForCongrats));
        }
    }

    private View BuildStudentAttendanceCard(
        DailyDisplayRow row,
        List<string> allFields,
        int absenceStreak,
        string defaultCat,
        bool showAbsenceFollowUp,
        bool showSurahCongrats,
        int minVersesForCongrats)
    {
        string key = row.Key;
        string phone = row.Phone;
        string name = row.Name;
        var rec = row.Record;
        var card = MakeCard();
        string status = row.IsFrozen ? "مجمد" : (rec?.Status ?? "غائب");
        string statusLabel = row.IsFrozen ? "مجمد مؤقتاً" : DisplayStatusLabel(status);
        string badgeColor = row.IsFrozen ? (IsDark ? "#FFD54F" : "#F57F17")
                          : status == "حاضر" ? (IsDark ? "#81C784" : "#2E7D32")
                          : status == "مستأذن" ? (IsDark ? "#FFD54F" : "#F57F17")
                          : (IsDark ? "#EF9A9A" : "#C62828");
        string icon = row.IsFrozen ? "❄️" : (status == "حاضر" ? "✅" : status == "مستأذن" ? "🟡" : "❌");

        int verses = row.Verses;
        string verseTag = verses > 0 ? $"  📖 {verses} آية" : "";
        string catTag = (!string.IsNullOrWhiteSpace(row.Category) && (row.Category != defaultCat || _categoryFilter != "الكل"))
            ? $" ({row.Category})" : "";

        var tvHeader = new TextView(this)
        {
            Text = $"{icon} {name}{catTag}  [{statusLabel}]" + (rec != null && status != "غائب" && !row.IsFrozen ? $"  ⏰ {rec.RecordTime}" : "") + verseTag,
            TextSize = 14
        };
        tvHeader.SetTextColor(Color.ParseColor(badgeColor));
        tvHeader.SetTypeface(null, TypefaceStyle.Bold);
        card.AddView(tvHeader);

        if (row.IsFrozen)
        {
            var tvFr = new TextView(this) { Text = $"• إجازة خاصة: {row.FreezeRange} (لا يُحتسب غائباً)", TextSize = 12 };
            tvFr.SetTextColor(Color.ParseColor(ColTextSub));
            tvFr.SetPadding(0, Dp(4), 0, 0);
            card.AddView(tvFr);
        }

        if (!row.IsFrozen && status == "غائب" && absenceStreak >= 2)
        {
            var streakBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
            streakBox.SetPadding(Dp(10), Dp(7), Dp(10), Dp(7));
            var sBg = new GradientDrawable();
            sBg.SetCornerRadius(Dp(8));
            sBg.SetColor(Color.ParseColor(IsDark ? "#381B1E" : "#FFEBEE"));
            sBg.SetStroke(1, Color.ParseColor(IsDark ? "#EF9A9A" : "#C62828"));
            streakBox.Background = sBg;
            streakBox.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };

            var tvWarn = new TextView(this)
            {
                Text = $"⚠️ تنبيه: غياب متتالي ({absenceStreak} أيام بدون عذر)",
                TextSize = 12
            };
            tvWarn.SetTextColor(Color.ParseColor(IsDark ? "#FFAB91" : "#BF360C"));
            tvWarn.SetTypeface(null, TypefaceStyle.Bold);
            streakBox.AddView(tvWarn);

            if (showAbsenceFollowUp)
            {
                var btnFollowUp = MakeSmallBtn("💬 متابعة عبر واتساب", "#1B5E20", "#FFFFFF");
                btnFollowUp.Click += (s, e) =>
                {
                    string msg = $"السلام عليكم أخي {name}،\nنفتقدك في الحلقة منذ {absenceStreak} أيام، عسى المانع خيراً، طمئنّا عليك جزاك الله خيراً.";
                    OpenWhatsAppChatWithPhone(phone, msg, $"متابعة الغياب: {name}");
                };
                streakBox.AddView(btnFollowUp);
            }
            card.AddView(streakBox);
        }

        if (showSurahCongrats &&
            rec != null && status == "حاضر" && rec.Fields.TryGetValue("التسميع", out var tasCheck))
        {
            var (doneSurah, doneSurahVerses) = QuranParser.DetectCompletedSurahInfo(tasCheck);
            if (!string.IsNullOrEmpty(doneSurah) && doneSurahVerses >= minVersesForCongrats)
            {
                var celBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
                celBox.SetPadding(Dp(10), Dp(7), Dp(10), Dp(7));
                var cBg = new GradientDrawable();
                cBg.SetCornerRadius(Dp(8));
                cBg.SetColor(Color.ParseColor(ColTabActiveBg));
                cBg.SetStroke(1, Color.ParseColor(ColAccentTitle));
                celBox.Background = cBg;
                celBox.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };

                var tvCel = new TextView(this) { Text = $"🎉 أتمّ سورة ({doneSurah}) كاملة!", TextSize = 12 };
                tvCel.SetTextColor(Color.ParseColor(ColAccentTitle));
                tvCel.SetTypeface(null, TypefaceStyle.Bold);
                celBox.AddView(tvCel);

                var cBtnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                var btnCongrats = MakeSmallBtn("🎊 تهنئة عبر واتساب", "#1B5E20", "#FFFFFF");
                btnCongrats.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(4), TopMargin = Dp(4) };
                btnCongrats.Click += (s, e) =>
                {
                    string cMsg = $"🎉 مبارك للأخ المتميّز *{name}* إتمامه تسميع سورة *{doneSurah}* كاملةً بفضل الله وتوفيقه! نسأل الله أن يبارك له في حفظه ويزيده علماً ورفعةً بالقرآن 🌿";
                    OpenWhatsAppChatWithPhone(phone, cMsg, $"تهنئة {name}");
                };
                cBtnRow.AddView(btnCongrats);

                if (row.Student != null)
                {
                    var capturedSt = row.Student;
                    var btnCert = MakeSmallBtn("📜 شهادة PDF", "#9E7628", "#FFFFFF");
                    btnCert.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) };
                    btnCert.Click += (s, e) => OpenIssueCertificateDialog(capturedSt, doneSurah);
                    cBtnRow.AddView(btnCert);
                }
                celBox.AddView(cBtnRow);
                card.AddView(celBox);
            }
        }

        if (rec != null && rec.Fields.TryGetValue(AppDatabase.WarningFieldKey, out var recWarning) && !string.IsNullOrWhiteSpace(recWarning))
        {
            var warnBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
            warnBox.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
            var wBg = new GradientDrawable();
            wBg.SetCornerRadius(Dp(8));
            wBg.SetColor(Color.ParseColor(IsDark ? "#3A2218" : "#FFF3E0"));
            wBg.SetStroke(1, Color.ParseColor(IsDark ? "#FF8A65" : "#EF6C00"));
            warnBox.Background = wBg;
            warnBox.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };

            var tvRecWarn = new TextView(this) { Text = $"⚠️ {recWarning}", TextSize = 12 };
            tvRecWarn.SetTextColor(Color.ParseColor(IsDark ? "#FFCCBC" : "#BF360C"));
            tvRecWarn.SetTypeface(null, TypefaceStyle.Bold);
            tvRecWarn.SetTextIsSelectable(true);
            warnBox.AddView(tvRecWarn);

            var btnSendWarn = MakeSmallBtn("📤 إرسال تنبيه بالخطأ للطالب", "#D84315", "#FFFFFF");
            btnSendWarn.Click += (s, e) => SendRecitationWarningToStudent(name, phone, recWarning);
            warnBox.AddView(btnSendWarn);

            card.AddView(warnBox);
        }

        if (rec != null)
        {
            var fixedMap = AppDatabase.GetFixedFieldConfigs(_prefs);
            var sb = new StringBuilder();
            foreach (var f in allFields)
            {
                if (f == "الاسم" || f == "التاريخ" || f == "اليوم") continue;
                if (status == "حاضر" && f == "السبب") continue;
                if ((status == "مستأذن" || status == "غائب") && f != "السبب") continue;
                if (IsFieldConfiguredFixed(fixedMap, f, out _)) continue;

                string val = rec.Fields.TryGetValue(f, out var v) ? v : "";
                if (string.IsNullOrWhiteSpace(val) || val == "لم يُحدد") continue;
                sb.AppendLine($"• {f}: {val}");
            }

            if (!IsPrivacyMode && status == "حاضر" && rec.Fields.TryGetValue(AppDatabase.RatingFieldKey, out var ratingVal) && !string.IsNullOrWhiteSpace(ratingVal))
                sb.AppendLine($"• ⭐ التقييم: {ratingVal}");

            if (sb.Length > 0)
            {
                var tvDetails = new TextView(this) { Text = sb.ToString().TrimEnd(), TextSize = 13 };
                tvDetails.SetPadding(0, Dp(6), 0, 0);
                tvDetails.SetTextColor(Color.ParseColor(ColTextSub));
                tvDetails.SetTextIsSelectable(true);
                card.AddView(tvDetails);
            }
        }

        if (_prefs.GetBoolean("ShowPromotionSuggestion", true) &&
            status == "حاضر" && row.Student != null &&
            TryGetPromotionSuggestion(row.Student, out var nextPromoCat))
        {
            var promoBox = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            promoBox.SetGravity(GravityFlags.CenterVertical);
            promoBox.SetPadding(Dp(10), Dp(6), Dp(10), Dp(6));
            var prBg = new GradientDrawable();
            prBg.SetCornerRadius(Dp(8));
            prBg.SetColor(Color.ParseColor(IsDark ? "#162436" : "#E3F2FD"));
            prBg.SetStroke(1, Color.ParseColor(IsDark ? "#64B5F6" : "#1565C0"));
            promoBox.Background = prBg;
            promoBox.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };

            var tvPromo = new TextView(this)
            {
                Text = $"🎓 اقتراح ترقية: انتقال من ({row.Category}) إلى ({nextPromoCat})",
                TextSize = 11,
                LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            };
            tvPromo.SetTextColor(Color.ParseColor(IsDark ? "#90CAF9" : "#0D47A1"));
            tvPromo.SetTypeface(null, TypefaceStyle.Bold);

            var capSt = row.Student;
            string capNext = nextPromoCat;
            var btnPromo = MakeSmallBtn("ترقية", "#1565C0", "#FFFFFF");
            btnPromo.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
            btnPromo.Click += (s, e) => PromoteStudentToCategory(capSt, capNext);

            promoBox.AddView(tvPromo);
            promoBox.AddView(btnPromo);
            card.AddView(promoBox);
        }

        if (IsEditMode)
        {
            var btnEdit = MakeSmallBtn("✏️ تعديل الحالة والأقسام", IsDark ? "#2A2E3D" : "#ECEFF1", ColText);
            btnEdit.Click += (s, e) => ShowManualEditStudentDayDialog(key, phone, name, _selectedDate, rec, allFields, RefreshDailySheet);
            card.AddView(btnEdit);
        }

        return card;
    }

    private void ShowManualEditStudentDayDialog(
        string key, string phone, string name, string targetDate,
        AttendanceRecord? rec, List<string> fields, Action onSaved)
    {
        var dialogRoot = new LinearLayout(this) { Orientation = Orientation.Vertical };

        var scroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(340))
        };
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(18), Dp(10), Dp(18), Dp(14));

        var tvDateInfo = new TextView(this)
        {
            Text = $"📅 التاريخ: {targetDate} ({ArabicHelper.ToHijriFromIso(targetDate)})",
            TextSize = 12
        };
        tvDateInfo.SetTextColor(Color.ParseColor(ColTextSub));
        tvDateInfo.SetPadding(0, 0, 0, Dp(8));
        box.AddView(tvDateInfo);

        var fixedMap = AppDatabase.GetFixedFieldConfigs(_prefs);
        var hiddenFixedValues = new Dictionary<string, string>();
        bool IsFixedOverrideField(string fieldName, out string fixedVal) =>
            IsFieldConfiguredFixed(fixedMap, fieldName, out fixedVal);

        var inputs = new Dictionary<string, EditText>();
        foreach (var f in fields)
        {
            if (f == "الاسم" || f == "التاريخ" || f == "اليوم") continue;
            if (IsFixedOverrideField(f, out var fixedVal))
            {
                hiddenFixedValues[f] = fixedVal;
                continue;
            }
            var lbl = new TextView(this) { Text = f, TextSize = 13 };
            lbl.SetTextColor(Color.ParseColor(ColAccentTitle));
            lbl.SetPadding(0, Dp(6), 0, 0);
            var edt = MakeEditText(f, (rec != null && rec.Fields.TryGetValue(f, out var val) && val != "لم يُحدد") ? val : "");
            box.AddView(lbl);
            box.AddView(edt);
            inputs[f] = edt;
        }
        string selectedRating = (rec != null && rec.Fields.TryGetValue(AppDatabase.RatingFieldKey, out var curR)) ? curR : "";
        var lblRating = new TextView(this) { Text = "⭐ تقييم التلاوة (اختياري):", TextSize = 13 };
        lblRating.SetTextColor(Color.ParseColor(ColAccentTitle));
        lblRating.SetPadding(0, Dp(8), 0, 0);
        box.AddView(lblRating);

        var btnRating = MakeSmallBtn(string.IsNullOrWhiteSpace(selectedRating) ? "بدون تقييم" : $"⭐ {selectedRating}", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnRating.Click += (s, e) =>
        {
            string[] rOpts = { "بدون تقييم", "ممتاز", "جيد جداً", "جيد", "يحتاج إعادة" };
            NewDialog()
                .SetTitle("اختر تقييم التلاوة")
                .SetItems(rOpts, (d2, args2) =>
                {
                    selectedRating = args2.Which == 0 ? "" : rOpts[args2.Which];
                    btnRating.Text = string.IsNullOrWhiteSpace(selectedRating) ? "بدون تقييم" : $"⭐ {selectedRating}";
                })
                .Show();
        };
        box.AddView(btnRating);

        Button? btnTransfer = null;
        if (rec != null)
        {
            btnTransfer = MakeActionBtn("🔄 نقل هذا السجل لطالب آخر", "#4527A0");
            box.AddView(btnTransfer);
        }

        scroll.AddView(box);
        dialogRoot.AddView(scroll);

        var sep = new View(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(1))
        };
        sep.SetBackgroundColor(Color.ParseColor(ColCardBorder));
        dialogRoot.AddView(sep);

        var actionBar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        actionBar.SetPadding(Dp(12), Dp(10), Dp(12), Dp(8));
        actionBar.SetBackgroundColor(Color.ParseColor(IsDark ? "#141720" : "#F5F7FA"));

        var btnPresent = MakeSmallBtn("✅ حاضر", "#2E7D32", "#FFFFFF");
        var btnExcused = MakeSmallBtn("🟡 بعذر", "#F57F17", "#FFFFFF");
        var btnAbsent = MakeSmallBtn("❌ غائب", "#C62828", "#FFFFFF");

        btnPresent.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };
        btnExcused.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4), RightMargin = Dp(4) };
        btnAbsent.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };

        actionBar.AddView(btnPresent);
        actionBar.AddView(btnExcused);
        actionBar.AddView(btnAbsent);
        dialogRoot.AddView(actionBar);

        Dictionary<string, string> Collect(string status)
        {
            var dict = new Dictionary<string, string>();
            foreach (var kv in inputs)
            {
                if (kv.Key == "السبب" && status == "حاضر") { dict[kv.Key] = ""; continue; }
                dict[kv.Key] = string.IsNullOrWhiteSpace(kv.Value.Text) ? "" : kv.Value.Text.Trim();
            }
            foreach (var fkv in hiddenFixedValues)
            {
                if (fkv.Key == "السبب" && status == "حاضر") continue;
                dict[fkv.Key] = fkv.Value;
            }
            AppDatabase.ApplyFixedFieldValues(_prefs, dict, status);
            if (status == "حاضر" && !string.IsNullOrWhiteSpace(selectedRating))
                dict[AppDatabase.RatingFieldKey] = selectedRating;
            return dict;
        }

        var dialog = NewDialog()
            .SetTitle($"تعديل سجل: {name}")
            .SetView(dialogRoot)
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Create();

        btnPresent.Click += (s, e) =>
        {
            _db.ManualUpdateAttendance(key, phone, name, targetDate, "حاضر", Collect("حاضر"));
            onSaved();
            dialog.Dismiss();
        };
        btnExcused.Click += (s, e) =>
        {
            _db.ManualUpdateAttendance(key, phone, name, targetDate, "مستأذن", Collect("مستأذن"));
            onSaved();
            dialog.Dismiss();
        };
        btnAbsent.Click += (s, e) =>
        {
            _db.ManualUpdateAttendance(key, phone, name, targetDate, "غائب", Collect("غائب"));
            onSaved();
            dialog.Dismiss();
        };

        if (btnTransfer != null && rec != null)
        {
            btnTransfer.Click += (s, e) =>
            {
                dialog.Dismiss();
                OpenTransferRecordDialog(rec, onSaved);
            };
        }

        dialog.Show();
    }

    // ============================================================
    // التبويب 2: الطلاب (قائمة الطلاب مباشرة في الأعلى + شريط أدوات أنيق)
    // ============================================================
    private ScrollView BuildStudentsTab()
    {
        var scroll = new ScrollView(this);
        var container = MakePageLayout();

        // شريط علوي مضغوط للإضافة والاستيراد والدمج
        var topBarCard = MakeCard();
        var topBtnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };

        var btnAddPopup = MakeSmallBtn("➕ إضافة طالب", "#1B5E20", "#FFFFFF");
        btnAddPopup.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };
        btnAddPopup.Click += (s, e) => ShowAddStudentPopupDialog();

        var btnManageTools = MakeSmallBtn("🛠️ استيراد ودمج", "#0277BD", "#FFFFFF");
        btnManageTools.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };
        btnManageTools.Click += (s, e) => OpenStudentToolsDialog();

        topBtnRow.AddView(btnAddPopup);
        topBtnRow.AddView(btnManageTools);
        topBarCard.AddView(topBtnRow);
        container.AddView(topBarCard);

        // قائمة الطلاب والبحث تظهر فوراً في الشاشة الأولى
        var listCard = MakeCard();
        listCard.AddView(MakeCardTitle("👥 قائمة الطلاب (اضغط على الطالب لعرض سجله الشامل)"));
        _edtStudentSearch = MakeEditText("🔍 بحث بالاسم أو الاسم البديل أو الرقم...");
        _edtStudentSearch.TextChanged += (s, e) =>
        {
            if (_studentSearchRunnable != null) _uiDebounceHandler.RemoveCallbacks(_studentSearchRunnable);
            _studentSearchRunnable = new Java.Lang.Runnable(() => RefreshStudentsListCore(forceReload: false));
            _uiDebounceHandler.PostDelayed(_studentSearchRunnable, 180);
        };
        listCard.AddView(_edtStudentSearch);

        var stFilterRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        stFilterRow.SetPadding(0, Dp(6), 0, Dp(2));
        string[] stFilterLabels = { "الكل", "📵 بدون رقم", "🏷️ بديلة", "❄️ مجمد" };
        for (int i = 0; i < 4; i++)
        {
            int modeIdx = i;
            var fb = MakeSmallBtn(stFilterLabels[i], IsDark ? "#232736" : "#ECEFF1", ColText);
            fb.SetPadding(Dp(4), Dp(6), Dp(4), Dp(6));
            fb.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            {
                LeftMargin = i > 0 ? Dp(2) : 0,
                RightMargin = i < 3 ? Dp(2) : 0
            };
            fb.Click += (s, e) => { _studentFilterMode = modeIdx; UpdateStudentFilterStyle(); RefreshStudentsListCore(forceReload: false); };
            _studentFilterButtons[i] = fb;
            stFilterRow.AddView(fb);
        }
        listCard.AddView(stFilterRow);
        UpdateStudentFilterStyle();

        _studentsListContainer = new LinearLayout(this) { Orientation = Orientation.Vertical };
        listCard.AddView(_studentsListContainer);

        container.AddView(listCard);
        scroll.AddView(container);
        return scroll;
    }

    private void UpdateStudentFilterStyle()
    {
        for (int i = 0; i < 4; i++)
        {
            if (_studentFilterButtons[i] == null) continue;
            bool active = _studentFilterMode == i;
            var bg = new GradientDrawable();
            bg.SetCornerRadius(Dp(8));
            bg.SetColor(active ? Color.ParseColor("#1B5E20") : Color.ParseColor(IsDark ? "#232736" : "#ECEFF1"));
            _studentFilterButtons[i].Background = bg;
            _studentFilterButtons[i].SetTextColor(active ? Color.White : Color.ParseColor(ColText));
            _studentFilterButtons[i].SetTypeface(null, active ? TypefaceStyle.Bold : TypefaceStyle.Normal);
        }
    }

    private void ShowAddStudentPopupDialog()
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(18), Dp(10), Dp(18), Dp(10));

        var edtName = MakeEditText("اسم الطالب");
        var edtPhone = MakeEditText("رقم الهاتف (اختياري)", "", InputTypes.ClassPhone);
        var availCats = AppDatabase.GetStudentCategories(_prefs);
        string chosenCat = availCats[0];
        var btnCat = MakeSmallBtn($"🏷️ المستوى: {chosenCat}", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnCat.Click += (s, e) =>
        {
            var curCats = AppDatabase.GetStudentCategories(_prefs).ToArray();
            NewDialog()
                .SetTitle("اختر مستوى / فئة الطالب")
                .SetItems(curCats, (d2, a2) =>
                {
                    chosenCat = curCats[a2.Which];
                    btnCat.Text = $"🏷️ المستوى: {chosenCat}";
                })
                .Show();
        };
        box.AddView(edtName);
        box.AddView(edtPhone);
        box.AddView(btnCat);

        NewDialog()
            .SetTitle("➕ إضافة طالب جديد")
            .SetView(box)
            .SetPositiveButton("حفظ الطالب", (s, e) =>
            {
                if (_db.AddStudent(edtPhone.Text ?? "", edtName.Text ?? "", chosenCat))
                {
                    RefreshStudentsList();
                    ShowToast("✅ تم حفظ الطالب بنجاح");
                }
                else ShowToast("يرجى إدخال اسم طالب صحيح");
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void OpenStudentToolsDialog()
    {
        string[] tools =
        {
            "📱 استيراد من جهات الاتصال",
            "🔗 ربط الطلاب الحاليين بجهات الاتصال",
            "🔎 كشف المكررين المقترحين (باختيارك)",
            "📥 استيراد من ملف (.xlsx / .csv / .txt)",
            "📤 تصدير قائمة الطلاب إلى إكسل (.xlsx)",
            "🔀 دمج اسمين يدوياً"
        };

        NewDialog()
            .SetTitle("🛠️ أدوات إدارة الطلاب")
            .SetItems(tools, (s, args) =>
            {
                switch (args.Which)
                {
                    case 0:
                        if (ContactsHelper.HasPermission(this)) OpenContactsImportDialog();
                        else RequestPermissions(new[] { Android.Manifest.Permission.ReadContacts }, ReqContactsImportCode);
                        break;
                    case 1:
                        if (ContactsHelper.HasPermission(this)) RunAutoLinkContacts();
                        else RequestPermissions(new[] { Android.Manifest.Permission.ReadContacts }, ReqContactsAutoLinkCode);
                        break;
                    case 2:
                        OpenDuplicateStudentsReviewDialog();
                        break;
                    case 3:
                        LaunchFileImportPicker();
                        break;
                    case 4:
                        ExportStudentsListExcel();
                        break;
                    case 5:
                        ShowMergeStudentsDialog();
                        break;
                }
            })
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Show();
    }

    private void ExportStudentsListExcel()
    {
        var students = _db.GetAllStudents();
        if (students.Count == 0)
        {
            ShowToast("قائمة الطلاب فارغة");
            return;
        }

        var headers = new List<string> { "اسم الطالب", "رقم الهاتف", "تاريخ الإضافة", "الأسماء البديلة" };
        var rows = students.Select(s => new List<string>
        {
            s.Name,
            s.Phone,
            string.IsNullOrWhiteSpace(s.AddedDate) ? "" : s.AddedDate,
            string.IsNullOrWhiteSpace(s.Aliases) ? "" : s.Aliases.Replace("|", " ، ")
        }).ToList();

        var loading = ShowLoadingDialog("⏳ جاري تجهيز ملف إكسل للطلاب...");
        Task.Run(() =>
        {
            var sheet = new ExcelXlsxExporter.SheetData { Name = "قائمة الطلاب", Headers = headers, Rows = rows };
            byte[] bytes = ExcelXlsxExporter.BuildWorkbook(new List<ExcelXlsxExporter.SheetData> { sheet });
            string fileName = $"Halaqa_Students_{DateTime.Now:yyyy-MM-dd}.xlsx";
            RunOnUiThread(() =>
            {
                try { loading.Dismiss(); } catch { }
                FileExportHelper.ExportWithMode(this, _prefs, fileName, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", bytes, FileExportHelper.FolderReports, "مشاركة قائمة الطلاب", forceSave: false, autoShare: true, isDark: IsDark);
            });
        });
    }

    private void OpenDuplicateStudentsReviewDialog()
    {
        var groups = _db.FindPotentialDuplicateGroups();
        if (groups.Count == 0)
        {
            ShowToast("✅ لم يتم العثور على أسماء مكررة مقترحة في القائمة", ToastLength.Long);
            return;
        }

        var selectedIndices = new HashSet<int>(Enumerable.Range(0, groups.Count));
        var chosenPrimaryByGroup = new Dictionary<int, StudentRecord>();
        for (int i = 0; i < groups.Count; i++)
            chosenPrimaryByGroup[i] = groups[i].SuggestedPrimary;

        var scroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(400))
        };
        var host = new LinearLayout(this) { Orientation = Orientation.Vertical };
        host.SetPadding(Dp(12), Dp(8), Dp(12), Dp(12));

        var tvHint = new TextView(this)
        {
            Text = $"تم اكتشاف {groups.Count} مجموعة يُحتمل تكرارها. حدّد ما تريد دمجه واضغط «تغيير الاسم الرئيسي» عند الحاجة:",
            TextSize = 12
        };
        tvHint.SetTextColor(Color.ParseColor(ColTextSub));
        tvHint.SetPadding(0, 0, 0, Dp(8));
        host.AddView(tvHint);

        for (int idx = 0; idx < groups.Count; idx++)
        {
            int gIdx = idx;
            var grp = groups[idx];

            var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
            card.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
            var bg = new GradientDrawable();
            bg.SetCornerRadius(Dp(8));
            bg.SetColor(Color.ParseColor(ColStudentItemBg));
            bg.SetStroke(1, Color.ParseColor(ColStudentItemBorder));
            card.Background = bg;
            card.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(8) };

            var cb = new CheckBox(this)
            {
                Checked = true,
                TextSize = 13
            };
            cb.SetTextColor(Color.ParseColor(ColText));
            cb.SetTypeface(null, TypefaceStyle.Bold);

            var tvMembers = new TextView(this) { TextSize = 12 };
            tvMembers.SetTextColor(Color.ParseColor(ColTextSub));
            tvMembers.SetPadding(Dp(6), Dp(4), Dp(6), Dp(4));

            void RefreshGroupCard()
            {
                var prim = chosenPrimaryByGroup[gIdx];
                cb.Text = $"الاسم الرئيسي: {prim.Name}";
                var others = grp.Members.Where(m => m.Id != prim.Id)
                    .Select(m => $"• سيُدمج: {m.Name}" + (string.IsNullOrEmpty(m.Phone) ? "" : $" ({m.Phone})"));
                tvMembers.Text = $"السبب: {grp.MatchReason}\n" + string.Join("\n", others);
            }

            RefreshGroupCard();

            cb.CheckedChange += (s, e) =>
            {
                if (e.IsChecked) selectedIndices.Add(gIdx);
                else selectedIndices.Remove(gIdx);
            };

            var btnPickPrimary = MakeSmallBtn("🔄 تغيير الاسم الرئيسي", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
            btnPickPrimary.Click += (s, e) =>
            {
                string[] opts = grp.Members.Select(m => m.Name + (string.IsNullOrEmpty(m.Phone) ? "" : $" ({m.Phone})")).ToArray();
                NewDialog()
                    .SetTitle("اختر الاسم الذي سيبقى كملف رئيسي")
                    .SetItems(opts, (d2, a2) =>
                    {
                        chosenPrimaryByGroup[gIdx] = grp.Members[a2.Which];
                        RefreshGroupCard();
                    })
                    .SetNegativeButton("إلغاء", (d2, a2) => { })
                    .Show();
            };

            card.AddView(cb);
            card.AddView(tvMembers);
            card.AddView(btnPickPrimary);
            host.AddView(card);
        }

        scroll.AddView(host);

        NewDialog()
            .SetTitle($"🔎 المكررون المقترحون ({groups.Count})")
            .SetView(scroll)
            .SetPositiveButton("دمج المحدد", (s, e) =>
            {
                if (selectedIndices.Count == 0)
                {
                    ShowToast("لم يتم تحديد أي مجموعة للدمج");
                    return;
                }

                var toMerge = selectedIndices.OrderBy(i => i).ToList();
                var loading = ShowLoadingDialog("⏳ جاري دمج المجموعات المحددة...");
                Task.Run(() =>
                {
                    int mergedRecords = 0;
                    Exception? err = null;
                    try
                    {
                        foreach (int gi in toMerge)
                        {
                            var grp = groups[gi];
                            var primary = chosenPrimaryByGroup[gi];
                            foreach (var member in grp.Members)
                            {
                                if (member.Id == primary.Id) continue;
                                var freshPrimary = _db.GetAllStudents().FirstOrDefault(x => x.Id == primary.Id);
                                var freshMember = _db.GetAllStudents().FirstOrDefault(x => x.Id == member.Id);
                                if (freshPrimary != null && freshMember != null)
                                {
                                    _db.MergeStudents(freshMember, freshPrimary);
                                    mergedRecords++;
                                }
                            }
                        }
                    }
                    catch (Exception ex) { err = ex; }

                    RunOnUiThread(() =>
                    {
                        try { loading.Dismiss(); } catch { }
                        RefreshStudentsList();
                        if (err != null)
                            ShowToast($"خطأ أثناء الدمج: {err.Message}", ToastLength.Long);
                        else
                            ShowToast($"✅ تم دمج {mergedRecords} اسم مكرر بنجاح وحفظها كأسماء بديلة", ToastLength.Long);
                    });
                });
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void RunAutoLinkContacts()
    {
        var loading = ShowLoadingDialog("⏳ جاري ربط الطلاب بجهات الاتصال...");
        Task.Run(() =>
        {
            int linked = 0;
            Exception? err = null;
            try
            {
                linked = _db.AutoLinkStudentsWithContacts(this);
            }
            catch (Exception ex)
            {
                err = ex;
            }

            RunOnUiThread(() =>
            {
                try { loading.Dismiss(); } catch { }
                RefreshStudentsList();
                if (err != null)
                    ShowToast($"تعذر إكمال الربط: {err.Message}", ToastLength.Long);
                else
                    ShowToast(linked > 0 ? $"✅ تم ربط {linked} طالب بأرقامهم بنجاح" : "لم يُعثر على طلاب جدد للربط", ToastLength.Long);
            });
        });
    }

    private void RefreshStudentsList() => RefreshStudentsListCore(forceReload: true);

    private void RefreshStudentsListCore(bool forceReload)
    {
        _studentsListContainer.RemoveAllViews();
        if (forceReload || _studentsCacheDirty || _cachedStudentsList == null)
        {
            _cachedStudentsList = _db.GetAllStudents();
            _studentsCacheDirty = false;
        }
        var students = _cachedStudentsList;
        string queryNorm = AppDatabase.NormalizePersonName(_edtStudentSearch?.Text);
        string rawQuery = (_edtStudentSearch?.Text ?? "").Trim();

        var filtered = string.IsNullOrEmpty(queryNorm) && string.IsNullOrEmpty(rawQuery)
            ? students
            : students.Where(s =>
                s.GetAllKnownNames().Any(kn => AppDatabase.NormalizePersonName(kn).Contains(queryNorm)) ||
                (!string.IsNullOrEmpty(rawQuery) && s.Phone.Contains(rawQuery))).ToList();

        if (_studentFilterMode == 1)
            filtered = filtered.Where(s => string.IsNullOrWhiteSpace(s.Phone)).ToList();
        else if (_studentFilterMode == 2)
            filtered = filtered.Where(s => !string.IsNullOrWhiteSpace(s.Aliases)).ToList();
        else if (_studentFilterMode == 3)
            filtered = filtered.Where(s => s.HasActiveFreeze()).ToList();

        var tvCount = new TextView(this) { Text = $"إجمالي الطلاب: {filtered.Count}", TextSize = 13 };
        tvCount.SetTextColor(Color.ParseColor(ColTextSub));
        tvCount.SetPadding(0, Dp(6), 0, Dp(8));
        _studentsListContainer.AddView(tvCount);

        foreach (var st in filtered)
        {
            var row = new LinearLayout(this) { Orientation = Orientation.Vertical };
            row.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));
            var bg = new GradientDrawable();
            bg.SetCornerRadius(Dp(8));
            bg.SetColor(Color.ParseColor(ColStudentItemBg));
            bg.SetStroke(1, Color.ParseColor(ColStudentItemBorder));
            row.Background = bg;
            row.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(8) };

            string lastProg = QuranParser.FormatLastProgress(st.LastSurahIndex, st.LastVerse);
            string progressTxt = !string.IsNullOrEmpty(lastProg) ? $" | آخر تسميع: {lastProg}" : "";
            string phoneTxt = MaskPhoneForDisplay(st.Phone);
            string aliasTag = !string.IsNullOrWhiteSpace(st.Aliases) ? "  🏷️" : "";
            string frozenTag = st.HasActiveFreeze() ? "  ❄️ [مجمد]" : "";
            string catTag = !string.IsNullOrWhiteSpace(st.Category) ? $" [{st.Category}]" : "";

            var tv = new TextView(this) { Text = $"👤 {st.Name}{catTag}{aliasTag}{frozenTag}\n📞 {phoneTxt}{progressTxt}", TextSize = 14 };
            tv.SetTextColor(Color.ParseColor(ColText));
            row.AddView(tv);
            row.Click += (s, e) => ShowStudentComprehensiveDialog(st);

            if (IsEditMode)
            {
                var btnEdit = MakeSmallBtn("✏️ تعديل / حذف", IsDark ? "#3E321A" : "#FFECB3", IsDark ? "#FFE082" : "#4E342E");
                btnEdit.Click += (s, e) => ShowEditStudentDialog(st);
                row.AddView(btnEdit);
            }

            _studentsListContainer.AddView(row);
        }
    }

    // ============================================================
    // شاشة السجل الشامل للطالب (مع التحديد والنسخ + منع قص الأزرار السفلية)
    // ============================================================
    private void ShowStudentComprehensiveDialog(StudentRecord st)
    {
        string localFilter = "الكل"; // الكل | حاضر | مستأذن | غائب
        int selectedJuz = 0; // 0: الكل | 1..30: تصفية على فترة الجزء المختار
        int visibleLimit = 60;

        var outerScroll = new ScrollView(this);
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(12), Dp(8), Dp(12), Dp(18));

        var tvSummaryBox = new TextView(this) { TextSize = 13 };
        tvSummaryBox.SetTextColor(Color.ParseColor(ColText));
        tvSummaryBox.SetTextIsSelectable(true);
        tvSummaryBox.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
        var sumBg = new GradientDrawable();
        sumBg.SetCornerRadius(Dp(8));
        sumBg.SetColor(Color.ParseColor(ColStudentItemBg));
        sumBg.SetStroke(1, Color.ParseColor(ColStudentItemBorder));
        tvSummaryBox.Background = sumBg;
        root.AddView(tvSummaryBox);

        var juzHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.AddView(juzHost);

        var juzDetailHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.AddView(juzDetailHost);

        var profToolsRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        profToolsRow.SetPadding(0, Dp(8), 0, 0);

        var btnFreezeNotes = MakeSmallBtn("📝 ملاحظات", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnFreezeNotes.SetPadding(Dp(6), Dp(6), Dp(6), Dp(6));
        btnFreezeNotes.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(2) };

        var btnExams = MakeSmallBtn("🏆 الاختبارات", "#6A1B9A", "#FFFFFF");
        btnExams.SetPadding(Dp(6), Dp(6), Dp(6), Dp(6));
        btnExams.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(2), RightMargin = Dp(2) };

        var btnReport = MakeSmallBtn("📤 تقرير فردي", "#00695C", "#FFFFFF");
        btnReport.SetPadding(Dp(6), Dp(6), Dp(6), Dp(6));
        btnReport.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(2) };
        btnReport.Click += (s, e) => OpenDetailedStudentRangeReportDialog(st);

        profToolsRow.AddView(btnFreezeNotes);
        profToolsRow.AddView(btnExams);
        profToolsRow.AddView(btnReport);
        root.AddView(profToolsRow);

        var filterRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        filterRow.SetPadding(0, Dp(8), 0, Dp(6));
        string[] fKeys = { "الكل", "حاضر", "مستأذن", "غائب" };
        var fBtns = new Button[4];

        var timelineHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        timelineHost.SetPadding(0, Dp(2), 0, Dp(12));

        StudentRecord freshSt = st;
        List<string> allFields = new();
        List<string> combinedDates = new();
        Dictionary<string, AttendanceRecord> recByDate = new();
        QuranParser.JuzProgressDetail[] juzDetails = Array.Empty<QuranParser.JuzProgressDetail>();
        int juzDoneCnt = 0, juzPartCnt = 0, juzApproxPages = 0, juzPct = 0;
        HashSet<int> testedJuzSet = new();
        int totalPresent = 0, totalExcused = 0, totalAbsent = 0;

        void ReloadProfileData()
        {
            freshSt = _db.GetAllStudents().FirstOrDefault(x => x.Id == st.Id) ?? st;
            var offDays = AppDatabase.GetOffDays(_prefs);
            allFields = _db.GetDynamicFields();

            var activeDates = _db.GetAllActiveDatesDescending(offDays, _prefs, 5000);
            var studentRecords = _db.GetStudentAttendanceInRange(freshSt, "1900-01-01", "2999-12-31");
            recByDate = studentRecords
                .GroupBy(r => r.RecordDate)
                .ToDictionary(g => g.Key, g => g.First());

            int absenceMode = AppDatabase.GetAbsenceStartMode(_prefs);
            string firstAtt = _db.GetStudentFirstAttendanceDate(freshSt);
            string effStart = AppDatabase.ResolveStudentEffectiveStartDate(freshSt, firstAtt, absenceMode);

            combinedDates = new List<string>(activeDates);
            var seenDates = new HashSet<string>(activeDates);
            foreach (var r in studentRecords)
            {
                if (!string.IsNullOrWhiteSpace(r.RecordDate) &&
                    !AppDatabase.IsOffDay(r.RecordDate, offDays, _prefs) &&
                    seenDates.Add(r.RecordDate))
                {
                    combinedDates.Add(r.RecordDate);
                }
            }
            if (!string.IsNullOrEmpty(effStart))
                combinedDates = combinedDates.Where(d => string.CompareOrdinal(d, effStart) >= 0).ToList();
            combinedDates.Sort((a, b) => string.CompareOrdinal(b, a));

            totalPresent = 0; totalExcused = 0; totalAbsent = 0;
            foreach (var d in combinedDates)
            {
                if (recByDate.TryGetValue(d, out var r))
                {
                    if (r.Status == "حاضر") totalPresent++;
                    else if (r.Status == "مستأذن") totalExcused++;
                    else totalAbsent++;
                }
                else if (!freshSt.IsFrozenOnDate(d))
                {
                    totalAbsent++;
                }
            }

            var datedTasmee = studentRecords
                .Where(r => r.Status == "حاضر" && r.Fields.TryGetValue("التسميع", out var t) && !string.IsNullOrWhiteSpace(t) && t != "لم يُحدد")
                .OrderBy(r => r.RecordDate)
                .Select(r => (r.RecordDate, r.Fields["التسميع"]));

            var mushaf = QuranParser.ComputeDetailedMushafJuzProgress(datedTasmee);
            juzDetails = mushaf.Details;
            juzDoneCnt = mushaf.CompletedJuz;
            juzPartCnt = mushaf.PartialJuz;
            juzApproxPages = mushaf.ApproxPages;
            juzPct = mushaf.PercentMushaf;

            var stExams = _db.GetAllExams(studentKey: freshSt.StudentKey);
            testedJuzSet = new HashSet<int>();
            foreach (var ex in stExams)
                foreach (int j in ex.ParsedJuzNumbers()) testedJuzSet.Add(j);
            btnExams.Text = stExams.Count > 0 ? $"🏆 اختبارات ({stExams.Count})" : "🏆 الاختبارات";

            int streak = _db.ComputeConsecutiveAbsenceForStudent(freshSt, DateTime.Now.ToString("yyyy-MM-dd"), offDays, _prefs);
            string lastSurah = QuranParser.FormatLastProgress(freshSt.LastSurahIndex, freshSt.LastVerse);
            if (string.IsNullOrEmpty(lastSurah)) lastSurah = "-";

            var sbSum = new StringBuilder();
            sbSum.AppendLine($"📞 الهاتف: {MaskPhoneForDisplay(freshSt.Phone)}  |  🏷️ المستوى: {freshSt.Category}");
            if (!string.IsNullOrWhiteSpace(freshSt.Aliases))
                sbSum.AppendLine($"🏷️ أسماء بديلة: {freshSt.Aliases.Replace("|", " ، ")}");
            if (freshSt.HasActiveFreeze())
                sbSum.AppendLine($"❄️ تجميد مؤقت: من {freshSt.FreezeStart} إلى {freshSt.FreezeEnd}");
            sbSum.AppendLine($"📖 الآيات الفريدة: {mushaf.UniqueVerses} آية  |  📌 آخر تسميع: {lastSurah}");
            if (!string.IsNullOrWhiteSpace(freshSt.Notes))
                sbSum.AppendLine(IsPrivacyMode ? "🔒 ملاحظات المشرف مخفية (وضع الخصوصية)" : $"📝 ملاحظة المشرف: {freshSt.Notes}");
            if (streak >= 2)
                sbSum.AppendLine($"🚨 غياب متتالي حالياً: {streak} أيام بدون عذر");
            tvSummaryBox.Text = sbSum.ToString().TrimEnd();

            fBtns[0].Text = $"الكل\n({combinedDates.Count})";
            fBtns[1].Text = $"✅ حاضر\n({totalPresent})";
            fBtns[2].Text = $"🟡 بعذر\n({totalExcused})";
            fBtns[3].Text = $"❌ غائب\n({totalAbsent})";
        }

        void RenderProfileView()
        {
            juzHost.RemoveAllViews();
            juzHost.AddView(BuildInteractiveMushafJuzGridView(
                juzDetails, juzDoneCnt, juzPartCnt, juzApproxPages, juzPct, selectedJuz, testedJuzSet,
                clickedJuz =>
                {
                    selectedJuz = (selectedJuz == clickedJuz) ? 0 : clickedJuz;
                    visibleLimit = 60;
                    RenderProfileView();
                }));

            juzDetailHost.RemoveAllViews();
            string juzRangeStart = "", juzRangeEnd = "";
            QuranParser.JuzProgressDetail? activeJuzDetail = null;
            if (selectedJuz >= 1 && selectedJuz <= 30 && juzDetails.Length == 30)
            {
                activeJuzDetail = juzDetails[selectedJuz - 1];
                juzRangeStart = activeJuzDetail.FirstDateIso;
                juzRangeEnd = activeJuzDetail.LastDateIso;

                var jdBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
                jdBox.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
                var jdBg = new GradientDrawable();
                jdBg.SetCornerRadius(Dp(8));
                jdBg.SetColor(Color.ParseColor(IsDark ? "#1B2838" : "#E3F2FD"));
                jdBg.SetStroke(1, Color.ParseColor(IsDark ? "#64B5F6" : "#1565C0"));
                jdBox.Background = jdBg;
                jdBox.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };

                string stateTxt = activeJuzDetail.State == 2 ? "🟢 مكتمل" : activeJuzDetail.State == 1 ? $"🟡 جارٍ ({activeJuzDetail.Percent}%)" : "⬜ لم يبدأ بعد";
                string periodTxt = !string.IsNullOrEmpty(juzRangeStart)
                    ? $"📅 فترة الجزء: من {juzRangeStart} إلى {juzRangeEnd} ({activeJuzDetail.TouchedDates.Count} يوم تسميع)"
                    : "📅 لم تُسجَّل بطاقات تسميع في هذا الجزء بعد.";
                string surahsTxt = activeJuzDetail.SurahNames.Count > 0
                    ? $"\n📖 السور المسمّعة فيه: {string.Join("، ", activeJuzDetail.SurahNames.Take(10))}" + (activeJuzDetail.SurahNames.Count > 10 ? " ..." : "")
                    : "";

                var tvJd = new TextView(this)
                {
                    Text = $"📚 {QuranParser.GetArabicJuzName(selectedJuz)} ({selectedJuz}) — {stateTxt}\n{periodTxt}{surahsTxt}",
                    TextSize = 12
                };
                tvJd.SetTextColor(Color.ParseColor(ColText));
                jdBox.AddView(tvJd);

                var jdBtnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                jdBtnRow.SetPadding(0, Dp(6), 0, 0);

                int capJuz = selectedJuz;
                string capPeriod = !string.IsNullOrEmpty(juzRangeStart)
                    ? $"{ArabicHelper.ToHijriFromIso(juzRangeStart)} – {ArabicHelper.ToHijriFromIso(juzRangeEnd)}" : "";

                var btnJuzCert = MakeSmallBtn("📜 شهادة الجزء", "#9E7628", "#FFFFFF");
                btnJuzCert.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.1f) { LeftMargin = Dp(2) };
                btnJuzCert.Click += (s, e) => OpenIssueCertificateDialog(freshSt, preselectedJuz: capJuz, customPeriodOverride: capPeriod);

                var btnJuzExam = MakeSmallBtn("📝 اختبار الجزء", "#6A1B9A", "#FFFFFF");
                btnJuzExam.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.1f) { LeftMargin = Dp(2), RightMargin = Dp(2) };
                btnJuzExam.Click += (s, e) => OpenRecordExamDialog(freshSt, new List<int> { capJuz }, onSaved: () => { ReloadProfileData(); RenderProfileView(); });

                var btnClrJuz = MakeSmallBtn("✖ الكل", IsDark ? "#2A2E3D" : "#ECEFF1", ColText);
                btnClrJuz.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 0.7f) { RightMargin = Dp(2) };
                btnClrJuz.Click += (s, e) => { selectedJuz = 0; RenderProfileView(); };

                jdBtnRow.AddView(btnJuzCert);
                jdBtnRow.AddView(btnJuzExam);
                jdBtnRow.AddView(btnClrJuz);
                jdBox.AddView(jdBtnRow);
                juzDetailHost.AddView(jdBox);
            }

            for (int i = 0; i < 4; i++)
            {
                bool active = localFilter == fKeys[i];
                var bg = new GradientDrawable();
                bg.SetCornerRadius(Dp(8));
                bg.SetColor(active ? Color.ParseColor("#1B5E20") : Color.ParseColor(IsDark ? "#232736" : "#ECEFF1"));
                fBtns[i].Background = bg;
                fBtns[i].SetTextColor(active ? Color.White : Color.ParseColor(ColText));
            }

            timelineHost.RemoveAllViews();
            IEnumerable<string> filteredDates = combinedDates;
            if (activeJuzDetail != null)
            {
                if (!string.IsNullOrEmpty(juzRangeStart) && !string.IsNullOrEmpty(juzRangeEnd))
                {
                    filteredDates = filteredDates.Where(d =>
                        string.CompareOrdinal(d, juzRangeStart) >= 0 &&
                        string.CompareOrdinal(d, juzRangeEnd) <= 0);
                }
                else
                {
                    filteredDates = Array.Empty<string>();
                }
            }

            var matchedDates = new List<string>();
            foreach (var d in filteredDates)
            {
                recByDate.TryGetValue(d, out var r);
                string stVal = r?.Status ?? (freshSt.IsFrozenOnDate(d) ? "مجمد" : "غائب");
                if (localFilter != "الكل" && stVal != localFilter) continue;
                matchedDates.Add(d);
            }

            var displayDates = matchedDates.Take(visibleLimit).ToList();
            foreach (var d in displayDates)
            {
                recByDate.TryGetValue(d, out var rec);
                bool isFrozen = rec == null && freshSt.IsFrozenOnDate(d);
                string stVal = isFrozen ? "مجمد" : (rec?.Status ?? "غائب");
                string dayName = DateTime.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)
                    ? ArabicHelper.GetArabicDayName(dt) : "";
                string icon = isFrozen ? "❄️" : (stVal == "حاضر" ? "✅" : stVal == "مستأذن" ? "🟡" : "❌");
                string colorHex = isFrozen ? (IsDark ? "#FFD54F" : "#F57F17")
                                : stVal == "حاضر" ? (IsDark ? "#81C784" : "#2E7D32")
                                : stVal == "مستأذن" ? (IsDark ? "#FFD54F" : "#F57F17")
                                : (IsDark ? "#EF9A9A" : "#C62828");
                bool isInJuzDay = activeJuzDetail != null && activeJuzDetail.TouchedDates.Contains(d);

                var dayCard = new LinearLayout(this) { Orientation = Orientation.Vertical };
                dayCard.SetPadding(Dp(10), Dp(7), Dp(10), Dp(7));
                var cBg = new GradientDrawable();
                cBg.SetCornerRadius(Dp(8));
                cBg.SetColor(Color.ParseColor(isInJuzDay ? (IsDark ? "#1B2E22" : "#F1F8E9") : ColCard));
                cBg.SetStroke(1, Color.ParseColor(isInJuzDay ? ColAccentTitle : ColCardBorder));
                dayCard.Background = cBg;
                dayCard.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) };

                var headRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                headRow.SetGravity(GravityFlags.CenterVertical);

                var tvDayHead = new TextView(this)
                {
                    Text = $"{icon} {d} ({dayName}) — [{(isFrozen ? "مجمد" : DisplayStatusLabel(stVal))}]",
                    TextSize = 12,
                    LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                };
                tvDayHead.SetTextColor(Color.ParseColor(colorHex));
                tvDayHead.SetTypeface(null, TypefaceStyle.Bold);
                headRow.AddView(tvDayHead);

                if (IsEditMode)
                {
                    string capturedDate = d;
                    AttendanceRecord? capturedRec = rec;
                    void OpenEditDay() => ShowManualEditStudentDayDialog(
                        freshSt.StudentKey, freshSt.Phone, freshSt.Name, capturedDate,
                        capturedRec, allFields,
                        () =>
                        {
                            int savedY = outerScroll.ScrollY;
                            ReloadProfileData();
                            RenderProfileView();
                            outerScroll.Post(() => outerScroll.ScrollTo(0, savedY));
                            RefreshStudentsList();
                            RefreshDailySheet();
                            ShowToast($"✅ تم تحديث سجل يوم {capturedDate}");
                        });

                    var btnEditTiny = MakeSmallBtn("✏️", IsDark ? "#2A2E3D" : "#ECEFF1", ColText);
                    btnEditTiny.SetPadding(Dp(8), Dp(2), Dp(8), Dp(2));
                    btnEditTiny.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
                    btnEditTiny.Click += (s, e) => OpenEditDay();
                    headRow.AddView(btnEditTiny);
                    dayCard.Click += (s, e) => OpenEditDay();
                }

                dayCard.AddView(headRow);

                if (rec != null)
                {
                    var fixedMapComp = AppDatabase.GetFixedFieldConfigs(_prefs);
                    var detSb = new StringBuilder();
                    foreach (var f in allFields)
                    {
                        if (f == "الاسم" || f == "التاريخ" || f == "اليوم") continue;
                        if (stVal == "حاضر" && f == "السبب") continue;
                        if ((stVal == "مستأذن" || stVal == "غائب") && f != "السبب") continue;
                        if (IsFieldConfiguredFixed(fixedMapComp, f, out _)) continue;
                        if (rec.Fields.TryGetValue(f, out var v) && !string.IsNullOrWhiteSpace(v) && v != "لم يُحدد")
                            detSb.AppendLine($"• {f}: {v}");
                    }
                    if (detSb.Length > 0)
                    {
                        var tvDet = new TextView(this) { Text = detSb.ToString().TrimEnd(), TextSize = 12 };
                        tvDet.SetTextColor(Color.ParseColor(ColTextSub));
                        tvDet.SetPadding(0, Dp(3), 0, 0);
                        tvDet.SetTextIsSelectable(true);
                        dayCard.AddView(tvDet);
                    }
                }

                timelineHost.AddView(dayCard);
            }

            if (displayDates.Count == 0)
            {
                var tvEmpty = new TextView(this)
                {
                    Text = activeJuzDetail != null
                        ? "لا توجد بطاقات مسجّلة في فترة هذا الجزء."
                        : "لا توجد أيام مطابقة لهذا الفلتر.",
                    TextSize = 13
                };
                tvEmpty.SetTextColor(Color.ParseColor(ColTextSub));
                tvEmpty.SetPadding(Dp(6), Dp(10), Dp(6), Dp(10));
                timelineHost.AddView(tvEmpty);
            }

            if (matchedDates.Count > visibleLimit)
            {
                var btnMore = MakeActionBtn($"⬇️ عرض المزيد ({visibleLimit} من {matchedDates.Count} يوم)", "#1565C0");
                btnMore.Click += (s, e) => { visibleLimit += 80; RenderProfileView(); };
                timelineHost.AddView(btnMore);
            }
        }

        for (int i = 0; i < 4; i++)
        {
            string capturedKey = fKeys[i];
            var fb = MakeSmallBtn(fKeys[i], IsDark ? "#232736" : "#ECEFF1", ColText);
            fb.TextSize = 11;
            fb.SetPadding(Dp(3), Dp(5), Dp(3), Dp(5));
            fb.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            {
                LeftMargin = i > 0 ? Dp(2) : 0,
                RightMargin = i < 3 ? Dp(2) : 0
            };
            fb.Click += (s, e) => { localFilter = capturedKey; visibleLimit = 60; RenderProfileView(); };
            fBtns[i] = fb;
            filterRow.AddView(fb);
        }

        root.AddView(filterRow);
        root.AddView(timelineHost);
        outerScroll.AddView(root);

        btnExams.Click += (s, e) => OpenExamsSheetDialog(freshSt);

        btnFreezeNotes.Click += (s, e) =>
        {
            string fStart = freshSt.FreezeStart;
            string fEnd = freshSt.FreezeEnd;
            var fnBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
            fnBox.SetPadding(Dp(14), Dp(10), Dp(14), Dp(10));

            var lblN = new TextView(this) { Text = "📝 ملاحظات المشرف (خاصة بك فقط — لا تظهر في التقارير):", TextSize = 12 };
            lblN.SetTextColor(Color.ParseColor(ColAccentTitle));
            var edtNotes = MakeEditText("أضف ملاحظة خاصة عن الطالب...", freshSt.Notes, InputTypes.ClassText | InputTypes.TextFlagMultiLine);
            EnableInnerVerticalScroll(edtNotes, 3, 6);

            var lblF = new TextView(this) { Text = "\n❄️ إجازة خاصة / تجميد مؤقت (لا يُحتسب غائباً خلالها):", TextSize = 12 };
            lblF.SetTextColor(Color.ParseColor(ColAccentTitle));
            var btnFS = MakeSmallBtn(string.IsNullOrWhiteSpace(fStart) ? "بداية التجميد: غير محدد" : $"بداية التجميد: {fStart}", ColTabActiveBg, ColTabActiveTxt);
            var btnFE = MakeSmallBtn(string.IsNullOrWhiteSpace(fEnd) ? "نهاية التجميد: غير محدد" : $"نهاية التجميد: {fEnd}", ColTabActiveBg, ColTabActiveTxt);
            var btnFClr = MakeSmallBtn("✖ إلغاء التجميد المؤقت", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");

            btnFS.Click += (s2, e2) => ShowDatePicker(string.IsNullOrWhiteSpace(fStart) ? DateTime.Now.ToString("yyyy-MM-dd") : fStart, d =>
            {
                fStart = d;
                if (string.IsNullOrWhiteSpace(fEnd)) fEnd = d;
                btnFS.Text = $"بداية التجميد: {fStart}";
                btnFE.Text = $"نهاية التجميد: {fEnd}";
            });
            btnFE.Click += (s2, e2) => ShowDatePicker(string.IsNullOrWhiteSpace(fEnd) ? DateTime.Now.ToString("yyyy-MM-dd") : fEnd, d =>
            {
                fEnd = d;
                if (string.IsNullOrWhiteSpace(fStart)) fStart = d;
                btnFS.Text = $"بداية التجميد: {fStart}";
                btnFE.Text = $"نهاية التجميد: {fEnd}";
            });
            btnFClr.Click += (s2, e2) =>
            {
                fStart = ""; fEnd = "";
                btnFS.Text = "بداية التجميد: غير محدد";
                btnFE.Text = "نهاية التجميد: غير محدد";
            };

            fnBox.AddView(lblN);
            fnBox.AddView(edtNotes);
            fnBox.AddView(lblF);
            fnBox.AddView(btnFS);
            fnBox.AddView(btnFE);
            fnBox.AddView(btnFClr);

            NewDialog()
                .SetTitle($"📝 ملاحظات وتجميد: {freshSt.Name}")
                .SetView(fnBox)
                .SetPositiveButton("حفظ", (s2, e2) =>
                {
                    _db.UpdateStudentNotesAndFreeze(freshSt.Id, edtNotes.Text ?? "", fStart, fEnd);
                    ReloadProfileData();
                    RenderProfileView();
                    RefreshStudentsList();
                    RefreshDailySheet();
                    ShowToast("✅ تم الحفظ");
                })
                .SetNegativeButton("إلغاء", (s2, e2) => { })
                .Show();
        };

        ReloadProfileData();
        RenderProfileView();

        NewDialog()
            .SetTitle($"👤 السجل الشامل: {st.Name}")
            .SetView(outerScroll)
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Show();
    }

    private void OpenDetailedStudentRangeReportDialog(StudentRecord st)
    {
        string pStart = _rangeStart;
        string pEnd = _rangeEnd;

        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(16), Dp(10), Dp(16), Dp(10));

        var tvSub = new TextView(this)
        {
            Text = $"الطالب: {st.Name}" + (string.IsNullOrWhiteSpace(st.Phone) ? " (بدون رقم هاتف محفوظ)" : $" ({st.Phone})"),
            TextSize = 13
        };
        tvSub.SetTextColor(Color.ParseColor(ColTextSub));
        box.AddView(tvSub);

        var btnFrom = MakeSmallBtn($"من تاريخ: {pStart} ({ArabicHelper.ToHijriFromIso(pStart)})", ColTabActiveBg, ColTabActiveTxt);
        var btnTo = MakeSmallBtn($"إلى تاريخ: {pEnd} ({ArabicHelper.ToHijriFromIso(pEnd)})", ColTabActiveBg, ColTabActiveTxt);

        btnFrom.Click += (s, e) => ShowDatePicker(pStart, d =>
        {
            pStart = d;
            btnFrom.Text = $"من تاريخ: {pStart} ({ArabicHelper.ToHijriFromIso(pStart)})";
        });

        btnTo.Click += (s, e) => ShowDatePicker(pEnd, d =>
        {
            pEnd = d;
            btnTo.Text = $"إلى تاريخ: {pEnd} ({ArabicHelper.ToHijriFromIso(pEnd)})";
        });

        var btnSendText = MakeActionBtn("💬 إرسال التقرير المفصّل نصياً (واتساب)", "#1B5E20");
        var btnExportPdf = MakeActionBtn("📄 تصدير التقرير المفصّل ملف PDF", "#00695C");

        box.AddView(btnFrom);
        box.AddView(btnTo);
        box.AddView(btnSendText);
        box.AddView(btnExportPdf);

        var dialog = NewDialog()
            .SetTitle($"تقرير فردي مفصّل: {st.Name}")
            .SetView(box)
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Create();

        btnSendText.Click += (s, e) =>
        {
            string s1 = pStart, s2 = pEnd;
            if (string.CompareOrdinal(s1, s2) > 0) (s1, s2) = (s2, s1);

            string textReport = IndividualStudentReportBuilder.BuildTextReport(_db, _prefs, st, s1, s2);
            dialog.Dismiss();
            OpenWhatsAppChatWithPhone(st.Phone, textReport, $"إرسال تقرير {st.Name}");
        };

        btnExportPdf.Click += (s, e) =>
        {
            string s1 = pStart, s2 = pEnd;
            if (string.CompareOrdinal(s1, s2) > 0) (s1, s2) = (s2, s1);
            dialog.Dismiss();
            var loading = ShowLoadingDialog("⏳ جاري تجهيز التقرير الفردي PDF...");
            Task.Run(() =>
            {
                var (pdfBytes, fileName) = IndividualStudentReportBuilder.BuildPdfReportBytes(_db, _prefs, st, s1, s2);
                RunOnUiThread(() =>
                {
                    try { loading.Dismiss(); } catch { }
                    FileExportHelper.ExportWithMode(this, _prefs, fileName, "application/pdf", pdfBytes, FileExportHelper.FolderReports, $"مشاركة تقرير {st.Name}", forceSave: false, autoShare: true, isDark: IsDark);
                });
            });
        };

        dialog.Show();
    }

    private void ShowMergeStudentsDialog()
    {
        var students = _db.GetAllStudents();
        if (students.Count < 2)
        {
            ShowToast("يجب وجود طالبين على الأقل للدمج");
            return;
        }

        string[] names = students.Select(s => $"{s.Name}" + (string.IsNullOrEmpty(s.Phone) ? "" : $" ({s.Phone})")).ToArray();
        NewDialog()
            .SetTitle("الخطوة 1: اختر الاسم المكرر (الذي سيُحذف بعد نقل سجلاته)")
            .SetItems(names, (s, args) =>
            {
                var source = students[args.Which];
                var remaining = students.Where(x => x.Id != source.Id).ToList();
                string[] targetNames = remaining.Select(x => $"{x.Name}" + (string.IsNullOrEmpty(x.Phone) ? "" : $" ({x.Phone})")).ToArray();

                NewDialog()
                    .SetTitle($"الخطوة 2: اختر الملف الأصلي لدمج ({source.Name}) داخله")
                    .SetItems(targetNames, (s2, args2) =>
                    {
                        var target = remaining[args2.Which];
                        ConfirmCriticalAction(
                            "تأكيد الدمج",
                            $"سيتم نقل كل سجلات ({source.Name}) إلى ({target.Name}) وحفظ الاسم المكرر كاسم بديل تلقائياً وحذف الملف المكرر. هل أنت متأكد؟",
                            "نعم، ادمج",
                            () =>
                            {
                                _db.MergeStudents(source, target);
                                RefreshStudentsList();
                                ShowToast("تم الدمج وحفظ الاسم البديل بنجاح", ToastLength.Long);
                            });
                    })
                    .SetNegativeButton("إلغاء", (s2, e2) => { })
                    .Show();
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void ShowEditStudentDialog(StudentRecord st)
    {
        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(16), Dp(10), Dp(16), Dp(10));
        var edtName = MakeEditText("اسم الطالب", st.Name);
        var edtPhone = MakeEditText("رقم الهاتف", st.Phone, InputTypes.ClassPhone);
        var edtAlias = MakeEditText("إضافة اسم بديل (اختياري)");
        var editCats = AppDatabase.GetStudentCategories(_prefs);
        string chosenCat = string.IsNullOrWhiteSpace(st.Category) ? editCats[0] : st.Category;
        var btnCat = MakeSmallBtn($"🏷️ المستوى: {chosenCat}", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnCat.Click += (s, e) =>
        {
            var curCats = AppDatabase.GetStudentCategories(_prefs).ToArray();
            NewDialog()
                .SetTitle("اختر مستوى / فئة الطالب")
                .SetItems(curCats, (d2, a2) =>
                {
                    chosenCat = curCats[a2.Which];
                    btnCat.Text = $"🏷️ المستوى: {chosenCat}";
                })
                .Show();
        };
        var edtNotes = MakeEditText("ملاحظات المشرف الخاصة (اختياري)", st.Notes, InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edtNotes, 2, 5);

        box.AddView(edtName);
        box.AddView(edtPhone);
        box.AddView(edtAlias);
        box.AddView(btnCat);
        box.AddView(edtNotes);

        if (!string.IsNullOrWhiteSpace(st.Aliases))
        {
            var tvAliases = new TextView(this)
            {
                Text = $"الأسماء البديلة الحالية: {st.Aliases.Replace("|", " ، ")}",
                TextSize = 12
            };
            tvAliases.SetTextColor(Color.ParseColor(ColTextSub));
            tvAliases.SetPadding(0, Dp(6), 0, 0);
            box.AddView(tvAliases);
        }
        scroll.AddView(box);

        NewDialog()
            .SetTitle($"تعديل: {st.Name}")
            .SetView(scroll)
            .SetPositiveButton("حفظ", (s, e) =>
            {
                _db.UpdateStudentExtended(st.Id, st.Phone, st.Name,
                    edtPhone.Text ?? st.Phone, edtName.Text ?? st.Name,
                    chosenCat, edtNotes.Text ?? "", st.FreezeStart, st.FreezeEnd);
                if (!string.IsNullOrWhiteSpace(edtAlias.Text))
                    _db.AddStudentAlias(st.Id, edtAlias.Text);
                RefreshStudentsList();
                RefreshDailySheet();
            })
            .SetNeutralButton("🗑️ نقل للسلة", (s, e) =>
            {
                ConfirmCriticalAction(
                    "تأكيد نقل الطالب إلى سلة المحذوفات",
                    $"سيتم نقل الطالب ({st.Name}) وكامل سجلاته إلى «سلة المحذوفات» في الإعدادات لمدة 3 أيام يمكنك خلالها استعادته، ثم يُحذف نهائياً.\n\nهل تريد المتابعة؟",
                    "نعم، انقله للسلة",
                    () =>
                    {
                        _db.MoveStudentToTrash(st.Id, st.Phone, st.Name);
                        RefreshStudentsList();
                        RefreshDailySheet();
                        UpdateTrashBinButton();
                        ShowToast($"🗑️ نُقل ({st.Name}) إلى سلة المحذوفات لمدة 3 أيام", ToastLength.Long);
                    });
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void OpenContactsImportDialog()
    {
        var contacts = ContactsHelper.LoadAllContacts(this);
        if (contacts.Count == 0)
        {
            ShowToast("لم يتم العثور على جهات اتصال");
            return;
        }

        var selected = new HashSet<string>();
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(14), Dp(10), Dp(14), Dp(10));

        var edtSearch = MakeEditText("بحث في جهات الاتصال...");
        var listScroll = new ScrollView(this) { LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(340)) };
        var checkBoxHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        listScroll.AddView(checkBoxHost);

        void RenderList(string filter)
        {
            checkBoxHost.RemoveAllViews();
            string normF = ArabicHelper.Normalize(filter);
            var shown = string.IsNullOrEmpty(normF)
                ? contacts.Take(150).ToList()
                : contacts.Where(c => ArabicHelper.Normalize(c.Name).Contains(normF) || c.Phone.Contains(normF)).Take(150).ToList();

            foreach (var c in shown)
            {
                var cb = new CheckBox(this) { Text = $"{c.Name} ({c.Phone})", Checked = selected.Contains(c.Phone) };
                cb.SetTextColor(Color.ParseColor(ColText));
                cb.CheckedChange += (s, e) => { if (e.IsChecked) selected.Add(c.Phone); else selected.Remove(c.Phone); };
                checkBoxHost.AddView(cb);
            }
        }

        edtSearch.TextChanged += (s, e) => RenderList(edtSearch.Text ?? "");
        RenderList("");

        root.AddView(edtSearch);
        root.AddView(listScroll);

        NewDialog()
            .SetTitle("استيراد من جهات الاتصال")
            .SetView(root)
            .SetPositiveButton("استيراد المحددين", (s, e) =>
            {
                int count = 0;
                foreach (var c in contacts.Where(x => selected.Contains(x.Phone)))
                    if (_db.AddStudent(c.Phone, c.Name)) count++;
                RefreshStudentsList();
                ShowToast($"تم استيراد {count} طالب بنجاح", ToastLength.Long);
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    // ============================================================
    // التبويب 3: التقارير + كشف الغياب المتتالي + الإجازات + مختبر البطاقات
    // ============================================================
    private ScrollView BuildReportsTab()
    {
        var scroll = new ScrollView(this);
        var container = MakePageLayout();

        var formatsCard = MakeCard();
        formatsCard.AddView(MakeCardTitle("🎛️ صيغ التصدير وخيارات الطباعة"));

        var swWa = MakeSwitch("رسالة نصية للواتساب", _prefs.GetBoolean("EnableText", true));
        swWa.CheckedChange += (s, e) => _prefs.Edit()?.PutBoolean("EnableText", e.IsChecked)?.Apply();

        var swExcel = MakeSwitch("ملف إكسل مع الأرقام (.xlsx)", _prefs.GetBoolean("EnableExcel", true));
        swExcel.CheckedChange += (s, e) => _prefs.Edit()?.PutBoolean("EnableExcel", e.IsChecked)?.Apply();

        var swPdf = MakeSwitch("ملف PDF للطباعة (.pdf)", _prefs.GetBoolean("EnablePdf", true));
        swPdf.CheckedChange += (s, e) => _prefs.Edit()?.PutBoolean("EnablePdf", e.IsChecked)?.Apply();

        var btnPrintOpts = MakeActionBtn("⚙️ الأقسام المطبوعة وترويسة التقرير", "#37474F");
        btnPrintOpts.Click += (s, e) => OpenPrintableOptionsDialog();

        formatsCard.AddView(swWa);
        formatsCard.AddView(swExcel);
        formatsCard.AddView(swPdf);
        formatsCard.AddView(btnPrintOpts);
        container.AddView(formatsCard);

        var dailyCard = MakeCard();
        dailyCard.AddView(MakeCardTitle("📄 الكشف اليومي والمتابعة"));
        var btnExpDaily = MakeActionBtn("📤 تصدير كشف اليوم المحدد", "#1B5E20");
        btnExpDaily.Click += (s, e) => ExportDailyReport(_selectedDate, swWa.Checked, swExcel.Checked, swPdf.Checked);

        var btnConsecutiveAbs = MakeActionBtn("🚨 كشف الغياب المتتالي للواتساب", "#BF360C");
        btnConsecutiveAbs.Click += (s, e) => ShareConsecutiveAbsencesReport();

        dailyCard.AddView(btnExpDaily);
        dailyCard.AddView(btnConsecutiveAbs);
        container.AddView(dailyCard);

        var rangeCard = MakeCard();
        rangeCard.AddView(MakeCardTitle("📈 التقرير الشهري والتكريم"));

        var presetsRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        presetsRow.SetPadding(0, Dp(2), 0, Dp(4));

        void ApplyRangePreset(string sIso, string eIso)
        {
            _rangeStart = sIso;
            _rangeEnd = eIso;
            _btnRangeStart.Text = $"من تاريخ: {_rangeStart} ({ArabicHelper.ToHijriFromIso(_rangeStart)})";
            _btnRangeEnd.Text = $"إلى تاريخ: {_rangeEnd} ({ArabicHelper.ToHijriFromIso(_rangeEnd)})";
        }

        var btnPWeek = MakeSmallBtn("هذا الأسبوع", IsDark ? "#232736" : "#ECEFF1", ColText);
        var btnPMonth = MakeSmallBtn("هذا الشهر", IsDark ? "#232736" : "#ECEFF1", ColText);
        var btnPLastM = MakeSmallBtn("الشهر الماضي", IsDark ? "#232736" : "#ECEFF1", ColText);
        var btnPAll = MakeSmallBtn("كل السجلات", IsDark ? "#232736" : "#ECEFF1", ColText);

        var presetBtns = new[] { btnPWeek, btnPMonth, btnPLastM, btnPAll };
        for (int i = 0; i < presetBtns.Length; i++)
        {
            presetBtns[i].LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            {
                LeftMargin = i > 0 ? Dp(2) : 0,
                RightMargin = i < presetBtns.Length - 1 ? Dp(2) : 0
            };
            presetBtns[i].SetPadding(Dp(4), Dp(6), Dp(4), Dp(6));
            presetsRow.AddView(presetBtns[i]);
        }

        btnPWeek.Click += (s, e) =>
        {
            var today = DateTime.Now.Date;
            int offset = ((int)today.DayOfWeek - (int)DayOfWeek.Saturday + 7) % 7;
            ApplyRangePreset(today.AddDays(-offset).ToString("yyyy-MM-dd"), today.ToString("yyyy-MM-dd"));
        };
        btnPMonth.Click += (s, e) =>
        {
            var today = DateTime.Now.Date;
            ApplyRangePreset(new DateTime(today.Year, today.Month, 1).ToString("yyyy-MM-dd"), today.ToString("yyyy-MM-dd"));
        };
        btnPLastM.Click += (s, e) =>
        {
            var firstThis = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            var firstPrev = firstThis.AddMonths(-1);
            var lastPrev = firstThis.AddDays(-1);
            ApplyRangePreset(firstPrev.ToString("yyyy-MM-dd"), lastPrev.ToString("yyyy-MM-dd"));
        };
        btnPAll.Click += (s, e) =>
        {
            var allDates = _db.GetActiveDatesInRange("2000-01-01", "2099-12-31");
            if (allDates.Count > 0) ApplyRangePreset(allDates[0], allDates[^1]);
            else ShowToast("لا توجد سجلات بعد");
        };
        rangeCard.AddView(presetsRow);

        _btnRangeStart = MakeSmallBtn($"من تاريخ: {_rangeStart} ({ArabicHelper.ToHijriFromIso(_rangeStart)})", ColTabActiveBg, ColTabActiveTxt);
        _btnRangeStart.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };
        _btnRangeStart.Click += (s, e) => ShowDatePicker(_rangeStart, d => { _rangeStart = d; _btnRangeStart.Text = $"من تاريخ: {_rangeStart} ({ArabicHelper.ToHijriFromIso(_rangeStart)})"; });

        _btnRangeEnd = MakeSmallBtn($"إلى تاريخ: {_rangeEnd} ({ArabicHelper.ToHijriFromIso(_rangeEnd)})", ColTabActiveBg, ColTabActiveTxt);
        _btnRangeEnd.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };
        _btnRangeEnd.Click += (s, e) => ShowDatePicker(_rangeEnd, d => { _rangeEnd = d; _btnRangeEnd.Text = $"إلى تاريخ: {_rangeEnd} ({ArabicHelper.ToHijriFromIso(_rangeEnd)})"; });

        _btnReportCategoryFilter = MakeSmallBtn($"🏷️ تصفية التقرير حسب المستوى: {_reportCategoryFilter}", IsDark ? "#232736" : "#ECEFF1", ColText);
        _btnReportCategoryFilter.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };
        _btnReportCategoryFilter.Click += (s, e) =>
        {
            var opts = new List<string> { "الكل" };
            opts.AddRange(AppDatabase.GetStudentCategories(_prefs));
            int nextIdx = (opts.IndexOf(_reportCategoryFilter) + 1) % opts.Count;
            _reportCategoryFilter = opts[nextIdx];
            _btnReportCategoryFilter.Text = $"🏷️ تصفية التقرير حسب المستوى: {_reportCategoryFilter}";
        };

        var previewRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        previewRow.SetPadding(0, Dp(6), 0, 0);

        var btnPreview = MakeActionBtn("👁️ معاينة التقرير", "#455A64");
        btnPreview.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.5f) { LeftMargin = Dp(4) };
        btnPreview.Click += (s, e) => PreviewRangeReport();

        var btnCopyPreview = MakeActionBtn("📋 نسخ", "#0277BD");
        btnCopyPreview.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 0.9f) { RightMargin = Dp(4) };
        btnCopyPreview.Click += (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(_tvRangePreview.Text)) PreviewRangeReport();
            var clip = GetSystemService(ClipboardService) as Android.Content.ClipboardManager;
            if (clip != null && !string.IsNullOrWhiteSpace(_tvRangePreview.Text))
            {
                clip.PrimaryClip = ClipData.NewPlainText("RangePreview", _tvRangePreview.Text);
                ShowToast("📋 تم نسخ معاينة التقرير إلى الحافظة");
            }
        };
        previewRow.AddView(btnPreview);
        previewRow.AddView(btnCopyPreview);

        var exportRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        exportRow.SetPadding(0, Dp(6), 0, 0);

        var btnExportRange = MakeActionBtn("📤 تصدير التقرير", "#00695C");
        btnExportRange.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.3f) { LeftMargin = Dp(4) };
        btnExportRange.Click += (s, e) => ExportRangeReport(_rangeStart, _rangeEnd, swWa.Checked, swExcel.Checked, swPdf.Checked);

        var btnCertificate = MakeActionBtn("📜 شهادة تقدير PDF", "#9E7628");
        btnCertificate.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.1f) { RightMargin = Dp(4) };
        btnCertificate.Click += (s, e) => OpenIssueCertificateDialog();

        exportRow.AddView(btnExportRange);
        exportRow.AddView(btnCertificate);

        _tvRangePreview = new TextView(this) { TextSize = 13 };
        _tvRangePreview.SetPadding(0, Dp(10), 0, 0);
        _tvRangePreview.SetTextColor(Color.ParseColor(ColText));
        _tvRangePreview.SetTextIsSelectable(true);

        rangeCard.AddView(_btnRangeStart);
        rangeCard.AddView(_btnRangeEnd);
        rangeCard.AddView(_btnReportCategoryFilter);
        rangeCard.AddView(previewRow);
        rangeCard.AddView(exportRow);
        rangeCard.AddView(_tvRangePreview);
        container.AddView(rangeCard);

        var examsCard = MakeCard();
        examsCard.AddView(MakeCardTitle("📝 اختبارات الأجزاء وكشف الاختبار"));
        var examBtnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };

        var btnNewExam = MakeActionBtn("➕ رصد درجة اختبار", "#6A1B9A");
        btnNewExam.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };
        btnNewExam.Click += (s, e) => OpenRecordExamDialog();

        var btnExamSheet = MakeActionBtn("🖨️ طباعة كشف الاختبار", "#00695C");
        btnExamSheet.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.1f) { RightMargin = Dp(4) };
        btnExamSheet.Click += (s, e) => OpenExamsSheetDialog();

        examBtnRow.AddView(btnNewExam);
        examBtnRow.AddView(btnExamSheet);
        examsCard.AddView(examBtnRow);
        container.AddView(examsCard);

        scroll.AddView(container);
        return scroll;
    }

    private void UpdateVacationStatusLabel()
    {
        if (_btnVacStart == null || _btnVacEnd == null || _tvVacStatus == null) return;
        var (vs, ve) = AppDatabase.GetVacationRange(_prefs);
        if (string.IsNullOrEmpty(vs) || string.IsNullOrEmpty(ve))
        {
            _btnVacStart.Text = "بداية الإجازة: غير محدد";
            _btnVacEnd.Text = "نهاية الإجازة: غير محدد";
            _tvVacStatus.Text = "لا توجد فترة إجازة مفعّلة حالياً.";
        }
        else
        {
            _btnVacStart.Text = $"بداية الإجازة: {vs} ({ArabicHelper.ToHijriFromIso(vs)})";
            _btnVacEnd.Text = $"نهاية الإجازة: {ve} ({ArabicHelper.ToHijriFromIso(ve)})";
            _tvVacStatus.Text = $"✅ فترة الإجازة المفعّلة: من {vs} إلى {ve}";
        }
        if (_tvVacAccSub != null)
        {
            var offDays = AppDatabase.GetOffDays(_prefs);
            string wkTxt = offDays.Count > 0 ? string.Join("، ", offDays.OrderBy(x => x).Select(ArabicHelper.GetArabicDayName)) : "لا يوجد";
            string vTxt = (!string.IsNullOrEmpty(vs) && !string.IsNullOrEmpty(ve)) ? $" • مؤقتة: {vs} ← {ve}" : "";
            _tvVacAccSub.Text = $"الأسبوعية: {wkTxt}{vTxt}";
        }
    }

    private void ShareConsecutiveAbsencesReport()
    {
        var students = _db.GetAllStudents();
        var offDays = AppDatabase.GetOffDays(_prefs);
        var streaks = _db.ComputeConsecutiveAbsencesUpTo(_selectedDate, students, offDays, _prefs);

        if (streaks.Count == 0)
        {
            ShowToast("لا يوجد طلاب لديهم غياب متتالي (يومين فأكثر) حتى التاريخ المحدد", ToastLength.Long);
            return;
        }

        string hijri = ArabicHelper.ToHijriFromIso(_selectedDate);
        var sb = new StringBuilder();
        sb.AppendLine("🚨 *كشف المتابعة للغياب المتتالي بدون عذر*");
        sb.AppendLine($"📅 حتى تاريخ: *{hijri}* ({_selectedDate})");
        sb.AppendLine("•┈┈┈┈• 🔏 ♾️ 🔏 •┈┈┈┈•\n");

        int i = 0;
        foreach (var st in students.Where(s => streaks.ContainsKey(s.StudentKey)).OrderByDescending(s => streaks[s.StudentKey]))
        {
            i++;
            int days = streaks[st.StudentKey];
            sb.AppendLine($"{i}. *{st.Name}* — غياب متتالي: *{days} أيام*");
        }

        string msg = sb.ToString().TrimEnd();
        var clip = GetSystemService(ClipboardService) as Android.Content.ClipboardManager;
        if (clip != null)
            clip.PrimaryClip = ClipData.NewPlainText("ConsecutiveAbsence", msg);

        var sendIntent = new Intent(Intent.ActionSend);
        sendIntent.SetType("text/plain");
        sendIntent.PutExtra(Intent.ExtraText, msg);
        StartActivity(Intent.CreateChooser(sendIntent, "إرسال كشف الغياب المتتالي"));
    }

    private string FormatCellForExport(string field, string status, Dictionary<string, string>? fields)
    {
        if (field == "السبب")
        {
            if (status == "حاضر") return "";
            if (fields != null && fields.TryGetValue("السبب", out var r) && !string.IsNullOrWhiteSpace(r) && r != "لم يُحدد")
                return r;
            return "";
        }

        if (fields == null) return "";
        if (fields.TryGetValue(field, out var v) && !string.IsNullOrWhiteSpace(v) && v != "لم يُحدد")
            return v;
        return "";
    }

    private void ExportDailyReport(string targetDate, bool doText, bool doExcel, bool doPdf)
    {
        if (!doText && !doExcel && !doPdf)
        {
            ShowToast("فعّل صيغة تصدير واحدة على الأقل");
            return;
        }

        var students = _db.GetAllStudents();
        var attendance = _db.GetAttendanceByDate(targetDate);
        var (fields, headerFixed) = ResolveExportPrintableFields();
        string hijri = ArabicHelper.ToHijriFromIso(targetDate);
        string fixedBanner = headerFixed.Count > 0
            ? string.Join("  |  ", headerFixed.Select(h => $"{h.Key}: {h.Value}"))
            : "";

        bool includeTimeCol = AppDatabase.ShouldPrintTimeColumnInExports(_prefs);

        var excelHeaders = new List<string> { "اسم الطالب", "رقم الهاتف", "الحالة" };
        if (includeTimeCol) excelHeaders.Add("الوقت");
        excelHeaders.AddRange(fields);

        var pdfHeaders = new List<string> { "اسم الطالب", "الحالة" };
        if (includeTimeCol) pdfHeaders.Add("الوقت");
        pdfHeaders.AddRange(fields);

        var excelRows = new List<List<string>>();
        var pdfRows = new List<List<string>>();
        var coveredKeys = new HashSet<string>();

        foreach (var rec in attendance.Values.OrderBy(r => r.Status == "حاضر" ? 0 : r.Status == "مستأذن" ? 1 : 2).ThenBy(r => r.StudentName))
        {
            coveredKeys.Add(rec.StudentKey);
            string timeVal = rec.Status == "غائب" ? "" : rec.RecordTime;
            string statusDisp = DisplayStatusLabel(rec.Status);

            var eRow = new List<string> { rec.StudentName, rec.StudentPhone, statusDisp };
            if (includeTimeCol) eRow.Add(timeVal);
            var pRow = new List<string> { rec.StudentName, statusDisp };
            if (includeTimeCol) pRow.Add(timeVal);
            foreach (var f in fields)
            {
                string cell = FormatCellForExport(f, rec.Status, rec.Fields);
                eRow.Add(cell);
                pRow.Add(cell);
            }
            excelRows.Add(eRow);
            pdfRows.Add(pRow);
        }

        foreach (var st in students.Where(s => !coveredKeys.Contains(s.StudentKey)))
        {
            var eRow = new List<string> { st.Name, st.Phone, "غائب" };
            if (includeTimeCol) eRow.Add("");
            var pRow = new List<string> { st.Name, "غائب" };
            if (includeTimeCol) pRow.Add("");
            foreach (var _ in fields) { eRow.Add(""); pRow.Add(""); }
            excelRows.Add(eRow);
            pdfRows.Add(pRow);
        }

        var loading = ShowLoadingDialog("⏳ جاري تجهيز كشف اليوم في الخلفية...");
        Task.Run(() =>
        {
            byte[]? excelBytes = null;
            byte[]? pdfBytes = null;
            string? textSummary = null;

            if (doExcel)
            {
                var sheet = new ExcelXlsxExporter.SheetData { Name = $"كشف {targetDate}", Headers = excelHeaders, Rows = excelRows };
                excelBytes = ExcelXlsxExporter.BuildWorkbook(new List<ExcelXlsxExporter.SheetData> { sheet });
            }
            if (doPdf)
            {
                pdfBytes = PdfTableExporter.BuildTablePdf(
                    "كشف الحضور والإنجاز اليومي للحلقة",
                    $"التاريخ الهجري: {hijri}  |  التاريخ الميلادي: {targetDate}",
                    pdfHeaders, pdfRows, fixedBanner);
            }
            if (doText)
                textSummary = BuildDailyWhatsAppSummary(targetDate);

            RunOnUiThread(() =>
            {
                try { loading.Dismiss(); } catch { }
                if (excelBytes != null)
                {
                    FileExportHelper.ExportWithMode(this, _prefs, $"Halaqa_Daily_{targetDate}.xlsx",
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        excelBytes, FileExportHelper.FolderReports, "مشاركة ملف إكسل",
                        forceSave: false, autoShare: (!doText && !doPdf), isDark: IsDark);
                }
                if (pdfBytes != null)
                {
                    FileExportHelper.ExportWithMode(this, _prefs, $"Halaqa_Daily_{targetDate}.pdf",
                        "application/pdf",
                        pdfBytes, FileExportHelper.FolderReports, "مشاركة ملف PDF",
                        forceSave: false, autoShare: !doText, isDark: IsDark);
                }
                if (!string.IsNullOrEmpty(textSummary))
                {
                    var sendIntent = new Intent(Intent.ActionSend);
                    sendIntent.SetType("text/plain");
                    sendIntent.PutExtra(Intent.ExtraText, textSummary);
                    StartActivity(Intent.CreateChooser(sendIntent, "إرسال الكشف"));
                }
            });
        });
    }

    private sealed class StudentRangeStat
    {
        public StudentRecord St { get; set; } = null!;
        public int StudentActiveDays { get; set; }
        public string EffectiveStartDate { get; set; } = "";
        public int Present { get; set; }
        public int Excused { get; set; }
        public int Absent { get; set; }
        public int Rate { get; set; }
        public int Verses { get; set; }
        public int LongestAttendanceStreak { get; set; }
        public int ConsecutiveNoNewTasmeeDays { get; set; }
        public int NeedsRepeatCount { get; set; }
        public string StartRecitation { get; set; } = "-";
        public string EndRecitation { get; set; } = "-";
    }

    private (List<string> ActiveDates, List<StudentRangeStat> Summary) ComputeRangeStats(string start, string end)
    {
        var offDays = AppDatabase.GetOffDays(_prefs);
        var students = _db.GetAllStudents();
        if (_reportCategoryFilter != "الكل")
            students = students.Where(s => s.Category == _reportCategoryFilter).ToList();

        var dates = _db.GetActiveDatesInRange(start, end, offDays, _prefs);
        var byDayRaw = _db.GetAttendanceInRangeGroupedByDate(start, end);
        var byDay = dates.ToDictionary(d => d, d => byDayRaw.TryGetValue(d, out var m) ? m : new Dictionary<string, AttendanceRecord>());

        int absenceMode = AppDatabase.GetAbsenceStartMode(_prefs);
        var firstDatesMap = absenceMode > 0 ? _db.GetAllStudentsFirstAttendanceDates() : new Dictionary<string, string>();

        int formatStyle = AppDatabase.GetRecitationFormatStyle(_prefs);
        int printMode = AppDatabase.GetRecitationPrintMode(_prefs);
        string customTemplate = AppDatabase.GetRecitationCustomTemplate(_prefs);

        var list = new List<StudentRangeStat>();

        foreach (var st in students)
        {
            firstDatesMap.TryGetValue(st.StudentKey, out var stFirstDate);
            string effStart = AppDatabase.ResolveStudentEffectiveStartDate(st, stFirstDate, absenceMode);

            var stDates = (!string.IsNullOrEmpty(effStart)
                ? dates.Where(d => string.CompareOrdinal(d, effStart) >= 0)
                : dates)
                .Where(d => !st.IsFrozenOnDate(d))
                .ToList();

            int p = 0, ex = 0;
            int curStreak = 0, maxStreak = 0;
            int curNoNew = 0, maxNoNew = 0;
            int needsRepeat = 0;
            string rawFirstTasmee = "";
            string rawLastTasmee = "";
            var studentDayRecords = new List<AttendanceRecord>();

            foreach (var d in stDates)
            {
                if (byDay[d].TryGetValue(st.StudentKey, out var rec))
                {
                    studentDayRecords.Add(rec);
                    if (rec.Status == "حاضر")
                    {
                        p++;
                        curStreak++;
                        if (curStreak > maxStreak) maxStreak = curStreak;

                        bool hasNewTas = rec.Fields.TryGetValue("التسميع", out var tasVal) &&
                                         !string.IsNullOrWhiteSpace(tasVal) &&
                                         tasVal != "لم يُحدد" &&
                                         AppDatabase.ComputeRecordVerses(rec) > 0;
                        if (hasNewTas)
                        {
                            string cleanTas = tasVal!.Trim();
                            if (string.IsNullOrEmpty(rawFirstTasmee))
                                rawFirstTasmee = cleanTas;
                            rawLastTasmee = cleanTas;
                            curNoNew = 0;
                        }
                        else
                        {
                            curNoNew++;
                            if (curNoNew > maxNoNew) maxNoNew = curNoNew;
                        }

                        if (rec.Fields.TryGetValue(AppDatabase.RatingFieldKey, out var rtg) && rtg == "يحتاج إعادة")
                            needsRepeat++;
                    }
                    else if (rec.Status == "مستأذن")
                    {
                        ex++;
                        curStreak = 0;
                    }
                    else
                    {
                        curStreak = 0;
                    }
                }
                else
                {
                    curStreak = 0;
                }
            }

            string firstBoundary = QuranParser.ExtractBoundaryRecitation(rawFirstTasmee, wantLast: false, formatStyle, printMode, customTemplate);
            string lastBoundary = QuranParser.ExtractBoundaryRecitation(rawLastTasmee, wantLast: true, formatStyle, printMode, customTemplate);

            int uniqueV = AppDatabase.ComputeUniqueVersesForRecords(studentDayRecords);
            int ab = Math.Max(0, stDates.Count - (p + ex));
            int rate = stDates.Count > 0 ? (int)Math.Round(p * 100.0 / stDates.Count) : 0;

            list.Add(new StudentRangeStat
            {
                St = st,
                StudentActiveDays = stDates.Count,
                EffectiveStartDate = effStart,
                Present = p,
                Excused = ex,
                Absent = ab,
                Rate = rate,
                Verses = uniqueV,
                LongestAttendanceStreak = maxStreak,
                ConsecutiveNoNewTasmeeDays = maxNoNew,
                NeedsRepeatCount = needsRepeat,
                StartRecitation = firstBoundary,
                EndRecitation = lastBoundary
            });
        }

        return (dates, list);
    }

    private string BuildWeekdayAnalyticsLine(
        List<string> dates,
        List<StudentRangeStat> summary,
        Dictionary<string, Dictionary<string, AttendanceRecord>>? preloadedByDay = null)
    {
        if (dates.Count < 3 || summary.Count == 0) return "";
        var byDay = preloadedByDay ?? _db.GetAttendanceInRangeGroupedByDate(dates[0], dates[^1]);
        var totalByDow = new Dictionary<int, int>();
        var presentByDow = new Dictionary<int, int>();
        var absentByDow = new Dictionary<int, int>();

        foreach (var d in dates)
        {
            if (!DateTime.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)) continue;
            int dow = (int)dt.DayOfWeek;
            if (!byDay.TryGetValue(d, out var dayMap)) dayMap = new Dictionary<string, AttendanceRecord>();
            foreach (var item in summary)
            {
                if (!string.IsNullOrEmpty(item.EffectiveStartDate) && string.CompareOrdinal(d, item.EffectiveStartDate) < 0) continue;
                if (item.St.IsFrozenOnDate(d)) continue;
                totalByDow[dow] = totalByDow.GetValueOrDefault(dow) + 1;
                if (dayMap.TryGetValue(item.St.StudentKey, out var rec) && rec.Status == "حاضر")
                    presentByDow[dow] = presentByDow.GetValueOrDefault(dow) + 1;
                else if (!dayMap.TryGetValue(item.St.StudentKey, out var rec2) || rec2.Status == "غائب")
                    absentByDow[dow] = absentByDow.GetValueOrDefault(dow) + 1;
            }
        }

        var validDows = totalByDow.Where(kv => kv.Value > 0).Select(kv => new
        {
            Dow = kv.Key,
            PresentPct = (int)Math.Round(presentByDow.GetValueOrDefault(kv.Key) * 100.0 / kv.Value),
            AbsentPct = (int)Math.Round(absentByDow.GetValueOrDefault(kv.Key) * 100.0 / kv.Value)
        }).ToList();

        if (validDows.Count < 2) return "";
        var best = validDows.OrderByDescending(x => x.PresentPct).First();
        var worst = validDows.OrderByDescending(x => x.AbsentPct).First();
        return $"📊 تحليل أيام الأسبوع: أعلى التزام ({ArabicHelper.GetArabicDayName(best.Dow)} {best.PresentPct}%) | أعلى غياب ({ArabicHelper.GetArabicDayName(worst.Dow)} {worst.AbsentPct}%)";
    }

    private void PreviewRangeReport()
    {
        var loading = ShowLoadingDialog("⏳ جاري حساب إحصائيات الفترة في الخلفية...");
        string sIso = _rangeStart, eIso = _rangeEnd;
        Task.Run(() =>
        {
            var (dates, summary) = ComputeRangeStats(sIso, eIso);
            var sb = new StringBuilder();
            sb.AppendLine($"📅 الفترة: {ArabicHelper.ToHijriFromIso(sIso)} إلى {ArabicHelper.ToHijriFromIso(eIso)}");
        sb.AppendLine($"📌 أيام الحلقة الفعلية (بعد استثناء الإجازات): {dates.Count} يوم" +
                      (_reportCategoryFilter != "الكل" ? $"  |  🏷️ المستوى: {_reportCategoryFilter}" : ""));
        sb.AppendLine();

        var top = summary.Where(x => x.Verses > 0).OrderByDescending(x => x.Verses).Take(5).ToList();
        if (top.Count > 0)
        {
            sb.AppendLine("🏆 الأكثر تسميعاً (الآيات الفريدة):");
            for (int i = 0; i < top.Count; i++)
                sb.AppendLine($"  {i + 1}. {top[i].St.Name} — {top[i].Verses} آية ({top[i].Rate}% حضور)");
            sb.AppendLine();
        }

        var consistent = summary.Where(x => x.LongestAttendanceStreak >= 3)
            .OrderByDescending(x => x.LongestAttendanceStreak)
            .ThenByDescending(x => x.Rate)
            .Take(5).ToList();
        if (consistent.Count > 0)
        {
            sb.AppendLine("🔥 المواظبون (أطول سلسلة حضور متواصل):");
            for (int i = 0; i < consistent.Count; i++)
                sb.AppendLine($"  {i + 1}. {consistent[i].St.Name} — {consistent[i].LongestAttendanceStreak} أيام متواصلة ({consistent[i].Rate}%)");
            sb.AppendLine();
        }

        string dowLine = BuildWeekdayAnalyticsLine(dates, summary);
        if (!string.IsNullOrEmpty(dowLine))
            sb.AppendLine(dowLine);

        var reviewOnly = summary.Where(x => x.ConsecutiveNoNewTasmeeDays >= 5).ToList();
        if (reviewOnly.Count > 0)
        {
            sb.AppendLine($"⚠️ تنبيه المتابعة (حضور 5 أيام متتالية دون حفظ جديد): {string.Join("، ", reviewOnly.Select(x => x.St.Name))}");
        }

        var needRepeat = summary.Where(x => x.NeedsRepeatCount >= 2).ToList();
        if (needRepeat.Count > 0)
        {
            sb.AppendLine($"🔁 يحتاج متابعة إتقان (تكرار تقييم «يحتاج إعادة»): {string.Join("، ", needRepeat.Select(x => $"{x.St.Name} ({x.NeedsRepeatCount})"))}");
        }
        sb.AppendLine();

            foreach (var item in summary)
            {
                sb.AppendLine($"• {item.St.Name} (أيامه: {item.StudentActiveDays}): حاضر {item.Present} | غائب بعذر {item.Excused} | غائب {item.Absent} ({item.Rate}%) | {item.Verses} آية");
                sb.AppendLine($"  ▶ بداية التسميع: {item.StartRecitation}  |  ⏹ نهاية التسميع: {item.EndRecitation}");
            }
            string finalText = sb.ToString();
            RunOnUiThread(() =>
            {
                try { loading.Dismiss(); } catch { }
                _tvRangePreview.Text = finalText;
            });
        });
    }

    private void ExportRangeReport(string start, string end, bool doText, bool doExcel, bool doPdf)
    {
        if (!doText && !doExcel && !doPdf)
        {
            ShowToast("فعّل صيغة تصدير واحدة على الأقل");
            return;
        }

        var loading = ShowLoadingDialog("⏳ جاري إعداد وتصدير تقرير الفترة في الخلفية...");
        Task.Run(() =>
        {
            var (dates, summary) = ComputeRangeStats(start, end);
        var (fields, headerFixed) = ResolveExportPrintableFields();
        string hStart = ArabicHelper.ToHijriFromIso(start);
        string hEnd = ArabicHelper.ToHijriFromIso(end);
        string fixedBanner = headerFixed.Count > 0
            ? string.Join("  |  ", headerFixed.Select(h => $"{h.Key}: {h.Value}"))
            : "";

        var excelSumHeaders = new List<string>
        {
            "اسم الطالب", "رقم الهاتف", "أيام الحلقة", "حاضر", "غائب بعذر", "غائب",
            "نسبة الحضور", "الآيات الفريدة", "أطول سلسلة حضور", "بداية التسميع", "نهاية التسميع", "آخر تسميع"
        };
        var excelSumRows = summary.Select(x => new List<string>
        {
            x.St.Name, x.St.Phone, x.StudentActiveDays.ToString(),
            x.Present.ToString(), x.Excused.ToString(), x.Absent.ToString(), $"{x.Rate}%", x.Verses.ToString(),
            x.LongestAttendanceStreak.ToString(),
            x.StartRecitation, x.EndRecitation,
            QuranParser.FormatLastProgress(x.St.LastSurahIndex, x.St.LastVerse)
        }).ToList();

        var pdfSumHeaders = new List<string>
        {
            "اسم الطالب", "أيام الحلقة", "حاضر", "غائب بعذر", "غائب",
            "نسبة الحضور", "الآيات الفريدة", "بداية التسميع", "نهاية التسميع"
        };
        var pdfSumRows = summary.Select(x => new List<string>
        {
            x.St.Name, x.StudentActiveDays.ToString(),
            x.Present.ToString(), x.Excused.ToString(), x.Absent.ToString(), $"{x.Rate}%", x.Verses.ToString(),
            x.StartRecitation, x.EndRecitation
        }).ToList();

            byte[]? excelOutBytes = null;
            if (doExcel)
            {
            bool includeTimeDet = AppDatabase.ShouldPrintTimeColumnInExports(_prefs);
            var detHeaders = new List<string> { "التاريخ الميلادي", "التاريخ الهجري", "اسم الطالب", "رقم الهاتف", "الحالة" };
            if (includeTimeDet) detHeaders.Add("الوقت");
            detHeaders.AddRange(fields);
            var detRows = new List<List<string>>();

            var expByDay = _db.GetAttendanceInRangeGroupedByDate(start, end);
            foreach (var d in dates)
            {
                string hd = ArabicHelper.ToHijriFromIso(d);
                if (!expByDay.TryGetValue(d, out var dayMap)) dayMap = new Dictionary<string, AttendanceRecord>();
                foreach (var x in summary)
                {
                    if (dayMap.TryGetValue(x.St.StudentKey, out var rec))
                    {
                        var r = new List<string> { d, hd, x.St.Name, x.St.Phone, DisplayStatusLabel(rec.Status) };
                        if (includeTimeDet) r.Add(rec.RecordTime);
                        foreach (var f in fields) r.Add(FormatCellForExport(f, rec.Status, rec.Fields));
                        detRows.Add(r);
                    }
                    else
                    {
                        bool beforeStudentStart = !string.IsNullOrEmpty(x.EffectiveStartDate) &&
                                                  string.CompareOrdinal(d, x.EffectiveStartDate) < 0;
                        string absentCell = x.St.IsFrozenOnDate(d) ? "مجمد" : (beforeStudentStart ? "-" : "غائب");
                        var r = new List<string> { d, hd, x.St.Name, x.St.Phone, absentCell };
                        if (includeTimeDet) r.Add("");
                        foreach (var _ in fields) r.Add("");
                        detRows.Add(r);
                    }
                }
            }

            var sheets = new List<ExcelXlsxExporter.SheetData>
            {
                new() { Name = "ملخص الإحصائيات", Headers = excelSumHeaders, Rows = excelSumRows },
                new() { Name = "السجل التفصيلي", Headers = detHeaders, Rows = detRows }
            };

                excelOutBytes = ExcelXlsxExporter.BuildWorkbook(sheets);
            }

            byte[]? pdfOutBytes = null;
            if (doPdf)
            {
                pdfOutBytes = PdfTableExporter.BuildTablePdf(
                    "التقرير الإحصائي الشامل للحلقة",
                    $"من: {hStart} ({start})  إلى: {hEnd} ({end})  |  إجمالي أيام الحلقة: {dates.Count}",
                    pdfSumHeaders, pdfSumRows, fixedBanner);
            }

            string? textOut = null;
            if (doText)
            {
                var sb = new StringBuilder();
                sb.AppendLine("📈 *التقرير الإحصائي الشامل للحلقة*");
                sb.AppendLine($"📅 من: *{hStart}* إلى *{hEnd}*");
                sb.AppendLine($"📌 أيام الحلقة الفعلية: *{dates.Count}* يوم");
                foreach (var hf in headerFixed)
                    sb.AppendLine($"🏷️ {hf.Key}: *{hf.Value}*");
                sb.AppendLine("•┈┈┈┈• 🔏 ♾️ 🔏 •┈┈┈┈•\n");

                var top = summary.Where(x => x.Verses > 0).OrderByDescending(x => x.Verses).Take(5).ToList();
                if (top.Count > 0)
                {
                    sb.AppendLine("🏆 *الأكثر تسميعاً (الآيات الفريدة):*");
                    for (int k = 0; k < top.Count; k++)
                        sb.AppendLine($"  {k + 1}. *{top[k].St.Name}* — {top[k].Verses} آية");
                    sb.AppendLine();
                }

                var consistent = summary.Where(x => x.LongestAttendanceStreak >= 3)
                    .OrderByDescending(x => x.LongestAttendanceStreak)
                    .Take(3).ToList();
                if (consistent.Count > 0)
                {
                    sb.AppendLine("🔥 *المواظبون (أطول سلسلة حضور متواصل):*");
                    for (int k = 0; k < consistent.Count; k++)
                        sb.AppendLine($"  {k + 1}. *{consistent[k].St.Name}* — {consistent[k].LongestAttendanceStreak} أيام متواصلة");
                    sb.AppendLine();
                }

                string dowLine = BuildWeekdayAnalyticsLine(dates, summary);
                if (!string.IsNullOrEmpty(dowLine))
                    sb.AppendLine(dowLine + "\n");

                int i = 0;
                foreach (var x in summary)
                {
                    i++;
                    string daysNote = x.StudentActiveDays != dates.Count ? $" (أيامه: {x.StudentActiveDays})" : "";
                    sb.AppendLine($"{i}. *{x.St.Name}*{daysNote}");
                    sb.AppendLine($"   ✅ حاضر: {x.Present} | 🟡 غائب بعذر: {x.Excused} | ❌ غائب: {x.Absent} ({x.Rate}%) | 📖 {x.Verses} آية");
                    sb.AppendLine($"   ▶ بداية التسميع: {x.StartRecitation}");
                    sb.AppendLine($"   ⏹ نهاية التسميع: {x.EndRecitation}");
                    if (i < summary.Count)
                        sb.AppendLine("──────────");
                }
                textOut = sb.ToString();
            }

            RunOnUiThread(() =>
            {
                try { loading.Dismiss(); } catch { }
                if (excelOutBytes != null)
                {
                    FileExportHelper.ExportWithMode(this, _prefs, $"Halaqa_Monthly_{start}_to_{end}.xlsx",
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        excelOutBytes, FileExportHelper.FolderReports, "مشاركة التقرير الشهري",
                        forceSave: false, autoShare: (!doText && !doPdf), isDark: IsDark);
                }
                if (pdfOutBytes != null)
                {
                    FileExportHelper.ExportWithMode(this, _prefs, $"Halaqa_Monthly_{start}_to_{end}.pdf",
                        "application/pdf",
                        pdfOutBytes, FileExportHelper.FolderReports, "مشاركة التقرير الشهري PDF",
                        forceSave: false, autoShare: !doText, isDark: IsDark);
                }
                if (!string.IsNullOrEmpty(textOut))
                {
                    var sendIntent = new Intent(Intent.ActionSend);
                    sendIntent.SetType("text/plain");
                    sendIntent.PutExtra(Intent.ExtraText, textOut);
                    StartActivity(Intent.CreateChooser(sendIntent, "إرسال التقرير الشهري"));
                }
            });
        });
    }

    // ============================================================
    // التبويب 4: الإعدادات (نظيفة ومرتّبة + الخيارات المطوّرة الشاملة)
    // ============================================================
    private ScrollView BuildSettingsTab()
    {
        var scroll = new ScrollView(this);
        var container = MakePageLayout();

        var quickCard = MakeCard();
        quickCard.AddView(MakeCardTitle("🎛️ التحكم السريع"));

        (LinearLayout Tile, TextView StateView) MakeQuickTile(string title, Action onClick)
        {
            var tile = new LinearLayout(this) { Orientation = Orientation.Vertical };
            tile.SetPadding(Dp(10), Dp(10), Dp(10), Dp(10));
            var tvT = new TextView(this) { Text = title, TextSize = 13 };
            tvT.SetTextColor(Color.ParseColor(ColText));
            tvT.SetTypeface(null, TypefaceStyle.Bold);
            var tvS = new TextView(this) { Text = "", TextSize = 11 };
            tvS.SetTextColor(Color.ParseColor(ColTextSub));
            tvS.SetPadding(0, Dp(3), 0, 0);
            tile.AddView(tvT);
            tile.AddView(tvS);
            tile.Click += (s, e) => onClick();
            return (tile, tvS);
        }

        var qcRow1 = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        (_qcTileDark, _qcDarkState) = MakeQuickTile("🌙 الوضع الداكن", () =>
        {
            _prefs.Edit()?.PutBoolean("DarkMode", !IsDark)?.Apply();
            Recreate();
        });
        (_qcTilePrivacy, _qcPrivState) = MakeQuickTile("🔒 الخصوصية", TogglePrivacyModeQuick);
        _qcTileDark.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };
        _qcTilePrivacy.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };
        qcRow1.AddView(_qcTileDark);
        qcRow1.AddView(_qcTilePrivacy);
        quickCard.AddView(qcRow1);

        var qcRow2 = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        qcRow2.SetPadding(0, Dp(8), 0, 0);
        (_qcTileEdit, _qcEditState) = MakeQuickTile("✏️ التعديل والحذف", ToggleEditModeQuick);
        (_qcTileReminder, _qcRemState) = MakeQuickTile("🔔 التذكير اليومي", ToggleReminderQuick);
        _qcTileEdit.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };
        _qcTileReminder.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };
        qcRow2.AddView(_qcTileEdit);
        qcRow2.AddView(_qcTileReminder);
        quickCard.AddView(qcRow2);

        int remH = Math.Clamp(_prefs.GetInt("DailyReminderHour", 21), 0, 23);
        int remM = Math.Clamp(_prefs.GetInt("DailyReminderMinute", 30), 0, 59);
        _btnReminderTime = MakeSmallBtn($"⏰ وقت التذكير اليومي: {remH:D2}:{remM:D2} (اضغط للتغيير)", ColTabActiveBg, ColTabActiveTxt);
        _btnReminderTime.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(8) };
        _btnReminderTime.Click += (s, e) => OpenDailyReminderTimeDialog();
        quickCard.AddView(_btnReminderTime);

        UpdateQuickControlsUi();
        container.AddView(quickCard);

        var advCard = MakeCard();
        advCard.AddView(MakeCardTitle("⚙️ خيارات متقدمة"));
        var tvAdvSub = new TextView(this)
        {
            Text = "أقسام البطاقة، التقويم الهجري والغياب، صيغة التسميع، قوالب البطاقات والشهادات والشعار والتوقيع، قفل PIN ووضع التصدير، والمدقق الإملائي.",
            TextSize = 12
        };
        tvAdvSub.SetTextColor(Color.ParseColor(ColTextSub));
        var btnAdvanced = MakeActionBtn("📂 فتح فئات الخيارات المتقدمة (7 فئات)", "#37474F");
        btnAdvanced.Click += (s, e) => OpenAdvancedOptionsDialog();
        advCard.AddView(tvAdvSub);
        advCard.AddView(btnAdvanced);
        container.AddView(advCard);

        var (waCard, waBody) = BuildCollapsibleSection("🔔 الواتساب وصندوق المراجعة", "إعدادات الإشعارات، البطارية، المجموعة، وصندوق المراجعة", false, out _tvWaAccSub);
        _tvPermStatus = new TextView(this) { TextSize = 13 };
        _tvPermStatus.SetPadding(0, Dp(4), 0, Dp(8));
        waBody.AddView(_tvPermStatus);

        var btnPerm = MakeActionBtn("فتح إعدادات صلاحية الإشعارات", "#1B5E20");
        btnPerm.Click += (s, e) => StartActivity(new Intent("android.settings.ACTION_NOTIFICATION_LISTENER_SETTINGS"));
        waBody.AddView(btnPerm);

        var btnBattery = MakeActionBtn("🔋 استثناء التطبيق من توفير البطارية", "#EF6C00");
        btnBattery.Click += (s, e) => OpenBatteryOptimizationSettings();
        waBody.AddView(btnBattery);

        _btnReviewIgnored = MakeActionBtn("📥 صندوق المراجعة والرسائل غير المصنّفة", "#6A1B9A");
        _btnReviewIgnored.Click += (s, e) => OpenIgnoredMessagesDialog();
        waBody.AddView(_btnReviewIgnored);

        var edtGroup = MakeEditText("اسم مجموعة الواتساب", _prefs.GetString("TargetGroup", "") ?? "");
        var btnSaveGroup = MakeActionBtn("حفظ اسم المجموعة", "#388E3C");
        btnSaveGroup.Click += (s, e) =>
        {
            _prefs.Edit()?.PutString("TargetGroup", edtGroup.Text?.Trim() ?? "")?.Apply();
            UpdatePermissionBadge();
            ShowToast("تم الحفظ");
        };
        waBody.AddView(edtGroup);
        waBody.AddView(btnSaveGroup);
        container.AddView(waCard);

        var (offDaysCard, offDaysBody) = BuildCollapsibleSection("📅 الإجازات (تُستثنى من الغياب والتقارير)", "اضغط لفتح إعدادات الإجازات الأسبوعية والمؤقتة", false, out _tvVacAccSub);

        var tvPeriodTitle = new TextView(this) { Text = "تحديد فترة إجازة (من تاريخ إلى تاريخ):", TextSize = 13 };
        tvPeriodTitle.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvPeriodTitle.SetTypeface(null, TypefaceStyle.Bold);
        offDaysBody.AddView(tvPeriodTitle);

        var (curVStart, curVEnd) = AppDatabase.GetVacationRange(_prefs);
        string initStart = string.IsNullOrEmpty(curVStart) ? DateTime.Now.ToString("yyyy-MM-dd") : curVStart;
        string initEnd = string.IsNullOrEmpty(curVEnd) ? DateTime.Now.ToString("yyyy-MM-dd") : curVEnd;

        _btnVacStart = MakeSmallBtn(
            string.IsNullOrEmpty(curVStart) ? "بداية الإجازة: غير محدد" : $"بداية الإجازة: {curVStart} ({ArabicHelper.ToHijriFromIso(curVStart)})",
            ColTabActiveBg, ColTabActiveTxt);
        _btnVacStart.Click += (s, e) =>
        {
            var (vs, ve) = AppDatabase.GetVacationRange(_prefs);
            ShowDatePicker(string.IsNullOrEmpty(vs) ? initStart : vs, d =>
            {
                string endVal = string.IsNullOrEmpty(ve) ? d : ve;
                _prefs.Edit()?.PutString("VacationStart", d)?.PutString("VacationEnd", endVal)?.Apply();
                UpdateVacationStatusLabel();
            });
        };

        _btnVacEnd = MakeSmallBtn(
            string.IsNullOrEmpty(curVEnd) ? "نهاية الإجازة: غير محدد" : $"نهاية الإجازة: {curVEnd} ({ArabicHelper.ToHijriFromIso(curVEnd)})",
            ColTabActiveBg, ColTabActiveTxt);
        _btnVacEnd.Click += (s, e) =>
        {
            var (vs, ve) = AppDatabase.GetVacationRange(_prefs);
            ShowDatePicker(string.IsNullOrEmpty(ve) ? initEnd : ve, d =>
            {
                string startVal = string.IsNullOrEmpty(vs) ? d : vs;
                _prefs.Edit()?.PutString("VacationStart", startVal)?.PutString("VacationEnd", d)?.Apply();
                UpdateVacationStatusLabel();
            });
        };

        var btnClearVac = MakeSmallBtn("✖ إلغاء فترة الإجازة", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");
        btnClearVac.Click += (s, e) =>
        {
            _prefs.Edit()?.Remove("VacationStart")?.Remove("VacationEnd")?.Apply();
            UpdateVacationStatusLabel();
            ShowToast("تم إلغاء فترة الإجازة");
        };

        _tvVacStatus = new TextView(this) { TextSize = 12 };
        _tvVacStatus.SetPadding(0, Dp(4), 0, Dp(8));
        _tvVacStatus.SetTextColor(Color.ParseColor(ColTextSub));

        offDaysBody.AddView(_btnVacStart);
        offDaysBody.AddView(_btnVacEnd);
        offDaysBody.AddView(btnClearVac);
        offDaysBody.AddView(_tvVacStatus);
        UpdateVacationStatusLabel();

        var tvWeeklyTitle = new TextView(this) { Text = "أيام الإجازة الأسبوعية الثابتة (تسري من تاريخ تفعيلها):", TextSize = 13 };
        tvWeeklyTitle.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvWeeklyTitle.SetTypeface(null, TypefaceStyle.Bold);
        tvWeeklyTitle.SetPadding(0, Dp(4), 0, Dp(6));
        offDaysBody.AddView(tvWeeklyTitle);

        _weeklyDaysContainer = new LinearLayout(this) { Orientation = Orientation.Vertical };
        offDaysBody.AddView(_weeklyDaysContainer);
        RenderWeeklyHolidaysList();
        container.AddView(offDaysCard);

        var (backupCard, backupBody) = BuildCollapsibleSection("💾 النسخ الاحتياطي والأرشفة وإدارة السجلات", "تحفظ النسخ مباشرة في HalaqaReports/Backups", false, out _tvBackupAccSub);

        _tvBackupStatus = new TextView(this) { TextSize = 12 };
        _tvBackupStatus.SetPadding(0, 0, 0, Dp(6));
        backupBody.AddView(_tvBackupStatus);
        UpdateBackupBadge();

        var btnFullZip = MakeActionBtn("📦 نسخة احتياطية شاملة (.zip: بيانات + إعدادات)", "#4527A0");
        btnFullZip.Click += (s, e) =>
        {
            byte[] zipBytes = _db.ExportFullBackupZipBytes(_prefs);
            string fileName = $"Halaqa_FullBackup_{DateTime.Now:yyyy-MM-dd}.zip";
            FileExportHelper.ExportWithMode(this, _prefs, fileName, "application/zip", zipBytes, FileExportHelper.FolderBackups, "مشاركة النسخة الاحتياطية الشاملة", forceSave: true, autoShare: true, isDark: IsDark);
            AppDatabase.RecordBackupNow(_prefs);
            UpdateBackupBadge();
        };

        var btnBackupDb = MakeActionBtn("📤 حفظ قاعدة البيانات (.db)", "#1565C0");
        btnBackupDb.Click += (s, e) =>
        {
            byte[] dbBytes = _db.ExportRawDatabaseBytes();
            string fileName = $"Halaqa_Backup_{DateTime.Now:yyyy-MM-dd}.db";
            FileExportHelper.ExportWithMode(this, _prefs, fileName, "application/octet-stream", dbBytes, FileExportHelper.FolderBackups, "مشاركة النسخة الاحتياطية", forceSave: true, autoShare: true, isDark: IsDark);
            AppDatabase.RecordBackupNow(_prefs);
            UpdateBackupBadge();
        };

        var btnRestoreDb = MakeActionBtn("📥 استعادة نسخة احتياطية (.zip / .db)", "#2E7D32");
        btnRestoreDb.Click += (s, e) => LaunchFileImportPicker();

        var btnMergeDb = MakeActionBtn("🔀 دمج قاعدة بيانات خارجية (.db)", "#0F766E");
        btnMergeDb.Click += (s, e) =>
        {
            _suppressPinOnNextResume = true;
            var intent = new Intent(Intent.ActionGetContent);
            intent.SetType("*/*");
            intent.AddCategory(Intent.CategoryOpenable);
            StartActivityForResult(Intent.CreateChooser(intent, "اختر ملف قاعدة البيانات (.db)"), RequestPickMergeDb);
        };

        var btnArchive = MakeActionBtn("🗂️ أرشفة الفترات السابقة (للسرعة مع كثرة السجلات)", "#9E7628");
        btnArchive.Click += (s, e) => OpenArchiveOldRecordsDialog();

        var btnCleanTemp = MakeActionBtn("🧹 تنظيف الملفات المؤقتة والكاش", "#546E7A");
        btnCleanTemp.Click += (s, e) =>
        {
            var (cnt, sizeBytes) = FileExportHelper.GetTemporaryFilesSummary(this);
            if (cnt == 0)
            {
                ShowToast("✅ لا توجد ملفات مؤقتة تحتاج للتنظيف حالياً");
                return;
            }
            string sizeLabel = FileExportHelper.FormatByteSize(sizeBytes);
            ConfirmCriticalAction(
                "🧹 تنظيف الملفات المؤقتة",
                $"تم العثور على {cnt} ملف مؤقت بحجم إجمالي ({sizeLabel}).\n\nسيتم حذف الملفات المؤقتة وذاكرة الكاش فقط لتسريع التطبيق دون المساس بقاعدة البيانات أو السجلات أو الإعدادات.\n\nهل تريد المتابعة؟",
                "نعم، نظّف الآن",
                () =>
                {
                    var (delCnt, freedBytes) = FileExportHelper.CleanTemporaryFiles(this);
                    ShowToast($"🧹 تم تنظيف {delCnt} ملف مؤقت وتفريغ {FileExportHelper.FormatByteSize(freedBytes)}", ToastLength.Long);
                });
        };

        _btnTrashBin = MakeActionBtn("🗑️ سلة المحذوفات", "#B71C1C");
        _btnTrashBin.Visibility = ViewStates.Gone;
        _btnTrashBin.Click += (s, e) => OpenTrashBinDialog();

        backupBody.AddView(btnFullZip);
        backupBody.AddView(btnBackupDb);
        backupBody.AddView(btnRestoreDb);
        backupBody.AddView(btnMergeDb);
        backupBody.AddView(btnArchive);
        backupBody.AddView(btnCleanTemp);
        backupBody.AddView(_btnTrashBin);
        UpdateTrashBinButton();
        container.AddView(backupCard);

        var (testCard, testBody) = BuildCollapsibleSection("🧪 مختبر البطاقات", "تجربة تحليل وتسجيل بطاقة حضور أو استئذان يدوياً", false, out _);
        var edtTestSender = MakeEditText("المرسل (اختياري)");
        var edtTestMsg = MakeEditText("نص البطاقة", "", InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edtTestMsg, 5, 10);

        var testBtnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        testBtnRow.SetPadding(0, Dp(8), 0, 0);

        var btnRunTest = MakeActionBtn("تحليل وتسجيل الآن", "#4527A0");
        btnRunTest.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.7f) { LeftMargin = Dp(4) };

        var btnClearTest = MakeActionBtn("🗑️ تفريغ", "#C62828");
        btnClearTest.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 0.8f) { RightMargin = Dp(4) };

        _tvTestResult = new TextView(this) { TextSize = 13 };
        _tvTestResult.SetPadding(0, Dp(8), 0, 0);
        _tvTestResult.SetTextColor(Color.ParseColor(ColText));
        _tvTestResult.SetTextIsSelectable(true);

        btnClearTest.Click += (s, e) =>
        {
            edtTestSender.Text = "";
            edtTestMsg.Text = "";
            _tvTestResult.Text = "";
            ShowToast("تم تفريغ الحقول");
        };

        btnRunTest.Click += (s, e) =>
        {
            string inputText = edtTestMsg.Text ?? "";
            string inputSender = edtTestSender.Text ?? "";
            var multi = CardParser.SplitMultipleMessages(inputText);

            if (multi.Count > 1)
            {
                var sbMulti = new StringBuilder();
                int saved = 0;
                foreach (var card in multi)
                {
                    string useSender = string.IsNullOrWhiteSpace(card.Sender) ? inputSender : card.Sender;
                    var r = _db.ProcessAndRecordCard(this, useSender, card.CardText, card.Timestamp);
                    if (!string.IsNullOrEmpty(r.Status))
                    {
                        saved++;
                        string warnTag = r.ProcessedFields.TryGetValue(AppDatabase.WarningFieldKey, out var w) && !string.IsNullOrWhiteSpace(w)
                            ? $"\n  ⚠️ {w}" : "";
                        sbMulti.AppendLine($"• {r.StudentName} ({DisplayStatusLabel(r.Status)}) - {r.HijriDate}{warnTag}");
                    }
                }
                int qCnt = _db.GetIgnoredMessagesCount();
                string qNote = qCnt > 0 ? $"\n📥 راجع صندوق المراجعة ({qCnt} رسالة محوّلة)." : "";
                _tvTestResult.Text = saved > 0
                    ? $"✅ تم تحليل وتسجيل {saved} بطاقات بنجاح:\n{sbMulti}{qNote}"
                    : (qCnt > 0 ? $"📥 تم تحويل البطاقة إلى صندوق المراجعة ({qCnt})." : "⚠️ لم يتم التعرف على النص كبطاقة حضور أو استئذان.");
                UpdateIgnoredBadges();
                return;
            }

            var res = _db.ProcessAndRecordCard(this, inputSender, inputText);
            UpdateIgnoredBadges();
            if (string.IsNullOrEmpty(res.Status))
            {
                int qCnt = _db.GetIgnoredMessagesCount();
                _tvTestResult.Text = qCnt > 0
                    ? $"📥 تم تحويل البطاقة إلى صندوق المراجعة (الإجمالي: {qCnt})."
                    : "⚠️ لم يتم التعرف على النص كبطاقة حضور أو استئذان.";
                return;
            }
            var sb = new StringBuilder();
            sb.AppendLine("✅ تم التحليل والتسجيل بنجاح!");
            sb.AppendLine($"• الطالب: {res.StudentName} ({DisplayStatusLabel(res.Status)})");
            sb.AppendLine($"• التاريخ: {res.HijriDate} ({res.DateIso})");
            if (res.ProcessedFields.TryGetValue(AppDatabase.WarningFieldKey, out var singleWarn) && !string.IsNullOrWhiteSpace(singleWarn))
                sb.AppendLine($"⚠️ {singleWarn}");

            foreach (var kv in res.ProcessedFields)
            {
                if (kv.Key == AppDatabase.WarningFieldKey || kv.Key == AppDatabase.AutoReplyWarningFieldKey || string.IsNullOrWhiteSpace(kv.Value)) continue;
                sb.AppendLine($"▫ {kv.Key}: {kv.Value}");
            }
            _tvTestResult.Text = sb.ToString();
        };

        testBtnRow.AddView(btnRunTest);
        testBtnRow.AddView(btnClearTest);

        testBody.AddView(edtTestSender);
        testBody.AddView(edtTestMsg);
        testBody.AddView(testBtnRow);
        testBody.AddView(_tvTestResult);
        container.AddView(testCard);

        var tvDev = new TextView(this)
        {
            Text = "للتواصل والاستفسار عبر البريد التالي:\nyaseerahmeedyosr314@gmail.com",
            TextSize = 12,
            Gravity = GravityFlags.Center
        };
        tvDev.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvDev.SetTextIsSelectable(true);
        tvDev.SetPadding(Dp(8), Dp(10), Dp(8), Dp(14));
        tvDev.Click += (s, e) =>
        {
            CopyTextToClipboard("ContactEmail", "yaseerahmeedyosr314@gmail.com");
            ShowToast("📋 تم نسخ البريد الإلكتروني");
        };
        container.AddView(tvDev);

        scroll.AddView(container);
        return scroll;
    }

    private void UpdateBackupBadge()
    {
        if (_tvBackupStatus == null) return;
        var (label, isOverdue) = AppDatabase.GetLastBackupInfo(_prefs);
        _tvBackupStatus.Text = label;
        _tvBackupStatus.SetTextColor(Color.ParseColor(isOverdue
            ? (IsDark ? "#FFAB91" : "#BF360C")
            : (IsDark ? "#81C784" : "#2E7D32")));
        if (_tvBackupAccSub != null)
            _tvBackupAccSub.Text = label;
    }

    private LinearLayout MakeSubSectionBox(string title)
    {
        var sec = new LinearLayout(this) { Orientation = Orientation.Vertical };
        sec.SetPadding(Dp(12), Dp(10), Dp(12), Dp(12));
        var bg = new GradientDrawable();
        bg.SetCornerRadius(Dp(10));
        bg.SetColor(Color.ParseColor(IsDark ? "#1E2230" : "#F8FAFC"));
        bg.SetStroke(1, Color.ParseColor(ColCardBorder));
        sec.Background = bg;
        sec.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(10) };
        sec.AddView(MakeCardTitle(title));
        return sec;
    }

    private void OpenSelectPrintableFieldsDialog()
    {
        var allFields = _db.GetDynamicFields().Where(f => f != "الاسم" && f != "التاريخ" && f != "اليوم").ToList();
        if (allFields.Count == 0)
        {
            ShowToast("لا توجد أقسام متاحة");
            return;
        }

        var printable = AppDatabase.GetPrintableFields(_prefs, allFields);
        var checkedArr = allFields.Select(f => printable.Contains(f)).ToArray();

        NewDialog()
            .SetTitle("🖨️ الأقسام التي تُطبع في التقارير")
            .SetMultiChoiceItems(allFields.ToArray(), checkedArr, (s, args) =>
            {
                checkedArr[args.Which] = args.IsChecked;
            })
            .SetPositiveButton("حفظ الاختيار", (s, e) =>
            {
                var chosen = new List<string>();
                for (int i = 0; i < allFields.Count; i++)
                    if (checkedArr[i]) chosen.Add(allFields[i]);
                AppDatabase.SetPrintableFields(_prefs, chosen);
                ShowToast($"✅ سيتم طباعة {chosen.Count} قسم في التقارير");
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void OpenManageStudentAddedDatesDialog()
    {
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(14), Dp(10), Dp(14), Dp(10));

        var tvHint = new TextView(this)
        {
            Text = "اضغط على أي طالب لتعديل تاريخ إضافته (يُستخدم عند اختيار احتساب الغياب «من تاريخ إضافة الطالب»):",
            TextSize = 12
        };
        tvHint.SetTextColor(Color.ParseColor(ColTextSub));
        root.AddView(tvHint);

        var bulkRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        bulkRow.SetPadding(0, Dp(6), 0, Dp(4));

        var btnSetAll = MakeSmallBtn("📌 توحيد للجميع", "#1565C0", "#FFFFFF");
        btnSetAll.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };

        var btnSetEmpty = MakeSmallBtn("📌 للفارغين فقط", "#00695C", "#FFFFFF");
        btnSetEmpty.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };

        bulkRow.AddView(btnSetAll);
        bulkRow.AddView(btnSetEmpty);
        root.AddView(bulkRow);

        var edtSearch = MakeEditText("🔍 بحث عن طالب...");
        root.AddView(edtSearch);

        var listScroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(340))
        };
        var listHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        listHost.SetPadding(0, Dp(6), 0, Dp(12));
        listScroll.AddView(listHost);
        root.AddView(listScroll);

        void RenderList()
        {
            listHost.RemoveAllViews();
            var students = _db.GetAllStudents();
            string qNorm = AppDatabase.NormalizePersonName(edtSearch.Text);
            var shown = string.IsNullOrEmpty(qNorm)
                ? students
                : students.Where(s => AppDatabase.NormalizePersonName(s.Name).Contains(qNorm)).ToList();

            foreach (var st in shown)
            {
                var captured = st;
                var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                row.SetGravity(GravityFlags.CenterVertical);
                row.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
                var rBg = new GradientDrawable();
                rBg.SetCornerRadius(Dp(8));
                rBg.SetColor(Color.ParseColor(ColStudentItemBg));
                rBg.SetStroke(1, Color.ParseColor(ColStudentItemBorder));
                row.Background = rBg;
                row.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) };

                string dateLabel = string.IsNullOrWhiteSpace(st.AddedDate) ? "غير محدد" : st.AddedDate;
                var tvName = new TextView(this)
                {
                    Text = $"👤 {st.Name}\n📅 {dateLabel}",
                    TextSize = 13,
                    LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                };
                tvName.SetTextColor(Color.ParseColor(ColText));
                row.AddView(tvName);

                var btnPick = MakeSmallBtn("تغيير", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
                btnPick.Click += (s, e) =>
                {
                    string initIso = string.IsNullOrWhiteSpace(captured.AddedDate) ? DateTime.Now.ToString("yyyy-MM-dd") : captured.AddedDate;
                    ShowDatePicker(initIso, d =>
                    {
                        _db.UpdateStudentAddedDate(captured.Id, d);
                        RenderList();
                    });
                };
                row.AddView(btnPick);

                if (!string.IsNullOrWhiteSpace(st.AddedDate))
                {
                    var btnClr = MakeSmallBtn("✖", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");
                    btnClr.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { RightMargin = Dp(4) };
                    btnClr.Click += (s, e) =>
                    {
                        _db.UpdateStudentAddedDate(captured.Id, "");
                        RenderList();
                    };
                    row.AddView(btnClr);
                }

                listHost.AddView(row);
            }
        }

        btnSetAll.Click += (s, e) => ShowDatePicker(DateTime.Now.ToString("yyyy-MM-dd"), d =>
        {
            int n = _db.SetAddedDateForAllStudents(d, onlyEmpty: false);
            RenderList();
            ShowToast($"✅ تم توحيد تاريخ الإضافة ({d}) لـ {n} طالب");
        });

        btnSetEmpty.Click += (s, e) => ShowDatePicker(DateTime.Now.ToString("yyyy-MM-dd"), d =>
        {
            int n = _db.SetAddedDateForAllStudents(d, onlyEmpty: true);
            RenderList();
            ShowToast($"✅ تم تعيين التاريخ ({d}) لـ {n} طالب بدون تاريخ");
        });

        edtSearch.TextChanged += (s, e) => RenderList();
        RenderList();

        NewDialog()
            .SetTitle("🗓️ تعديل تواريخ إضافة الطلاب")
            .SetView(root)
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Show();
    }

    private void OpenBatteryOptimizationSettings()
    {
        try
        {
            var intent = new Intent(Settings.ActionIgnoreBatteryOptimizationSettings);
            StartActivity(intent);
            ShowToast("ابحث عن (محضر الحلقة) واختر: عدم التحسين / بدون قيود", ToastLength.Long);
        }
        catch
        {
            try
            {
                var fallback = new Intent(Settings.ActionApplicationDetailsSettings);
                fallback.SetData(Android.Net.Uri.Parse("package:" + PackageName));
                StartActivity(fallback);
            }
            catch { }
        }
    }

    private void UpdateIgnoredBadges()
    {
        int cnt = _db.GetIgnoredMessagesCount();

        if (_btnIgnoredShortcut != null)
        {
            if (cnt > 0)
            {
                _btnIgnoredShortcut.Visibility = ViewStates.Visible;
                _btnIgnoredShortcut.Text = $"📥 صندوق المراجعة ({cnt})";
            }
            else
            {
                _btnIgnoredShortcut.Visibility = ViewStates.Gone;
            }
        }

        if (_btnReviewIgnored != null)
            _btnReviewIgnored.Text = cnt > 0 ? $"📥 صندوق المراجعة والرسائل غير المصنّفة ({cnt})" : "📥 صندوق المراجعة والرسائل غير المصنّفة (فارغ)";

        if (_tabButtons[3] != null)
            _tabButtons[3].Text = cnt > 0 ? $"⚙️ ({cnt})\nالإعدادات" : "⚙️\nالإعدادات";
    }

    private void OpenIgnoredMessagesDialog()
    {
        var items = _db.GetIgnoredMessages();
        if (items.Count == 0)
        {
            ShowToast("صندوق المراجعة فارغ");
            return;
        }

        var scroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(420))
        };
        var listContainer = new LinearLayout(this) { Orientation = Orientation.Vertical };
        listContainer.SetPadding(Dp(12), Dp(10), Dp(12), Dp(14));

        AlertDialog? dialog = null;

        for (int i = 0; i < items.Count; i++)
        {
            var msg = items[i];
            string snippet = msg.MessageText.Replace("\n", " ");
            if (snippet.Length > 55) snippet = snippet.Substring(0, 55) + "...";

            var itemBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
            itemBox.SetPadding(Dp(10), Dp(10), Dp(10), Dp(10));
            var itemBg = new GradientDrawable();
            itemBg.SetCornerRadius(Dp(8));
            itemBg.SetColor(Color.ParseColor(IsDark ? "#202432" : "#F8FAFC"));
            itemBg.SetStroke(1, Color.ParseColor(ColCardBorder));
            itemBox.Background = itemBg;

            if (!string.IsNullOrWhiteSpace(msg.ReviewReason))
            {
                var tvReason = new TextView(this)
                {
                    Text = msg.ReviewReason,
                    TextSize = 13
                };
                tvReason.SetTextColor(Color.ParseColor(IsDark ? "#FFD54F" : "#E65100"));
                tvReason.SetTypeface(null, TypefaceStyle.Bold);
                tvReason.SetTextIsSelectable(true);
                itemBox.AddView(tvReason);
            }

            var tvMeta = new TextView(this)
            {
                Text = $"👤 {msg.Sender}  |  📤 تاريخ الإرسال: {msg.ReceivedAt}",
                TextSize = 12
            };
            tvMeta.SetTextColor(Color.ParseColor(ColAccentTitle));
            tvMeta.SetPadding(0, Dp(3), 0, Dp(3));
            tvMeta.SetTextIsSelectable(true);
            itemBox.AddView(tvMeta);

            var tvBody = new TextView(this)
            {
                Text = snippet,
                TextSize = 12
            };
            tvBody.SetTextColor(Color.ParseColor(ColTextSub));
            tvBody.SetTextIsSelectable(true);
            itemBox.AddView(tvBody);

            int capturedIndex = i;
            string capFullMsg = msg.MessageText;
            var cardBtnsRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            cardBtnsRow.SetPadding(0, Dp(4), 0, 0);

            var btnOpenRev = MakeSmallBtn("🔍 مراجعة وتعديل", ColTabActiveBg, ColTabActiveTxt);
            btnOpenRev.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.2f) { LeftMargin = Dp(4) };
            btnOpenRev.Click += (s, e) =>
            {
                dialog?.Dismiss();
                ShowSingleIgnoredMessageDialog(capturedIndex);
            };

            var btnCopyRev = MakeSmallBtn("📋 نسخ النص", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
            btnCopyRev.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 0.9f) { RightMargin = Dp(4) };
            btnCopyRev.Click += (s, e) =>
            {
                CopyTextToClipboard("ReviewMessage", capFullMsg);
                ShowToast("📋 تم نسخ نص الرسالة بالكامل");
            };

            cardBtnsRow.AddView(btnOpenRev);
            cardBtnsRow.AddView(btnCopyRev);
            itemBox.AddView(cardBtnsRow);

            itemBox.Click += (s, e) =>
            {
                dialog?.Dismiss();
                ShowSingleIgnoredMessageDialog(capturedIndex);
            };

            listContainer.AddView(itemBox);

            if (i < items.Count - 1)
            {
                var divider = new View(this);
                var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(1));
                lp.SetMargins(Dp(6), Dp(8), Dp(6), Dp(8));
                divider.LayoutParameters = lp;
                divider.SetBackgroundColor(Color.ParseColor(ColCardBorder));
                listContainer.AddView(divider);
            }
        }

        scroll.AddView(listContainer);

        dialog = NewDialog()
            .SetTitle($"📥 صندوق المراجعة ({items.Count} رسالة)")
            .SetView(scroll)
            .SetPositiveButton("🧹 حذف حسب السبب", (s, e) => OpenDeleteIgnoredByReasonDialog())
            .SetNeutralButton("مسح الكل", (s, e) =>
            {
                ConfirmCriticalAction(
                    "تأكيد مسح صندوق المراجعة",
                    $"سيتم حذف جميع الرسائل الموجودة في صندوق المراجعة ({items.Count} رسالة) نهائياً. هل أنت متأكد؟",
                    "نعم، امسح الكل",
                    () =>
                    {
                        _db.ClearIgnoredMessages();
                        RefreshCurrentTab();
                        ShowToast("تم مسح صندوق المراجعة بالكامل");
                    });
            })
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Create();

        dialog.Show();
    }

    private void OpenDeleteIgnoredByReasonDialog()
    {
        var categories = _db.GetIgnoredMessageCategoriesWithCounts();
        var reasons = _db.GetIgnoredMessageReasonsWithCounts();
        if (reasons.Count == 0)
        {
            ShowToast("صندوق المراجعة فارغ");
            return;
        }

        var scroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(420))
        };
        var container = new LinearLayout(this) { Orientation = Orientation.Vertical };
        container.SetPadding(Dp(12), Dp(10), Dp(12), Dp(14));

        AlertDialog? dialog = null;

        // القسم الأول: الحذف الجماعي حسب الفئة العامة
        container.AddView(MakeCardTitle("📦 حذف سريع حسب الفئة العامة:"));
        for (int i = 0; i < categories.Count; i++)
        {
            var cat = categories[i];
            var catBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
            catBox.SetPadding(Dp(10), Dp(9), Dp(10), Dp(9));
            var cBg = new GradientDrawable();
            cBg.SetCornerRadius(Dp(8));
            cBg.SetColor(Color.ParseColor(IsDark ? "#262033" : "#F3E5F5"));
            cBg.SetStroke(1, Color.ParseColor(IsDark ? "#7E57C2" : "#BA68C8"));
            catBox.Background = cBg;

            var tvCat = new TextView(this) { Text = cat.Category, TextSize = 13 };
            tvCat.SetTextColor(Color.ParseColor(ColText));
            tvCat.SetTypeface(null, TypefaceStyle.Bold);
            catBox.AddView(tvCat);

            var tvCatCnt = new TextView(this) { Text = $"🧹 حذف كل رسائل الفئة ({cat.Count} رسالة)", TextSize = 12 };
            tvCatCnt.SetTextColor(Color.ParseColor(IsDark ? "#CE93D8" : "#6A1B9A"));
            tvCatCnt.SetPadding(0, Dp(3), 0, 0);
            catBox.AddView(tvCatCnt);

            catBox.Click += (s, e) =>
            {
                ConfirmCriticalAction(
                    "تأكيد الحذف حسب الفئة",
                    $"هل تريد حذف جميع الرسائل ({cat.Count} رسالة) ضمن فئة:\n{cat.Category}؟",
                    "نعم، احذف الفئة",
                    () =>
                    {
                        int deleted = _db.DeleteIgnoredMessagesByCategory(cat.Category);
                        dialog?.Dismiss();
                        RefreshCurrentTab();
                        ShowToast($"تم حذف {deleted} رسالة");
                    });
            };
            container.AddView(catBox);

            if (i < categories.Count - 1)
            {
                var div = new View(this);
                var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(1));
                lp.SetMargins(Dp(6), Dp(6), Dp(6), Dp(6));
                div.LayoutParameters = lp;
                div.SetBackgroundColor(Color.ParseColor(ColCardBorder));
                container.AddView(div);
            }
        }

        // القسم الثاني: الحذف التفصيلي حسب النص الدقيق للسبب
        var tvDetHead = MakeCardTitle("\n🔍 أو حذف حسب السبب التفصيلي:");
        container.AddView(tvDetHead);

        for (int i = 0; i < reasons.Count; i++)
        {
            var chosen = reasons[i];

            var rowBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
            rowBox.SetPadding(Dp(10), Dp(10), Dp(10), Dp(10));
            var rBg = new GradientDrawable();
            rBg.SetCornerRadius(Dp(8));
            rBg.SetColor(Color.ParseColor(IsDark ? "#202432" : "#F8FAFC"));
            rBg.SetStroke(1, Color.ParseColor(ColCardBorder));
            rowBox.Background = rBg;

            var tvReason = new TextView(this)
            {
                Text = chosen.Reason,
                TextSize = 13
            };
            tvReason.SetTextColor(Color.ParseColor(ColText));
            tvReason.SetTypeface(null, TypefaceStyle.Bold);
            rowBox.AddView(tvReason);

            var tvCnt = new TextView(this)
            {
                Text = $"🧹 حذف ({chosen.Count} رسالة)",
                TextSize = 12
            };
            tvCnt.SetTextColor(Color.ParseColor(IsDark ? "#FFAB91" : "#C62828"));
            tvCnt.SetPadding(0, Dp(4), 0, 0);
            rowBox.AddView(tvCnt);

            rowBox.Click += (s, e) =>
            {
                ConfirmCriticalAction(
                    "تأكيد الحذف حسب السبب",
                    $"هل تريد حذف جميع الرسائل ({chosen.Count} رسالة) التي سببها:\n{chosen.Reason}؟",
                    "نعم، احذفها",
                    () =>
                    {
                        int deleted = _db.DeleteIgnoredMessagesByReason(chosen.Reason);
                        dialog?.Dismiss();
                        RefreshCurrentTab();
                        ShowToast($"تم حذف {deleted} رسالة");
                    });
            };

            container.AddView(rowBox);

            if (i < reasons.Count - 1)
            {
                var divider = new View(this);
                var lp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(1));
                lp.SetMargins(Dp(6), Dp(8), Dp(6), Dp(8));
                divider.LayoutParameters = lp;
                divider.SetBackgroundColor(Color.ParseColor(ColCardBorder));
                container.AddView(divider);
            }
        }

        scroll.AddView(container);

        dialog = NewDialog()
            .SetTitle("🧹 اختر الفئة أو السبب لحذف رسائله")
            .SetView(scroll)
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Create();

        dialog.Show();
    }

    private static string ReplaceCardStudentName(string cardText, string newName)
    {
        if (string.IsNullOrWhiteSpace(cardText) || string.IsNullOrWhiteSpace(newName)) return cardText;
        var lines = cardText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        bool replaced = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string norm = ArabicHelper.Normalize(lines[i]);
            if (norm.StartsWith("الاسم") || norm.StartsWith("اسم الطالب") || norm.StartsWith("الطالب"))
            {
                lines[i] = $"الاسم: {newName}";
                replaced = true;
                break;
            }
        }
        if (replaced) return string.Join("\n", lines);
        return $"الاسم: {newName}\n{cardText}";
    }

    private void ShowSingleIgnoredMessageDialog(int index)
    {
        var allItems = _db.GetIgnoredMessages();
        if (allItems.Count == 0)
        {
            RefreshCurrentTab();
            ShowToast("✅ اكتملت مراجعة جميع الرسائل");
            return;
        }

        if (index < 0) index = 0;
        if (index >= allItems.Count) index = allItems.Count - 1;
        var msg = allItems[index];

        DateTime? ts = msg.TimestampMs > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(msg.TimestampMs).LocalDateTime : null;
        string reasonLine = string.IsNullOrWhiteSpace(msg.ReviewReason) ? "" : $"السبب: {msg.ReviewReason}\n";

        var scroll = new ScrollView(this) { FillViewport = true };
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(16), Dp(8), Dp(16), Dp(20));

        // شريط التنقل السريع (السابق / التالي)
        Button? btnPrevMsg = null;
        Button? btnNextMsg = null;
        if (allItems.Count > 1)
        {
            var navRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            navRow.SetGravity(GravityFlags.CenterVertical);
            navRow.SetPadding(0, 0, 0, Dp(8));

            btnPrevMsg = MakeSmallBtn("▶ السابق", IsDark ? "#2A2E3D" : "#ECEFF1", ColText);
            btnPrevMsg.Enabled = index > 0;
            btnPrevMsg.Alpha = index > 0 ? 1f : 0.45f;

            var tvPos = new TextView(this)
            {
                Text = $"رسالة {index + 1} من {allItems.Count}",
                TextSize = 13,
                Gravity = GravityFlags.Center,
                LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            };
            tvPos.SetTextColor(Color.ParseColor(ColAccentTitle));
            tvPos.SetTypeface(null, TypefaceStyle.Bold);

            btnNextMsg = MakeSmallBtn("التالي ◀", IsDark ? "#2A2E3D" : "#ECEFF1", ColText);
            btnNextMsg.Enabled = index < allItems.Count - 1;
            btnNextMsg.Alpha = index < allItems.Count - 1 ? 1f : 0.45f;

            navRow.AddView(btnPrevMsg);
            navRow.AddView(tvPos);
            navRow.AddView(btnNextMsg);
            box.AddView(navRow);
        }

        var tvInfo = new TextView(this)
        {
            Text = $"{reasonLine}📤 تاريخ الإرسال: {msg.ReceivedAt}",
            TextSize = 12
        };
        tvInfo.SetTextColor(Color.ParseColor(ColTextSub));
        tvInfo.SetTextIsSelectable(true);
        box.AddView(tvInfo);

        var lblSender = new TextView(this) { Text = "المرسل:", TextSize = 12 };
        lblSender.SetTextColor(Color.ParseColor(ColAccentTitle));
        lblSender.SetPadding(0, Dp(6), 0, 0);
        box.AddView(lblSender);

        var edtSender = MakeEditText("اسم أو رقم المرسل", msg.Sender);
        box.AddView(edtSender);

        var lblBody = new TextView(this) { Text = "نص الرسالة:", TextSize = 12 };
        lblBody.SetTextColor(Color.ParseColor(ColAccentTitle));
        lblBody.SetPadding(0, Dp(6), 0, 0);
        box.AddView(lblBody);

        var edtBody = MakeEditText("نص الرسالة", msg.MessageText, InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edtBody, 6, 12);
        box.AddView(edtBody);

        var editCopyRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        editCopyRow.SetPadding(0, Dp(4), 0, 0);
        var btnSaveEdit = MakeSmallBtn("💾 حفظ التعديل فقط", IsDark ? "#263238" : "#ECEFF1", ColText);
        btnSaveEdit.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };
        var btnCopySingle = MakeSmallBtn("📋 نسخ نص الرسالة", IsDark ? "#1B2838" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnCopySingle.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };
        btnCopySingle.Click += (s, e) =>
        {
            CopyTextToClipboard("ReviewBody", edtBody.Text ?? msg.MessageText);
            ShowToast("📋 تم نسخ نص الرسالة إلى الحافظة");
        };
        editCopyRow.AddView(btnSaveEdit);
        editCopyRow.AddView(btnCopySingle);
        box.AddView(editCopyRow);

        string rsn = msg.ReviewReason ?? "";
        bool isSenderMismatch = rsn.Contains("اختلاف الاسم");
        bool isDateIssue = rsn.Contains("تعارض اليوم") || rsn.Contains("أقدم من 3 أيام");

        Button? btnApproveAsSender = null;
        Button? btnAuthorizeSender = null;
        Button? btnPickDateAndApprove = null;
        Button? btnKeepSendDate = null;

        if (isSenderMismatch)
        {
            string senderCleanInit = AppDatabase.CleanPersonDisplayName(msg.Sender);
            var senderStudentInit = !string.IsNullOrWhiteSpace(senderCleanInit) && !AppDatabase.IsGroupTitleAsName(senderCleanInit)
                ? _db.FindMatchingStudent(this, msg.Sender, "")
                : null;
            string resolvedSenderName = senderStudentInit?.Name ?? senderCleanInit;
            if (!string.IsNullOrWhiteSpace(resolvedSenderName) && !AppDatabase.IsGroupTitleAsName(resolvedSenderName))
            {
                btnApproveAsSender = MakeActionBtn($"🔄 اعتمادها باسم المرسل الحقيقي ({resolvedSenderName})", "#00695C");
                box.AddView(btnApproveAsSender);
            }

            btnAuthorizeSender = MakeActionBtn("🤝 اعتماد هذا المرسل للطالب دائماً", "#0277BD");
            box.AddView(btnAuthorizeSender);
        }
        else if (isDateIssue)
        {
            btnPickDateAndApprove = MakeActionBtn("📅 اختيار التاريخ الصحيح وتسجيلها", "#0277BD");
            box.AddView(btnPickDateAndApprove);

            btnKeepSendDate = MakeActionBtn("✔️ الإبقاء بتاريخ الإرسال وإغلاق التنبيه", "#00695C");
            box.AddView(btnKeepSendDate);
        }

        var actionRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        actionRow.SetPadding(0, Dp(8), 0, 0);

        var btnApprovePresent = MakeSmallBtn("✅ حاضر", "#2E7D32", "#FFFFFF");
        btnApprovePresent.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(3) };

        var btnApproveExcused = MakeSmallBtn("🟡 بعذر", "#F57F17", "#FFFFFF");
        btnApproveExcused.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(3), RightMargin = Dp(3) };

        var btnDeleteMsg = MakeSmallBtn("🗑️ حذف", "#C62828", "#FFFFFF");
        btnDeleteMsg.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(3) };

        actionRow.AddView(btnApprovePresent);
        actionRow.AddView(btnApproveExcused);
        actionRow.AddView(btnDeleteMsg);
        box.AddView(actionRow);

        scroll.AddView(box);

        void ScrollFocusedIntoView(View target)
        {
            scroll.PostDelayed(() =>
            {
                try { scroll.SmoothScrollTo(0, Math.Max(0, target.Top - Dp(28))); } catch { }
            }, 180);
        }
        edtSender.FocusChange += (s, e) => { if (e.HasFocus) ScrollFocusedIntoView(edtSender); };
        edtBody.FocusChange += (s, e) => { if (e.HasFocus) ScrollFocusedIntoView(edtBody); };

        var dialog = NewDialog()
            .SetTitle($"مراجعة الرسالة ({index + 1}/{allItems.Count})")
            .SetView(scroll)
            .SetNegativeButton("إغلاق", (s, e) => RefreshCurrentTab())
            .Create();
        dialog.Window?.SetSoftInputMode(SoftInput.AdjustResize | SoftInput.StateHidden);

        // ربط أزرار التنقل السابق / التالي
        if (btnPrevMsg != null) btnPrevMsg.Click += (s, e) => { dialog.Dismiss(); ShowSingleIgnoredMessageDialog(index - 1); };
        if (btnNextMsg != null) btnNextMsg.Click += (s, e) => { dialog.Dismiss(); ShowSingleIgnoredMessageDialog(index + 1); };

        btnSaveEdit.Click += (s, e) =>
        {
            string updatedSender = AppDatabase.CleanPersonDisplayName(edtSender.Text);
            string updatedText = (edtBody.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(updatedText))
            {
                ShowToast("لا يمكن حفظ نص فارغ");
                return;
            }
            _db.UpdateIgnoredMessage(msg.Id, updatedSender, updatedText);
            RefreshCurrentTab();
            ShowToast("✅ تم حفظ التعديلات");
        };

        if (btnApproveAsSender != null)
        {
            btnApproveAsSender.Click += (s, e) =>
            {
                string updatedSender = AppDatabase.CleanPersonDisplayName(edtSender.Text);
                string updatedText = (edtBody.Text ?? "").Trim();
                if (string.IsNullOrWhiteSpace(updatedText))
                {
                    ShowToast("لا يمكن اعتماد رسالة فارغة");
                    return;
                }
                var senderSt = _db.FindMatchingStudent(this, updatedSender, "");
                string realName = senderSt?.Name ?? updatedSender;
                string fixedText = ReplaceCardStudentName(updatedText, realName);
                string detected = CardParser.DetectCardType(fixedText) ?? "حاضر";

                _db.ProcessAndRecordCard(this, updatedSender, fixedText, ts, forcedStatus: detected, bypassReviewQueue: true);
                _db.DeleteIgnoredMessage(msg.Id);
                dialog.Dismiss();
                RefreshCurrentTab();
                ShowToast($"✅ تم اعتماد البطاقة باسم ({realName})");
                if (allItems.Count > 1) ShowSingleIgnoredMessageDialog(index);
            };
        }

        if (btnAuthorizeSender != null)
        {
            btnAuthorizeSender.Click += (s, e) =>
            {
                string updatedSender = AppDatabase.CleanPersonDisplayName(edtSender.Text);
                string updatedText = (edtBody.Text ?? "").Trim();
                if (string.IsNullOrWhiteSpace(updatedSender))
                {
                    ShowToast("اسم المرسل فارغ");
                    return;
                }

                var parsedFields = CardParser.ParseMessage(updatedText, _db.GetDynamicFields(), true);
                string cardName = parsedFields.TryGetValue("الاسم", out var cn) ? AppDatabase.CleanPersonDisplayName(cn) : "";
                var matched = _db.FindMatchingStudent(this, updatedSender, cardName);
                string targetName = matched?.Name ?? cardName;

                if (string.IsNullOrWhiteSpace(targetName))
                {
                    ShowToast("لم يتم العثور على اسم الطالب داخل نص البطاقة");
                    return;
                }

                var senderStudent = _db.FindMatchingStudent(this, updatedSender, "");
                string senderCanonical = senderStudent?.Name ?? updatedSender;

                AppDatabase.AuthorizeSenderForStudent(_prefs, senderCanonical, targetName);
                AppDatabase.AuthorizeSenderForStudent(_prefs, updatedSender, targetName);
                ShowToast($"✅ تم اعتماد المرسل ({updatedSender}) للطالب ({targetName}) دائماً", ToastLength.Long);
            };
        }

        if (btnPickDateAndApprove != null)
        {
            btnPickDateAndApprove.Click += (s, e) =>
            {
                string initIso = (ts ?? DateTime.Now).ToString("yyyy-MM-dd");
                ShowDatePicker(initIso, pickedIso =>
                {
                    if (!DateTime.TryParseExact(pickedIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var pickedDt))
                        pickedDt = DateTime.Now;
                    string updatedSender = AppDatabase.CleanPersonDisplayName(edtSender.Text);
                    string updatedText = (edtBody.Text ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(updatedText)) return;

                    var lines = updatedText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                    for (int li = 0; li < lines.Length; li++)
                    {
                        string nl = ArabicHelper.Normalize(lines[li]);
                        if (nl.StartsWith("التاريخ")) lines[li] = $"التاريخ: {pickedIso}";
                        else if (nl.StartsWith("اليوم")) lines[li] = $"اليوم: {ArabicHelper.GetArabicDayName(pickedDt)}";
                    }
                    string fixedBody = string.Join("\n", lines);
                    string detected = CardParser.DetectCardType(fixedBody) ?? "حاضر";
                    _db.ProcessAndRecordCard(this, updatedSender, fixedBody, pickedDt, forcedStatus: detected, bypassReviewQueue: true);
                    _db.DeleteIgnoredMessage(msg.Id);
                    dialog.Dismiss();
                    RefreshCurrentTab();
                    ShowToast($"✅ تم تسجيل البطاقة بتاريخ {pickedIso}");
                    if (allItems.Count > 1) ShowSingleIgnoredMessageDialog(index);
                });
            };
        }

        if (btnKeepSendDate != null)
        {
            btnKeepSendDate.Click += (s, e) =>
            {
                if (rsn.Contains("أقدم من 3 أيام"))
                {
                    string updatedSender = AppDatabase.CleanPersonDisplayName(edtSender.Text);
                    string updatedText = (edtBody.Text ?? "").Trim();
                    string detected = CardParser.DetectCardType(updatedText) ?? "حاضر";
                    _db.ProcessAndRecordCard(this, updatedSender, updatedText, ts ?? DateTime.Now, forcedStatus: detected, bypassReviewQueue: true);
                }
                _db.DeleteIgnoredMessage(msg.Id);
                dialog.Dismiss();
                RefreshCurrentTab();
                ShowToast("✔️ تم الإبقاء بتاريخ الإرسال وإغلاق التنبيه");
                if (allItems.Count > 1) ShowSingleIgnoredMessageDialog(index);
            };
        }

        btnApprovePresent.Click += (s, e) =>
        {
            string updatedSender = AppDatabase.CleanPersonDisplayName(edtSender.Text);
            string updatedText = (edtBody.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(updatedText))
            {
                ShowToast("لا يمكن اعتماد رسالة فارغة");
                return;
            }
            _db.UpdateIgnoredMessage(msg.Id, updatedSender, updatedText);
            _db.ProcessAndRecordCard(this, updatedSender, updatedText, ts, forcedStatus: "حاضر", bypassReviewQueue: true);
            _db.DeleteIgnoredMessage(msg.Id);
            dialog.Dismiss();
            RefreshCurrentTab();
            ShowToast("✅ تم اعتماد الرسالة وتسجيل الحضور");
            if (allItems.Count > 1) ShowSingleIgnoredMessageDialog(index);
        };

        btnApproveExcused.Click += (s, e) =>
        {
            string updatedSender = AppDatabase.CleanPersonDisplayName(edtSender.Text);
            string updatedText = (edtBody.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(updatedText))
            {
                ShowToast("لا يمكن اعتماد رسالة فارغة");
                return;
            }
            _db.UpdateIgnoredMessage(msg.Id, updatedSender, updatedText);
            _db.ProcessAndRecordCard(this, updatedSender, updatedText, ts, forcedStatus: "مستأذن", bypassReviewQueue: true);
            _db.DeleteIgnoredMessage(msg.Id);
            dialog.Dismiss();
            RefreshCurrentTab();
            ShowToast("🟡 تم اعتماد الرسالة وتسجيل الغياب بعذر");
            if (allItems.Count > 1) ShowSingleIgnoredMessageDialog(index);
        };

        btnDeleteMsg.Click += (s, e) =>
        {
            ConfirmCriticalAction(
                "تأكيد حذف الرسالة",
                "هل أنت متأكد من حذف هذه الرسالة من صندوق المراجعة؟",
                "نعم، احذفها",
                () =>
                {
                    _db.DeleteIgnoredMessage(msg.Id);
                    dialog.Dismiss();
                    RefreshCurrentTab();
                    ShowToast("تم حذف الرسالة");
                    if (allItems.Count > 1) ShowSingleIgnoredMessageDialog(index);
                });
        };

        dialog.Show();
    }

    private void UpdatePermissionBadge()
    {
        if (_tvPermStatus == null) return;
        string enabled = Settings.Secure.GetString(ContentResolver, "enabled_notification_listeners") ?? "";
        bool granted = enabled.Contains(PackageName ?? "halaqaattendance");

        var pm = GetSystemService(PowerService) as PowerManager;
        bool batteryFree = Build.VERSION.SdkInt < BuildVersionCodes.M ||
                           (pm != null && pm.IsIgnoringBatteryOptimizations(PackageName ?? ""));

        string notifLine = granted ? "✅ صلاحية قراءة الإشعارات: مفعّلة" : "❌ صلاحية قراءة الإشعارات: غير مفعّلة";
        string battLine = batteryFree ? "✅ استثناء البطارية: مفعّل (يعمل دون توقف)" : "⚠️ استثناء البطارية: غير مفعّل (يُنصح بتفعيله)";

        _tvPermStatus.Text = $"{notifLine}\n{battLine}";
        _tvPermStatus.SetTextColor(Color.ParseColor(granted ? (IsDark ? "#81C784" : "#2E7D32") : (IsDark ? "#EF9A9A" : "#C62828")));
        if (_tvWaAccSub != null)
        {
            int rCnt = _db.GetIgnoredMessagesCount();
            string grp = _prefs.GetString("TargetGroup", "")?.Trim() ?? "";
            string grpStr = string.IsNullOrEmpty(grp) ? "" : $" • المجموعة: {grp}";
            _tvWaAccSub.Text = $"{(granted ? "✅ الإشعارات مفعّلة" : "❌ الإشعارات غير مفعّلة")} • المراجعة: {rCnt}{grpStr}";
        }
    }

    private void ShowEditFieldDialog(string oldKey, Action? onChanged = null)
    {
        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(18), Dp(10), Dp(18), Dp(10));

        var edt = MakeEditText("اسم القسم", oldKey);
        bool isReq = AppDatabase.GetRequiredFields(_prefs).Contains(oldKey);
        var swRequired = MakeSwitch("قسم إجباري في بطاقة الحضور", isReq);

        bool isQuran = AppDatabase.GetQuranFields(_prefs).Contains(oldKey);
        var swQuranic = MakeSwitch("قسم قرآني (يُحلَّل كسور وآيات مثل التسميع)", isQuran);

        var fixedMap = AppDatabase.GetFixedFieldConfigs(_prefs);
        fixedMap.TryGetValue(oldKey, out var curFixed);

        var lblFixed = new TextView(this)
        {
            Text = "\nقيمة ثابتة أو افتراضية لهذا القسم (اختياري، مثل اسم الشيخ أو اسم الحلقة):",
            TextSize = 12
        };
        lblFixed.SetTextColor(Color.ParseColor(ColAccentTitle));
        var edtFixedVal = MakeEditText("اتركه فارغاً بدون قيمة ثابتة", curFixed?.Value ?? "");
        var swOverrideFixed = MakeSwitch("اعتماد القيمة الثابتة وتجاهل ما يكتبه الطالب (وإلا تكون افتراضية عند الفراغ)", curFixed?.OverrideStudent ?? false);

        box.AddView(edt);
        box.AddView(swRequired);
        box.AddView(swQuranic);
        box.AddView(lblFixed);
        box.AddView(edtFixedVal);
        box.AddView(swOverrideFixed);
        scroll.AddView(box);

        NewDialog()
            .SetTitle($"تعديل القسم: {oldKey}")
            .SetView(scroll)
            .SetPositiveButton("حفظ", (s, e) =>
            {
                string newName = (edt.Text ?? oldKey).Replace(":", "").Replace("*", "").Replace("_", "").Trim();
                if (string.IsNullOrWhiteSpace(newName)) newName = oldKey;
                _db.UpdateDynamicField(oldKey, newName);
                if (newName != oldKey)
                    AppDatabase.RenameFieldMetadata(_prefs, oldKey, newName);

                AppDatabase.SetFieldRequired(_prefs, newName, swRequired.Checked);
                AppDatabase.SetFieldQuranic(_prefs, newName, swQuranic.Checked);
                AppDatabase.SetFixedFieldConfig(_prefs, newName, edtFixedVal.Text?.Trim() ?? "", swOverrideFixed.Checked);

                onChanged?.Invoke();
                ShowToast("✅ تم تحديث إعدادات القسم");
            })
            .SetNeutralButton("حذف القسم", (s, e) =>
            {
                ConfirmCriticalAction(
                    "تأكيد حذف القسم",
                    $"هل أنت متأكد من حذف القسم ({oldKey}) من قائمة أقسام البطاقة؟",
                    "نعم، احذف القسم",
                    () =>
                    {
                        _db.DeleteDynamicField(oldKey);
                        AppDatabase.DeleteFieldMetadata(_prefs, oldKey);
                        onChanged?.Invoke();
                        ShowToast($"تم حذف القسم ({oldKey})");
                    });
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    // ============================================================
    // أدوات التصميم الموحدة للوضعين الفاتح والداكن + التمرير داخل مربعات النص
    // ============================================================
    private void EnableInnerVerticalScroll(EditText edt, int minLines, int maxLines)
    {
        edt.SetSingleLine(false);
        edt.SetHorizontallyScrolling(false);
        edt.SetMinLines(minLines);
        edt.SetMaxLines(maxLines);
        edt.Gravity = GravityFlags.Top | GravityFlags.Start;
        edt.VerticalScrollBarEnabled = true;
        edt.MovementMethod = ScrollingMovementMethod.Instance;
        edt.Touch += (s, e) =>
        {
            if (s is EditText box && e.Event != null)
            {
                if (box.HasFocus)
                {
                    if (e.Event.Action == MotionEventActions.Down || e.Event.Action == MotionEventActions.Move)
                        box.Parent?.RequestDisallowInterceptTouchEvent(true);
                    else if (e.Event.Action == MotionEventActions.Up || e.Event.Action == MotionEventActions.Cancel)
                        box.Parent?.RequestDisallowInterceptTouchEvent(false);
                }
                else
                {
                    box.Parent?.RequestDisallowInterceptTouchEvent(false);
                }
            }
            e.Handled = false;
        };
    }

    private LinearLayout MakePageLayout()
    {
        var l = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            LayoutParameters = new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        };
        l.SetPadding(Dp(12), Dp(12), Dp(12), Dp(24));
        return l;
    }

    private LinearLayout MakeCard()
    {
        var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
        card.SetPadding(Dp(14), Dp(14), Dp(14), Dp(14));
        var bg = new GradientDrawable();
        bg.SetCornerRadius(Dp(12));
        bg.SetColor(Color.ParseColor(ColCard));
        bg.SetStroke(1, Color.ParseColor(ColCardBorder));
        card.Background = bg;
        card.Elevation = Dp(2);
        card.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(12) };
        return card;
    }

    private TextView MakeCardTitle(string text)
    {
        var tv = new TextView(this) { Text = text, TextSize = 15 };
        tv.SetTextColor(Color.ParseColor(ColAccentTitle));
        tv.SetTypeface(null, TypefaceStyle.Bold);
        tv.SetPadding(0, 0, 0, Dp(8));
        return tv;
    }

    private EditText MakeEditText(string hint, string text = "", InputTypes inputType = InputTypes.ClassText)
    {
        var edt = new EditText(this) { Hint = hint, Text = text, InputType = inputType };
        edt.SetTextColor(Color.ParseColor(ColText));
        edt.SetHintTextColor(Color.ParseColor(ColInputHint));
        edt.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));
        var bg = new GradientDrawable();
        bg.SetCornerRadius(Dp(8));
        bg.SetColor(Color.ParseColor(ColInputBg));
        bg.SetStroke(1, Color.ParseColor(ColCardBorder));
        edt.Background = bg;
        edt.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };
        return edt;
    }

    private Switch MakeSwitch(string label, bool isChecked)
    {
        var sw = new Switch(this) { Text = label, Checked = isChecked };
        sw.SetTextColor(Color.ParseColor(ColText));
        sw.SetPadding(0, Dp(6), 0, Dp(6));
        return sw;
    }

    private Button MakeActionBtn(string text, string hexColor)
    {
        var btn = new Button(this) { Text = text, TextSize = 14 };
        btn.SetAllCaps(false);
        btn.SetTextColor(Color.White);
        var bg = new GradientDrawable();
        bg.SetCornerRadius(Dp(8));
        bg.SetColor(Color.ParseColor(hexColor));
        btn.Background = bg;
        btn.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(8) };
        return btn;
    }

    private Button MakeSmallBtn(string text, string bgHex, string txtHex)
    {
        var btn = new Button(this) { Text = text, TextSize = 12 };
        btn.SetAllCaps(false);
        btn.SetMinWidth(0);
        btn.SetMinimumWidth(0);
        btn.SetMinHeight(0);
        btn.SetMinimumHeight(0);
        btn.SetTextColor(Color.ParseColor(txtHex));
        var bg = new GradientDrawable();
        bg.SetCornerRadius(Dp(8));
        bg.SetColor(Color.ParseColor(bgHex));
        btn.Background = bg;
        btn.SetPadding(Dp(10), Dp(6), Dp(10), Dp(6));
        btn.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };
        return btn;
    }

    private void ShowDatePicker(string initialIso, Action<string> onPicked)
    {
        if (!DateTime.TryParseExact(initialIso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt))
            dt = DateTime.Now;
        new DatePickerDialog(this, (s, args) => onPicked($"{args.Year:D4}-{args.Month + 1:D2}-{args.DayOfMonth:D2}"), dt.Year, dt.Month - 1, dt.Day).Show();
    }

    private (LinearLayout Card, LinearLayout Body) BuildCollapsibleSection(string title, string subtitle, bool startExpanded, out TextView subtitleView)
    {
        var card = MakeCard();
        var head = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        head.SetGravity(GravityFlags.CenterVertical);

        var textCol = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
        };

        var tvT = new TextView(this) { Text = title, TextSize = 14 };
        tvT.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvT.SetTypeface(null, TypefaceStyle.Bold);

        var tvS = new TextView(this) { Text = subtitle, TextSize = 11 };
        tvS.SetTextColor(Color.ParseColor(ColTextSub));
        tvS.SetPadding(0, Dp(2), 0, 0);
        subtitleView = tvS;

        textCol.AddView(tvT);
        textCol.AddView(tvS);

        var tvArrow = new TextView(this) { Text = startExpanded ? "▲" : "▼", TextSize = 13 };
        tvArrow.SetTextColor(Color.ParseColor(ColTextSub));
        tvArrow.SetPadding(Dp(8), 0, Dp(2), 0);

        head.AddView(textCol);
        head.AddView(tvArrow);
        card.AddView(head);

        var body = new LinearLayout(this) { Orientation = Orientation.Vertical };
        body.SetPadding(0, Dp(10), 0, 0);
        body.Visibility = startExpanded ? ViewStates.Visible : ViewStates.Gone;
        card.AddView(body);

        head.Click += (s, e) =>
        {
            bool willOpen = body.Visibility != ViewStates.Visible;
            body.Visibility = willOpen ? ViewStates.Visible : ViewStates.Gone;
            tvArrow.Text = willOpen ? "▲" : "▼";
        };

        return (card, body);
    }

    private void TogglePrivacyModeQuick()
    {
        bool next = !IsPrivacyMode;
        _prefs.Edit()?.PutBoolean("PrivacyMode", next)?.Apply();
        UpdateHeaderDisplays();
        UpdateQuickControlsUi();
        ShowToast(next ? "🔒 وضع الخصوصية مفعّل (إخفاء الأرقام والملاحظات وتقييمات التلاوة)" : "🔓 تم إيقاف وضع الخصوصية");
        _uiDebounceHandler.Post(() =>
        {
            RefreshDailySheetCore(forceReload: false);
            RefreshStudentsListCore(forceReload: false);
        });
    }

    private void ToggleEditModeQuick()
    {
        bool next = !IsEditMode;
        if (next && AppDatabase.IsPinLockEditEnabled(_prefs))
        {
            VerifyPinIfRequired(true, "تفعيل وضع التعديل والحذف", () =>
            {
                _prefs.Edit()?.PutBoolean("EnableDbEdit", true)?.Apply();
                UpdateQuickControlsUi();
                RefreshCurrentTab();
                ShowToast("🔓 تم تفعيل وضع التعديل والحذف");
            });
            return;
        }
        _prefs.Edit()?.PutBoolean("EnableDbEdit", next)?.Apply();
        UpdateQuickControlsUi();
        ShowToast(next ? "🔓 تم تفعيل وضع التعديل والحذف" : "🔐 تم قفل التعديل والحذف");
        _uiDebounceHandler.Post(RefreshCurrentTab);
    }

    private void ToggleReminderQuick()
    {
        bool next = !_prefs.GetBoolean("DailyReminderEnabled", false);
        _prefs.Edit()?.PutBoolean("DailyReminderEnabled", next)?.Apply();
        if (next && Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu &&
            CheckSelfPermission("android.permission.POST_NOTIFICATIONS") != Permission.Granted)
        {
            RequestPermissions(new[] { "android.permission.POST_NOTIFICATIONS" }, ReqPostNotificationsCode);
        }
        DailyReminderReceiver.ScheduleIfEnabled(this);
        UpdateQuickControlsUi();
        ShowToast(next ? "✅ تم تفعيل التذكير اليومي للمشرف" : "🔕 تم إيقاف التذكير اليومي");
    }

    private void UpdateQuickControlsUi()
    {
        void StyleTile(LinearLayout? tile, TextView? stateTv, bool active, string activeBg, string activeBorder, string stateText, string stateColor)
        {
            if (tile == null || stateTv == null) return;
            var bg = new GradientDrawable();
            bg.SetCornerRadius(Dp(10));
            bg.SetColor(Color.ParseColor(active ? activeBg : (IsDark ? "#202432" : "#F1F5F9")));
            bg.SetStroke(active ? Dp(2) : 1, Color.ParseColor(active ? activeBorder : ColCardBorder));
            tile.Background = bg;
            stateTv.Text = stateText;
            stateTv.SetTextColor(Color.ParseColor(active ? stateColor : ColTextSub));
        }

        StyleTile(_qcTileDark, _qcDarkState, IsDark, ColTabActiveBg, ColAccentTitle,
            IsDark ? "مفعّل حالياً ●" : "الوضع الفاتح ○", ColAccentTitle);

        StyleTile(_qcTilePrivacy, _qcPrivState, IsPrivacyMode,
            IsDark ? "#332A14" : "#FFF8E1", IsDark ? "#FFD54F" : "#F57F17",
            IsPrivacyMode ? "مفعّل (إخفاء التقييم والأرقام) ●" : "متوقف ○",
            IsDark ? "#FFD54F" : "#E65100");

        bool pinEdit = AppDatabase.IsPinLockEditEnabled(_prefs);
        StyleTile(_qcTileEdit, _qcEditState, IsEditMode,
            IsDark ? "#381B1E" : "#FFEBEE", IsDark ? "#EF9A9A" : "#C62828",
            IsEditMode ? "نشط — انتبه عند الحذف ●" : (pinEdit ? "مغلق (محمي بـ PIN) 🔐" : "مغلق للأمان ○"),
            IsDark ? "#EF9A9A" : "#C62828");

        bool remOn = _prefs.GetBoolean("DailyReminderEnabled", false);
        int remH = Math.Clamp(_prefs.GetInt("DailyReminderHour", 21), 0, 23);
        int remM = Math.Clamp(_prefs.GetInt("DailyReminderMinute", 30), 0, 59);
        StyleTile(_qcTileReminder, _qcRemState, remOn, ColTabActiveBg, ColAccentTitle,
            remOn ? $"مفعّل ({remH:D2}:{remM:D2}) ●" : "متوقف ○", ColAccentTitle);

        if (_btnReminderTime != null)
        {
            _btnReminderTime.Visibility = remOn ? ViewStates.Visible : ViewStates.Gone;
            _btnReminderTime.Text = $"⏰ وقت التذكير اليومي: {remH:D2}:{remM:D2} (اضغط للتغيير)";
        }
    }

    private static bool IsFieldConfiguredFixed(Dictionary<string, FixedFieldConfig> fixedMap, string fieldName, out string fixedVal)
    {
        if (fixedMap.TryGetValue(fieldName, out var fCfg) && !string.IsNullOrWhiteSpace(fCfg.Value))
        {
            fixedVal = fCfg.Value;
            return true;
        }
        if (fieldName == "اسم الشيخ" || fieldName == "شيخ الحلقة")
        {
            string alt = fieldName == "اسم الشيخ" ? "شيخ الحلقة" : "اسم الشيخ";
            if (fixedMap.TryGetValue(alt, out var altCfg) && !string.IsNullOrWhiteSpace(altCfg.Value))
            {
                fixedVal = altCfg.Value;
                return true;
            }
        }
        fixedVal = "";
        return false;
    }

    private void CopyTextToClipboard(string label, string text)
    {
        try
        {
            var clip = GetSystemService(ClipboardService) as Android.Content.ClipboardManager;
            if (clip != null)
                clip.PrimaryClip = ClipData.NewPlainText(label, text ?? "");
        }
        catch { }
    }

    private View MakeSelectableMessageView(string text)
    {
        var scroll = new ScrollView(this);
        var tv = new TextView(this)
        {
            Text = text ?? "",
            TextSize = 13
        };
        tv.SetTextColor(Color.ParseColor(ColText));
        tv.SetPadding(Dp(18), Dp(12), Dp(18), Dp(12));
        tv.SetTextIsSelectable(true);
        scroll.AddView(tv);
        return scroll;
    }

    private bool TryGetPromotionSuggestion(StudentRecord st, out string nextCategory)
    {
        nextCategory = "";
        var cats = AppDatabase.GetStudentCategories(_prefs);
        if (cats.Count < 2) return false;

        string curCat = string.IsNullOrWhiteSpace(st.Category) ? cats[0] : st.Category.Trim();
        string normCur = ArabicHelper.Normalize(curCat);

        string targetNext = "";
        if (normCur.Contains("تاسيس") || normCur.Contains("تلقين") || normCur.Contains("مبتد"))
        {
            targetNext = cats.FirstOrDefault(c => ArabicHelper.Normalize(c).Contains("حفظ")) ?? cats[0];
        }
        else if (normCur.Contains("حفظ"))
        {
            targetNext = cats.FirstOrDefault(c => ArabicHelper.Normalize(c).Contains("تثبيت") || ArabicHelper.Normalize(c).Contains("مراجعه") || ArabicHelper.Normalize(c).Contains("خاتم")) ?? "";
        }

        if (string.IsNullOrWhiteSpace(targetNext) || targetNext == curCat) return false;

        var exams = _db.GetAllExams(studentKey: st.StudentKey);
        if (normCur.Contains("حفظ"))
        {
            if (exams.Any(ex => ex.ParsedJuzNumbers().Count >= 30 && ex.Percent >= 75))
            {
                nextCategory = targetNext;
                return true;
            }
            return false;
        }

        bool passedExam = exams.Any(ex => ex.Percent >= 75);
        if (passedExam || (st.LastSurahIndex >= 0 && st.LastSurahIndex <= 77))
        {
            nextCategory = targetNext;
            return true;
        }
        return false;
    }

    private void PromoteStudentToCategory(StudentRecord st, string nextCategory)
    {
        _db.UpdateStudentExtended(st.Id, st.Phone, st.Name, st.Phone, st.Name, nextCategory, st.Notes, st.FreezeStart, st.FreezeEnd);
        _dailyCacheDirty = true;
        _studentsCacheDirty = true;
        RefreshCurrentTab();
        ShowToast($"🎓 تمت ترقية ({st.Name}) إلى مستوى ({nextCategory}) بنجاح!", ToastLength.Long);
    }
}
