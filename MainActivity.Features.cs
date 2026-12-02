#pragma warning disable CS0618, CA1416, CA1422

using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Views;
using Android.Webkit;
using Android.Widget;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HalaqaAttendance;

public partial class MainActivity
{
    private Action? _onCertTemplatesChangedCallback;
    private Action? _onCertAssetsChangedCallback;

    // ============================================================
    // 1. نافذة «⚙️ خيارات متقدمة» بنظام الفئات المنظمة (6 فئات)
    // ============================================================
    private LinearLayout MakeCategoryRow(string title, string subtitle, Action onClick)
    {
        var item = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        item.SetGravity(GravityFlags.CenterVertical);
        item.SetPadding(Dp(12), Dp(11), Dp(12), Dp(11));
        var bg = new GradientDrawable();
        bg.SetCornerRadius(Dp(10));
        bg.SetColor(Color.ParseColor(IsDark ? "#1E2230" : "#F8FAFC"));
        bg.SetStroke(1, Color.ParseColor(ColCardBorder));
        item.Background = bg;
        item.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(8) };

        var textCol = new LinearLayout(this)
        {
            Orientation = Orientation.Vertical,
            LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
        };

        var tvMain = new TextView(this) { Text = title, TextSize = 14 };
        tvMain.SetTextColor(Color.ParseColor(ColText));
        tvMain.SetTypeface(null, TypefaceStyle.Bold);

        var tvSub = new TextView(this) { Text = subtitle, TextSize = 11 };
        tvSub.SetTextColor(Color.ParseColor(ColTextSub));
        tvSub.SetPadding(0, Dp(2), 0, 0);

        textCol.AddView(tvMain);
        textCol.AddView(tvSub);

        var tvArrow = new TextView(this) { Text = "◀", TextSize = 14 };
        tvArrow.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvArrow.SetPadding(Dp(8), 0, 0, 0);

        item.AddView(textCol);
        item.AddView(tvArrow);
        item.Click += (s, e) => onClick();
        return item;
    }

    private void OpenAdvancedOptionsDialog()
    {
        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(12), Dp(10), Dp(12), Dp(14));

        int hOff = ArabicHelper.HijriDayOffset;
        string hOffTxt = hOff == 0 ? "تلقائي" : (hOff > 0 ? $"+{hOff} يوم" : $"{hOff} يوم");
        int absMode = AppDatabase.GetAbsenceStartMode(_prefs);

        AlertDialog? menuDialog = null;

        box.AddView(MakeCategoryRow(
            "🗂️ أقسام البطاقة ومستويات الطلاب",
            "إضافة وترتيب الأقسام، القيم الثابتة، وتعديل مستويات الطلاب",
            () => { menuDialog?.Dismiss(); OpenAdvFieldsCategoryDialog(); }));

        box.AddView(MakeCategoryRow(
            "📅 التقويم الهجري والغياب وتواريخ الإضافة",
            $"إزاحة الهجري ({hOffTxt}) • {AbsenceStartModeLabels[absMode]}",
            () => { menuDialog?.Dismiss(); OpenAdvCalendarAbsenceCategoryDialog(); }));

        box.AddView(MakeCategoryRow(
            "📖 صيغة التسميع والمراجعة",
            "طريقة الطباعة، القالب المخصص، وإعادة تنسيق السجلات",
            () => { menuDialog?.Dismiss(); OpenAdvRecitationCategoryDialog(); }));

        box.AddView(MakeCategoryRow(
            "📋 القوالب والنماذج وقوالب الشهادات",
            "بطاقة الحضور المزخرفة، الاستئذان، واستيراد شهادات HTML",
            () => { menuDialog?.Dismiss(); OpenAdvTemplatesCategoryDialog(); }));

        box.AddView(MakeCategoryRow(
            "🛡️ التحقق الذكي والمدقق الإملائي والرد الآلي",
            "تصحيح إملاء التجويد، نطاق الآيات الناقص، والمرسلون المعتمدون",
            () => { menuDialog?.Dismiss(); OpenAdvSmartRulesCategoryDialog(); }));

        int expMode = FileExportHelper.GetDefaultExportMode(_prefs);
        string pinSub = AppDatabase.HasSecurityPin(_prefs)
            ? (AppDatabase.IsPinLockAppEnabled(_prefs) ? "قفل التطبيق مفعّل" : (AppDatabase.IsPinLockEditEnabled(_prefs) ? "قفل التعديل مفعّل" : "الرمز مُعدّ"))
            : "بدون قفل PIN";
        box.AddView(MakeCategoryRow(
            "🔐 الأمان وحفظ واسترداد الإعدادات والتصدير",
            $"{pinSub} • التصدير: {FileExportHelper.ExportModeLabels[expMode]} • نسخ الإعدادات (.json)",
            () => { menuDialog?.Dismiss(); OpenAdvSecurityAndExportCategoryDialog(); }));

        scroll.AddView(box);

        menuDialog = NewDialog()
            .SetTitle("⚙️ خيارات متقدمة")
            .SetView(scroll)
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Create();

        menuDialog.Show();
    }

    // ------------------------------------------------------------
    // الفئة 1: أقسام البطاقة وإعداداتها (مفصولة عن وضع التعديل!)
    // ------------------------------------------------------------
    private void OpenAdvFieldsCategoryDialog()
    {
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));

        var addRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        addRow.SetGravity(GravityFlags.CenterVertical);

        var edtNewField = MakeEditText("اسم القسم الجديد (مثل: اسم الحلقة)");
        edtNewField.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(6) };

        var btnAdd = MakeSmallBtn("➕ إضافة", "#00695C", "#FFFFFF");
        addRow.AddView(edtNewField);
        addRow.AddView(btnAdd);
        root.AddView(addRow);

        var btnCatsMgr = MakeSmallBtn("🏷️ إدارة مستويات / فئات الطلاب (حفظ، تلقين، ...)", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnCatsMgr.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };
        btnCatsMgr.Click += (s, e) => OpenManageStudentCategoriesDialog();
        root.AddView(btnCatsMgr);

        var listScroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(360))
        };
        var listHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        listHost.SetPadding(0, Dp(8), 0, Dp(12));
        listScroll.AddView(listHost);
        root.AddView(listScroll);

        void RenderFields()
        {
            listHost.RemoveAllViews();
            var reqSet = AppDatabase.GetRequiredFields(_prefs);
            var quranSet = AppDatabase.GetQuranFields(_prefs);
            var fixedMap = AppDatabase.GetFixedFieldConfigs(_prefs);
            var fields = _db.GetDynamicFields();

            for (int i = 0; i < fields.Count; i++)
            {
                string f = fields[i];
                var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                row.SetGravity(GravityFlags.CenterVertical);
                row.SetPadding(Dp(6), Dp(6), Dp(6), Dp(6));

                var rBg = new GradientDrawable();
                rBg.SetCornerRadius(Dp(8));
                rBg.SetColor(Color.ParseColor(ColStudentItemBg));
                rBg.SetStroke(1, Color.ParseColor(ColStudentItemBorder));
                row.Background = rBg;
                row.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) };

                var tags = new List<string>();
                if (reqSet.Contains(f)) tags.Add("إجباري");
                if (quranSet.Contains(f)) tags.Add("قرآني");
                if (fixedMap.TryGetValue(f, out var fCfg) && !string.IsNullOrWhiteSpace(fCfg.Value))
                    tags.Add(fCfg.OverrideStudent ? $"ثابت: {fCfg.Value}" : $"افتراضي: {fCfg.Value}");

                string tagLine = tags.Count > 0 ? $"\n[{string.Join(" | ", tags)}]" : "";
                var tv = new TextView(this)
                {
                    Text = $"• {f}{tagLine}",
                    TextSize = 13,
                    LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                };
                tv.SetTextColor(Color.ParseColor(tags.Count > 0 ? ColAccentTitle : ColText));
                row.AddView(tv);

                if (i > 0)
                {
                    var btnUp = MakeSmallBtn("⬆", IsDark ? "#232736" : "#ECEFF1", ColText);
                    btnUp.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));
                    btnUp.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(2) };
                    btnUp.Click += (s, e) => { _db.MoveDynamicField(f, -1); RenderFields(); };
                    row.AddView(btnUp);
                }

                if (i < fields.Count - 1)
                {
                    var btnDown = MakeSmallBtn("⬇", IsDark ? "#232736" : "#ECEFF1", ColText);
                    btnDown.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));
                    btnDown.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(2) };
                    btnDown.Click += (s, e) => { _db.MoveDynamicField(f, 1); RenderFields(); };
                    row.AddView(btnDown);
                }

                var btnEd = MakeSmallBtn("تعديل", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
                btnEd.SetPadding(Dp(9), Dp(4), Dp(9), Dp(4));
                btnEd.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(2) };
                btnEd.Click += (s, e) => ShowEditFieldDialog(f, RenderFields);
                row.AddView(btnEd);

                listHost.AddView(row);
            }
        }

        btnAdd.Click += (s, e) =>
        {
            string newF = (edtNewField.Text ?? "").Replace(":", "").Replace("*", "").Replace("_", "").Trim();
            if (_db.AddDynamicField(newF))
            {
                if (_prefs.Contains("PrintableFields"))
                {
                    var pSet = AppDatabase.GetPrintableFields(_prefs, _db.GetDynamicFields());
                    pSet.Add(newF);
                    AppDatabase.SetPrintableFields(_prefs, pSet);
                }
                edtNewField.Text = "";
                RenderFields();
                ShowToast($"✅ تمت إضافة القسم ({newF})");
            }
        };

        RenderFields();

        NewDialog()
            .SetTitle("🗂️ أقسام البطاقة وإعداداتها")
            .SetView(root)
            .SetNegativeButton("رجوع", (s, e) => OpenAdvancedOptionsDialog())
            .Show();
    }

    // ------------------------------------------------------------
    // الفئة 2: التقويم الهجري (±2 يوم) والغياب وتواريخ الإضافة
    // ------------------------------------------------------------
    private void OpenAdvCalendarAbsenceCategoryDialog()
    {
        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(14));

        var tvHTitle = MakeCardTitle("🌙 ضبط التقويم الهجري (حسب رؤية الهلال)");
        box.AddView(tvHTitle);

        var tvHPreview = new TextView(this) { TextSize = 13 };
        tvHPreview.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvHPreview.SetTypeface(null, TypefaceStyle.Bold);
        tvHPreview.SetPadding(0, Dp(4), 0, Dp(8));

        var offRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        int[] offsets = { -2, -1, 0, 1, 2 };
        var offBtns = new Button[offsets.Length];

        void RefreshOffsetButtons()
        {
            int cur = ArabicHelper.HijriDayOffset;
            for (int i = 0; i < offsets.Length; i++)
            {
                bool active = cur == offsets[i];
                var bg = new GradientDrawable();
                bg.SetCornerRadius(Dp(8));
                bg.SetColor(active ? Color.ParseColor("#1B5E20") : Color.ParseColor(IsDark ? "#232736" : "#ECEFF1"));
                offBtns[i].Background = bg;
                offBtns[i].SetTextColor(active ? Color.White : Color.ParseColor(ColText));
            }
            tvHPreview.Text = $"👁️ تاريخ اليوم الهجري: {ArabicHelper.ToHijriFull(DateTime.Now)}";
        }

        for (int i = 0; i < offsets.Length; i++)
        {
            int val = offsets[i];
            string lbl = val == 0 ? "تلقائي" : (val > 0 ? $"+{val}" : val.ToString(CultureInfo.InvariantCulture));
            var b = MakeSmallBtn(lbl, IsDark ? "#232736" : "#ECEFF1", ColText);
            b.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            {
                LeftMargin = i > 0 ? Dp(2) : 0,
                RightMargin = i < offsets.Length - 1 ? Dp(2) : 0
            };
            b.Click += (s, e) =>
            {
                _prefs.Edit()?.PutInt("HijriDayOffset", val)?.Apply();
                ArabicHelper.HijriDayOffset = val;
                RefreshOffsetButtons();
                UpdateHeaderDisplays();
                RefreshCurrentTab();
            };
            offBtns[i] = b;
            offRow.AddView(b);
        }

        box.AddView(offRow);
        box.AddView(tvHPreview);
        RefreshOffsetButtons();

        var tvHNote = new TextView(this)
        {
            Text = "تُطبَّق الإزاحة تلقائياً على العرض والتقارير والقوالب وتحليل التواريخ الهجرية في البطاقات.",
            TextSize = 11
        };
        tvHNote.SetTextColor(Color.ParseColor(ColTextSub));
        tvHNote.SetPadding(0, 0, 0, Dp(12));
        box.AddView(tvHNote);

        var secAbs = MakeSubSectionBox("📅 احتساب الغياب وتواريخ الإضافة");
        int curAbsMode = AppDatabase.GetAbsenceStartMode(_prefs);
        var btnAbsMode = MakeActionBtn($"احتساب الغياب: {AbsenceStartModeLabels[curAbsMode]}", "#1565C0");
        btnAbsMode.Click += (s, e) =>
        {
            int selected = AppDatabase.GetAbsenceStartMode(_prefs);
            NewDialog()
                .SetTitle("اختر بداية احتساب الغياب لكل طالب")
                .SetSingleChoiceItems(AbsenceStartModeLabels, selected, (d, args) =>
                {
                    _prefs.Edit()?
                        .PutInt("AbsenceStartMode", args.Which)?
                        .PutBoolean("CountAbsenceFromFirstAttendance", args.Which == 1)?
                        .Apply();
                    btnAbsMode.Text = $"احتساب الغياب: {AbsenceStartModeLabels[args.Which]}";
                    ShowToast($"تم الاعتماد: {AbsenceStartModeLabels[args.Which]}");
                    (d as Dialog)?.Dismiss();
                })
                .SetNegativeButton("إلغاء", (d, args) => { })
                .Show();
        };
        secAbs.AddView(btnAbsMode);

        var btnManageAddedDates = MakeActionBtn("🗓️ تعديل تواريخ إضافة الطلاب (AddedDate)", "#0277BD");
        btnManageAddedDates.Click += (s, e) => OpenManageStudentAddedDatesDialog();
        secAbs.AddView(btnManageAddedDates);

        box.AddView(secAbs);
        scroll.AddView(box);

        NewDialog()
            .SetTitle("📅 التقويم الهجري والغياب")
            .SetView(scroll)
            .SetNegativeButton("رجوع", (s, e) => OpenAdvancedOptionsDialog())
            .Show();
    }

    // ------------------------------------------------------------
    // الفئة 3: صيغة التسميع والمراجعة
    // ------------------------------------------------------------
    private void OpenAdvRecitationCategoryDialog()
    {
        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(14));

        int curPrintMode = AppDatabase.GetRecitationPrintMode(_prefs);
        var btnPrintMode = MakeActionBtn($"طريقة الطباعة: {PrintModeLabels[curPrintMode]}", "#00695C");
        int curFmtStyle = AppDatabase.GetRecitationFormatStyle(_prefs);
        var btnFmtPreset = MakeActionBtn($"الصيغة الجاهزة: {OfficialFormatStyleLabels[curFmtStyle]}", "#2E7D32");
        var edtCustomFmt = MakeEditText(
            "قالب مخصص (اختياري): {السورة} {البداية} إلى {النهاية}",
            AppDatabase.GetRecitationCustomTemplate(_prefs));

        var tvFmtPreview = new TextView(this) { TextSize = 12 };
        tvFmtPreview.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvFmtPreview.SetPadding(Dp(6), Dp(6), Dp(6), Dp(2));

        void RefreshRecitationPreview()
        {
            int pm = AppDatabase.GetRecitationPrintMode(_prefs);
            int fs = AppDatabase.GetRecitationFormatStyle(_prefs);
            string custom = edtCustomFmt.Text?.Trim() ?? "";
            string sample = QuranParser.FormatSurahRange(38, 57, 65, "", fs, pm, custom);
            tvFmtPreview.Text = $"👁️ معاينة مباشرة: {sample}";
        }

        btnPrintMode.Click += (s, e) =>
        {
            int cur = AppDatabase.GetRecitationPrintMode(_prefs);
            NewDialog()
                .SetTitle("طريقة طباعة التسميع والمراجعة")
                .SetSingleChoiceItems(PrintModeLabels, cur, (d, args) =>
                {
                    _prefs.Edit()?.PutInt("RecitationPrintMode", args.Which)?.Apply();
                    btnPrintMode.Text = $"طريقة الطباعة: {PrintModeLabels[args.Which]}";
                    RefreshRecitationPreview();
                    (d as Dialog)?.Dismiss();
                })
                .SetNegativeButton("إلغاء", (d, args) => { })
                .Show();
        };

        btnFmtPreset.Click += (s, e) =>
        {
            int cur = AppDatabase.GetRecitationFormatStyle(_prefs);
            NewDialog()
                .SetTitle("اختر الصيغة الرسمية لعرض التسميع")
                .SetSingleChoiceItems(OfficialFormatStyleLabels, cur, (d, args) =>
                {
                    _prefs.Edit()?.PutInt("RecitationFormatStyle", args.Which)?.Apply();
                    btnFmtPreset.Text = $"الصيغة الجاهزة: {OfficialFormatStyleLabels[args.Which]}";
                    RefreshRecitationPreview();
                    (d as Dialog)?.Dismiss();
                })
                .SetNegativeButton("إلغاء", (d, args) => { })
                .Show();
        };

        edtCustomFmt.TextChanged += (s, e) => RefreshRecitationPreview();

        box.AddView(btnPrintMode);
        box.AddView(btnFmtPreset);

        var tvCustomFmtLbl = new TextView(this)
        {
            Text = "قالب التسميع المخصص ({السورة} ، {البداية} ، {النهاية}):",
            TextSize = 12
        };
        tvCustomFmtLbl.SetTextColor(Color.ParseColor(ColTextSub));
        tvCustomFmtLbl.SetPadding(0, Dp(6), 0, 0);
        box.AddView(tvCustomFmtLbl);
        box.AddView(edtCustomFmt);
        box.AddView(tvFmtPreview);
        RefreshRecitationPreview();

        var tvFmtFieldsLbl = new TextView(this)
        {
            Text = "الأقسام القرآنية التي يُطبّق عليها توحيد الصيغة:",
            TextSize = 13
        };
        tvFmtFieldsLbl.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvFmtFieldsLbl.SetTypeface(null, TypefaceStyle.Bold);
        tvFmtFieldsLbl.SetPadding(0, Dp(8), 0, Dp(2));
        box.AddView(tvFmtFieldsLbl);

        var fmtFieldsSet = AppDatabase.GetFormattedQuranFields(_prefs);
        foreach (var qf in AppDatabase.GetQuranFields(_prefs).ToList())
        {
            string capturedQf = qf;
            var cb = new CheckBox(this) { Text = qf, Checked = fmtFieldsSet.Contains(qf) };
            cb.SetTextColor(Color.ParseColor(ColText));
            cb.CheckedChange += (s, e) =>
            {
                var curSet = AppDatabase.GetFormattedQuranFields(_prefs);
                if (e.IsChecked) curSet.Add(capturedQf);
                else curSet.Remove(capturedQf);
                _prefs.Edit()?.PutString("FormattedQuranFields", string.Join("|", curSet))?.Apply();
            };
            box.AddView(cb);
        }

        var btnReformatAll = MakeActionBtn("🔄 إعادة تنسيق جميع السجلات السابقة", "#4527A0");
        btnReformatAll.Click += (s, e) =>
        {
            _prefs.Edit()?.PutString("RecitationCustomTemplate", edtCustomFmt.Text?.Trim() ?? "")?.Apply();
            ConfirmCriticalAction(
                "تأكيد إعادة تنسيق كل السجلات",
                "سيتم تطبيق صيغة التسميع وطريقة الطباعة والقيم الثابتة الحالية على جميع السجلات المحفوظة سابقاً. هل تريد المتابعة؟",
                "نعم، أعد التنسيق",
                () =>
                {
                    var loading = ShowLoadingDialog("⏳ جاري إعادة تنسيق جميع السجلات...");
                    Task.Run(() =>
                    {
                        int count = 0;
                        Exception? err = null;
                        try { count = _db.ReformatAllAttendanceRecords(this); }
                        catch (Exception ex) { err = ex; }

                        RunOnUiThread(() =>
                        {
                            try { loading.Dismiss(); } catch { }
                            RefreshCurrentTab();
                            ShowToast(err != null ? $"خطأ: {err.Message}" : $"✅ تم إعادة تنسيق {count} سجل بنجاح", ToastLength.Long);
                        });
                    });
                });
        };
        box.AddView(btnReformatAll);
        scroll.AddView(box);

        NewDialog()
            .SetTitle("📖 صيغة التسميع والمراجعة")
            .SetView(scroll)
            .SetPositiveButton("حفظ", (s, e) =>
            {
                _prefs.Edit()?.PutString("RecitationCustomTemplate", edtCustomFmt.Text?.Trim() ?? "")?.Apply();
                ShowToast("✅ تم حفظ صيغة التسميع");
                OpenAdvancedOptionsDialog();
            })
            .SetNegativeButton("رجوع", (s, e) => OpenAdvancedOptionsDialog())
            .Show();
    }

    // ------------------------------------------------------------
    // الفئة 4: القوالب والنماذج وقوالب الشهادات الخارجية (HTML -> PDF)
    // ------------------------------------------------------------
    private void OpenAdvTemplatesCategoryDialog()
    {
        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(12), Dp(10), Dp(12), Dp(14));

        var secCerts = MakeSubSectionBox("📜 قوالب الشهادات الخارجية (.html / .zip → PDF)");

        bool showFavOnly = false;
        var tplFilterRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        tplFilterRow.SetPadding(0, 0, 0, Dp(6));

        var btnFilterAllTpl = MakeSmallBtn("📋 الكل", ColTabActiveBg, ColTabActiveTxt);
        btnFilterAllTpl.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };

        var btnFilterFavTpl = MakeSmallBtn("⭐ المفضلة", IsDark ? "#232736" : "#ECEFF1", ColText);
        btnFilterFavTpl.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };

        tplFilterRow.AddView(btnFilterAllTpl);
        tplFilterRow.AddView(btnFilterFavTpl);
        secCerts.AddView(tplFilterRow);

        var certsHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        secCerts.AddView(certsHost);

        void UpdateTplFilterButtons(int allCount, int favCount)
        {
            btnFilterAllTpl.Text = $"📋 الكل ({allCount})";
            btnFilterFavTpl.Text = $"⭐ المفضلة ({favCount})";

            var bgAll = new GradientDrawable();
            bgAll.SetCornerRadius(Dp(8));
            bgAll.SetColor(Color.ParseColor(!showFavOnly ? ColTabActiveBg : (IsDark ? "#232736" : "#ECEFF1")));
            btnFilterAllTpl.Background = bgAll;
            btnFilterAllTpl.SetTextColor(Color.ParseColor(!showFavOnly ? ColTabActiveTxt : ColText));

            var bgFav = new GradientDrawable();
            bgFav.SetCornerRadius(Dp(8));
            bgFav.SetColor(Color.ParseColor(showFavOnly ? (IsDark ? "#3E321A" : "#FFF8E1") : (IsDark ? "#232736" : "#ECEFF1")));
            btnFilterFavTpl.Background = bgFav;
            btnFilterFavTpl.SetTextColor(Color.ParseColor(showFavOnly ? (IsDark ? "#FFD54F" : "#E65100") : ColText));
        }

        void RenderCertTemplates()
        {
            certsHost.RemoveAllViews();
            var allSummaries = _db.GetCertificateTemplateSummaries(favoritesOnly: false);
            int favCount = allSummaries.Count(x => x.IsFavorite);
            UpdateTplFilterButtons(allSummaries.Count, favCount);

            var list = showFavOnly ? allSummaries.Where(x => x.IsFavorite).ToList() : allSummaries;
            if (list.Count == 0)
            {
                var tvEmpty = new TextView(this)
                {
                    Text = showFavOnly ? "لا توجد قوالب في المفضلة بعد — اضغط على أي قالب لإضافته إلى المفضلة." : "لا توجد قوالب بعد.",
                    TextSize = 12
                };
                tvEmpty.SetTextColor(Color.ParseColor(ColTextSub));
                tvEmpty.SetPadding(Dp(6), Dp(8), Dp(6), Dp(8));
                certsHost.AddView(tvEmpty);
                return;
            }

            foreach (var tpl in list)
            {
                var captured = tpl;
                var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                row.SetGravity(GravityFlags.CenterVertical);
                row.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
                var bg = new GradientDrawable();
                bg.SetCornerRadius(Dp(8));
                bg.SetColor(Color.ParseColor(tpl.IsDefault ? ColTabActiveBg : ColStudentItemBg));
                bg.SetStroke(1, Color.ParseColor(tpl.IsDefault ? ColAccentTitle : (tpl.IsFavorite ? "#C5A059" : ColStudentItemBorder)));
                row.Background = bg;
                row.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(5) };

                var textCol = new LinearLayout(this)
                {
                    Orientation = Orientation.Vertical,
                    LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                };

                string prefix = (tpl.IsDefault ? "✅ " : "📄 ") + (tpl.IsFavorite ? "⭐ " : "");
                var tvName = new TextView(this)
                {
                    Text = $"{prefix}{tpl.Name}",
                    TextSize = 13
                };
                tvName.SetTextColor(Color.ParseColor(tpl.IsDefault ? ColAccentTitle : ColText));
                tvName.SetTypeface(null, TypefaceStyle.Bold);
                textCol.AddView(tvName);

                var tags = new List<string>();
                if (tpl.IsDefault) tags.Add("افتراضي");
                if (tpl.IsFavorite) tags.Add("مفضلة");
                string subTxt = tags.Count > 0
                    ? $"{string.Join(" • ", tags)} • اضغط لعرض الخيارات"
                    : "اضغط للمفضلة أو التعيين كافتراضي أو التعديل";

                var tvSub = new TextView(this) { Text = subTxt, TextSize = 11 };
                tvSub.SetTextColor(Color.ParseColor(ColTextSub));
                textCol.AddView(tvSub);

                var tvMenu = new TextView(this) { Text = "⋮", TextSize = 16 };
                tvMenu.SetTextColor(Color.ParseColor(ColTextSub));
                tvMenu.SetPadding(Dp(8), 0, Dp(2), 0);

                row.AddView(textCol);
                row.AddView(tvMenu);

                row.Click += (s, e) =>
                {
                    var actions = new List<(string Label, Action Run)>();
                    actions.Add(("👁️ معاينة القالب", () => ShowCertificateTemplatePreviewDialog(captured, RenderCertTemplates)));
                    actions.Add((captured.IsFavorite ? "☆ إزالة من المفضلة" : "⭐ إضافة إلى المفضلة", () =>
                    {
                        _db.ToggleFavoriteCertificateTemplate(captured.Id, !captured.IsFavorite);
                        RenderCertTemplates();
                        ShowToast(!captured.IsFavorite ? "⭐ تمت الإضافة إلى المفضلة" : "تمت الإزالة من المفضلة");
                    }));
                    if (!captured.IsDefault)
                    {
                        actions.Add(("✅ تعيين كقالب افتراضي", () =>
                        {
                            _db.SetDefaultCertificateTemplate(captured.Id);
                            RenderCertTemplates();
                            ShowToast("✅ تم تعيين القالب الافتراضي");
                        }));
                    }
                    actions.Add(("✏️ تعديل القالب", () => OpenEditCertificateTemplateDialog(captured, RenderCertTemplates)));
                    if (!captured.IsBuiltIn)
                    {
                        actions.Add(("🗑️ حذف القالب", () =>
                        {
                            ConfirmCriticalAction("حذف قالب الشهادة", $"هل تريد حذف القالب ({captured.Name})؟", "نعم، احذفه", () =>
                            {
                                _db.DeleteCertificateTemplate(captured.Id);
                                RenderCertTemplates();
                            });
                        }));
                    }

                    NewDialog()
                        .SetTitle(captured.Name)
                        .SetItems(actions.Select(a => a.Label).ToArray(), (d, a) => actions[a.Which].Run())
                        .SetNegativeButton("إلغاء", (d, a) => { })
                        .Show();
                };

                certsHost.AddView(row);
            }
        }

        btnFilterAllTpl.Click += (s, e) => { showFavOnly = false; RenderCertTemplates(); };
        btnFilterFavTpl.Click += (s, e) => { showFavOnly = true; RenderCertTemplates(); };

        RenderCertTemplates();
        _onCertTemplatesChangedCallback = RenderCertTemplates;

        var btnImportCert = MakeActionBtn("📥 استيراد قالب أو عدة قوالب (.html / .zip)", "#9E7628");
        btnImportCert.Click += (s, e) =>
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("*/*");
            intent.PutExtra(Intent.ExtraAllowMultiple, true);
            intent.PutExtra(Intent.ExtraMimeTypes, new[] { "text/html", "application/zip", "application/x-zip-compressed", "text/plain", "application/octet-stream" });
            _suppressPinOnNextResume = true;
            StartActivityForResult(intent, RequestPickImportCertHtml);
        };
        secCerts.AddView(btnImportCert);

        var tvVarsHint = new TextView(this)
        {
            Text = "المتغيرات الموحدة المدعومة (بشرطة سفلية _):\n{اسم_الطالب} {رقم_الطالب} {مستوى_الطالب} {اسم_الحلقة} {شيخ_الحلقة} {اللقب} {نص_التكريم} {الفترة_الزمنية} {بداية_الفترة} {نهاية_الفترة} {مقدار_الإنجاز} {عدد_الآيات} {بداية_التسميع} {نهاية_التسميع} {المواظبة_والحضور} {نسبة_الحضور} {أيام_الحضور} {إجمالي_الأيام} {أيام_الغياب} {السورة_المتممة} {الجزء_المتمم} {درجة_الاختبار} {تقدير_الاختبار} {نطاق_الاختبار} {اليوم} {التاريخ_الهجري} {التاريخ_الميلادي} {شعار_المقرأة} {توقيع_الشيخ} {ختم_الحلقة}",
            TextSize = 11
        };
        tvVarsHint.SetTextColor(Color.ParseColor(ColTextSub));
        tvVarsHint.SetPadding(0, Dp(6), 0, 0);
        tvVarsHint.SetTextIsSelectable(true);
        secCerts.AddView(tvVarsHint);
        box.AddView(secCerts);

        var secAssets = MakeSubSectionBox("🖼️ الهوية البصرية للشهادات (الشعار / توقيع الشيخ / ختم الحلقة)");
        var assetsHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        secAssets.AddView(assetsHost);

        void RenderCertAssets()
        {
            assetsHost.RemoveAllViews();
            var items = new[]
            {
                ("🖼️ شعار المقرأة", CertificatePdfGenerator.AssetLogoFile, RequestPickCertLogo),
                ("✍️ توقيع الشيخ", CertificatePdfGenerator.AssetSignatureFile, RequestPickCertSignature),
                ("🔖 ختم الحلقة", CertificatePdfGenerator.AssetStampFile, RequestPickCertStamp)
            };

            foreach (var (label, fileName, reqCode) in items)
            {
                bool exists = CertificatePdfGenerator.HasCertAsset(this, fileName);
                var r = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                r.SetGravity(GravityFlags.CenterVertical);
                r.SetPadding(Dp(8), Dp(7), Dp(8), Dp(7));
                var rBg = new GradientDrawable();
                rBg.SetCornerRadius(Dp(8));
                rBg.SetColor(Color.ParseColor(ColStudentItemBg));
                rBg.SetStroke(1, Color.ParseColor(exists ? ColAccentTitle : ColStudentItemBorder));
                r.Background = rBg;
                r.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) };

                var tv = new TextView(this)
                {
                    Text = $"{label}\n{(exists ? "✅ مستورد وجاهز للشهادات" : "غير مستورد بعد")}",
                    TextSize = 12,
                    LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                };
                tv.SetTextColor(Color.ParseColor(exists ? ColAccentTitle : ColText));
                r.AddView(tv);

                string capFile = fileName;
                int capReq = reqCode;
                var btnPickImg = MakeSmallBtn(exists ? "تغيير" : "📥 استيراد", "#1565C0", "#FFFFFF");
                btnPickImg.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(4) };
                btnPickImg.Click += (s, e) =>
                {
                    var imgIntent = new Intent(Intent.ActionOpenDocument);
                    imgIntent.AddCategory(Intent.CategoryOpenable);
                    imgIntent.SetType("image/*");
                    _suppressPinOnNextResume = true;
                    StartActivityForResult(imgIntent, capReq);
                };
                r.AddView(btnPickImg);

                if (exists)
                {
                    var btnRemImg = MakeSmallBtn("🗑️", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");
                    btnRemImg.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
                    btnRemImg.Click += (s, e) =>
                    {
                        CertificatePdfGenerator.DeleteCertAsset(this, capFile);
                        RenderCertAssets();
                        ShowToast($"تم حذف {label}");
                    };
                    r.AddView(btnRemImg);
                }

                assetsHost.AddView(r);
            }
        }
        RenderCertAssets();
        _onCertAssetsChangedCallback = RenderCertAssets;
        box.AddView(secAssets);

        var secCards = MakeSubSectionBox("📋 قوالب بطاقات الحضور والاستئذان الجاهزة");
        var lblAtt = new TextView(this) { Text = "قالب بطاقة الحضور المزخرفة ({اليوم} {التاريخ_الميلادي} {التاريخ_الهجري} {اسم_الحلقة} {شيخ_الحلقة}):", TextSize = 12 };
        lblAtt.SetTextColor(Color.ParseColor(ColTextSub));
        string curAttTpl = _prefs.GetString("TemplateAttendanceCard", AppDatabase.DefaultAttendanceCardTemplate) ?? AppDatabase.DefaultAttendanceCardTemplate;
        var edtAttTpl = MakeEditText("قالب بطاقة الحضور", curAttTpl, InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edtAttTpl, 5, 10);

        var lblExc = new TextView(this) { Text = "\nقالب بطاقة الاستئذان:", TextSize = 12 };
        lblExc.SetTextColor(Color.ParseColor(ColTextSub));
        string curExcTpl = _prefs.GetString("TemplateExcuseCard", AppDatabase.DefaultExcuseCardTemplate) ?? AppDatabase.DefaultExcuseCardTemplate;
        var edtExcTpl = MakeEditText("قالب بطاقة الاستئذان", curExcTpl, InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edtExcTpl, 3, 7);

        var btnResetCards = MakeSmallBtn("↩️ استعادة القوالب الافتراضية", IsDark ? "#232736" : "#ECEFF1", ColText);
        btnResetCards.Click += (s, e) =>
        {
            edtAttTpl.Text = AppDatabase.DefaultAttendanceCardTemplate;
            edtExcTpl.Text = AppDatabase.DefaultExcuseCardTemplate;
            ShowToast("تمت استعادة النصوص الافتراضية — اضغط حفظ للاعتماد");
        };

        secCards.AddView(lblAtt);
        secCards.AddView(edtAttTpl);
        secCards.AddView(lblExc);
        secCards.AddView(edtExcTpl);
        secCards.AddView(btnResetCards);
        box.AddView(secCards);

        scroll.AddView(box);

        var tplDlg = NewDialog()
            .SetTitle("📋 القوالب وقوالب الشهادات")
            .SetView(scroll)
            .SetPositiveButton("حفظ القوالب", (s, e) =>
            {
                _onCertTemplatesChangedCallback = null;
                _prefs.Edit()?
                    .PutString("TemplateAttendanceCard", edtAttTpl.Text ?? "")?
                    .PutString("TemplateExcuseCard", edtExcTpl.Text ?? "")?
                    .Apply();
                ShowToast("✅ تم حفظ قوالب البطاقات");
                OpenAdvancedOptionsDialog();
            })
            .SetNegativeButton("رجوع", (s, e) => { _onCertTemplatesChangedCallback = null; OpenAdvancedOptionsDialog(); })
            .Create();
        tplDlg.DismissEvent += (s, e) => { _onCertTemplatesChangedCallback = null; _onCertAssetsChangedCallback = null; };
        tplDlg.Show();
    }

    private void ShowCertificateTemplatePreviewDialog(CertificateTemplateRecord tpl, Action? onChanged = null)
    {
        var fullTpl = string.IsNullOrEmpty(tpl.HtmlContent) ? (_db.GetCertificateTemplateById(tpl.Id) ?? tpl) : tpl;
        var fixedMapPrev = AppDatabase.GetFixedFieldConfigs(_prefs);
        string sampleHalaqa = IsFieldConfiguredFixed(fixedMapPrev, "اسم الحلقة", out var hVal) && !string.IsNullOrWhiteSpace(hVal) ? hVal : "حلقة القرآن الكريم";
        string sampleSheikh = IsFieldConfiguredFixed(fixedMapPrev, "شيخ الحلقة", out var sVal) && !string.IsNullOrWhiteSpace(sVal) ? sVal : "الشيخ المعلّم";
        var sampleData = new CertificateData
        {
            StudentName = "محمد أحمد عبدالله",
            StudentLevel = "الحفظ والإتقان",
            HalaqaName = sampleHalaqa,
            SheikhName = sampleSheikh,
            RankTitle = "🏆 المركز الأول",
            BodyText = "وذلك نظير اجتهاده المبارك وتفوّقه في الحفظ والمراجعة وإتقان التلاوة خلال الفترة المحددة، سائلين الله له دوام التوفيق.",
            PeriodText = "1 جمادى الآخرة – 30 جمادى الآخرة 1448 هـ",
            VersesText = "120 آية مسمّعة",
            AttendanceText = "98% (24 من 25 يوماً)",
            StartRecitation = "النبأ (1)",
            EndRecitation = "الطارق (17)",
            HijriDate = ArabicHelper.ToHijriFull(DateTime.Now),
            GregorianDate = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DayName = ArabicHelper.GetArabicDayName(DateTime.Now),
            ShowPeriod = true,
            ShowVerses = true,
            ShowAttendance = true,
            EnableDecoration = true,
            LogoDataUri = CertificatePdfGenerator.GetCertAssetDataUri(this, CertificatePdfGenerator.AssetLogoFile),
            SignatureDataUri = CertificatePdfGenerator.GetCertAssetDataUri(this, CertificatePdfGenerator.AssetSignatureFile),
            StampDataUri = CertificatePdfGenerator.GetCertAssetDataUri(this, CertificatePdfGenerator.AssetStampFile),
            ShowLogo = CertificatePdfGenerator.HasCertAsset(this, CertificatePdfGenerator.AssetLogoFile),
            ShowSignature = CertificatePdfGenerator.HasCertAsset(this, CertificatePdfGenerator.AssetSignatureFile),
            ShowStamp = CertificatePdfGenerator.HasCertAsset(this, CertificatePdfGenerator.AssetStampFile)
        };

        string rendered = CertificatePdfGenerator.RenderHtml(fullTpl.HtmlContent, sampleData, this);

        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));

        var wv = new WebView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(240))
        };
        wv.Settings.AllowFileAccess = true;
        wv.Settings.LoadWithOverviewMode = true;
        wv.Settings.UseWideViewPort = true;
        wv.Settings.BuiltInZoomControls = false;
        wv.Settings.DisplayZoomControls = false;
        wv.Settings.TextZoom = 100;
        wv.SetBackgroundColor(Color.Transparent);
        wv.HorizontalScrollBarEnabled = false;
        wv.VerticalScrollBarEnabled = false;
        wv.Post(() =>
        {
            int w = wv.Width;
            if (w > 0) wv.SetInitialScale(Math.Clamp((int)Math.Floor(w * 100.0 / 842.0), 25, 100));
            wv.LoadDataWithBaseURL(CertificatePdfGenerator.AssetBaseUrl, rendered, "text/html", "UTF-8", null);
        });
        box.AddView(wv);

        void CleanupWv()
        {
            try { wv.StopLoading(); wv.LoadUrl("about:blank"); wv.Destroy(); } catch { }
        }

        var dlg = NewDialog()
            .SetTitle($"👁️ معاينة: {fullTpl.Name}")
            .SetView(box)
            .SetPositiveButton("✏️ تعديل التصميم", (s, e) =>
            {
                CleanupWv();
                OpenEditCertificateTemplateDialog(fullTpl, () => onChanged?.Invoke());
            })
            .SetNeutralButton("✅ تعيين كافتراضي", (s, e) =>
            {
                CleanupWv();
                _db.SetDefaultCertificateTemplate(fullTpl.Id);
                onChanged?.Invoke();
                ShowToast("✅ تم تعيين القالب الافتراضي");
            })
            .SetNegativeButton("إغلاق", (s, e) => CleanupWv())
            .Create();
        dlg.DismissEvent += (s, e) => CleanupWv();
        dlg.Show();
    }

    private void OpenEditCertificateTemplateDialog(CertificateTemplateRecord tpl, Action onSaved)
    {
        if (string.IsNullOrEmpty(tpl.HtmlContent))
            tpl = _db.GetCertificateTemplateById(tpl.Id) ?? tpl;
        var cfg = CertificatePdfGenerator.ExtractVisualConfig(tpl.HtmlContent);
        int chosenTheme = Math.Clamp(cfg.ThemeIndex, 0, CertificatePdfGenerator.ThemeNames.Length - 1);

        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(12));

        var edtName = MakeEditText("اسم القالب", tpl.Name);
        box.AddView(edtName);

        var btnTheme = MakeSmallBtn($"🎨 ثيم الألوان: {CertificatePdfGenerator.ThemeNames[chosenTheme]}", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnTheme.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(8) };
        btnTheme.Click += (s, e) =>
        {
            NewDialog()
                .SetTitle("اختر ثيم ألوان الشهادة")
                .SetItems(CertificatePdfGenerator.ThemeNames, (d, a) =>
                {
                    chosenTheme = a.Which;
                    btnTheme.Text = $"🎨 ثيم الألوان: {CertificatePdfGenerator.ThemeNames[chosenTheme]}";
                })
                .Show();
        };
        box.AddView(btnTheme);

        var lblTexts = new TextView(this) { Text = "\n✍️ النصوص والعناوين الثابتة في الشهادة:", TextSize = 13 };
        lblTexts.SetTextColor(Color.ParseColor(ColAccentTitle));
        lblTexts.SetTypeface(null, TypefaceStyle.Bold);
        box.AddView(lblTexts);

        var edtVerse = MakeEditText("الآية أو الحديث العلوي", cfg.TopVerse);
        var edtTitle = MakeEditText("العنوان الرئيسي (مثل: شهادة شكر وتقدير)", cfg.MainTitle);
        var edtIntro = MakeEditText("جملة التقديم قبل اسم الطالب", cfg.IntroLine);
        var edtTeacherLbl = MakeEditText("تسمية خانة الشيخ (مثل: معلم / شيخ الحلقة)", cfg.TeacherLabel);
        var edtDateLbl = MakeEditText("تسمية خانة التاريخ (مثل: تاريخ الإصدار)", cfg.DateLabel);

        var lblSeal = new TextView(this) { Text = "\n🏅 نص الختم الدائري (3 أسطر قصيرة):", TextSize = 12 };
        lblSeal.SetTextColor(Color.ParseColor(ColAccentTitle));
        var sealRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var edtS1 = MakeEditText("سطر 1", cfg.SealLine1);
        var edtS2 = MakeEditText("سطر 2", cfg.SealLine2);
        var edtS3 = MakeEditText("سطر 3", cfg.SealLine3);
        edtS1.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(2), TopMargin = Dp(4) };
        edtS2.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 0.8f) { LeftMargin = Dp(2), RightMargin = Dp(2), TopMargin = Dp(4) };
        edtS3.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 0.9f) { RightMargin = Dp(2), TopMargin = Dp(4) };
        sealRow.AddView(edtS1);
        sealRow.AddView(edtS2);
        sealRow.AddView(edtS3);

        var lblVis = new TextView(this) { Text = "\n🎛️ العناصر الظاهرة في التصميم:", TextSize = 13 };
        lblVis.SetTextColor(Color.ParseColor(ColAccentTitle));
        lblVis.SetTypeface(null, TypefaceStyle.Bold);

        var swHalaqa = MakeSwitch("إظهار شارة اسم الحلقة في الأعلى", cfg.ShowHalaqaPill);
        var swStats = MakeSwitch("إظهار شريط الإحصائيات (الفترة / الإنجاز / الحضور)", cfg.ShowStatsStrip);
        var swSeal = MakeSwitch("إظهار الختم الدائري في الأسفل", cfg.ShowSeal);
        var swFooter = MakeSwitch("إظهار تذييل التوقيع وتاريخ الإصدار", cfg.ShowFooter);

        box.AddView(edtVerse);
        box.AddView(edtTitle);
        box.AddView(edtIntro);
        box.AddView(edtTeacherLbl);
        box.AddView(edtDateLbl);
        box.AddView(lblSeal);
        box.AddView(sealRow);
        box.AddView(lblVis);
        box.AddView(swHalaqa);
        box.AddView(swStats);
        box.AddView(swSeal);
        box.AddView(swFooter);

        AlertDialog? visualDlg = null;
        var btnRawHtml = MakeSmallBtn("</> تعديل الكود المصدري HTML (للمتقدمين)", IsDark ? "#232736" : "#ECEFF1", ColTextSub);
        btnRawHtml.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(10) };
        btnRawHtml.Click += (s, e) =>
        {
            visualDlg?.Dismiss();
            OpenRawHtmlCertificateEditorDialog(tpl, onSaved);
        };
        box.AddView(btnRawHtml);

        scroll.AddView(box);

        visualDlg = NewDialog()
            .SetTitle($"🎨 تخصيص تصميم الشهادة: {tpl.Name}")
            .SetView(scroll)
            .SetPositiveButton("💾 حفظ التصميم", (s, e) =>
            {
                var updatedCfg = new CertificateVisualConfig
                {
                    ThemeIndex = chosenTheme,
                    TopVerse = edtVerse.Text?.Trim() ?? cfg.TopVerse,
                    MainTitle = edtTitle.Text?.Trim() ?? cfg.MainTitle,
                    IntroLine = edtIntro.Text?.Trim() ?? cfg.IntroLine,
                    TeacherLabel = edtTeacherLbl.Text?.Trim() ?? cfg.TeacherLabel,
                    DateLabel = edtDateLbl.Text?.Trim() ?? cfg.DateLabel,
                    SealLine1 = edtS1.Text?.Trim() ?? cfg.SealLine1,
                    SealLine2 = edtS2.Text?.Trim() ?? cfg.SealLine2,
                    SealLine3 = edtS3.Text?.Trim() ?? cfg.SealLine3,
                    ShowHalaqaPill = swHalaqa.Checked,
                    ShowStatsStrip = swStats.Checked,
                    ShowSeal = swSeal.Checked,
                    ShowFooter = swFooter.Checked
                };
                string n = string.IsNullOrWhiteSpace(edtName.Text) ? tpl.Name : edtName.Text.Trim();
                bool isBuiltInDefault = tpl.IsBuiltIn;
                string newHtml;
                if (isBuiltInDefault)
                {
                    newHtml = CertificatePdfGenerator.BuildHtmlFromVisualConfig(updatedCfg);
                }
                else
                {
                    newHtml = CertificatePdfGenerator.ApplyThemePaletteToTemplateHtml(tpl.HtmlContent ?? "", chosenTheme);
                    string cfgJson = System.Text.Json.JsonSerializer.Serialize(updatedCfg).Replace("-->", "");
                    newHtml = System.Text.RegularExpressions.Regex.Replace(
                        newHtml,
                        @"<!--CERT_CFG:.*?-->",
                        $"<!--CERT_CFG:{cfgJson}-->",
                        System.Text.RegularExpressions.RegexOptions.Singleline);
                }
                _db.UpdateCertificateTemplate(tpl.Id, n, newHtml);
                onSaved();
                ShowToast("✅ تم حفظ تصميم الشهادة بنجاح");
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Create();

        visualDlg.Show();
    }

    private void OpenRawHtmlCertificateEditorDialog(CertificateTemplateRecord tpl, Action onSaved)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(10));

        var edtName = MakeEditText("اسم القالب", tpl.Name);
        var edtHtml = MakeEditText("كود HTML للشهادة", tpl.HtmlContent, InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edtHtml, 8, 14);
        box.AddView(edtName);
        box.AddView(edtHtml);

        NewDialog()
            .SetTitle($"</> الكود المصدري: {tpl.Name}")
            .SetView(box)
            .SetPositiveButton("حفظ", (s, e) =>
            {
                string n = string.IsNullOrWhiteSpace(edtName.Text) ? tpl.Name : edtName.Text.Trim();
                string h = string.IsNullOrWhiteSpace(edtHtml.Text) ? tpl.HtmlContent : edtHtml.Text;
                _db.UpdateCertificateTemplate(tpl.Id, n, h);
                onSaved();
                ShowToast("✅ تم تحديث كود القالب");
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    // ------------------------------------------------------------
    // الفئة 5: التحقق الذكي والمدقق الإملائي والرد الآلي
    // ------------------------------------------------------------
    private void OpenAdvSmartRulesCategoryDialog()
    {
        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(14));

        var secCardBtns = MakeSubSectionBox("🎛️ أزرار البطاقات السريعة في الكشف اليومي");

        bool showCongrats = _prefs.GetBoolean("ShowSurahCongratsBox", true);
        var swShowCongrats = MakeSwitch("🎉 إظهار صندوق التهنئة والشهادة عند إتمام سورة", showCongrats);
        secCardBtns.AddView(swShowCongrats);

        int[] minVerseOpts = { 0, 15, 20, 30, 50 };
        string[] minVerseLabels = { "جميع السور (بما فيها القصار)", "السور ذات 15 آية فأكثر", "السور ذات 20 آية فأكثر", "السور ذات 30 آية فأكثر", "السور ذات 50 آية فأكثر" };
        int curMinV = _prefs.GetInt("SurahCongratsMinVerses", 0);
        int curMinIdx = Math.Max(0, Array.IndexOf(minVerseOpts, curMinV));
        var btnMinV = MakeSmallBtn($"📏 نطاق التهنئة: {minVerseLabels[curMinIdx]}", IsDark ? "#232736" : "#ECEFF1", ColText);
        btnMinV.Visibility = showCongrats ? ViewStates.Visible : ViewStates.Gone;
        btnMinV.Click += (s, e) =>
        {
            NewDialog()
                .SetTitle("اختر السور التي يظهر لها صندوق التهنئة")
                .SetItems(minVerseLabels, (d, a) =>
                {
                    _prefs.Edit()?.PutInt("SurahCongratsMinVerses", minVerseOpts[a.Which])?.Apply();
                    btnMinV.Text = $"📏 نطاق التهنئة: {minVerseLabels[a.Which]}";
                    RefreshDailySheet();
                })
                .Show();
        };
        swShowCongrats.CheckedChange += (s, e) =>
        {
            _prefs.Edit()?.PutBoolean("ShowSurahCongratsBox", e.IsChecked)?.Apply();
            btnMinV.Visibility = e.IsChecked ? ViewStates.Visible : ViewStates.Gone;
            RefreshDailySheet();
        };
        secCardBtns.AddView(btnMinV);

        var swShowFollowUp = MakeSwitch("💬 إظهار زر المتابعة عبر واتساب للغياب المتتالي", _prefs.GetBoolean("ShowAbsenceFollowUpBtn", true));
        swShowFollowUp.CheckedChange += (s, e) =>
        {
            _prefs.Edit()?.PutBoolean("ShowAbsenceFollowUpBtn", e.IsChecked)?.Apply();
            RefreshDailySheet();
        };
        secCardBtns.AddView(swShowFollowUp);

        var swShowPromo = MakeSwitch("🎓 إظهار اقتراح ترقية مستوى الطالب تلقائياً عند الإتمام", _prefs.GetBoolean("ShowPromotionSuggestion", true));
        swShowPromo.CheckedChange += (s, e) =>
        {
            _prefs.Edit()?.PutBoolean("ShowPromotionSuggestion", e.IsChecked)?.Apply();
            RefreshDailySheet();
        };
        secCardBtns.AddView(swShowPromo);
        box.AddView(secCardBtns);

        var swTajweedSpell = MakeSwitch(
            "✍️ مدقق إملائي تلقائي لخانة التجويد (يصحح الكلمات الخاطئة فقط)",
            _prefs.GetBoolean("DevTajweedSpellCheck", true));
        swTajweedSpell.CheckedChange += (s, e) =>
            _prefs.Edit()?.PutBoolean("DevTajweedSpellCheck", e.IsChecked)?.Apply();
        box.AddView(swTajweedSpell);

        var tajBtnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var btnCustomTajDict = MakeSmallBtn("📖 مصطلحات مخصصة", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnCustomTajDict.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4), TopMargin = Dp(4) };
        btnCustomTajDict.Click += (s, e) => OpenCustomTajweedDictDialog();

        var btnFixOldTaj = MakeSmallBtn("✨ تصحيح القديم الآن", ColTabActiveBg, ColTabActiveTxt);
        btnFixOldTaj.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4), TopMargin = Dp(4) };
        btnFixOldTaj.Click += (s, e) =>
        {
            var loading = ShowLoadingDialog("⏳ جاري تصحيح إملاء التجويد في السجلات السابقة...");
            Task.Run(() =>
            {
                int n = _db.SpellCheckAllTajweedRecords(this);
                RunOnUiThread(() =>
                {
                    try { loading.Dismiss(); } catch { }
                    RefreshCurrentTab();
                    ShowToast(n > 0 ? $"✅ تم تصحيح إملاء التجويد في {n} سجل سابق" : "جميع سجلات التجويد سليمة إملائياً بالفعل", ToastLength.Long);
                });
            });
        };
        tajBtnRow.AddView(btnCustomTajDict);
        tajBtnRow.AddView(btnFixOldTaj);
        box.AddView(tajBtnRow);

        var swFuzzyHeaders = MakeSwitch(
            "التسامح الإملائي لعناوين الأقسام بدون نقطتين",
            _prefs.GetBoolean("DevFuzzyHeaders", false));
        swFuzzyHeaders.CheckedChange += (s, e) =>
            _prefs.Edit()?.PutBoolean("DevFuzzyHeaders", e.IsChecked)?.Apply();
        box.AddView(swFuzzyHeaders);

        var swSenderMismatch = MakeSwitch(
            "فحص تطابق اسم البطاقة مع المرسل (يراعي الأرقام المشتركة)",
            _prefs.GetBoolean("DevCheckSenderMismatch", false));
        swSenderMismatch.CheckedChange += (s, e) =>
            _prefs.Edit()?.PutBoolean("DevCheckSenderMismatch", e.IsChecked)?.Apply();
        box.AddView(swSenderMismatch);

        var swIncompleteRange = MakeSwitch(
            "تحويل نطاق الآيات الناقص مثل ص(60»» لصندوق المراجعة",
            _prefs.GetBoolean("DevCheckIncompleteRange", true));
        swIncompleteRange.CheckedChange += (s, e) =>
            _prefs.Edit()?.PutBoolean("DevCheckIncompleteRange", e.IsChecked)?.Apply();
        box.AddView(swIncompleteRange);

        var swSurahJump = MakeSwitch(
            "تحويل القفزة الكبيرة بين السور (> 5 سور) للمراجعة",
            _prefs.GetBoolean("DevCheckSurahJump", false));
        swSurahJump.CheckedChange += (s, e) =>
            _prefs.Edit()?.PutBoolean("DevCheckSurahJump", e.IsChecked)?.Apply();
        box.AddView(swSurahJump);

        bool seqEnabled = _prefs.GetBoolean("DevCheckSurahSequence", true);
        var swSurahSeq = MakeSwitch("تنبيه عدم إكمال السورة أو تخطّي/تكرار/عكس مسار السور", seqEnabled);
        box.AddView(swSurahSeq);

        var swAutoReplySeq = MakeSwitch("↪ تفعيل الرد الآلي لهذا التنبيه في المجموعة", _prefs.GetBoolean("AutoReplySurahSequence", false));
        swAutoReplySeq.SetPadding(Dp(18), Dp(4), 0, Dp(6));
        swAutoReplySeq.Visibility = seqEnabled ? ViewStates.Visible : ViewStates.Gone;
        box.AddView(swAutoReplySeq);

        var swAutoReply = MakeSwitch("الرد التلقائي على أخطاء آيات التسميع في المجموعة", _prefs.GetBoolean("AutoReplyRecitationErrors", false));
        box.AddView(swAutoReply);

        var replyBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
        var tvTplTitle = new TextView(this) { Text = "\nقالب الرد التلقائي ({الاسم} ، {التنبيه}):", TextSize = 13 };
        tvTplTitle.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvTplTitle.SetTypeface(null, TypefaceStyle.Bold);
        replyBox.AddView(tvTplTitle);

        string defaultTpl = "⚠️ تنبيه للأخ ({الاسم}):\n{التنبيه}\nيرجى مراجعة التسميع وتصحيحه مشكوراً.";
        var edtTpl = MakeEditText("نص قالب الرد التلقائي", _prefs.GetString("TemplateAutoReply", defaultTpl) ?? defaultTpl, InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edtTpl, 3, 6);
        replyBox.AddView(edtTpl);

        void SyncReplyBoxVisibility()
        {
            bool show = (swSurahSeq.Checked && swAutoReplySeq.Checked) || swAutoReply.Checked;
            replyBox.Visibility = show ? ViewStates.Visible : ViewStates.Gone;
        }

        swSurahSeq.CheckedChange += (s, e) =>
        {
            _prefs.Edit()?.PutBoolean("DevCheckSurahSequence", e.IsChecked)?.Apply();
            swAutoReplySeq.Visibility = e.IsChecked ? ViewStates.Visible : ViewStates.Gone;
            SyncReplyBoxVisibility();
        };
        swAutoReplySeq.CheckedChange += (s, e) =>
        {
            _prefs.Edit()?.PutBoolean("AutoReplySurahSequence", e.IsChecked)?.Apply();
            SyncReplyBoxVisibility();
        };
        swAutoReply.CheckedChange += (s, e) =>
        {
            _prefs.Edit()?.PutBoolean("AutoReplyRecitationErrors", e.IsChecked)?.Apply();
            SyncReplyBoxVisibility();
        };
        SyncReplyBoxVisibility();
        box.AddView(replyBox);

        var proxiesCount = AppDatabase.GetAuthorizedProxySenders(_prefs).Count;
        var btnProxies = MakeActionBtn($"🤝 إدارة المرسلين المعتمدين بالنيابة ({proxiesCount})", "#0277BD");
        btnProxies.Click += (s, e) => OpenAuthorizedProxiesDialog();
        box.AddView(btnProxies);

        scroll.AddView(box);

        NewDialog()
            .SetTitle("🛡️ التحقق الذكي والمدقق الإملائي")
            .SetView(scroll)
            .SetPositiveButton("حفظ", (s, e) =>
            {
                _prefs.Edit()?.PutString("TemplateAutoReply", edtTpl.Text?.Trim() ?? "")?.Apply();
                ShowToast("✅ تم حفظ قواعد التحقق والمدقق");
                OpenAdvancedOptionsDialog();
            })
            .SetNegativeButton("رجوع", (s, e) => OpenAdvancedOptionsDialog())
            .Show();
    }

    private void OpenCustomTajweedDictDialog()
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(10));

        var tvHint = new TextView(this)
        {
            Text = "أضف في كل سطر مصطلحاً صحيحاً (مثل: الشاطبية) أو قاعدة تصحيح بصيغة (خطأ = صواب) مثل:\nالشاطبيه = الشاطبية",
            TextSize = 12
        };
        tvHint.SetTextColor(Color.ParseColor(ColTextSub));
        box.AddView(tvHint);

        var edt = MakeEditText("كلمة_خاطئة = التصحيح", _prefs.GetString("CustomTajweedDict", "") ?? "", InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edt, 5, 10);
        box.AddView(edt);

        NewDialog()
            .SetTitle("📖 قاموس التجويد المخصص")
            .SetView(box)
            .SetPositiveButton("حفظ", (s, e) =>
            {
                _prefs.Edit()?.PutString("CustomTajweedDict", edt.Text?.Trim() ?? "")?.Apply();
                ShowToast("✅ تم حفظ المصطلحات المخصصة للمدقق");
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void OpenAuthorizedProxiesDialog()
    {
        var scroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(320))
        };
        var host = new LinearLayout(this) { Orientation = Orientation.Vertical };
        host.SetPadding(Dp(12), Dp(8), Dp(12), Dp(12));
        scroll.AddView(host);

        void RenderProxies()
        {
            host.RemoveAllViews();
            var list = AppDatabase.GetAuthorizedProxySenders(_prefs);
            if (list.Count == 0)
            {
                var tvE = new TextView(this) { Text = "لا يوجد مرسلون معتمدون بالنيابة حالياً.", TextSize = 13 };
                tvE.SetTextColor(Color.ParseColor(ColTextSub));
                host.AddView(tvE);
                return;
            }

            foreach (var p in list)
            {
                string rawPair = p.RawPair;
                var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                row.SetGravity(GravityFlags.CenterVertical);
                row.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
                var bg = new GradientDrawable();
                bg.SetCornerRadius(Dp(8));
                bg.SetColor(Color.ParseColor(ColStudentItemBg));
                bg.SetStroke(1, Color.ParseColor(ColStudentItemBorder));
                row.Background = bg;
                row.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) };

                var tv = new TextView(this)
                {
                    Text = p.DisplayLabel,
                    TextSize = 13,
                    LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                };
                tv.SetTextColor(Color.ParseColor(ColText));
                row.AddView(tv);

                var btnDel = MakeSmallBtn("حذف", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");
                btnDel.Click += (s, e) =>
                {
                    AppDatabase.RemoveAuthorizedProxySender(_prefs, rawPair);
                    RenderProxies();
                    ShowToast("تم إلغاء الاعتماد");
                };
                row.AddView(btnDel);
                host.AddView(row);
            }
        }

        RenderProxies();

        NewDialog()
            .SetTitle("🤝 المرسلون المعتمدون بالنيابة")
            .SetView(scroll)
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Show();
    }

    private void HandleCertAssetPicked(Android.Net.Uri uri, string fileName, string displayLabel)
    {
        bool ok = CertificatePdfGenerator.SaveResizedCertAssetPng(this, uri, fileName);
        if (ok)
        {
            _onCertAssetsChangedCallback?.Invoke();
            ShowToast($"✅ تم استيراد {displayLabel} بنجاح", ToastLength.Long);
        }
        else
        {
            ShowToast($"⚠️ تعذر قراءة صورة {displayLabel}", ToastLength.Long);
        }
    }

    private void OpenAdvSecurityAndExportCategoryDialog()
    {
        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(14));

        var secPin = MakeSubSectionBox("🔐 الحماية برمز PIN (مرن: على التعديل أو كامل التطبيق)");
        var tvPinStatus = new TextView(this) { TextSize = 12 };
        tvPinStatus.SetTextColor(Color.ParseColor(ColTextSub));
        secPin.AddView(tvPinStatus);

        var btnSetPin = MakeActionBtn("", "#4527A0");
        var btnRemovePin = MakeSmallBtn("🗑️ إلغاء رمز PIN", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");
        var swPinEdit = MakeSwitch("✏️ طلب رمز PIN عند تفعيل وضع التعديل والحذف", AppDatabase.IsPinLockEditEnabled(_prefs));
        var swPinApp = MakeSwitch("🔒 قفل التطبيق بالكامل برمز PIN عند الفتح", AppDatabase.IsPinLockAppEnabled(_prefs));

        void SyncPinUi()
        {
            bool hasPin = AppDatabase.HasSecurityPin(_prefs);
            tvPinStatus.Text = hasPin
                ? "✅ رمز الحماية PIN مضبوط وجاهز. يمكنك اختيار نطاق القفل بالأسفل:"
                : "لم يتم تعيين رمز PIN بعد — اضغط «تعيين رمز PIN» لتفعيل القفل.";
            btnSetPin.Text = hasPin ? "🔑 تغيير رمز PIN" : "🔑 تعيين رمز PIN جديد";
            btnRemovePin.Visibility = hasPin ? ViewStates.Visible : ViewStates.Gone;
            swPinEdit.Enabled = hasPin;
            swPinApp.Enabled = hasPin;
            if (!hasPin)
            {
                swPinEdit.Checked = false;
                swPinApp.Checked = false;
            }
        }

        btnSetPin.Click += (s, e) => OpenSetPinDialog(SyncPinUi);
        btnRemovePin.Click += (s, e) =>
        {
            VerifyPinIfRequired(true, "تأكيد إلغاء رمز PIN", () =>
            {
                AppDatabase.SetSecurityPin(_prefs, "");
                SyncPinUi();
                UpdateQuickControlsUi();
                ShowToast("تم إلغاء رمز الحماية PIN");
            });
        };

        swPinEdit.CheckedChange += (s, e) =>
        {
            if (!AppDatabase.HasSecurityPin(_prefs)) { swPinEdit.Checked = false; return; }
            _prefs.Edit()?.PutBoolean("PinLockEditMode", e.IsChecked)?.Apply();
            UpdateQuickControlsUi();
        };

        swPinApp.CheckedChange += (s, e) =>
        {
            if (!AppDatabase.HasSecurityPin(_prefs)) { swPinApp.Checked = false; return; }
            _prefs.Edit()?.PutBoolean("PinLockFullApp", e.IsChecked)?.Apply();
            _pinUnlockedSession = true;
        };

        secPin.AddView(btnSetPin);
        secPin.AddView(btnRemovePin);
        secPin.AddView(swPinEdit);
        secPin.AddView(swPinApp);
        SyncPinUi();
        box.AddView(secPin);

        var secExp = MakeSubSectionBox("📤 وضع حفظ وإرسال الملفات (توفير المساحة)");
        var tvExpDesc = new TextView(this)
        {
            Text = "ينطبق هذا الاختيار على الشهادات والتقارير وكشوف الاختبارات لتجنّب امتلاء مساحة الهاتف.\n📌 ملاحظة: النسخ الاحتياطية والأرشيفات تُحفظ دائماً في مجلد Backups مباشرةً بغض النظر عن هذا التحديد.",
            TextSize = 12
        };
        tvExpDesc.SetTextColor(Color.ParseColor(ColTextSub));
        secExp.AddView(tvExpDesc);

        int curMode = FileExportHelper.GetDefaultExportMode(_prefs);
        var btnExpMode = MakeActionBtn($"الوضع الحالي: {FileExportHelper.ExportModeLabels[curMode]}", "#00695C");
        btnExpMode.Click += (s, e) =>
        {
            int cur = FileExportHelper.GetDefaultExportMode(_prefs);
            NewDialog()
                .SetTitle("اختر وضع التصدير الافتراضي")
                .SetSingleChoiceItems(FileExportHelper.ExportModeLabels, cur, (d, a) =>
                {
                    FileExportHelper.SetDefaultExportMode(_prefs, a.Which);
                    btnExpMode.Text = $"الوضع الحالي: {FileExportHelper.ExportModeLabels[a.Which]}";
                    ShowToast($"✅ تم ضبط التصدير: {FileExportHelper.ExportModeLabels[a.Which]}");
                    (d as Dialog)?.Dismiss();
                })
                .SetNegativeButton("إلغاء", (d, a) => { })
                .Show();
        };
        secExp.AddView(btnExpMode);
        box.AddView(secExp);

        var secJson = MakeSubSectionBox("💾 حفظ واسترداد إعدادات التطبيق (.json)");
        var tvJsonDesc = new TextView(this)
        {
            Text = "يحفظ هذا الخيار كافة إعداداتك وقوالبك وأقسامك وقواعد التحقق وضبط الهجري في ملف (.json) مستقل دون بيانات الطلاب.",
            TextSize = 12
        };
        tvJsonDesc.SetTextColor(Color.ParseColor(ColTextSub));
        secJson.AddView(tvJsonDesc);

        var btnExportJson = MakeActionBtn("📤 تصدير إعدادات التطبيق (.json)", "#1565C0");
        btnExportJson.Click += (s, e) =>
        {
            string json = AppDatabase.ExportSettingsJson(_prefs);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            string fileName = $"Halaqa_Settings_{DateTime.Now:yyyy-MM-dd}.json";
            var (uri, path) = FileExportHelper.SaveToDownloads(this, fileName, "application/json", bytes, FileExportHelper.FolderBackups);
            ShowToast($"✅ تم تصدير الإعدادات إلى:\n{path}", ToastLength.Long);
            FileExportHelper.ShareFile(this, uri, "application/json", "مشاركة ملف إعدادات التطبيق");
        };

        var btnImportJson = MakeActionBtn("📥 استرداد إعدادات التطبيق (.json)", "#2E7D32");
        btnImportJson.Click += (s, e) =>
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("*/*");
            intent.PutExtra(Intent.ExtraMimeTypes, new[] { "application/json", "text/plain", "application/octet-stream" });
            _suppressPinOnNextResume = true;
            StartActivityForResult(intent, RequestPickImportSettingsJson);
        };

        secJson.AddView(btnExportJson);
        secJson.AddView(btnImportJson);
        box.AddView(secJson);

        scroll.AddView(box);

        NewDialog()
            .SetTitle("🔐 الأمان وحفظ الإعدادات والتصدير")
            .SetView(scroll)
            .SetNegativeButton("رجوع", (s, e) => OpenAdvancedOptionsDialog())
            .Show();
    }

    private void OpenSetPinDialog(Action? onDone = null)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(16), Dp(10), Dp(16), Dp(10));

        var edtPin1 = MakeEditText("أدخل رمز PIN (4 أرقام فأكثر)", "", InputTypes.ClassNumber | InputTypes.NumberVariationPassword);
        var edtPin2 = MakeEditText("أعد إدخال رمز PIN للتأكيد", "", InputTypes.ClassNumber | InputTypes.NumberVariationPassword);
        box.AddView(edtPin1);
        box.AddView(edtPin2);

        NewDialog()
            .SetTitle("🔑 تعيين رمز الحماية PIN")
            .SetView(box)
            .SetPositiveButton("حفظ الرمز", (s, e) =>
            {
                string p1 = (edtPin1.Text ?? "").Trim();
                string p2 = (edtPin2.Text ?? "").Trim();
                if (p1.Length < 4) { ShowToast("يجب أن يتكون الرمز من 4 أرقام على الأقل"); return; }
                if (p1 != p2) { ShowToast("❌ الرمزان غير متطابقين"); return; }
                AppDatabase.SetSecurityPin(_prefs, p1);
                _pinUnlockedSession = true;
                onDone?.Invoke();
                ShowToast("✅ تم حفظ رمز الحماية PIN بنجاح");
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void OpenArchiveOldRecordsDialog()
    {
        string cutoffIso = DateTime.Now.AddMonths(-6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        bool includeExams = true;

        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(12));

        var tvInfo = new TextView(this)
        {
            Text = "تساعد الأرشفة في إبقاء قاعدة العمل اليومية خفيفة وسريعة مع كثرة الطلاب والسنوات، حيث يتم حفظ السجلات القديمة في ملف أرشيف مستقل داخل Backups ثم حذفها من القاعدة النشطة.",
            TextSize = 12
        };
        tvInfo.SetTextColor(Color.ParseColor(ColTextSub));
        box.AddView(tvInfo);

        var presetRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        presetRow.SetPadding(0, Dp(8), 0, Dp(4));
        var btn6M = MakeSmallBtn("أقدم من 6 أشهر", IsDark ? "#232736" : "#ECEFF1", ColText);
        var btn1Y = MakeSmallBtn("أقدم من سنة", IsDark ? "#232736" : "#ECEFF1", ColText);
        btn6M.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };
        btn1Y.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };
        presetRow.AddView(btn6M);
        presetRow.AddView(btn1Y);
        box.AddView(presetRow);

        var btnDate = MakeSmallBtn("", ColTabActiveBg, ColTabActiveTxt);
        btnDate.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) };
        box.AddView(btnDate);

        var swExams = MakeSwitch("تضمين سجلات الاختبارات القديمة في الأرشيف أيضاً", includeExams);
        box.AddView(swExams);

        var tvPreview = new TextView(this) { TextSize = 13 };
        tvPreview.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvPreview.SetTypeface(null, TypefaceStyle.Bold);
        tvPreview.SetPadding(0, Dp(8), 0, Dp(4));
        box.AddView(tvPreview);

        void UpdateArchivePreview()
        {
            btnDate.Text = $"📅 أرشفة كل ما قبل تاريخ: {cutoffIso} ({ArabicHelper.ToHijriFromIso(cutoffIso)})";
            var (attC, exC) = _db.GetArchiveCandidateStats(cutoffIso);
            tvPreview.Text = $"📊 السجلات المشمولة بالأرشفة:\n• سجلات حضور يومية: {attC}\n• سجلات اختبارات: {(includeExams ? exC : 0)}";
        }

        btn6M.Click += (s, e) => { cutoffIso = DateTime.Now.AddMonths(-6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); UpdateArchivePreview(); };
        btn1Y.Click += (s, e) => { cutoffIso = DateTime.Now.AddYears(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); UpdateArchivePreview(); };
        btnDate.Click += (s, e) => ShowDatePicker(cutoffIso, d => { cutoffIso = d; UpdateArchivePreview(); });
        swExams.CheckedChange += (s, e) => { includeExams = e.IsChecked; UpdateArchivePreview(); };
        UpdateArchivePreview();

        NewDialog()
            .SetTitle("🗂️ أرشفة الفترات السابقة")
            .SetView(box)
            .SetPositiveButton("🗂️ تنفيذ الأرشفة الآن", (s, e) =>
            {
                var (attC, exC) = _db.GetArchiveCandidateStats(cutoffIso);
                if (attC == 0 && (!includeExams || exC == 0))
                {
                    ShowToast("لا توجد سجلات أقدم من التاريخ المحدد للأرشفة");
                    return;
                }
                ConfirmCriticalAction(
                    "تأكيد أرشفة الفترات السابقة",
                    $"سيتم تصدير {attC} سجل حضور و{(includeExams ? exC : 0)} سجل اختبار أقدم من ({cutoffIso}) إلى ملف أرشيف محفوظ في Backups، ثم إزالتها من قاعدة العمل النشطة لتسريع التطبيق.\n\nهل تريد المتابعة؟",
                    "نعم، أرشف واحفظ",
                    () =>
                    {
                        var loading = ShowLoadingDialog("⏳ جاري إنشاء الأرشيف وضغط قاعدة البيانات...");
                        string capCut = cutoffIso;
                        bool capEx = includeExams;
                        Task.Run(() =>
                        {
                            var (zipBytes, aCnt, eCnt) = _db.ArchiveOldRecordsBefore(capCut, capEx);
                            string fileName = $"Halaqa_Archive_Before_{capCut}.zip";
                            RunOnUiThread(() =>
                            {
                                try { loading.Dismiss(); } catch { }
                                FileExportHelper.ExportWithMode(this, _prefs, fileName, "application/zip", zipBytes, FileExportHelper.FolderBackups, "مشاركة ملف الأرشيف", forceSave: true, autoShare: true, isDark: IsDark);
                                AppDatabase.RecordBackupNow(_prefs);
                                _dailyCacheDirty = true;
                                _studentsCacheDirty = true;
                                RefreshCurrentTab();
                                ShowToast($"✅ تمت أرشفة {aCnt} سجل حضور و{eCnt} اختبار وضغط القاعدة بنجاح", ToastLength.Long);
                            });
                        });
                    });
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    // ------------------------------------------------------------
    // الفئة 6: حفظ واسترداد إعدادات التطبيق (.json)
    // ------------------------------------------------------------
    private void OpenAdvSettingsBackupCategoryDialog()
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(14));

        var tvDesc = new TextView(this)
        {
            Text = "يحفظ هذا الخيار كافة إعداداتك وقوالبك وأقسامك وقواعد التحقق وضبط الهجري في ملف (.json) مستقل دون مشاركة بيانات طلابك، ويمكنك استرداده في أي وقت أو إرساله لمشرف حلقة أخرى.",
            TextSize = 13
        };
        tvDesc.SetTextColor(Color.ParseColor(ColTextSub));
        box.AddView(tvDesc);

        var btnExport = MakeActionBtn("📤 تصدير إعدادات التطبيق (.json)", "#1565C0");
        btnExport.Click += (s, e) =>
        {
            string json = AppDatabase.ExportSettingsJson(_prefs);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            string fileName = $"Halaqa_Settings_{DateTime.Now:yyyy-MM-dd}.json";
            var (uri, path) = FileExportHelper.SaveToDownloads(this, fileName, "application/json", bytes, FileExportHelper.FolderBackups);
            ShowToast($"✅ تم تصدير الإعدادات إلى:\n{path}", ToastLength.Long);
            FileExportHelper.ShareFile(this, uri, "application/json", "مشاركة ملف إعدادات التطبيق");
        };

        var btnImport = MakeActionBtn("📥 استرداد إعدادات التطبيق (.json)", "#2E7D32");
        btnImport.Click += (s, e) =>
        {
            var intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType("*/*");
            intent.PutExtra(Intent.ExtraMimeTypes, new[] { "application/json", "text/plain", "application/octet-stream" });
            _suppressPinOnNextResume = true;
            StartActivityForResult(intent, RequestPickImportSettingsJson);
        };

        box.AddView(btnExport);
        box.AddView(btnImport);

        NewDialog()
            .SetTitle("💾 حفظ واسترداد إعدادات التطبيق")
            .SetView(box)
            .SetNegativeButton("رجوع", (s, e) => OpenAdvancedOptionsDialog())
            .Show();
    }

    private void HandleSettingsJsonImportUri(Android.Net.Uri uri)
    {
        try
        {
            using var stream = ContentResolver?.OpenInputStream(uri);
            if (stream == null) { ShowToast("تعذر قراءة الملف"); return; }
            using var reader = new StreamReader(stream, Encoding.UTF8);
            string json = reader.ReadToEnd();
            var (ok, _, msg) = AppDatabase.ImportSettingsJson(_prefs, json);
            ShowToast(msg, ToastLength.Long);
            if (ok) Recreate();
        }
        catch (Exception ex)
        {
            ShowToast($"خطأ في استرداد الإعدادات: {ex.Message}", ToastLength.Long);
        }
    }

    private static bool IsValidCertHtml(string? html) =>
        !string.IsNullOrWhiteSpace(html) &&
        (html.Contains("<html", StringComparison.OrdinalIgnoreCase) || html.Contains("<div", StringComparison.OrdinalIgnoreCase));

    private static string CleanTemplateDisplayName(string? rawName)
    {
        string n = string.IsNullOrWhiteSpace(rawName) ? $"شهادة مستوردة ({DateTime.Now:MM-dd})" : rawName.Trim();
        n = System.IO.Path.GetFileName(n);
        if (n.EndsWith(".html", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 5);
        else if (n.EndsWith(".htm", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
        return string.IsNullOrWhiteSpace(n) ? $"شهادة مستوردة ({DateTime.Now:MM-dd})" : n.Trim();
    }

    private void HandleCertTemplateImportUris(List<Android.Net.Uri> uris)
    {
        if (uris == null || uris.Count == 0) return;

        var loading = ShowLoadingDialog(uris.Count > 1
            ? $"⏳ جاري استيراد {uris.Count} ملفات قوالب..."
            : "⏳ جاري قراءة واستيراد قالب الشهادة...");

        Task.Run(() =>
        {
            var extracted = new List<(string Name, string Html)>();
            int invalidFiles = 0;

            foreach (var uri in uris)
            {
                try
                {
                    using var stream = ContentResolver?.OpenInputStream(uri);
                    if (stream == null) { invalidFiles++; continue; }
                    using var ms = new MemoryStream();
                    stream.CopyTo(ms);
                    byte[] rawBytes = ms.ToArray();
                    if (rawBytes.Length == 0) { invalidFiles++; continue; }

                    bool isZip = rawBytes.Length >= 4 && rawBytes[0] == 0x50 && rawBytes[1] == 0x4B;
                    if (isZip)
                    {
                        ms.Position = 0;
                        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
                        foreach (var entry in zip.Entries.OrderBy(e => e.Name))
                        {
                            if (string.IsNullOrEmpty(entry.Name)) continue;
                            if (!entry.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase) &&
                                !entry.Name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase)) continue;
                            using var es = entry.Open();
                            using var er = new StreamReader(es, Encoding.UTF8);
                            string html = er.ReadToEnd();
                            if (IsValidCertHtml(html))
                                extracted.Add((CleanTemplateDisplayName(entry.Name), html));
                            else
                                invalidFiles++;
                        }
                    }
                    else
                    {
                        string html = Encoding.UTF8.GetString(rawBytes);
                        if (IsValidCertHtml(html))
                        {
                            string displayName = WhatsAppChatImporter.GetDisplayName(this, uri);
                            extracted.Add((CleanTemplateDisplayName(displayName), html));
                        }
                        else
                        {
                            invalidFiles++;
                        }
                    }
                }
                catch
                {
                    invalidFiles++;
                }
            }

            var (added, skipped, lastId) = _db.ImportCertificateTemplatesBatch(extracted);
            if (added == 1 && uris.Count == 1 && extracted.Count == 1 && lastId > 0)
                _db.SetDefaultCertificateTemplate(lastId);

            RunOnUiThread(() =>
            {
                try { loading.Dismiss(); } catch { }
                _onCertTemplatesChangedCallback?.Invoke();

                if (added == 0)
                {
                    string reason = skipped > 0
                        ? $"القوالب المختارة ({skipped}) موجودة مسبقاً بنفس الاسم."
                        : "لم يُعثر على ملفات HTML صالحة للشهادات.";
                    ShowToast($"⚠️ لم يُضف أي قالب جديد — {reason}", ToastLength.Long);
                }
                else if (added == 1 && extracted.Count == 1)
                {
                    ShowToast($"✅ تم استيراد القالب ({extracted[0].Name}) وتعيينه كافتراضي!", ToastLength.Long);
                }
                else
                {
                    string extra = skipped > 0 ? $" (تم تخطي {skipped} مكرر)" : "";
                    ShowToast($"✅ تم استيراد {added} قوالب شهادات دفعة واحدة بنجاح!{extra}", ToastLength.Long);
                }
            });
        });
    }

    // ============================================================
    // 2. سلة المحذوفات الذكية (3 أيام)
    // ============================================================
    private void UpdateTrashBinButton()
    {
        if (_btnTrashBin == null) return;
        int cnt = _db.GetTrashStudentsCount();
        if (cnt > 0)
        {
            _btnTrashBin.Visibility = ViewStates.Visible;
            _btnTrashBin.Text = $"🗑️ سلة المحذوفات ({cnt} طالب — تُحذف نهائياً بعد 3 أيام)";
        }
        else
        {
            _btnTrashBin.Visibility = ViewStates.Gone;
        }
    }

    private void OpenTrashBinDialog()
    {
        var items = _db.GetTrashStudents();
        if (items.Count == 0)
        {
            UpdateTrashBinButton();
            ShowToast("سلة المحذوفات فارغة");
            return;
        }

        var scroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(380))
        };
        var host = new LinearLayout(this) { Orientation = Orientation.Vertical };
        host.SetPadding(Dp(12), Dp(8), Dp(12), Dp(12));
        scroll.AddView(host);

        AlertDialog? dlg = null;

        void RenderTrash()
        {
            host.RemoveAllViews();
            var fresh = _db.GetTrashStudents();
            UpdateTrashBinButton();
            if (fresh.Count == 0)
            {
                dlg?.Dismiss();
                ShowToast("سلة المحذوفات فارغة الآن");
                return;
            }

            foreach (var t in fresh)
            {
                var captured = t;
                var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
                card.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
                var bg = new GradientDrawable();
                bg.SetCornerRadius(Dp(8));
                bg.SetColor(Color.ParseColor(ColStudentItemBg));
                bg.SetStroke(1, Color.ParseColor(ColStudentItemBorder));
                card.Background = bg;
                card.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(8) };

                var tvName = new TextView(this)
                {
                    Text = $"👤 {t.Name}\n⏳ {t.RemainingTimeLabel()}  |  📅 {t.RecordCount} سجل حضور محفوظ",
                    TextSize = 13
                };
                tvName.SetTextColor(Color.ParseColor(ColText));
                card.AddView(tvName);

                var btnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                btnRow.SetPadding(0, Dp(6), 0, 0);

                var btnRestore = MakeSmallBtn("♻️ استعادة الطالب وسجلاته", "#2E7D32", "#FFFFFF");
                btnRestore.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.4f) { LeftMargin = Dp(4) };
                btnRestore.Click += (s, e) =>
                {
                    _db.RestoreTrashStudent(captured.Id);
                    RefreshCurrentTab();
                    RenderTrash();
                    ShowToast($"♻️ تمت استعادة ({captured.Name}) بكامل سجلاته!");
                };

                var btnPermDel = MakeSmallBtn("🗑️ حذف نهائي", "#C62828", "#FFFFFF");
                btnPermDel.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 0.9f) { RightMargin = Dp(4) };
                btnPermDel.Click += (s, e) =>
                {
                    ConfirmCriticalAction("حذف نهائي الآن", $"سيتم حذف ({captured.Name}) وسجلاته نهائياً دون إمكانية الاستعادة. هل أنت متأكد؟", "نعم، احذف نهائياً", () =>
                    {
                        _db.DeleteTrashStudentPermanently(captured.Id);
                        RenderTrash();
                        ShowToast("تم الحذف النهائي");
                    });
                };

                btnRow.AddView(btnRestore);
                btnRow.AddView(btnPermDel);
                card.AddView(btnRow);
                host.AddView(card);
            }
        }

        RenderTrash();

        dlg = NewDialog()
            .SetTitle($"🗑️ سلة المحذوفات ({items.Count} طالب)")
            .SetView(scroll)
            .SetNeutralButton("إفراغ السلة", (s, e) =>
            {
                ConfirmCriticalAction("إفراغ السلة نهائياً", "هل تريد حذف جميع الطلاب في سلة المحذوفات نهائياً الآن؟", "نعم، أفرغ السلة", () =>
                {
                    _db.EmptyTrash();
                    UpdateTrashBinButton();
                    ShowToast("تم إفراغ السلة");
                });
            })
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Create();

        dlg.Show();
    }

    // ============================================================
    // 3. إصدار شهادة شكر وتقدير PDF (مع معاينة WebView حية وقوالب خارجية)
    // ============================================================
    private void OpenIssueCertificateDialog(
        StudentRecord? preselectedStudent = null,
        string? preselectedSurah = null,
        int? preselectedJuz = null,
        ExamRecord? preselectedExam = null,
        string? customPeriodOverride = null)
    {
        var (_, summary) = ComputeRangeStats(_rangeStart, _rangeEnd);
        var students = summary.OrderByDescending(x => x.Verses).ThenByDescending(x => x.Rate).ToList();
        if (students.Count == 0)
        {
            ShowToast("لا يوجد طلاب مسجلون لإصدار شهادة");
            return;
        }

        var templates = _db.GetCertificateTemplateSummaries();
        var tplHtmlCache = new Dictionary<int, string>();
        string GetTemplateHtml(int tplId)
        {
            if (tplHtmlCache.TryGetValue(tplId, out var cached)) return cached;
            string html = _db.GetCertificateTemplateById(tplId)?.HtmlContent ?? CertificatePdfGenerator.DefaultHtmlTemplate;
            tplHtmlCache[tplId] = html;
            return html;
        }
        var fixedMap = AppDatabase.GetFixedFieldConfigs(_prefs);
        string initHalaqa = _prefs.GetString("CertHalaqaName", "")?.Trim() ?? "";
        if (string.IsNullOrEmpty(initHalaqa))
            initHalaqa = fixedMap.TryGetValue("اسم الحلقة", out var hc) && !string.IsNullOrWhiteSpace(hc.Value)
                ? hc.Value
                : (_prefs.GetString("TargetGroup", "")?.Trim() ?? "الحلقة القرآنية");
        string initSheikh = _prefs.GetString("CertSheikhName", "")?.Trim() ?? "";
        if (string.IsNullOrEmpty(initSheikh))
        {
            if (fixedMap.TryGetValue("شيخ الحلقة", out var sc) && !string.IsNullOrWhiteSpace(sc.Value))
                initSheikh = sc.Value;
            else if (fixedMap.TryGetValue("اسم الشيخ", out var sc2) && !string.IsNullOrWhiteSpace(sc2.Value))
                initSheikh = sc2.Value;
            else
                initSheikh = "شيخ الحلقة";
        }

        int selectedStudentIdx = 0;
        if (preselectedStudent != null)
        {
            int idx = students.FindIndex(x => x.St.Id == preselectedStudent.Id);
            if (idx >= 0) selectedStudentIdx = idx;
        }
        int selectedTplIdx = Math.Max(0, templates.FindIndex(t => t.IsDefault));

        string[] occasionLabels =
        {
            "🥇 المركز الأول",
            "🥈 المركز الثاني",
            "🥉 المركز الثالث",
            "🌟 وسام المواظبة والانضباط التام",
            "📚 إتمام جزء كامل (تحديد الجزء)",
            "🚀 الوصول إلى جزء محدد (تحديد الجزء)",
            "🎉 إتمام سورة كاملة (تحديد السورة)",
            "📖 الوصول إلى سورة محددة (تحديد السورة)",
            "🏆 النجاح في اختبار الأجزاء",
            "✍️ مناسبة ونص مخصص"
        };

        int selectedOccasion = preselectedExam != null ? 8
            : preselectedJuz.HasValue ? 4
            : !string.IsNullOrWhiteSpace(preselectedSurah) ? 6 : 0;

        int chosenJuz = preselectedJuz ?? 30;
        int chosenSurahIdx = 0;
        if (!string.IsNullOrWhiteSpace(preselectedSurah))
        {
            int si = Array.IndexOf(QuranParser.Surahs, preselectedSurah);
            if (si >= 0) chosenSurahIdx = si;
        }
        else if (students[selectedStudentIdx].St.LastSurahIndex >= 0)
        {
            chosenSurahIdx = students[selectedStudentIdx].St.LastSurahIndex;
        }

        bool whiteBg = false;
        bool showPeriod = true;
        bool showVerses = true;
        bool showAttendance = preselectedExam == null && !preselectedJuz.HasValue;
        bool enableDecoration = _prefs.GetBoolean("CertEnableDecoration", true);
        bool showTashkeel = _prefs.GetBoolean("CertShowTashkeel", true);
        string logoDataUri = CertificatePdfGenerator.LoadCertAssetDataUri(this, CertificatePdfGenerator.AssetLogoFile);
        string sigDataUri = CertificatePdfGenerator.LoadCertAssetDataUri(this, CertificatePdfGenerator.AssetSignatureFile);
        string stampDataUri = CertificatePdfGenerator.LoadCertAssetDataUri(this, CertificatePdfGenerator.AssetStampFile);
        bool showLogo = _prefs.GetBoolean("CertShowLogo", true);
        bool showSignature = _prefs.GetBoolean("CertShowSignature", true);
        bool showStamp = _prefs.GetBoolean("CertShowStamp", true);
        string fontHeader = _prefs.GetString("CertFontHeader", CertificatePdfGenerator.FontKeyTemplate) ?? CertificatePdfGenerator.FontKeyTemplate;
        string fontStudent = _prefs.GetString("CertFontStudent", CertificatePdfGenerator.FontKeyTemplate) ?? CertificatePdfGenerator.FontKeyTemplate;
        string fontBody = _prefs.GetString("CertFontBody", CertificatePdfGenerator.FontKeyTemplate) ?? CertificatePdfGenerator.FontKeyTemplate;
        string fontFooter = _prefs.GetString("CertFontFooter", CertificatePdfGenerator.FontKeyTemplate) ?? CertificatePdfGenerator.FontKeyTemplate;

        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(12), Dp(8), Dp(12), Dp(14));

        var btnPickStudent = MakeSmallBtn("", ColTabActiveBg, ColTabActiveTxt);
        btnPickStudent.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) };

        var btnPickOccasion = MakeSmallBtn("", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnPickOccasion.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) };

        var btnPickTargetUnit = MakeSmallBtn("", ColTabActiveBg, ColTabActiveTxt);
        btnPickTargetUnit.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) };

        var tplPickRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        tplPickRow.SetPadding(0, Dp(4), 0, 0);

        var btnPickTpl = MakeSmallBtn("", IsDark ? "#232736" : "#ECEFF1", ColText);
        btnPickTpl.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };

        var btnToggleFav = MakeSmallBtn("☆", IsDark ? "#2A2518" : "#FFF8E1", IsDark ? "#FFD54F" : "#E65100");
        btnToggleFav.SetPadding(Dp(12), Dp(6), Dp(12), Dp(6));
        btnToggleFav.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);

        tplPickRow.AddView(btnPickTpl);
        tplPickRow.AddView(btnToggleFav);

        var btnPickFonts = MakeSmallBtn("🖋️ الخطوط والتشكيل (الترويسة / الاسم / النص)", IsDark ? "#263238" : "#EDE7F6", IsDark ? "#CE93D8" : "#4A148C");
        btnPickFonts.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) };

        var namesRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var edtHalaqa = MakeEditText("اسم الحلقة", initHalaqa);
        var edtSheikh = MakeEditText("شيخ الحلقة", initSheikh);
        edtHalaqa.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(3), TopMargin = Dp(6) };
        edtSheikh.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(3), TopMargin = Dp(6) };
        namesRow.AddView(edtHalaqa);
        namesRow.AddView(edtSheikh);

        var edtRank = MakeEditText("اللقب / عنوان التكريم", "");
        var edtAchievement = MakeEditText("مقدار الإنجاز (الخانة الوسطى)", "");
        var edtBody = MakeEditText("نص الشهادة (قابل للتعديل بحرية)", "", InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edtBody, 2, 5);

        var swShowPeriod = MakeSwitch("📅 إظهار الفترة الزمنية", showPeriod);
        var swShowVerses = MakeSwitch("📖 إظهار مقدار الإنجاز", showVerses);
        var swShowAtt = MakeSwitch("✅ إظهار المواظبة والحضور", showAttendance);
        var swDecoration = MakeSwitch("✨ تفعيل الزخرفة الخطية في الشهادة", enableDecoration);
        var swShowLogo = MakeSwitch(string.IsNullOrEmpty(logoDataUri) ? "🖼️ إظهار شعار المقرأة (استورده من القوالب)" : "🖼️ إظهار شعار المقرأة", showLogo && !string.IsNullOrEmpty(logoDataUri));
        var swShowSig = MakeSwitch(string.IsNullOrEmpty(sigDataUri) ? "✍️ إظهار توقيع الشيخ (استورده من القوالب)" : "✍️ إظهار توقيع الشيخ", showSignature && !string.IsNullOrEmpty(sigDataUri));
        var swShowStamp = MakeSwitch(string.IsNullOrEmpty(stampDataUri) ? "🔖 إظهار ختم الحلقة (استورده من القوالب)" : "🔖 إظهار ختم الحلقة", showStamp && !string.IsNullOrEmpty(stampDataUri));
        var swWhiteBg = MakeSwitch("📄 خلفية بيضاء صافية للطباعة", false);

        var varChipsScroll = new HorizontalScrollView(this)
        {
            HorizontalScrollBarEnabled = false,
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) }
        };
        var varChipsRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        string[] quickVars =
        {
            "{الفترة_الزمنية}", "{مقدار_الإنجاز}", "{المواظبة_والحضور}",
            "{بداية_التسميع}", "{نهاية_التسميع}", "{اسم_الطالب}",
            "{عدد_الآيات}", "{نسبة_الحضور}", "{السورة_المتممة}", "{الجزء_المتمم}"
        };
        string[] allCertVars =
        {
            "{اسم_الطالب}", "{رقم_الطالب}", "{مستوى_الطالب}", "{ملاحظات_الطالب}",
            "{اسم_الحلقة}", "{شيخ_الحلقة}", "{اسم_الشيخ}", "{اللقب}",
            "{الفترة_الزمنية}", "{بداية_الفترة}", "{نهاية_الفترة}",
            "{مقدار_الإنجاز}", "{عدد_الآيات}", "{عدد_الصفحات}", "{عدد_الأجزاء}",
            "{آخر_سورة}", "{آخر_آية}", "{بداية_التسميع}", "{نهاية_التسميع}",
            "{السورة_المتممة}", "{الجزء_المتمم}",
            "{التلقين}", "{التسميع}", "{المراجعة_الفردية}", "{المراجعة_الجماعية}", "{درس_التجويد}",
            "{المواظبة_والحضور}", "{نسبة_الحضور}", "{أيام_الحضور}", "{إجمالي_الأيام}", "{أيام_الغياب}",
            "{درجة_الاختبار}", "{تقدير_الاختبار}", "{نطاق_الاختبار}",
            "{اليوم}", "{التاريخ_الهجري}", "{التاريخ_الهجري_نص}", "{التاريخ_الميلادي}", "{الوقت_الحالي}"
        };

        void InsertVarIntoBody(string token)
        {
            string cur = edtBody.Text ?? "";
            int pos = edtBody.SelectionStart;
            if (pos < 0 || pos > cur.Length) pos = cur.Length;
            string updated = cur.Insert(pos, token);
            edtBody.Text = updated;
            try { edtBody.SetSelection(Math.Min(updated.Length, pos + token.Length)); } catch { }
        }

        foreach (var qv in quickVars)
        {
            string capV = qv;
            var chip = MakeSmallBtn(qv, IsDark ? "#1B2838" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
            chip.TextSize = 11;
            chip.SetPadding(Dp(7), Dp(3), Dp(7), Dp(3));
            chip.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(4) };
            chip.Click += (s, e) => InsertVarIntoBody(capV);
            varChipsRow.AddView(chip);
        }
        var btnAllVars = MakeSmallBtn("➕ كل المتغيرات", "#4527A0", "#FFFFFF");
        btnAllVars.TextSize = 11;
        btnAllVars.SetPadding(Dp(8), Dp(3), Dp(8), Dp(3));
        btnAllVars.Click += (s, e) =>
        {
            NewDialog()
                .SetTitle("اختر متغيراً لإدراجه في نص الشهادة")
                .SetItems(allCertVars, (d2, a2) => InsertVarIntoBody(allCertVars[a2.Which]))
                .SetNegativeButton("إغلاق", (d2, a2) => { })
                .Show();
        };
        varChipsRow.AddView(btnAllVars);
        varChipsScroll.AddView(varChipsRow);

        var webPreview = new WebView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(220)) { TopMargin = Dp(8) }
        };
        webPreview.Settings.AllowFileAccess = true;
        webPreview.Settings.LoadWithOverviewMode = true;
        webPreview.Settings.UseWideViewPort = true;
        webPreview.Settings.BuiltInZoomControls = false;
        webPreview.Settings.DisplayZoomControls = false;
        webPreview.Settings.TextZoom = 100;
        webPreview.SetBackgroundColor(Color.Transparent);
        webPreview.HorizontalScrollBarEnabled = false;
        webPreview.VerticalScrollBarEnabled = false;

        int lastScaledPreviewW = 0;

        bool suppressSync = false;
        string currentRenderedHtml = "";

        void ApplyOccasionPreset()
        {
            var stat = students[selectedStudentIdx];
            string surahName = QuranParser.Surahs[Math.Clamp(chosenSurahIdx, 0, QuranParser.Surahs.Length - 1)];
            string juzAcc = QuranParser.GetArabicJuzAccusativeName(chosenJuz);
            string juzNom = QuranParser.GetArabicJuzName(chosenJuz);

            string rank = occasionLabels[selectedOccasion];
            string ach = $"{stat.Verses} آية مسمّعة";
            string body = "وذلك نظير اجتهاده المبارك، وتفوّقه في مقدار الحفظ والمراجعة وإتقان التلاوة خلال الفترة المحددة، سائلين الله له دوام التوفيق وأن يجعل القرآن العظيم ربيع قلبه ونور صدره.";

            switch (selectedOccasion)
            {
                case 3:
                    body = "وذلك تقديراً لالتزامه المثالي وحضوره المتواصل دون انقطاع، وحرصه الدائم على اغتنام أوقات الحلقة، سائلين الله أن يبارك في وقته وجهده ويزيده رفعةً بالقرآن.";
                    break;
                case 4:
                    rank = $"📚 إتمام {juzAcc} كاملاً";
                    ach = $"إتمام {juzNom} ({chosenJuz})";
                    body = $"وذلك بمناسبة إكماله حفظ وتسميع {juzAcc} من كتاب الله تعالى بفضل الله وتوفيقه، سائلين المولى عز وجل أن يثبّته في صدره ويرزقه تمام حفظ كتابه والعمل به.";
                    break;
                case 5:
                    rank = $"🚀 الوصول إلى {juzAcc}";
                    ach = $"الوصول إلى {juzNom} ({chosenJuz})";
                    body = $"وذلك تقديراً لمثابرته المستمرة ووصوله إلى {juzAcc} من كتاب الله تعالى، سائلين الله له دوام الهمّة والتوفيق حتى بلوغ الختمة المباركة.";
                    break;
                case 6:
                    rank = $"🎉 إتمام سورة ({surahName}) كاملة";
                    ach = $"إتمام سورة ({surahName})";
                    body = $"تهنئةً قلبية بمناسبة إتمامه تسميع سورة ({surahName}) كاملةً بفضل الله وتوفيقه، سائلين المولى عز وجل أن يرزقه تمام حفظ كتابه والعمل به.";
                    break;
                case 7:
                    rank = $"📖 الوصول إلى سورة ({surahName})";
                    ach = $"الوصول إلى سورة ({surahName})";
                    body = $"وذلك تقديراً لاجتهاده المبارك ووصوله في التسميع إلى سورة ({surahName})، سائلين الله له مزيداً من التوفيق والثبات والإتقان.";
                    break;
                case 8:
                    string exScope = preselectedExam != null ? preselectedExam.ScopeLabel : $"{juzNom}";
                    string exScore = preselectedExam != null ? $"{preselectedExam.Score:0.##}/{preselectedExam.MaxScore:0.##} ({preselectedExam.GradeLabel})" : "ممتاز";
                    rank = $"🏆 اجتياز اختبار ({exScope})";
                    ach = $"الدرجة: {exScore}";
                    body = $"وذلك بمناسبة نجاحه المتميّز في اختبار ({exScope}) بتقدير ({(preselectedExam?.GradeLabel ?? "ممتاز")})، سائلين الله له دوام التوفيق والثبات وأن يرفعه بالقرآن درجات.";
                    break;
                case 9:
                    rank = "🏅 شهادة تقدير وتميّز";
                    break;
            }

            suppressSync = true;
            edtRank.Text = rank;
            edtAchievement.Text = ach;
            edtBody.Text = body;
            suppressSync = false;

            bool needsJuz = selectedOccasion == 4 || selectedOccasion == 5;
            bool needsSurah = selectedOccasion == 6 || selectedOccasion == 7;
            btnPickTargetUnit.Visibility = (needsJuz || needsSurah) ? ViewStates.Visible : ViewStates.Gone;
            if (needsJuz) btnPickTargetUnit.Text = $"📌 الجزء المختار: {juzNom} ({chosenJuz}) — اضغط للتغيير";
            else if (needsSurah) btnPickTargetUnit.Text = $"📌 السورة المختارة: سورة {surahName} — اضغط للتغيير";
        }

        CertificateData BuildData()
        {
            var stat = students[selectedStudentIdx];
            string hStart = ArabicHelper.ToHijriFromIso(_rangeStart);
            string hEnd = ArabicHelper.ToHijriFromIso(_rangeEnd);
            string periodStr = !string.IsNullOrWhiteSpace(customPeriodOverride)
                ? customPeriodOverride!
                : (preselectedExam != null ? preselectedExam.HijriDate : $"{hStart} – {hEnd}");

            var latestRec = _db.GetStudentAttendanceHistory(stat.St.StudentKey, 1).FirstOrDefault();
            string GetF(string k) => (latestRec != null && latestRec.Fields.TryGetValue(k, out var v) && v != "لم يُحدد") ? v : "";
            string lastSurahTxt = (stat.St.LastSurahIndex >= 0 && stat.St.LastSurahIndex < QuranParser.Surahs.Length)
                ? QuranParser.Surahs[stat.St.LastSurahIndex] : "-";
            DateTime nowDt = DateTime.Now;

            return new CertificateData
            {
                StudentName = stat.St.Name,
                StudentPhone = stat.St.Phone,
                StudentLevel = stat.St.Category,
                StudentNotes = stat.St.Notes,
                HalaqaName = edtHalaqa.Text?.Trim() ?? initHalaqa,
                SheikhName = edtSheikh.Text?.Trim() ?? initSheikh,
                RankTitle = edtRank.Text?.Trim() ?? occasionLabels[selectedOccasion],
                BodyText = edtBody.Text?.Trim() ?? "",
                PeriodText = periodStr,
                PeriodStart = hStart,
                PeriodEnd = hEnd,
                VersesText = edtAchievement.Text?.Trim() ?? $"{stat.Verses} آية مسمّعة",
                VersesCountText = $"{stat.Verses} آية",
                PagesCountText = $"{Math.Max(0, (int)Math.Round(stat.Verses / 15.0))} وجه تقريباً",
                JuzCountText = $"{Math.Max(0, stat.Verses / 200)} جزء",
                LastSurahText = lastSurahTxt,
                LastVerseText = stat.St.LastVerse > 0 ? stat.St.LastVerse.ToString(CultureInfo.InvariantCulture) : "-",
                StartRecitation = stat.StartRecitation,
                EndRecitation = stat.EndRecitation,
                TalqeenText = GetF("التلقين"),
                TasmeeText = GetF("التسميع"),
                IndivReviewText = GetF("المراجعة الفردية"),
                GroupReviewText = GetF("المراجعة الجماعية"),
                TajweedText = GetF("التجويد"),
                AttendanceText = $"{stat.Rate}% ({stat.Present} من {stat.StudentActiveDays} يوماً)",
                AttendanceRateText = $"{stat.Rate}%",
                PresentDaysText = stat.Present.ToString(CultureInfo.InvariantCulture),
                TotalDaysText = stat.StudentActiveDays.ToString(CultureInfo.InvariantCulture),
                AbsentDaysText = stat.Absent.ToString(CultureInfo.InvariantCulture),
                DayName = ArabicHelper.GetArabicDayName(nowDt),
                HijriDate = ArabicHelper.ToHijriSlashNumeric(nowDt),
                HijriDateText = ArabicHelper.ToHijriFull(nowDt),
                GregorianDate = nowDt.ToString("yyyy/MM/dd"),
                CurrentTimeText = nowDt.ToString("HH:mm"),
                CompletedSurah = QuranParser.Surahs[Math.Clamp(chosenSurahIdx, 0, QuranParser.Surahs.Length - 1)],
                CompletedJuz = QuranParser.GetArabicJuzName(chosenJuz),
                ExamScoreText = preselectedExam != null ? $"{preselectedExam.Score:0.##}/{preselectedExam.MaxScore:0.##}" : "",
                ExamGradeText = preselectedExam?.GradeLabel ?? "",
                ExamScopeText = preselectedExam?.ScopeLabel ?? "",
                LogoDataUri = logoDataUri,
                SignatureDataUri = sigDataUri,
                StampDataUri = stampDataUri,
                ShowLogo = showLogo,
                ShowSignature = showSignature,
                ShowStamp = showStamp,
                WhiteBackground = whiteBg,
                ShowPeriod = showPeriod,
                ShowVerses = showVerses,
                ShowAttendance = showAttendance,
                EnableDecoration = enableDecoration,
                ShowTashkeel = showTashkeel,
                HeaderFontKey = fontHeader,
                StudentFontKey = fontStudent,
                BodyFontKey = fontBody,
                FooterFontKey = fontFooter
            };
        }

        void UpdateFontSummaryButton()
        {
            bool anyCustom = fontHeader != CertificatePdfGenerator.FontKeyTemplate
                || fontStudent != CertificatePdfGenerator.FontKeyTemplate
                || fontBody != CertificatePdfGenerator.FontKeyTemplate
                || fontFooter != CertificatePdfGenerator.FontKeyTemplate;
            string tashTag = showTashkeel ? "تشكيل: مفعّل" : "تشكيل: مخفي";
            btnPickFonts.Text = anyCustom
                ? $"🖋️ الخطوط مخصصة • {tashTag} (اضغط للتعديل)"
                : $"🖋️ الخطوط والتشكيل • {tashTag}";
        }

        void ApplyPreviewScaleAndLoad()
        {
            int w = webPreview.Width;
            if (w > 100)
            {
                int targetH = (int)Math.Round(w * 595.0 / 842.0);
                var lp = webPreview.LayoutParameters;
                if (lp != null && Math.Abs(lp.Height - targetH) > 3)
                {
                    lp.Height = targetH;
                    webPreview.LayoutParameters = lp;
                }
                int scalePct = Math.Max(10, (int)Math.Floor(w * 100.0 / 842.0));
                webPreview.SetInitialScale(scalePct);
                lastScaledPreviewW = w;
            }
            string previewHtml = CertificatePdfGenerator.PreparePreviewHtml(currentRenderedHtml);
            webPreview.LoadDataWithBaseURL(CertificatePdfGenerator.AssetBaseUrl, previewHtml, "text/html", "UTF-8", null);
        }

        void RefreshPreview()
        {
            if (suppressSync) return;
            var curTpl = templates[selectedTplIdx];
            btnPickStudent.Text = $"👤 الطالب: {students[selectedStudentIdx].St.Name} ({students[selectedStudentIdx].Verses} آية | {students[selectedStudentIdx].Rate}%)";
            btnPickOccasion.Text = $"🏅 المناسبة: {occasionLabels[selectedOccasion]}";
            btnPickTpl.Text = $"📜 القالب: {(curTpl.IsFavorite ? "⭐ " : "")}{curTpl.Name}";
            btnToggleFav.Text = curTpl.IsFavorite ? "⭐" : "☆";
            UpdateFontSummaryButton();
            currentRenderedHtml = CertificatePdfGenerator.RenderHtml(GetTemplateHtml(curTpl.Id), BuildData(), this);
            ApplyPreviewScaleAndLoad();
        }

        webPreview.LayoutChange += (s, e) =>
        {
            int w = webPreview.Width;
            if (w > 100 && Math.Abs(w - lastScaledPreviewW) > 6 && !string.IsNullOrEmpty(currentRenderedHtml))
            {
                webPreview.Post(() => ApplyPreviewScaleAndLoad());
            }
        };

        btnPickStudent.Click += (s, e) =>
        {
            string[] names = students.Select(x => $"{x.St.Name} — {x.Verses} آية ({x.Rate}%)").ToArray();
            NewDialog()
                .SetTitle("اختر الطالب")
                .SetItems(names, (d, args) =>
                {
                    selectedStudentIdx = args.Which;
                    ApplyOccasionPreset();
                    RefreshPreview();
                })
                .Show();
        };

        btnPickOccasion.Click += (s, e) =>
        {
            NewDialog()
                .SetTitle("اختر مناسبة الشهادة")
                .SetItems(occasionLabels, (d, args) =>
                {
                    selectedOccasion = args.Which;
                    ApplyOccasionPreset();
                    RefreshPreview();
                })
                .Show();
        };

        btnPickTargetUnit.Click += (s, e) =>
        {
            if (selectedOccasion == 4 || selectedOccasion == 5)
            {
                string[] juzOpts = Enumerable.Range(1, 30).Select(j => $"{j}. {QuranParser.GetArabicJuzName(j)}").ToArray();
                NewDialog()
                    .SetTitle("اختر رقم الجزء")
                    .SetItems(juzOpts, (d, a) => { chosenJuz = a.Which + 1; ApplyOccasionPreset(); RefreshPreview(); })
                    .Show();
            }
            else
            {
                string[] sOpts = QuranParser.Surahs.Select((sn, idx) => $"{idx + 1}. سورة {sn}").ToArray();
                NewDialog()
                    .SetTitle("اختر السورة")
                    .SetItems(sOpts, (d, a) => { chosenSurahIdx = a.Which; ApplyOccasionPreset(); RefreshPreview(); })
                    .Show();
            }
        };

        btnPickTpl.Click += (s, e) =>
        {
            var favs = templates.Where(t => t.IsFavorite).ToList();
            void ShowPicker(List<CertificateTemplateRecord> source, string title)
            {
                string[] tNames = source.Select(t => $"{(t.IsFavorite ? "⭐ " : "📄 ")}{t.Name}{(t.IsDefault ? " (افتراضي)" : "")}").ToArray();
                var builder = NewDialog()
                    .SetTitle($"{title} (اضغط مطولاً للخيارات)")
                    .SetItems(tNames, (d, args) =>
                    {
                        var picked = source[args.Which];
                        int realIdx = templates.FindIndex(x => x.Id == picked.Id);
                        if (realIdx >= 0) selectedTplIdx = realIdx;
                        RefreshPreview();
                    })
                    .SetNegativeButton("إلغاء", (d, args) => { });

                if (favs.Count > 0 && source.Count == templates.Count)
                    builder.SetNeutralButton($"⭐ المفضلة فقط ({favs.Count})", (d, args) => ShowPicker(favs, "⭐ قوالب الشهادات المفضلة"));
                else if (source.Count != templates.Count)
                    builder.SetNeutralButton($"📋 عرض الكل ({templates.Count})", (d, args) => ShowPicker(templates, "اختر قالب الشهادة"));

                var pickerDlg = builder.Create();
                pickerDlg.Show();
                if (pickerDlg.ListView != null)
                {
                    pickerDlg.ListView.ItemLongClick += (lvSender, lvArgs) =>
                    {
                        int pos = lvArgs.Position;
                        if (pos < 0 || pos >= source.Count) return;
                        var targetTpl = source[pos];
                        pickerDlg.Dismiss();

                        void ReloadTemplatesAndPreview(int selectId)
                        {
                            tplHtmlCache.Remove(selectId);
                            templates = _db.GetCertificateTemplateSummaries();
                            int idxNew = templates.FindIndex(x => x.Id == selectId);
                            selectedTplIdx = idxNew >= 0 ? idxNew : 0;
                            RefreshPreview();
                        }

                        var lpActions = new List<(string Label, Action Run)>
                        {
                            ("👁️ معاينة القالب", () => ShowCertificateTemplatePreviewDialog(targetTpl, () => ReloadTemplatesAndPreview(targetTpl.Id))),
                            ("🎨 تغيير ثيم الألوان", () =>
                            {
                                var fullRec = _db.GetCertificateTemplateById(targetTpl.Id) ?? targetTpl;
                                var curCfg = CertificatePdfGenerator.ExtractVisualConfig(fullRec.HtmlContent);
                                NewDialog()
                                    .SetTitle($"🎨 ثيم ألوان: {targetTpl.Name}")
                                    .SetSingleChoiceItems(CertificatePdfGenerator.ThemeNames, Math.Clamp(curCfg.ThemeIndex, 0, CertificatePdfGenerator.ThemeNames.Length - 1), (td, ta) =>
                                    {
                                        curCfg.ThemeIndex = ta.Which;
                                        string updatedHtml = fullRec.IsBuiltIn
                                            ? CertificatePdfGenerator.BuildHtmlFromVisualConfig(curCfg)
                                            : CertificatePdfGenerator.ApplyThemePaletteToTemplateHtml(fullRec.HtmlContent ?? "", ta.Which);
                                        _db.UpdateCertificateTemplate(fullRec.Id, fullRec.Name, updatedHtml);
                                        (td as Dialog)?.Dismiss();
                                        ReloadTemplatesAndPreview(fullRec.Id);
                                        ShowToast($"🎨 تم تطبيق ثيم ({CertificatePdfGenerator.ThemeNames[ta.Which]})");
                                    })
                                    .SetNegativeButton("إلغاء", (td, ta) => { })
                                    .Show();
                            }),
                            ("✏️ تعديل التصميم / HTML", () => OpenEditCertificateTemplateDialog(targetTpl, () => ReloadTemplatesAndPreview(targetTpl.Id))),
                            (targetTpl.IsFavorite ? "☆ إزالة من المفضلة" : "⭐ إضافة إلى المفضلة", () =>
                            {
                                _db.ToggleFavoriteCertificateTemplate(targetTpl.Id, !targetTpl.IsFavorite);
                                ReloadTemplatesAndPreview(targetTpl.Id);
                                ShowToast(!targetTpl.IsFavorite ? "⭐ تمت الإضافة إلى المفضلة" : "تمت الإزالة من المفضلة");
                            })
                        };

                        if (!targetTpl.IsDefault)
                        {
                            lpActions.Add(("✅ تعيين كقالب افتراضي", () =>
                            {
                                _db.SetDefaultCertificateTemplate(targetTpl.Id);
                                ReloadTemplatesAndPreview(targetTpl.Id);
                                ShowToast("✅ تم تعيين القالب الافتراضي");
                            }));
                        }

                        if (!targetTpl.IsBuiltIn)
                        {
                            lpActions.Add(("🗑️ حذف القالب", () =>
                            {
                                ConfirmCriticalAction("حذف قالب الشهادة", $"هل تريد حذف القالب ({targetTpl.Name})؟", "نعم، احذفه", () =>
                                {
                                    _db.DeleteCertificateTemplate(targetTpl.Id);
                                    tplHtmlCache.Remove(targetTpl.Id);
                                    templates = _db.GetCertificateTemplateSummaries();
                                    selectedTplIdx = 0;
                                    RefreshPreview();
                                    ShowToast("🗑️ تم حذف القالب");
                                });
                            }));
                        }

                        NewDialog()
                            .SetTitle(targetTpl.Name)
                            .SetItems(lpActions.Select(a => a.Label).ToArray(), (md, ma) => lpActions[ma.Which].Run())
                            .SetNegativeButton("إلغاء", (md, ma) => { })
                            .Show();
                    };
                }
            }

            ShowPicker(templates, "اختر قالب الشهادة");
        };

        btnToggleFav.Click += (s, e) =>
        {
            var cur = templates[selectedTplIdx];
            cur.IsFavorite = !cur.IsFavorite;
            _db.ToggleFavoriteCertificateTemplate(cur.Id, cur.IsFavorite);
            int curId = cur.Id;
            templates = _db.GetCertificateTemplateSummaries();
            int newIdx = templates.FindIndex(x => x.Id == curId);
            if (newIdx >= 0) selectedTplIdx = newIdx;
            RefreshPreview();
            ShowToast(cur.IsFavorite ? "⭐ تمت إضافة القالب إلى المفضلة" : "تمت إزالة القالب من المفضلة");
        };

        btnPickFonts.Click += (s, e) =>
        {
            var availFonts = CertificatePdfGenerator.GetAvailableFonts(this);
            string[] fontLabels = availFonts.Select(f => f.DisplayName).ToArray();

            var fScroll = new ScrollView(this);
            var fBox = new LinearLayout(this) { Orientation = Orientation.Vertical };
            fBox.SetPadding(Dp(14), Dp(10), Dp(14), Dp(12));

            var tvInfo = new TextView(this)
            {
                Text = $"الخطوط العربية المتاحة أوفلاين: {Math.Max(0, availFonts.Count - 2)} خطاً\nاختر خطاً موحداً للكل أو خصّص خطاً مستقلاً لكل جزء من الشهادة:",
                TextSize = 12
            };
            tvInfo.SetTextColor(Color.ParseColor(ColTextSub));
            tvInfo.SetPadding(0, 0, 0, Dp(8));
            fBox.AddView(tvInfo);

            var btnAllFonts = MakeSmallBtn("⚡ تطبيق خط واحد على كامل الشهادة", "#1B5E20", "#FFFFFF");
            btnAllFonts.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(8) };

            var btnFHeader = MakeSmallBtn("", IsDark ? "#232736" : "#ECEFF1", ColText);
            var btnFStudent = MakeSmallBtn("", IsDark ? "#232736" : "#ECEFF1", ColText);
            var btnFBody = MakeSmallBtn("", IsDark ? "#232736" : "#ECEFF1", ColText);
            var btnFFooter = MakeSmallBtn("", IsDark ? "#232736" : "#ECEFF1", ColText);

            foreach (var b in new[] { btnFHeader, btnFStudent, btnFBody, btnFFooter })
                b.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) };

            var swTash = MakeSwitch("🔤 إظهار التشكيل والحركات في نصوص الشهادة", showTashkeel);

            var btnResetFonts = MakeSmallBtn("↩️ استعادة خطوط القالب الافتراضية", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");
            btnResetFonts.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };

            void SyncFontLabels()
            {
                btnFHeader.Text = $"🏛️ الترويسة والعنوان:\n{CertificatePdfGenerator.GetFontDisplayName(this, fontHeader)}";
                btnFStudent.Text = $"👤 اسم الطالب:\n{CertificatePdfGenerator.GetFontDisplayName(this, fontStudent)}";
                btnFBody.Text = $"📝 نص التكريم واللقب:\n{CertificatePdfGenerator.GetFontDisplayName(this, fontBody)}";
                btnFFooter.Text = $"📊 الإحصائيات والتذييل:\n{CertificatePdfGenerator.GetFontDisplayName(this, fontFooter)}";
            }

            void SaveFontsAndRefresh()
            {
                _prefs.Edit()?
                    .PutString("CertFontHeader", fontHeader)?
                    .PutString("CertFontStudent", fontStudent)?
                    .PutString("CertFontBody", fontBody)?
                    .PutString("CertFontFooter", fontFooter)?
                    .PutBoolean("CertShowTashkeel", showTashkeel)?
                    .Apply();
                SyncFontLabels();
                RefreshPreview();
            }

            void PickFontFor(string title, Action<string> onChosen)
            {
                NewDialog()
                    .SetTitle(title)
                    .SetItems(fontLabels, (d2, a2) =>
                    {
                        onChosen(availFonts[a2.Which].Key);
                        SaveFontsAndRefresh();
                    })
                    .Show();
            }

            btnAllFonts.Click += (s2, e2) => PickFontFor("تطبيق خط واحد على كامل الشهادة", k =>
            {
                fontHeader = k; fontStudent = k; fontBody = k; fontFooter = k;
            });
            btnFHeader.Click += (s2, e2) => PickFontFor("اختر خط الترويسة والعنوان", k => fontHeader = k);
            btnFStudent.Click += (s2, e2) => PickFontFor("اختر خط اسم الطالب", k => fontStudent = k);
            btnFBody.Click += (s2, e2) => PickFontFor("اختر خط نص التكريم واللقب", k => fontBody = k);
            btnFFooter.Click += (s2, e2) => PickFontFor("اختر خط الإحصائيات والتذييل", k => fontFooter = k);
            swTash.CheckedChange += (s2, e2) => { showTashkeel = e2.IsChecked; SaveFontsAndRefresh(); };
            btnResetFonts.Click += (s2, e2) =>
            {
                fontHeader = CertificatePdfGenerator.FontKeyTemplate;
                fontStudent = CertificatePdfGenerator.FontKeyTemplate;
                fontBody = CertificatePdfGenerator.FontKeyTemplate;
                fontFooter = CertificatePdfGenerator.FontKeyTemplate;
                showTashkeel = true;
                swTash.Checked = true;
                SaveFontsAndRefresh();
                ShowToast("↩️ تمت استعادة خطوط القالب الافتراضية");
            };

            SyncFontLabels();
            fBox.AddView(btnAllFonts);
            fBox.AddView(btnFHeader);
            fBox.AddView(btnFStudent);
            fBox.AddView(btnFBody);
            fBox.AddView(btnFFooter);
            fBox.AddView(swTash);
            fBox.AddView(btnResetFonts);
            fScroll.AddView(fBox);

            NewDialog()
                .SetTitle("🖋️ خطوط الشهادة والتشكيل")
                .SetView(fScroll)
                .SetPositiveButton("تم", (d2, a2) => { })
                .Show();
        };

        swShowPeriod.CheckedChange += (s, e) => { showPeriod = e.IsChecked; RefreshPreview(); };
        swShowVerses.CheckedChange += (s, e) => { showVerses = e.IsChecked; RefreshPreview(); };
        swShowAtt.CheckedChange += (s, e) => { showAttendance = e.IsChecked; RefreshPreview(); };
        swDecoration.CheckedChange += (s, e) =>
        {
            enableDecoration = e.IsChecked;
            _prefs.Edit()?.PutBoolean("CertEnableDecoration", enableDecoration)?.Apply();
            RefreshPreview();
        };
        swShowLogo.CheckedChange += (s, e) =>
        {
            showLogo = e.IsChecked;
            _prefs.Edit()?.PutBoolean("CertShowLogo", showLogo)?.Apply();
            RefreshPreview();
        };
        swShowSig.CheckedChange += (s, e) =>
        {
            showSignature = e.IsChecked;
            _prefs.Edit()?.PutBoolean("CertShowSignature", showSignature)?.Apply();
            RefreshPreview();
        };
        swShowStamp.CheckedChange += (s, e) =>
        {
            showStamp = e.IsChecked;
            _prefs.Edit()?.PutBoolean("CertShowStamp", showStamp)?.Apply();
            RefreshPreview();
        };
        swWhiteBg.CheckedChange += (s, e) => { whiteBg = e.IsChecked; RefreshPreview(); };

        var btnRefreshPrev = MakeSmallBtn("🔄 تحديث المعاينة بعد التعديل", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        btnRefreshPrev.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };
        btnRefreshPrev.Click += (s, e) => RefreshPreview();

        var exportBtnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        exportBtnRow.SetPadding(0, Dp(8), 0, 0);

        var btnExportPdf = MakeActionBtn("📤 حفظ PDF ومشاركة", "#1B5E20");
        btnExportPdf.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };

        var btnExportPng = MakeActionBtn("🖼️ صورة PNG للواتساب", "#00695C");
        btnExportPng.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };

        exportBtnRow.AddView(btnExportPdf);
        exportBtnRow.AddView(btnExportPng);

        var btnPrintSys = MakeActionBtn("🖨️ طباعة / حفظ عبر مدير الطباعة", "#37474F");

        box.AddView(btnPickStudent);
        box.AddView(btnPickOccasion);
        box.AddView(btnPickTargetUnit);
        box.AddView(tplPickRow);
        box.AddView(btnPickFonts);
        box.AddView(namesRow);
        box.AddView(edtRank);
        box.AddView(edtAchievement);
        box.AddView(varChipsScroll);
        box.AddView(edtBody);
        box.AddView(btnRefreshPrev);
        box.AddView(swShowPeriod);
        box.AddView(swShowVerses);
        box.AddView(swShowAtt);
        box.AddView(swDecoration);
        box.AddView(swShowLogo);
        box.AddView(swShowSig);
        box.AddView(swShowStamp);
        box.AddView(swWhiteBg);
        box.AddView(webPreview);
        box.AddView(exportBtnRow);
        box.AddView(btnPrintSys);
        scroll.AddView(box);

        ApplyOccasionPreset();
        RefreshPreview();

        void SaveCertNamesToPrefs()
        {
            _prefs.Edit()?
                .PutString("CertHalaqaName", edtHalaqa.Text?.Trim() ?? "")?
                .PutString("CertSheikhName", edtSheikh.Text?.Trim() ?? "")?
                .Apply();
        }

        bool webDestroyed = false;
        void DisposePreviewWebView()
        {
            if (webDestroyed) return;
            webDestroyed = true;
            try
            {
                webPreview.StopLoading();
                webPreview.LoadUrl("about:blank");
                webPreview.ClearHistory();
                webPreview.RemoveAllViews();
                webPreview.Destroy();
            }
            catch { }
        }

        var dlg = NewDialog()
            .SetTitle("📜 إصدار شهادة شكر وتقدير")
            .SetView(scroll)
            .SetNegativeButton("إغلاق", (s, e) => DisposePreviewWebView())
            .Create();
        dlg.DismissEvent += (s, e) => DisposePreviewWebView();

        btnExportPdf.Click += (s, e) =>
        {
            SaveCertNamesToPrefs();
            RefreshPreview();
            var loading = ShowLoadingDialog("⏳ جاري توليد شهادة PDF بدقة A4 كاملة...");
            string stName = students[selectedStudentIdx].St.Name;
            CertificatePdfGenerator.GeneratePdfBytesFromHtml(
                this,
                currentRenderedHtml,
                stName,
                (pdfBytes, fileName) =>
                {
                    try { loading.Dismiss(); } catch { }
                    FileExportHelper.ExportWithMode(this, _prefs, fileName, "application/pdf", pdfBytes, FileExportHelper.FolderCertificates, $"مشاركة شهادة {stName}", forceSave: false, autoShare: true, isDark: IsDark);
                },
                err =>
                {
                    try { loading.Dismiss(); } catch { }
                    ShowToast($"تعذر توليد الشهادة: {err}", ToastLength.Long);
                });
        };

        btnExportPng.Click += (s, e) =>
        {
            SaveCertNamesToPrefs();
            RefreshPreview();
            var loading = ShowLoadingDialog("⏳ جاري توليد الشهادة كصورة PNG عالية الدقة...");
            string stName = students[selectedStudentIdx].St.Name;
            CertificatePdfGenerator.GeneratePngBytesFromHtml(
                this,
                currentRenderedHtml,
                stName,
                (pngBytes, fileName) =>
                {
                    try { loading.Dismiss(); } catch { }
                    FileExportHelper.ExportWithMode(this, _prefs, fileName, "image/png", pngBytes, FileExportHelper.FolderCertificates, $"مشاركة صورة شهادة {stName}", forceSave: false, autoShare: true, isDark: IsDark);
                },
                err =>
                {
                    try { loading.Dismiss(); } catch { }
                    ShowToast($"تعذر توليد الصورة: {err}", ToastLength.Long);
                });
        };

        btnPrintSys.Click += (s, e) =>
        {
            SaveCertNamesToPrefs();
            RefreshPreview();
            CertificatePdfGenerator.PrintHtmlWithAndroidPrintManager(this, currentRenderedHtml, students[selectedStudentIdx].St.Name);
        };

        dlg.Show();
    }

    // ============================================================
    // 4. التحضير الجماعي السريع + نقل السجل لطالب آخر
    // ============================================================
    private void OpenBulkAttendanceDialog()
    {
        var students = _db.GetAllStudents().Where(s => !s.IsFrozenOnDate(_selectedDate)).ToList();
        if (students.Count == 0) { ShowToast("لا يوجد طلاب نشطون للتحضير"); return; }

        var att = _db.GetAttendanceByDate(_selectedDate);
        var selectedIds = new HashSet<int>(students.Where(s => !att.ContainsKey(s.StudentKey)).Select(s => s.Id));
        if (selectedIds.Count == 0) selectedIds = new HashSet<int>(students.Select(s => s.Id));

        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(14), Dp(8), Dp(14), Dp(8));

        var tvHint = new TextView(this)
        {
            Text = $"تحضير جماعي سريع ليوم {_selectedDate} (للأيام الحضورية):",
            TextSize = 12
        };
        tvHint.SetTextColor(Color.ParseColor(ColTextSub));
        root.AddView(tvHint);

        var scroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(320))
        };
        var host = new LinearLayout(this) { Orientation = Orientation.Vertical };
        scroll.AddView(host);

        foreach (var st in students)
        {
            int sid = st.Id;
            string curSt = att.TryGetValue(st.StudentKey, out var r) ? DisplayStatusLabel(r.Status) : "غائب";
            var cb = new CheckBox(this)
            {
                Text = $"{st.Name}  ({curSt})",
                Checked = selectedIds.Contains(sid),
                TextSize = 13
            };
            cb.SetTextColor(Color.ParseColor(ColText));
            cb.CheckedChange += (s, e) =>
            {
                if (e.IsChecked) selectedIds.Add(sid);
                else selectedIds.Remove(sid);
            };
            host.AddView(cb);
        }
        root.AddView(scroll);

        NewDialog()
            .SetTitle("✅ تحضير جماعي سريع")
            .SetView(root)
            .SetPositiveButton("✅ تسجيل كحاضر", (s, e) =>
            {
                var chosen = students.Where(x => selectedIds.Contains(x.Id)).ToList();
                int n = _db.BulkMarkAttendance(chosen, _selectedDate, "حاضر");
                RefreshDailySheet();
                ShowToast($"✅ تم تسجيل {n} طالب كحاضرين");
            })
            .SetNeutralButton("🟡 تسجيل بعذر", (s, e) =>
            {
                var chosen = students.Where(x => selectedIds.Contains(x.Id)).ToList();
                int n = _db.BulkMarkAttendance(chosen, _selectedDate, "مستأذن");
                RefreshDailySheet();
                ShowToast($"🟡 تم تسجيل {n} طالب كغائبين بعذر");
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    private void OpenTransferRecordDialog(AttendanceRecord rec, Action onDone)
    {
        var others = _db.GetAllStudents()
            .Where(s => s.StudentKey != rec.StudentKey)
            .OrderBy(s => s.Name)
            .ToList();
        if (others.Count == 0) { ShowToast("لا يوجد طلاب آخرون لنقل السجل إليهم"); return; }

        string[] names = others.Select(o => o.Name).ToArray();
        NewDialog()
            .SetTitle($"🔄 نقل سجل ({rec.StudentName}) إلى:")
            .SetItems(names, (s, args) =>
            {
                var target = others[args.Which];
                _db.TransferAttendanceRecord(rec, target);
                onDone();
                ShowToast($"✅ تم نقل السجل من ({rec.StudentName}) إلى ({target.Name})");
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    // ============================================================
    // 5. خريطة أجزاء المصحف الـ 30 داخل ملف الطالب
    // ============================================================
    private View BuildInteractiveMushafJuzGridView(
        QuranParser.JuzProgressDetail[] details,
        int doneCnt,
        int partCnt,
        int approxPages,
        int pct,
        int selectedJuz,
        HashSet<int> testedJuz,
        Action<int> onJuzClicked)
    {
        var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
        card.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
        var bg = new GradientDrawable();
        bg.SetCornerRadius(Dp(8));
        bg.SetColor(Color.ParseColor(ColCard));
        bg.SetStroke(1, Color.ParseColor(ColCardBorder));
        card.Background = bg;
        card.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(8) };

        var tvHead = new TextView(this)
        {
            Text = $"🗺️ خريطة المصحف: {doneCnt}/30 جزء مكتمل ({pct}%) | ≈ {approxPages} وجه",
            TextSize = 12
        };
        tvHead.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvHead.SetTypeface(null, TypefaceStyle.Bold);
        card.AddView(tvHead);

        var tvSubTip = new TextView(this)
        {
            Text = "💡 اضغط على أي جزء لعرض فترته الزمنية وبطاقاته أو اختباره:",
            TextSize = 10
        };
        tvSubTip.SetTextColor(Color.ParseColor(ColTextSub));
        card.AddView(tvSubTip);

        for (int rowIdx = 0; rowIdx < 3; rowIdx++)
        {
            var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            row.SetPadding(0, Dp(4), 0, 0);
            for (int colIdx = 0; colIdx < 10; colIdx++)
            {
                int juzNum = rowIdx * 10 + colIdx + 1;
                var d = details[juzNum - 1];
                bool isSel = selectedJuz == juzNum;
                bool isTested = testedJuz.Contains(juzNum);

                string cellBg = isSel ? "#1565C0"
                              : d.State == 2 ? (IsDark ? "#1B3322" : "#E8F5E9")
                              : d.State == 1 ? (IsDark ? "#332A14" : "#FFF8E1")
                              : (IsDark ? "#1E2230" : "#F1F5F9");
                string cellFg = isSel ? "#FFFFFF"
                              : d.State == 2 ? (IsDark ? "#81C784" : "#2E7D32")
                              : d.State == 1 ? (IsDark ? "#FFD54F" : "#F57F17")
                              : ColTextSub;

                var tvCell = new TextView(this)
                {
                    Text = isTested ? $"{juzNum}★" : juzNum.ToString(CultureInfo.InvariantCulture),
                    TextSize = isTested ? 9 : 10,
                    Gravity = GravityFlags.Center,
                    LayoutParameters = new LinearLayout.LayoutParams(0, Dp(27), 1f) { LeftMargin = Dp(1), RightMargin = Dp(1) }
                };
                tvCell.SetTextColor(Color.ParseColor(cellFg));
                tvCell.SetTypeface(null, TypefaceStyle.Bold);
                var cBg = new GradientDrawable();
                cBg.SetCornerRadius(Dp(5));
                cBg.SetColor(Color.ParseColor(cellBg));
                cBg.SetStroke(isSel ? Dp(2) : 1, Color.ParseColor(isSel ? "#90CAF9" : (d.State > 0 ? cellFg : ColCardBorder)));
                tvCell.Background = cBg;
                tvCell.Click += (s, e) => onJuzClicked(juzNum);
                row.AddView(tvCell);
            }
            card.AddView(row);
        }

        var tvLegend = new TextView(this)
        {
            Text = $"🟢 مكتمل ({doneCnt})  🟡 جارٍ ({partCnt})  ⬜ لم يبدأ ({30 - doneCnt - partCnt})  ★ مُختبَر",
            TextSize = 10
        };
        tvLegend.SetTextColor(Color.ParseColor(ColTextSub));
        tvLegend.SetPadding(0, Dp(4), 0, 0);
        card.AddView(tvLegend);

        var readyForExam = details.Where(x => x.State == 2 && !testedJuz.Contains(x.JuzNumber)).Select(x => x.JuzNumber).ToList();
        if (readyForExam.Count > 0)
        {
            var tvReady = new TextView(this)
            {
                Text = $"🔔 أجزاء مكتملة جاهزة للاختبار: {string.Join("، ", readyForExam)}",
                TextSize = 11
            };
            tvReady.SetTextColor(Color.ParseColor(IsDark ? "#FFD54F" : "#E65100"));
            tvReady.SetTypeface(null, TypefaceStyle.Bold);
            tvReady.SetPadding(0, Dp(3), 0, 0);
            card.AddView(tvReady);
        }

        return card;
    }

    // ============================================================
    // 6. اختيار نموذج البطاقة الجاهز (حضور مزخرف / استئذان)
    // ============================================================
    private string RenderBlankCardTemplate(string rawTemplate)
    {
        DateTime dt = DateTime.TryParseExact(_selectedDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed : DateTime.Now;

        string outTxt = rawTemplate
            .Replace("{اليوم}", ArabicHelper.GetArabicDayName(dt))
            .Replace("{التاريخ_الميلادي}", $"{dt:dd / MM / yyyy} م")
            .Replace("{التاريخ_الهجري}", ArabicHelper.ToHijriSlashNumeric(dt))
            .Replace("{التاريخ_الهجري_نص}", ArabicHelper.ToHijriFull(dt))
            .Replace("{الوقت_الحالي}", DateTime.Now.ToString("HH:mm"));

        var fixedMap = AppDatabase.GetFixedFieldConfigs(_prefs);
        foreach (var kv in fixedMap)
        {
            if (string.IsNullOrWhiteSpace(kv.Value.Value)) continue;
            string underKey = kv.Key.Replace(" ", "_");
            outTxt = outTxt.Replace($"{{{kv.Key}}}", kv.Value.Value);
            outTxt = outTxt.Replace($"{{{underKey}}}", kv.Value.Value);
        }

        string sheikhVal = "";
        if (fixedMap.TryGetValue("شيخ الحلقة", out var s1) && !string.IsNullOrWhiteSpace(s1.Value)) sheikhVal = s1.Value;
        else if (fixedMap.TryGetValue("اسم الشيخ", out var s2) && !string.IsNullOrWhiteSpace(s2.Value)) sheikhVal = s2.Value;
        else sheikhVal = _prefs.GetString("CertSheikhName", "")?.Trim() ?? "";

        if (!string.IsNullOrWhiteSpace(sheikhVal))
        {
            outTxt = outTxt
                .Replace("{شيخ_الحلقة}", sheikhVal)
                .Replace("{شيخ الحلقة}", sheikhVal)
                .Replace("{اسم_الشيخ}", sheikhVal)
                .Replace("{اسم الشيخ}", sheikhVal);
        }

        string grpFallback = "";
        if (fixedMap.TryGetValue("اسم الحلقة", out var h1) && !string.IsNullOrWhiteSpace(h1.Value)) grpFallback = h1.Value;
        else grpFallback = _prefs.GetString("CertHalaqaName", "")?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(grpFallback))
            grpFallback = _prefs.GetString("TargetGroup", "")?.Trim() ?? "";

        if (!string.IsNullOrWhiteSpace(grpFallback))
        {
            outTxt = outTxt
                .Replace("{اسم_الحلقة}", grpFallback)
                .Replace("{اسم الحلقة}", grpFallback);
        }

        return outTxt.TrimEnd();
    }

    private void OpenChooseBlankCardTemplateDialog()
    {
        string[] choices =
        {
            "✅ نموذج بطاقة الحضور والإنجاز (المزخرف)",
            "🟡 نموذج بطاقة الاستئذان"
        };

        NewDialog()
            .SetTitle("📋 اختر نموذج البطاقة الجاهز")
            .SetItems(choices, (s, args) =>
            {
                string raw = args.Which == 0
                    ? (_prefs.GetString("TemplateAttendanceCard", AppDatabase.DefaultAttendanceCardTemplate) ?? AppDatabase.DefaultAttendanceCardTemplate)
                    : (_prefs.GetString("TemplateExcuseCard", AppDatabase.DefaultExcuseCardTemplate) ?? AppDatabase.DefaultExcuseCardTemplate);
                string tpl = RenderBlankCardTemplate(raw);

                CopyTextToClipboard("BlankCardTemplate", tpl);

                NewDialog()
                    .SetTitle(args.Which == 0 ? "✅ تم نسخ نموذج بطاقة الحضور" : "🟡 تم نسخ نموذج الاستئذان")
                    .SetView(MakeSelectableMessageView(tpl))
                    .SetPositiveButton("📤 مشاركة للواتساب", (d2, e2) =>
                    {
                        var sendIntent = new Intent(Intent.ActionSend);
                        sendIntent.SetType("text/plain");
                        sendIntent.PutExtra(Intent.ExtraText, tpl);
                        StartActivity(Intent.CreateChooser(sendIntent, "مشاركة نموذج البطاقة"));
                    })
                    .SetNeutralButton("📋 نسخ النص", (d2, e2) =>
                    {
                        CopyTextToClipboard("BlankCardTemplate", tpl);
                        ShowToast("📋 تم نسخ نموذج البطاقة إلى الحافظة");
                    })
                    .SetNegativeButton("إغلاق", (d2, e2) => { })
                    .Show();
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    // ============================================================
    // 7. اختيار وقت التذكير اليومي للمشرف + نافذة إعدادات الطباعة في التقارير
    // ============================================================
    private void OpenDailyReminderTimeDialog()
    {
        int curH = Math.Clamp(_prefs.GetInt("DailyReminderHour", 21), 0, 23);
        int curM = Math.Clamp(_prefs.GetInt("DailyReminderMinute", 30), 0, 59);
        new TimePickerDialog(this, (s, args) =>
        {
            _prefs.Edit()?
                .PutInt("DailyReminderHour", args.HourOfDay)?
                .PutInt("DailyReminderMinute", args.Minute)?
                .Apply();
            DailyReminderReceiver.ScheduleIfEnabled(this);
            if (_btnReminderTime != null)
                _btnReminderTime.Text = $"⏰ وقت التذكير اليومي: {args.HourOfDay:D2}:{args.Minute:D2}";
            UpdateQuickControlsUi();
            ShowToast($"✅ تم ضبط التذكير اليومي الساعة {args.HourOfDay:D2}:{args.Minute:D2}");
        }, curH, curM, true).Show();
    }

    private void OpenPrintableOptionsDialog()
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(14), Dp(10), Dp(14), Dp(14));

        var btnPickPrintable = MakeActionBtn("☑️ تحديد الأقسام التي تُطبع في الواتساب وExcel وPDF", "#37474F");
        btnPickPrintable.Click += (s, e) => OpenSelectPrintableFieldsDialog();
        box.AddView(btnPickPrintable);

        var swHeaderFixed = MakeSwitch(
            "وضع الأقسام ذات القيمة الثابتة في ترويسة التقرير بدل تكرارها في كل صف",
            AppDatabase.ShouldPrintFixedFieldsInHeaderOnly(_prefs));
        swHeaderFixed.CheckedChange += (s, e) =>
            _prefs.Edit()?.PutBoolean("PrintFixedFieldsInHeaderOnly", e.IsChecked)?.Apply();
        box.AddView(swHeaderFixed);

        var swPrintTime = MakeSwitch(
            "إظهار عمود «الوقت» في كشوفات Excel وPDF",
            AppDatabase.ShouldPrintTimeColumnInExports(_prefs));
        swPrintTime.CheckedChange += (s, e) =>
            _prefs.Edit()?.PutBoolean("PrintTimeColumnInExports", e.IsChecked)?.Apply();
        box.AddView(swPrintTime);

        NewDialog()
            .SetTitle("⚙️ الأقسام المطبوعة وترويسة التقرير")
            .SetView(box)
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Show();
    }

    // ============================================================
    // 8. بناء شبكة الإجازات الأسبوعية مع تاريخ بدء السريان لكل يوم
    // ============================================================
    private void RenderWeeklyHolidaysList()
    {
        if (_weeklyDaysContainer == null) return;
        _weeklyDaysContainer.RemoveAllViews();

        var currentOff = AppDatabase.GetOffDays(_prefs);
        var startDates = AppDatabase.GetOffDayStartDates(_prefs);
        int[] dayOrder = { 6, 0, 1, 2, 3, 4, 5 };

        foreach (int dow in dayOrder)
        {
            int capturedDow = dow;
            bool isChecked = currentOff.Contains(dow);

            var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            row.SetGravity(GravityFlags.CenterVertical);
            row.SetPadding(Dp(6), Dp(2), Dp(6), Dp(2));
            var rBg = new GradientDrawable();
            rBg.SetCornerRadius(Dp(8));
            rBg.SetColor(Color.ParseColor(IsDark ? "#1E2230" : "#F8FAFC"));
            rBg.SetStroke(1, Color.ParseColor(ColCardBorder));
            row.Background = rBg;
            row.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(5) };

            var cb = new CheckBox(this)
            {
                Text = ArabicHelper.GetArabicDayName(dow),
                Checked = isChecked,
                LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            };
            cb.SetTextColor(Color.ParseColor(ColText));
            cb.CheckedChange += (s, e) =>
            {
                AppDatabase.SetOffDayEnabled(_prefs, capturedDow, e.IsChecked);
                UpdateVacationStatusLabel();
                RenderWeeklyHolidaysList();
                ShowToast(e.IsChecked
                    ? $"📅 فُعّلت إجازة ({ArabicHelper.GetArabicDayName(capturedDow)}) بدءاً من اليوم دون التأثير على الماضي"
                    : $"تم إلغاء إجازة ({ArabicHelper.GetArabicDayName(capturedDow)})");
            };
            row.AddView(cb);

            if (isChecked)
            {
                startDates.TryGetValue(dow, out var fromIso);
                string label = string.IsNullOrWhiteSpace(fromIso) ? "كل الأسابيع" : $"من {fromIso}";
                var btnFrom = MakeSmallBtn($"📅 {label}", ColTabActiveBg, ColTabActiveTxt);
                btnFrom.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));
                btnFrom.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
                btnFrom.Click += (s, e) =>
                {
                    string[] opts =
                    {
                        "📅 اختيار تاريخ بدء سريان محدد",
                        "♾️ تطبيقها على كل الأسابيع (بما في ذلك الماضي)"
                    };
                    NewDialog()
                        .SetTitle($"بداية سريان إجازة ({ArabicHelper.GetArabicDayName(capturedDow)})")
                        .SetItems(opts, (d2, args2) =>
                        {
                            if (args2.Which == 0)
                            {
                                string init = string.IsNullOrWhiteSpace(fromIso) ? DateTime.Now.ToString("yyyy-MM-dd") : fromIso;
                                ShowDatePicker(init, picked =>
                                {
                                    AppDatabase.SetOffDayStartDate(_prefs, capturedDow, picked);
                                    RenderWeeklyHolidaysList();
                                    ShowToast($"✅ ستسري إجازة ({ArabicHelper.GetArabicDayName(capturedDow)}) بدءاً من {picked}");
                                });
                            }
                            else
                            {
                                AppDatabase.SetOffDayStartDate(_prefs, capturedDow, "");
                                RenderWeeklyHolidaysList();
                                ShowToast("✅ تم تطبيق الإجازة على كل الأسابيع");
                            }
                        })
                        .SetNegativeButton("إلغاء", (d2, args2) => { })
                        .Show();
                };
                row.AddView(btnFrom);
            }

            _weeklyDaysContainer.AddView(row);
        }
    }

    private void OpenAfterHalaqaSummaryDialog()
    {
        var students = _db.GetAllStudents();
        var attendance = _db.GetAttendanceByDate(_selectedDate);
        var offDays = AppDatabase.GetOffDays(_prefs);
        var streaks = _db.ComputeConsecutiveAbsencesUpTo(_selectedDate, students, offDays, _prefs);
        bool showPromo = _prefs.GetBoolean("ShowPromotionSuggestion", true);
        int minVersesForCongrats = _prefs.GetInt("SurahCongratsMinVerses", 0);

        var absentToday = students
            .Where(s => !s.IsFrozenOnDate(_selectedDate) &&
                        (!attendance.TryGetValue(s.StudentKey, out var r) || r.Status == "غائب"))
            .OrderBy(s => s.Name)
            .ToList();

        var streakStudents = students
            .Where(s => streaks.ContainsKey(s.StudentKey))
            .OrderByDescending(s => streaks[s.StudentKey])
            .ToList();

        var completedToday = new List<(StudentRecord Student, string SurahName)>();
        var promoReady = new List<(StudentRecord Student, string NextCategory)>();

        foreach (var st in students)
        {
            if (attendance.TryGetValue(st.StudentKey, out var rec) && rec.Status == "حاضر" &&
                rec.Fields.TryGetValue("التسميع", out var tas))
            {
                var (doneSurah, doneV) = QuranParser.DetectCompletedSurahInfo(tas);
                if (!string.IsNullOrEmpty(doneSurah) && doneV >= minVersesForCongrats)
                    completedToday.Add((st, doneSurah));
            }

            if (showPromo && TryGetPromotionSuggestion(st, out var nextCat))
                promoReady.Add((st, nextCat));
        }

        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(12), Dp(10), Dp(12), Dp(14));

        var secAbs = MakeSubSectionBox($"❌ الغائبون اليوم ({absentToday.Count})");
        if (absentToday.Count == 0)
        {
            var tvOk = new TextView(this) { Text = "لا يوجد غياب اليوم بحمد الله ✅", TextSize = 12 };
            tvOk.SetTextColor(Color.ParseColor(ColAccentTitle));
            secAbs.AddView(tvOk);
        }
        else
        {
            var sbAbs = new StringBuilder();
            foreach (var s in absentToday)
            {
                string stTag = streaks.TryGetValue(s.StudentKey, out var sc) ? $" (غياب متتالي: {sc} أيام ⚠️)" : "";
                sbAbs.AppendLine($"• {s.Name}{stTag}");
            }
            var tvAbs = new TextView(this) { Text = sbAbs.ToString().TrimEnd(), TextSize = 12 };
            tvAbs.SetTextColor(Color.ParseColor(ColText));
            tvAbs.SetTextIsSelectable(true);
            secAbs.AddView(tvAbs);

            var btnMsgAbs = MakeActionBtn("💬 إرسال رسالة متابعة للغائبين", "#1B5E20");
            btnMsgAbs.Click += (s, e) => ShareLateStudentsReminder();
            secAbs.AddView(btnMsgAbs);
        }
        box.AddView(secAbs);

        if (streakStudents.Count > 0)
        {
            var secStr = MakeSubSectionBox($"🚨 تجاوزوا حد الغياب المتتالي ({streakStudents.Count})");
            var sbStr = new StringBuilder();
            foreach (var s in streakStudents)
                sbStr.AppendLine($"• {s.Name} — {streaks[s.StudentKey]} أيام متتالية");
            var tvStr = new TextView(this) { Text = sbStr.ToString().TrimEnd(), TextSize = 12 };
            tvStr.SetTextColor(Color.ParseColor(IsDark ? "#FFAB91" : "#BF360C"));
            tvStr.SetTextIsSelectable(true);
            secStr.AddView(tvStr);

            var btnStrWa = MakeSmallBtn("📤 مشاركة كشف الغياب المتتالي", "#BF360C", "#FFFFFF");
            btnStrWa.Click += (s, e) => ShareConsecutiveAbsencesReport();
            secStr.AddView(btnStrWa);
            box.AddView(secStr);
        }

        var secDone = MakeSubSectionBox($"🎉 أتمّوا سورة اليوم ({completedToday.Count})");
        if (completedToday.Count == 0)
        {
            var tvNone = new TextView(this) { Text = "لم تُرصد سور مكتملة اليوم.", TextSize = 12 };
            tvNone.SetTextColor(Color.ParseColor(ColTextSub));
            secDone.AddView(tvNone);
        }
        else
        {
            foreach (var (st, sName) in completedToday)
            {
                var capSt = st;
                string capSurah = sName;
                var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                row.SetGravity(GravityFlags.CenterVertical);
                row.SetPadding(0, Dp(4), 0, Dp(4));

                var tv = new TextView(this)
                {
                    Text = $"• {st.Name} — سورة {sName}",
                    TextSize = 12,
                    LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                };
                tv.SetTextColor(Color.ParseColor(ColText));
                tv.SetTextIsSelectable(true);

                var btnC = MakeSmallBtn("📜 شهادة", "#9E7628", "#FFFFFF");
                btnC.Click += (s, e) => OpenIssueCertificateDialog(capSt, capSurah);
                row.AddView(tv);
                row.AddView(btnC);
                secDone.AddView(row);
            }
        }
        box.AddView(secDone);

        if (promoReady.Count > 0)
        {
            var secPr = MakeSubSectionBox($"🎓 اقتراحات ترقية المستوى ({promoReady.Count})");
            foreach (var (st, nextCat) in promoReady)
            {
                var capSt = st;
                string capNext = nextCat;
                var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                row.SetGravity(GravityFlags.CenterVertical);
                row.SetPadding(0, Dp(4), 0, Dp(4));

                var tv = new TextView(this)
                {
                    Text = $"• {st.Name} ({st.Category} ← {nextCat})",
                    TextSize = 12,
                    LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                };
                tv.SetTextColor(Color.ParseColor(ColText));

                var btnUp = MakeSmallBtn("ترقية", "#1565C0", "#FFFFFF");
                btnUp.Click += (s, e) =>
                {
                    PromoteStudentToCategory(capSt, capNext);
                    btnUp.Enabled = false;
                    btnUp.Text = "✅ تم";
                };
                row.AddView(tv);
                row.AddView(btnUp);
                secPr.AddView(row);
            }
            box.AddView(secPr);
        }

        scroll.AddView(box);

        NewDialog()
            .SetTitle($"📋 ملخص ما بعد الحلقة ({_selectedDate})")
            .SetView(scroll)
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Show();
    }
}
