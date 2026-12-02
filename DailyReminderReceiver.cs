#pragma warning disable CS0618, CA1416, CA1422

using Android.App;
using Android.Content;
using Android.OS;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HalaqaAttendance;

[BroadcastReceiver(Enabled = true, Exported = false)]
public class DailyReminderReceiver : BroadcastReceiver
{
    public const string ChannelId = "halaqa_daily_reminder";
    private const int ReminderRequestCode = 4401;
    private const int NotificationId = 4402;

    public static void ScheduleIfEnabled(Context ctx)
    {
        var prefs = ctx.GetSharedPreferences("HalaqaPrefs", FileCreationMode.Private);
        if (prefs == null) return;
        bool enabled = prefs.GetBoolean("DailyReminderEnabled", false);
        if (!enabled)
        {
            Cancel(ctx);
            return;
        }

        int hour = Math.Clamp(prefs.GetInt("DailyReminderHour", 21), 0, 23);
        int minute = Math.Clamp(prefs.GetInt("DailyReminderMinute", 30), 0, 59);
        ScheduleDaily(ctx, hour, minute);
    }

    public static void ScheduleDaily(Context ctx, int hour, int minute)
    {
        try
        {
            var alarmMgr = ctx.GetSystemService(Context.AlarmService) as AlarmManager;
            if (alarmMgr == null) return;

            var intent = new Intent(ctx, typeof(DailyReminderReceiver));
            var flags = Build.VERSION.SdkInt >= BuildVersionCodes.M
                ? PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable
                : PendingIntentFlags.UpdateCurrent;
            var pi = PendingIntent.GetBroadcast(ctx, ReminderRequestCode, intent, flags);
            if (pi == null) return;

            var now = DateTime.Now;
            var next = new DateTime(now.Year, now.Month, now.Day, hour, minute, 0);
            if (next <= now) next = next.AddDays(1);

            long triggerMs = new DateTimeOffset(next).ToUnixTimeMilliseconds();
            alarmMgr.SetInexactRepeating(AlarmType.RtcWakeup, triggerMs, AlarmManager.IntervalDay, pi);
        }
        catch { }
    }

    public static void Cancel(Context ctx)
    {
        try
        {
            var alarmMgr = ctx.GetSystemService(Context.AlarmService) as AlarmManager;
            if (alarmMgr == null) return;

            var intent = new Intent(ctx, typeof(DailyReminderReceiver));
            var flags = Build.VERSION.SdkInt >= BuildVersionCodes.M
                ? PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable
                : PendingIntentFlags.UpdateCurrent;
            var pi = PendingIntent.GetBroadcast(ctx, ReminderRequestCode, intent, flags);
            if (pi != null) alarmMgr.Cancel(pi);
        }
        catch { }
    }

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null) return;
        try
        {
            var prefs = context.GetSharedPreferences("HalaqaPrefs", FileCreationMode.Private);
            if (prefs == null || !prefs.GetBoolean("DailyReminderEnabled", false)) return;

            ArabicHelper.SyncHijriOffset(prefs);
            string todayIso = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var offDays = AppDatabase.GetOffDays(prefs);
            if (AppDatabase.IsOffDay(todayIso, offDays, prefs)) return;

            using var db = new AppDatabase(context);
            var students = db.GetAllStudents();
            var attendance = db.GetAttendanceByDate(todayIso);
            int lateCount = students.Count(s => !s.IsFrozenOnDate(todayIso) && !attendance.ContainsKey(s.StudentKey));
            int reviewCount = db.GetIgnoredMessagesCount();
            var (_, backupOverdue) = AppDatabase.GetLastBackupInfo(prefs);

            var parts = new List<string>();
            if (lateCount > 0) parts.Add($"⏳ متبقّي {lateCount} طالب لم يرسلوا بطاقاتهم اليوم");
            if (reviewCount > 0) parts.Add($"📥 {reviewCount} رسالة بانتظار المراجعة");
            if (backupOverdue) parts.Add("💾 يُنصح بأخذ نسخة احتياطية للسجلات");

            if (parts.Count == 0) return;

            var nm = context.GetSystemService(Context.NotificationService) as NotificationManager;
            if (nm == null) return;

            if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
            {
                var channel = new NotificationChannel(ChannelId, "تذكير المشرف اليومي", NotificationImportance.Default)
                {
                    Description = "تنبيه يومي بالمتأخرين وصندوق المراجعة والنسخ الاحتياطي"
                };
                nm.CreateNotificationChannel(channel);
            }

            var openIntent = new Intent(context, typeof(MainActivity));
            openIntent.SetFlags(ActivityFlags.NewTask | ActivityFlags.ClearTop);
            var pFlags = Build.VERSION.SdkInt >= BuildVersionCodes.M
                ? PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable
                : PendingIntentFlags.UpdateCurrent;
            var contentPi = PendingIntent.GetActivity(context, 4403, openIntent, pFlags);

            Notification.Builder builder = Build.VERSION.SdkInt >= BuildVersionCodes.O
                ? new Notification.Builder(context, ChannelId)
                : new Notification.Builder(context);

            string body = string.Join("\n", parts);
            builder.SetContentTitle("🕌 تذكير محضر الحلقة")
                   .SetContentText(parts[0])
                   .SetStyle(new Notification.BigTextStyle().BigText(body))
                   .SetSmallIcon(Android.Resource.Drawable.IcDialogInfo)
                   .SetAutoCancel(true)
                   .SetContentIntent(contentPi);

            nm.Notify(NotificationId, builder.Build());
        }
        catch { }
    }
}
