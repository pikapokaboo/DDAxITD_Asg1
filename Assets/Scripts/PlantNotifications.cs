// Real notifications only exist on a phone. In the Editor (and on PC builds) the
// messages are printed to the Console instead, so the timing can still be tested.
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
#define GARDEN_PHONE_NOTIFICATIONS
#endif

using System;
using UnityEngine;
#if GARDEN_PHONE_NOTIFICATIONS
using Unity.Notifications;
#endif

/// <summary>
/// Sends "local" phone notifications using Unity's Mobile Notifications package.
/// The phone itself shows them at the scheduled time, so they work while the game is closed
/// and without an internet connection.
/// </summary>
public static class PlantNotifications
{
    private const string AndroidChannelId = "garden_reminders";

    private static bool isInitialised;

    /// <summary>
    /// Prepares notifications and asks the player for permission (Android 13+ and iOS).
    /// The phone only shows the permission pop-up once and remembers the answer.
    /// </summary>
    public static void Initialise()
    {
        if (isInitialised)
            return;

#if GARDEN_PHONE_NOTIFICATIONS
        NotificationCenterArgs settings = NotificationCenterArgs.Default;
        // Android groups notifications into "channels" that players can switch off in Settings.
        settings.AndroidChannelId = AndroidChannelId;
        settings.AndroidChannelName = "Garden reminders";
        settings.AndroidChannelDescription = "Tells you when your plants need care or are ready to harvest.";
        // Alert makes the reminder pop up on screen instead of only appearing in the list.
        settings.PresentationOptions |= NotificationPresentation.Alert;
        NotificationCenter.Initialize(settings);
        NotificationCenter.RequestPermission();
#endif

        isInitialised = true;
    }

    /// <summary>Schedules one notification for a moment in real (UTC) time.</summary>
    public static void Schedule(DateTime fireTimeUtc, string title, string message)
    {
        Initialise();

        TimeSpan waitTime = fireTimeUtc - GameClock.UtcNow;
        if (waitTime < TimeSpan.FromSeconds(1))
            waitTime = TimeSpan.FromSeconds(1);

#if GARDEN_PHONE_NOTIFICATIONS
        Notification notification = new Notification
        {
            Title = title,
            Text = message
        };
        NotificationCenter.ScheduleNotification(notification, new NotificationIntervalSchedule(waitTime));
#else
        Debug.Log($"[Notification in {FormatWaitTime(waitTime)}] {title} {message}");
#endif
    }

    /// <summary>
    /// Removes every scheduled notification and clears old ones from the notification list.
    /// Called when the player comes back, because the game then shows the plants itself.
    /// </summary>
    public static void CancelAll()
    {
        Initialise();

#if GARDEN_PHONE_NOTIFICATIONS
        NotificationCenter.CancelAllScheduledNotifications();
        NotificationCenter.CancelAllDeliveredNotifications();
#endif
    }

    private static string FormatWaitTime(TimeSpan waitTime)
    {
        return $"{(int)waitTime.TotalHours}h {waitTime.Minutes:00}m {waitTime.Seconds:00}s";
    }
}
