#pragma warning disable CS0618, CA1416, CA1422

using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Views;
using Android.Widget;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HalaqaAttendance;

public partial class MainActivity
{
    // ============================================================
    // 1. إدارة مستويات / فئات الطلاب (إضافة، تعديل، حذف)
    // ============================================================
    private void OpenManageStudentCategoriesDialog(Action? onClosed = null)
    {
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(12), Dp(10), Dp(12), Dp(10));

        var addRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        addRow.SetGravity(GravityFlags.CenterVertical);

        var edtNew = MakeEditText("مستوى جديد (مثل: خاتم أو تأسيس)");
        edtNew.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(6) };
        var btnAdd = MakeSmallBtn("➕ إضافة", "#00695C", "#FFFFFF");
        addRow.AddView(edtNew);
        addRow.AddView(btnAdd);
        root.AddView(addRow);

        var listScroll = new ScrollView(this)
        {
            LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(280))
        };
        var listHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        listHost.SetPadding(0, Dp(8), 0, Dp(8));
        listScroll.AddView(listHost);
        root.AddView(listScroll);

        void RenderCats()
        {
            listHost.RemoveAllViews();
            var cats = AppDatabase.GetStudentCategories(_prefs);
            for (int i = 0; i < cats.Count; i++)
            {
                string cat = cats[i];
                int idx = i;
                var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                row.SetGravity(GravityFlags.CenterVertical);
                row.SetPadding(Dp(10), Dp(6), Dp(10), Dp(6));
                var bg = new GradientDrawable();
                bg.SetCornerRadius(Dp(8));
                bg.SetColor(Color.ParseColor(ColStudentItemBg));
                bg.SetStroke(1, Color.ParseColor(ColStudentItemBorder));
                row.Background = bg;
                row.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) };

                var tv = new TextView(this)
                {
                    Text = $"🏷️ {cat}" + (idx == 0 ? "  (الافتراضي)" : ""),
                    TextSize = 13,
                    LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
                };
                tv.SetTextColor(Color.ParseColor(ColText));
                row.AddView(tv);

                var btnRename = MakeSmallBtn("✏️", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
                btnRename.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));
                btnRename.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(4) };
                btnRename.Click += (s, e) =>
                {
                    var edtR = MakeEditText("الاسم الجديد", cat);
                    var b = new LinearLayout(this) { Orientation = Orientation.Vertical };
                    b.SetPadding(Dp(16), Dp(10), Dp(16), Dp(6));
                    b.AddView(edtR);
                    NewDialog()
                        .SetTitle($"تعديل المستوى: {cat}")
                        .SetView(b)
                        .SetPositiveButton("حفظ", (d2, e2) =>
                        {
                            string nn = (edtR.Text ?? "").Replace("|", "").Trim();
                            if (string.IsNullOrWhiteSpace(nn) || nn == cat) return;
                            var cur = AppDatabase.GetStudentCategories(_prefs);
                            if (idx < cur.Count) cur[idx] = nn;
                            AppDatabase.SaveStudentCategories(_prefs, cur);
                            _db.RenameStudentCategoryInDb(cat, nn);
                            RenderCats();
                            RefreshCurrentTab();
                            ShowToast($"✅ تم تغيير المستوى إلى ({nn})");
                        })
                        .SetNegativeButton("إلغاء", (d2, e2) => { })
                        .Show();
                };
                row.AddView(btnRename);

                if (cats.Count > 1)
                {
                    var btnDel = MakeSmallBtn("🗑️", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");
                    btnDel.SetPadding(Dp(8), Dp(4), Dp(8), Dp(4));
                    btnDel.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
                    btnDel.Click += (s, e) =>
                    {
                        var cur = AppDatabase.GetStudentCategories(_prefs);
                        cur.Remove(cat);
                        AppDatabase.SaveStudentCategories(_prefs, cur);
                        if (cur.Count > 0) _db.RenameStudentCategoryInDb(cat, cur[0]);
                        RenderCats();
                        RefreshCurrentTab();
                        ShowToast($"تم حذف المستوى ({cat})");
                    };
                    row.AddView(btnDel);
                }

                listHost.AddView(row);
            }
        }

        btnAdd.Click += (s, e) =>
        {
            string val = (edtNew.Text ?? "").Replace("|", "").Trim();
            if (string.IsNullOrWhiteSpace(val)) return;
            var cur = AppDatabase.GetStudentCategories(_prefs);
            if (!cur.Contains(val))
            {
                cur.Add(val);
                AppDatabase.SaveStudentCategories(_prefs, cur);
                edtNew.Text = "";
                RenderCats();
                ShowToast($"✅ تمت إضافة المستوى ({val})");
            }
            else ShowToast("هذا المستوى موجود مسبقاً");
        };

        RenderCats();

        NewDialog()
            .SetTitle("🏷️ إدارة مستويات / فئات الطلاب")
            .SetView(root)
            .SetNegativeButton("رجوع", (s, e) => onClosed?.Invoke())
            .Show();
    }

    // ============================================================
    // 2. نافذة رصد وتعديل اختبار الأجزاء (+ حاسبة الخصم الفورية)
    // ============================================================
    private void OpenRecordExamDialog(
        StudentRecord? preselectedStudent = null,
        List<int>? preselectedJuz = null,
        ExamRecord? editingExam = null,
        Action? onSaved = null)
    {
        var allStudents = _db.GetAllStudents();
        if (allStudents.Count == 0)
        {
            ShowToast("أضف طالباً واحداً على الأقل أولاً");
            return;
        }

        StudentRecord chosenStudent = preselectedStudent
            ?? (editingExam != null ? allStudents.FirstOrDefault(s => s.StudentKey == editingExam.StudentKey) : null)
            ?? allStudents[0];

        var selectedJuz = new HashSet<int>(
            editingExam != null ? editingExam.ParsedJuzNumbers()
            : (preselectedJuz != null ? preselectedJuz : new List<int>()));

        string examDateIso = editingExam != null && !string.IsNullOrWhiteSpace(editingExam.ExamDate)
            ? editingExam.ExamDate
            : DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        double maxScore = editingExam != null && editingExam.MaxScore > 0 ? editingExam.MaxScore : 100.0;
        double scoreVal = editingExam != null ? editingExam.Score : maxScore;
        int hifzErr = editingExam?.HifzMistakes ?? 0;
        int alertErr = editingExam?.AlertMistakes ?? 0;
        int tajErr = editingExam?.TajweedMistakes ?? 0;
        bool manualScoreOverride = editingExam != null;

        var scroll = new ScrollView(this);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(Dp(12), Dp(8), Dp(12), Dp(14));

        var edtCustomScope = MakeEditText("أو اكتب وصف نطاق مخصص (اختياري، مثل: سورة البقرة كاملة)", editingExam != null && selectedJuz.Count == 0 ? editingExam.ScopeLabel : "");
        var tvAttemptInfo = new TextView(this) { TextSize = 12 };
        tvAttemptInfo.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvAttemptInfo.SetTypeface(null, TypefaceStyle.Bold);
        tvAttemptInfo.SetPadding(0, Dp(6), 0, Dp(4));

        var smartInfo = _db.GetStudentSmartExamJuzInfo(chosenStudent);
        var tvSmartHint = new TextView(this) { TextSize = 11 };
        tvSmartHint.SetTextColor(Color.ParseColor(ColTextSub));
        tvSmartHint.SetPadding(Dp(4), Dp(4), Dp(4), 0);

        void UpdateSmartHintLabel()
        {
            var sbH = new StringBuilder();
            if (smartInfo.MemorizedJuz.Count > 0)
                sbH.Append($"📖 محفوظه المسجّل: {smartInfo.MemorizedJuz.Count} أجزاء");
            else
                sbH.Append("📖 محفوظه المسجّل: لم يُرصد بعد");
            if (smartInfo.TestedJuz.Count > 0)
            {
                var tList = smartInfo.TestedJuz.OrderBy(x => x).ToList();
                sbH.Append($"  •  ✓ مُختبَر سابقاً: ({string.Join("، ", tList)})");
            }
            tvSmartHint.Text = sbH.ToString();
        }

        Action? refreshCellsDelegate = null;

        var btnPickSt = MakeSmallBtn($"👤 الطالب: {chosenStudent.Name}", ColTabActiveBg, ColTabActiveTxt);
        btnPickSt.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4) };
        if (editingExam == null)
        {
            btnPickSt.Click += (s, e) =>
            {
                string[] stNames = allStudents.Select(x => x.Name).ToArray();
                NewDialog()
                    .SetTitle("اختر الطالب المختبَر")
                    .SetItems(stNames, (d, a) =>
                    {
                        chosenStudent = allStudents[a.Which];
                        btnPickSt.Text = $"👤 الطالب: {chosenStudent.Name}";
                        smartInfo = _db.GetStudentSmartExamJuzInfo(chosenStudent);
                        UpdateSmartHintLabel();
                        refreshCellsDelegate?.Invoke();
                        RefreshScopeAndAttempt();
                    })
                    .Show();
            };
        }
        box.AddView(btnPickSt);
        UpdateSmartHintLabel();
        box.AddView(tvSmartHint);

        var btnDate = MakeSmallBtn($"📅 تاريخ الاختبار: {examDateIso} ({ArabicHelper.ToHijriFromIso(examDateIso)})", IsDark ? "#232736" : "#ECEFF1", ColText);
        btnDate.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(6) };
        btnDate.Click += (s, e) => ShowDatePicker(examDateIso, d =>
        {
            examDateIso = d;
            btnDate.Text = $"📅 تاريخ الاختبار: {examDateIso} ({ArabicHelper.ToHijriFromIso(examDateIso)})";
        });
        box.AddView(btnDate);

        var tvJuzLbl = new TextView(this) { Text = "\n📚 حدّد الجزء أو الأجزاء المختبَرة (اضغط للتحديد أو الإلغاء):", TextSize = 12 };
        tvJuzLbl.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvJuzLbl.SetTypeface(null, TypefaceStyle.Bold);
        box.AddView(tvJuzLbl);

        var quickRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        quickRow.SetPadding(0, Dp(4), 0, Dp(4));
        var btnQ3 = MakeSmallBtn("آخر 3 أجزاء", IsDark ? "#232736" : "#ECEFF1", ColText);
        var btnQ5 = MakeSmallBtn("آخر 5 أجزاء", IsDark ? "#232736" : "#ECEFF1", ColText);
        var btnQAll = MakeSmallBtn("المصحف كاملاً", IsDark ? "#232736" : "#ECEFF1", ColText);
        var btnQClr = MakeSmallBtn("تفريغ", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");
        var qBtns = new[] { btnQ3, btnQ5, btnQAll, btnQClr };
        for (int i = 0; i < qBtns.Length; i++)
        {
            qBtns[i].SetPadding(Dp(4), Dp(4), Dp(4), Dp(4));
            qBtns[i].LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)
            {
                LeftMargin = i > 0 ? Dp(2) : 0,
                RightMargin = i < qBtns.Length - 1 ? Dp(2) : 0
            };
            quickRow.AddView(qBtns[i]);
        }
        box.AddView(quickRow);

        var juzCells = new TextView[30];
        for (int r = 0; r < 3; r++)
        {
            var jRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            jRow.SetPadding(0, Dp(3), 0, 0);
            for (int c = 0; c < 10; c++)
            {
                int jNum = r * 10 + c + 1;
                var tvCell = new TextView(this)
                {
                    Text = jNum.ToString(CultureInfo.InvariantCulture),
                    TextSize = 11,
                    Gravity = GravityFlags.Center,
                    LayoutParameters = new LinearLayout.LayoutParams(0, Dp(28), 1f) { LeftMargin = Dp(1), RightMargin = Dp(1) }
                };
                tvCell.SetTypeface(null, TypefaceStyle.Bold);
                tvCell.Click += (s, e) =>
                {
                    if (!selectedJuz.Add(jNum)) selectedJuz.Remove(jNum);
                    RefreshJuzCells();
                    RefreshScopeAndAttempt();
                };
                juzCells[jNum - 1] = tvCell;
                jRow.AddView(tvCell);
            }
            box.AddView(jRow);
        }

        void RefreshJuzCells()
        {
            for (int j = 1; j <= 30; j++)
            {
                bool on = selectedJuz.Contains(j);
                bool tested = smartInfo.TestedJuz.Contains(j);
                var bg = new GradientDrawable();
                bg.SetCornerRadius(Dp(5));
                bg.SetColor(Color.ParseColor(on ? "#1B5E20" : (tested ? (IsDark ? "#2D2716" : "#FFF8E1") : (IsDark ? "#1E2230" : "#F1F5F9"))));
                bg.SetStroke(1, Color.ParseColor(on ? "#81C784" : (tested ? "#D4AF37" : ColCardBorder)));
                juzCells[j - 1].Background = bg;
                juzCells[j - 1].Text = tested ? $"{j}✓" : j.ToString(CultureInfo.InvariantCulture);
                juzCells[j - 1].TextSize = tested ? 9 : 11;
                juzCells[j - 1].SetTextColor(on ? Color.White : Color.ParseColor(tested ? (IsDark ? "#FFD54F" : "#E65100") : ColTextSub));
            }
        }

        refreshCellsDelegate = RefreshJuzCells;

        void PickSmartLastJuz(int count)
        {
            selectedJuz.Clear();
            var untestedMemorized = smartInfo.MemorizedJuz
                .Where(j => !smartInfo.TestedJuz.Contains(j))
                .OrderBy(j => j)
                .ToList();

            List<int> chosen;
            string toastMsg;

            if (untestedMemorized.Count > 0)
            {
                chosen = untestedMemorized.Skip(Math.Max(0, untestedMemorized.Count - count)).ToList();
                toastMsg = $"🎯 تم اختيار آخر {chosen.Count} أجزاء من المحفوظ غير المختبَرة ({string.Join("، ", chosen)})";
            }
            else
            {
                var allUntested = Enumerable.Range(1, 30).Where(j => !smartInfo.TestedJuz.Contains(j)).ToList();
                if (allUntested.Count > 0)
                {
                    chosen = allUntested.Skip(Math.Max(0, allUntested.Count - count)).ToList();
                    toastMsg = smartInfo.TestedJuz.Count > 0
                        ? $"🎯 تم تجاوز الأجزاء المختبَرة سابقاً واختيار ({string.Join("، ", chosen)})"
                        : $"📚 تم اختيار آخر {chosen.Count} أجزاء ({string.Join("، ", chosen)})";
                }
                else
                {
                    chosen = Enumerable.Range(31 - count, count).ToList();
                    toastMsg = "ℹ️ جميع الأجزاء الـ 30 سبق اختبارها — يمكنك تعديل التحديد يدوياً لإعادة الاختبار";
                }
            }

            foreach (int j in chosen) selectedJuz.Add(j);
            RefreshJuzCells();
            RefreshScopeAndAttempt();
            ShowToast(toastMsg, ToastLength.Long);
        }

        btnQ3.Click += (s, e) => PickSmartLastJuz(3);
        btnQ5.Click += (s, e) => PickSmartLastJuz(5);
        btnQAll.Click += (s, e) => { selectedJuz.Clear(); for (int j = 1; j <= 30; j++) selectedJuz.Add(j); RefreshJuzCells(); RefreshScopeAndAttempt(); };
        btnQClr.Click += (s, e) => { selectedJuz.Clear(); RefreshJuzCells(); RefreshScopeAndAttempt(); };

        box.AddView(edtCustomScope);
        box.AddView(tvAttemptInfo);

        string ResolveCurrentScope() => AppDatabase.FormatJuzScopeLabel(selectedJuz.ToList(), edtCustomScope.Text?.Trim() ?? "");

        void RefreshScopeAndAttempt()
        {
            string scope = ResolveCurrentScope();
            int nextAtt = editingExam != null ? editingExam.AttemptNumber : _db.GetNextExamAttemptNumber(chosenStudent.StudentKey, scope);
            tvAttemptInfo.Text = $"📌 النطاق: {scope}  |  🔁 المحاولة رقم: {nextAtt}";
        }

        edtCustomScope.TextChanged += (s, e) => RefreshScopeAndAttempt();
        RefreshJuzCells();
        RefreshScopeAndAttempt();

        var tvScoreSec = new TextView(this) { Text = "\n🧮 الدرجة وحاسبة الخصم الفورية:", TextSize = 12 };
        tvScoreSec.SetTextColor(Color.ParseColor(ColAccentTitle));
        tvScoreSec.SetTypeface(null, TypefaceStyle.Bold);
        box.AddView(tvScoreSec);

        var maxRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        maxRow.SetPadding(0, Dp(4), 0, Dp(4));
        double[] maxPresets = { 100, 50, 20, 10 };
        var edtMaxScore = MakeEditText("النهاية العظمى", maxScore.ToString("0.##", CultureInfo.InvariantCulture), InputTypes.ClassNumber | InputTypes.NumberFlagDecimal);
        var edtScore = MakeEditText("الدرجة المحققة", scoreVal.ToString("0.##", CultureInfo.InvariantCulture), InputTypes.ClassNumber | InputTypes.NumberFlagDecimal);

        var btnErrHifz = MakeSmallBtn("−1 حفظ (0)", IsDark ? "#381B1E" : "#FFEBEE", IsDark ? "#EF9A9A" : "#C62828");
        var btnErrAlert = MakeSmallBtn("−0.5 تنبيه (0)", IsDark ? "#332A14" : "#FFF8E1", IsDark ? "#FFD54F" : "#F57F17");
        var btnErrTaj = MakeSmallBtn("−0.5 تجويد (0)", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
        var btnResetErr = MakeSmallBtn("↩️", IsDark ? "#232736" : "#ECEFF1", ColText);

        var tvGradeBadge = new TextView(this) { TextSize = 13, Gravity = GravityFlags.Center };
        tvGradeBadge.SetPadding(Dp(10), Dp(6), Dp(10), Dp(6));
        tvGradeBadge.SetTypeface(null, TypefaceStyle.Bold);
        var gBg = new GradientDrawable();
        gBg.SetCornerRadius(Dp(8));
        gBg.SetColor(Color.ParseColor(ColTabActiveBg));
        tvGradeBadge.Background = gBg;
        tvGradeBadge.SetTextColor(Color.ParseColor(ColTabActiveTxt));

        bool suppressTextEvents = false;

        foreach (double mp in maxPresets)
        {
            double capMp = mp;
            var mb = MakeSmallBtn($"من {mp:0}", IsDark ? "#232736" : "#ECEFF1", ColText);
            mb.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(2), RightMargin = Dp(2) };
            mb.Click += (s, e) =>
            {
                maxScore = capMp;
                edtMaxScore.Text = maxScore.ToString("0.##", CultureInfo.InvariantCulture);
                manualScoreOverride = false;
                RecalcScoreFromMistakes();
            };
            maxRow.AddView(mb);
        }
        box.AddView(maxRow);

        var scoreInputsRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        edtScore.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4), TopMargin = Dp(4) };
        edtMaxScore.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4), TopMargin = Dp(4) };
        scoreInputsRow.AddView(edtScore);
        scoreInputsRow.AddView(edtMaxScore);
        box.AddView(scoreInputsRow);

        var deductRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        deductRow.SetPadding(0, Dp(6), 0, Dp(4));

        btnErrHifz.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.1f) { LeftMargin = Dp(2) };
        btnErrAlert.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.1f) { LeftMargin = Dp(2), RightMargin = Dp(2) };
        btnErrTaj.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.1f) { LeftMargin = Dp(2), RightMargin = Dp(2) };
        btnResetErr.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
        btnErrHifz.SetPadding(Dp(4), Dp(6), Dp(4), Dp(6));
        btnErrAlert.SetPadding(Dp(4), Dp(6), Dp(4), Dp(6));
        btnErrTaj.SetPadding(Dp(4), Dp(6), Dp(4), Dp(6));

        deductRow.AddView(btnErrHifz);
        deductRow.AddView(btnErrAlert);
        deductRow.AddView(btnErrTaj);
        deductRow.AddView(btnResetErr);
        box.AddView(deductRow);

        box.AddView(tvGradeBadge);

        void RefreshGradeBanner()
        {
            btnErrHifz.Text = $"−1 حفظ ({hifzErr})";
            btnErrAlert.Text = $"−0.5 تنبيه ({alertErr})";
            btnErrTaj.Text = $"−0.5 تجويد ({tajErr})";
            string grade = AppDatabase.ComputeExamGrade(scoreVal, maxScore);
            int pct = maxScore > 0 ? Math.Clamp((int)Math.Round(scoreVal * 100.0 / maxScore), 0, 100) : 0;
            tvGradeBadge.Text = $"🏆 النتيجة: {scoreVal:0.##} / {maxScore:0.##}  ({pct}%)  —  التقدير: {grade}";
        }

        void RecalcScoreFromMistakes()
        {
            double deducted = (hifzErr * 1.0) + (alertErr * 0.5) + (tajErr * 0.5);
            scoreVal = Math.Max(0.0, Math.Round((maxScore - deducted) * 2.0) / 2.0);
            suppressTextEvents = true;
            edtScore.Text = scoreVal.ToString("0.##", CultureInfo.InvariantCulture);
            suppressTextEvents = false;
            RefreshGradeBanner();
        }

        btnErrHifz.Click += (s, e) => { hifzErr++; manualScoreOverride = false; RecalcScoreFromMistakes(); };
        btnErrAlert.Click += (s, e) => { alertErr++; manualScoreOverride = false; RecalcScoreFromMistakes(); };
        btnErrTaj.Click += (s, e) => { tajErr++; manualScoreOverride = false; RecalcScoreFromMistakes(); };
        btnResetErr.Click += (s, e) => { hifzErr = 0; alertErr = 0; tajErr = 0; manualScoreOverride = false; RecalcScoreFromMistakes(); };

        edtScore.TextChanged += (s, e) =>
        {
            if (suppressTextEvents) return;
            if (double.TryParse((edtScore.Text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
            {
                scoreVal = Math.Max(0, v);
                manualScoreOverride = true;
                RefreshGradeBanner();
            }
        };
        edtMaxScore.TextChanged += (s, e) =>
        {
            if (double.TryParse((edtMaxScore.Text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double m) && m > 0)
            {
                maxScore = m;
                if (!manualScoreOverride) RecalcScoreFromMistakes();
                else RefreshGradeBanner();
            }
        };

        RefreshGradeBanner();

        var edtNotes = MakeEditText("ملاحظات اللجنة أو الشيخ (اختياري)", editingExam?.Notes ?? "", InputTypes.ClassText | InputTypes.TextFlagMultiLine);
        EnableInnerVerticalScroll(edtNotes, 2, 5);
        box.AddView(edtNotes);

        scroll.AddView(box);

        NewDialog()
            .SetTitle(editingExam != null ? $"✏️ تعديل اختبار: {chosenStudent.Name}" : "📝 رصد درجة اختبار جديد")
            .SetView(scroll)
            .SetPositiveButton("💾 حفظ النتيجة", (s, e) =>
            {
                string scope = ResolveCurrentScope();
                string juzCsv = string.Join(",", selectedJuz.OrderBy(j => j));
                string grade = AppDatabase.ComputeExamGrade(scoreVal, maxScore);

                ExamRecord savedRec;
                if (editingExam != null)
                {
                    editingExam.ExamDate = examDateIso;
                    editingExam.HijriDate = ArabicHelper.ToHijriFromIso(examDateIso);
                    editingExam.JuzList = juzCsv;
                    editingExam.ScopeLabel = scope;
                    editingExam.Score = scoreVal;
                    editingExam.MaxScore = maxScore;
                    editingExam.GradeLabel = grade;
                    editingExam.HifzMistakes = hifzErr;
                    editingExam.AlertMistakes = alertErr;
                    editingExam.TajweedMistakes = tajErr;
                    editingExam.Notes = edtNotes.Text?.Trim() ?? "";
                    _db.UpdateExam(editingExam);
                    savedRec = editingExam;
                }
                else
                {
                    savedRec = new ExamRecord
                    {
                        StudentId = chosenStudent.Id,
                        StudentKey = chosenStudent.StudentKey,
                        StudentName = chosenStudent.Name,
                        ExamDate = examDateIso,
                        HijriDate = ArabicHelper.ToHijriFromIso(examDateIso),
                        JuzList = juzCsv,
                        ScopeLabel = scope,
                        AttemptNumber = _db.GetNextExamAttemptNumber(chosenStudent.StudentKey, scope),
                        Score = scoreVal,
                        MaxScore = maxScore,
                        GradeLabel = grade,
                        HifzMistakes = hifzErr,
                        AlertMistakes = alertErr,
                        TajweedMistakes = tajErr,
                        Notes = edtNotes.Text?.Trim() ?? ""
                    };
                    savedRec.Id = _db.AddExam(savedRec);
                }

                onSaved?.Invoke();
                ShowToast($"✅ تم حفظ اختبار ({chosenStudent.Name}) — {scoreVal:0.##}/{maxScore:0.##} ({grade})", ToastLength.Long);

                if (savedRec.Percent >= 60)
                {
                    NewDialog()
                        .SetTitle("🎉 تم حفظ نتيجة الاختبار بنجاح")
                        .SetMessage($"الطالب: {chosenStudent.Name}\nالنطاق: {savedRec.ScopeLabel}\nالدرجة: {savedRec.Score:0.##}/{savedRec.MaxScore:0.##} ({savedRec.GradeLabel})\n\nهل تودّ إصدار شهادة نجاح في هذا الاختبار الآن؟")
                        .SetPositiveButton("📜 إصدار شهادة الآن", (d2, e2) => OpenIssueCertificateDialog(chosenStudent, preselectedExam: savedRec))
                        .SetNegativeButton("لاحقاً", (d2, e2) => { })
                        .Show();
                }
            })
            .SetNegativeButton("إلغاء", (s, e) => { })
            .Show();
    }

    // ============================================================
    // 3. شاشة كشف الاختبارات وزر طباعة كشف الاختبار (PDF / Excel / واتساب)
    // ============================================================
    private void OpenExamsSheetDialog(StudentRecord? fixedStudent = null)
    {
        _db.CleanupOrphanExams();
        int filterJuz = 0;
        bool useDateFilter = false;
        string dStart = _rangeStart;
        string dEnd = _rangeEnd;
        StudentRecord? selectedStudentFilter = fixedStudent;

        var outerScroll = new ScrollView(this);
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetPadding(Dp(12), Dp(8), Dp(12), Dp(14));

        var topBtnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        var btnAddExam = MakeSmallBtn("➕ رصد اختبار", "#1B5E20", "#FFFFFF");
        btnAddExam.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };

        var btnPrintSheet = MakeSmallBtn("🖨️ طباعة كشف الاختبار", "#00695C", "#FFFFFF");
        btnPrintSheet.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1.3f) { RightMargin = Dp(4) };

        topBtnRow.AddView(btnAddExam);
        topBtnRow.AddView(btnPrintSheet);
        root.AddView(topBtnRow);

        var filterRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        filterRow.SetPadding(0, Dp(6), 0, Dp(4));

        var btnFilterJuz = MakeSmallBtn("📚 الأجزاء: الكل", IsDark ? "#232736" : "#ECEFF1", ColText);
        btnFilterJuz.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { LeftMargin = Dp(4) };

        var btnFilterDate = MakeSmallBtn("📅 الفترة: الكل", IsDark ? "#232736" : "#ECEFF1", ColText);
        btnFilterDate.LayoutParameters = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f) { RightMargin = Dp(4) };

        filterRow.AddView(btnFilterJuz);
        filterRow.AddView(btnFilterDate);
        root.AddView(filterRow);

        Button? btnFilterStudent = null;
        if (fixedStudent == null)
        {
            btnFilterStudent = MakeSmallBtn("👤 الطالب: الكل (اضغط لفرز اختبارات طالب معين)", IsDark ? "#232736" : "#ECEFF1", ColText);
            btnFilterStudent.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(4), BottomMargin = Dp(2) };
            root.AddView(btnFilterStudent);
        }

        var tvCount = new TextView(this) { TextSize = 12 };
        tvCount.SetTextColor(Color.ParseColor(ColTextSub));
        tvCount.SetPadding(0, Dp(4), 0, Dp(6));
        root.AddView(tvCount);

        var listHost = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.AddView(listHost);
        outerScroll.AddView(root);

        List<ExamRecord> LoadFiltered() =>
            _db.GetAllExams(
                studentKey: selectedStudentFilter?.StudentKey,
                filterJuz: filterJuz,
                startDate: useDateFilter ? dStart : null,
                endDate: useDateFilter ? dEnd : null);

        void RenderExams()
        {
            listHost.RemoveAllViews();
            var items = LoadFiltered();
            tvCount.Text = $"إجمالي الاختبارات المعروضة: {items.Count}";

            if (items.Count == 0)
            {
                var tvE = new TextView(this) { Text = "لا توجد اختبارات مسجّلة مطابقة لهذا الفلتر بعد.", TextSize = 13 };
                tvE.SetTextColor(Color.ParseColor(ColTextSub));
                tvE.SetPadding(Dp(6), Dp(10), Dp(6), Dp(10));
                listHost.AddView(tvE);
                return;
            }

            var studentsByKey = _db.GetAllStudents().GroupBy(s => s.StudentKey).ToDictionary(g => g.Key, g => g.First());

            foreach (var ex in items)
            {
                var captured = ex;
                var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
                card.SetPadding(Dp(10), Dp(8), Dp(10), Dp(8));
                var bg = new GradientDrawable();
                bg.SetCornerRadius(Dp(8));
                bg.SetColor(Color.ParseColor(ColStudentItemBg));
                bg.SetStroke(1, Color.ParseColor(ColStudentItemBorder));
                card.Background = bg;
                card.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(8) };

                string gradeCol = ex.Percent >= 80 ? (IsDark ? "#81C784" : "#2E7D32")
                                : ex.Percent >= 60 ? (IsDark ? "#FFD54F" : "#F57F17")
                                : (IsDark ? "#EF9A9A" : "#C62828");

                var tvHead = new TextView(this)
                {
                    Text = $"👤 {ex.StudentName}  |  🏆 {ex.Score:0.##}/{ex.MaxScore:0.##} ({ex.Percent}% — {ex.GradeLabel})",
                    TextSize = 13
                };
                tvHead.SetTextColor(Color.ParseColor(gradeCol));
                tvHead.SetTypeface(null, TypefaceStyle.Bold);
                card.AddView(tvHead);

                string errInfo = (ex.HifzMistakes + ex.AlertMistakes + ex.TajweedMistakes) > 0
                    ? $"\n• الأخطاء: حفظ {ex.HifzMistakes} | تنبيه {ex.AlertMistakes} | تجويد {ex.TajweedMistakes}" : "";
                string noteInfo = !string.IsNullOrWhiteSpace(ex.Notes) ? $"\n• ملاحظة: {ex.Notes}" : "";

                var tvBody = new TextView(this)
                {
                    Text = $"📚 النطاق: {ex.ScopeLabel} (محاولة #{ex.AttemptNumber})\n📅 التاريخ: {ex.ExamDate} ({ex.HijriDate}){errInfo}{noteInfo}",
                    TextSize = 12
                };
                tvBody.SetTextColor(Color.ParseColor(ColTextSub));
                tvBody.SetPadding(0, Dp(3), 0, 0);
                tvBody.SetTextIsSelectable(true);
                card.AddView(tvBody);

                var actRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                actRow.SetPadding(0, Dp(4), 0, 0);

                if (studentsByKey.TryGetValue(ex.StudentKey, out var stObj))
                {
                    var btnCert = MakeSmallBtn("📜 شهادة", "#9E7628", "#FFFFFF");
                    btnCert.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(4) };
                    btnCert.Click += (s, e) => OpenIssueCertificateDialog(stObj, preselectedExam: captured);
                    actRow.AddView(btnCert);
                }

                if (IsEditMode)
                {
                    var btnEd = MakeSmallBtn("✏️ تعديل", IsDark ? "#263238" : "#E3F2FD", IsDark ? "#90CAF9" : "#0D47A1");
                    btnEd.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent) { LeftMargin = Dp(4) };
                    btnEd.Click += (s, e) => OpenRecordExamDialog(editingExam: captured, onSaved: RenderExams);
                    actRow.AddView(btnEd);

                    var btnDel = MakeSmallBtn("🗑️ حذف", IsDark ? "#3B1F23" : "#FFEBEE", IsDark ? "#EF9A9A" : "#B71C1C");
                    btnDel.LayoutParameters = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
                    btnDel.Click += (s, e) =>
                    {
                        ConfirmCriticalAction("حذف نتيجة الاختبار", $"هل تريد حذف اختبار ({captured.StudentName} - {captured.ScopeLabel})؟", "نعم، احذف", () =>
                        {
                            _db.DeleteExam(captured.Id);
                            RenderExams();
                            ShowToast("تم حذف نتيجة الاختبار");
                        });
                    };
                    actRow.AddView(btnDel);
                }

                if (actRow.ChildCount > 0) card.AddView(actRow);
                listHost.AddView(card);
            }
        }

        btnAddExam.Click += (s, e) => OpenRecordExamDialog(preselectedStudent: selectedStudentFilter, onSaved: RenderExams);

        if (btnFilterStudent != null)
        {
            btnFilterStudent.Click += (s, e) =>
            {
                var allStudents = _db.GetAllStudents();
                var examCounts = _db.GetAllExams()
                    .GroupBy(x => x.StudentKey)
                    .ToDictionary(g => g.Key, g => g.Count());
                var orderedStudents = allStudents
                    .OrderByDescending(st => examCounts.TryGetValue(st.StudentKey, out var c) ? c : 0)
                    .ThenBy(st => st.Name)
                    .ToList();

                var opts = new List<string> { "👥 كل الطلاب" };
                foreach (var st in orderedStudents)
                {
                    int cnt = examCounts.TryGetValue(st.StudentKey, out var c) ? c : 0;
                    opts.Add(cnt > 0 ? $"👤 {st.Name} ({cnt} اختبار)" : $"👤 {st.Name}");
                }

                NewDialog()
                    .SetTitle("فرز الاختبارات حسب الطالب")
                    .SetItems(opts.ToArray(), (d, a) =>
                    {
                        if (a.Which == 0)
                        {
                            selectedStudentFilter = null;
                            btnFilterStudent.Text = "👤 الطالب: الكل (اضغط لفرز اختبارات طالب معين)";
                        }
                        else
                        {
                            selectedStudentFilter = orderedStudents[a.Which - 1];
                            btnFilterStudent.Text = $"👤 الطالب: {selectedStudentFilter.Name} (اضغط للتغيير)";
                        }
                        RenderExams();
                    })
                    .Show();
            };
        }

        btnFilterJuz.Click += (s, e) =>
        {
            var opts = new List<string> { "كل الأجزاء" };
            for (int j = 1; j <= 30; j++) opts.Add($"الجزء {j} ({QuranParser.GetArabicJuzName(j)})");
            NewDialog()
                .SetTitle("تصفية حسب الجزء")
                .SetItems(opts.ToArray(), (d, a) =>
                {
                    filterJuz = a.Which;
                    btnFilterJuz.Text = filterJuz == 0 ? "📚 الأجزاء: الكل" : $"📚 الجزء {filterJuz}";
                    RenderExams();
                })
                .Show();
        };

        btnFilterDate.Click += (s, e) =>
        {
            string[] opts = { "كل التواريخ", $"فترة التقرير الحالية ({_rangeStart} إلى {_rangeEnd})" };
            NewDialog()
                .SetTitle("تصفية حسب الفترة")
                .SetItems(opts, (d, a) =>
                {
                    useDateFilter = a.Which == 1;
                    dStart = _rangeStart;
                    dEnd = _rangeEnd;
                    btnFilterDate.Text = useDateFilter ? $"📅 {dStart} ← {dEnd}" : "📅 الفترة: الكل";
                    RenderExams();
                })
                .Show();
        };

        btnPrintSheet.Click += (s, e) =>
        {
            var items = LoadFiltered();
            if (items.Count == 0) { ShowToast("لا توجد اختبارات لطباعتها"); return; }
            string[] formats =
            {
                "📄 طباعة / تصدير كشف الاختبارات (PDF)",
                "📊 تصدير كشف الاختبارات (Excel .xlsx)",
                "💬 مشاركة ملخص الاختبارات للواتساب"
            };
            NewDialog()
                .SetTitle("🖨️ اختر صيغة كشف الاختبار")
                .SetItems(formats, (d, a) => ExportExamsSheet(items, selectedStudentFilter, filterJuz, a.Which))
                .SetNegativeButton("إلغاء", (d, a) => { })
                .Show();
        };

        RenderExams();

        NewDialog()
            .SetTitle(fixedStudent != null ? $"📝 اختبارات الطالب: {fixedStudent.Name}" : "📝 سجل وكشف اختبارات الأجزاء")
            .SetView(outerScroll)
            .SetNegativeButton("إغلاق", (s, e) => { })
            .Show();
    }

    private void ExportExamsSheet(List<ExamRecord> items, StudentRecord? fixedStudent, int filterJuz, int mode)
    {
        string scopeSub = filterJuz > 0 ? $"الجزء {filterJuz}" : "جميع الأجزاء";
        string title = fixedStudent != null
            ? $"كشف اختبارات الطالب: {fixedStudent.Name}"
            : "كشف نتائج اختبارات الحلقة القرآنية";
        string subTitle = $"النطاق: {scopeSub}  |  عدد الاختبارات: {items.Count}  |  التاريخ: {ArabicHelper.ToHijriFull(DateTime.Now)}";

        var headers = new List<string> { "اسم الطالب", "نطاق الاختبار", "المحاولة", "التاريخ", "الدرجة", "النسبة", "التقدير", "ملاحظات" };
        var rows = items.Select(x => new List<string>
        {
            x.StudentName,
            x.ScopeLabel,
            $"#{x.AttemptNumber}",
            x.ExamDate,
            $"{x.Score:0.##} / {x.MaxScore:0.##}",
            $"{x.Percent}%",
            x.GradeLabel,
            x.Notes
        }).ToList();

        if (mode == 0)
        {
            var loading = ShowLoadingDialog("⏳ جاري تجهيز كشف الاختبارات PDF...");
            Task.Run(() =>
            {
                double avg = items.Count > 0 ? items.Average(x => x.Percent) : 0;
                int passed = items.Count(x => x.Percent >= 60);
                string banner = $"إجمالي الاختبارات: {items.Count}  |  الناجحون: {passed}  |  متوسط الدرجات: {avg:0.#}%";
                byte[] pdf = PdfTableExporter.BuildTablePdf(title, subTitle, headers, rows, banner);
                string fileName = $"Halaqa_Exams_{DateTime.Now:yyyy-MM-dd}.pdf";
                RunOnUiThread(() =>
                {
                    try { loading.Dismiss(); } catch { }
                    FileExportHelper.ExportWithMode(this, _prefs, fileName, "application/pdf", pdf, FileExportHelper.FolderExams, "مشاركة / طباعة كشف الاختبارات PDF", forceSave: false, autoShare: true, isDark: IsDark);
                });
            });
        }
        else if (mode == 1)
        {
            var loading = ShowLoadingDialog("⏳ جاري تجهيز كشف الاختبارات Excel...");
            Task.Run(() =>
            {
                var sheet = new ExcelXlsxExporter.SheetData { Name = "كشف الاختبارات", Headers = headers, Rows = rows };
                byte[] bytes = ExcelXlsxExporter.BuildWorkbook(new List<ExcelXlsxExporter.SheetData> { sheet });
                string fileName = $"Halaqa_Exams_{DateTime.Now:yyyy-MM-dd}.xlsx";
                RunOnUiThread(() =>
                {
                    try { loading.Dismiss(); } catch { }
                    FileExportHelper.ExportWithMode(this, _prefs, fileName, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", bytes, FileExportHelper.FolderExams, "مشاركة كشف الاختبارات Excel", forceSave: false, autoShare: true, isDark: IsDark);
                });
            });
        }
        else
        {
            var sb = new StringBuilder();
            sb.AppendLine($"📝 *{title}*");
            sb.AppendLine($"📅 {subTitle}");
            sb.AppendLine("•┈┈┈┈• 🔏 •┈┈┈┈•\n");
            int idx = 0;
            foreach (var x in items)
            {
                idx++;
                sb.AppendLine($"{idx}. *{x.StudentName}* — {x.ScopeLabel} (محاولة #{x.AttemptNumber})");
                sb.AppendLine($"   🏆 الدرجة: *{x.Score:0.##}/{x.MaxScore:0.##}* ({x.Percent}% — *{x.GradeLabel}*) | 📅 {x.ExamDate}");
                if (!string.IsNullOrWhiteSpace(x.Notes))
                    sb.AppendLine($"   📝 {x.Notes}");
            }
            var sendIntent = new Intent(Intent.ActionSend);
            sendIntent.SetType("text/plain");
            sendIntent.PutExtra(Intent.ExtraText, sb.ToString().TrimEnd());
            StartActivity(Intent.CreateChooser(sendIntent, "مشاركة كشف الاختبارات"));
        }
    }
}
