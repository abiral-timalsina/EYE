using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Notchify.Core;

namespace Notchify.Shell;

public partial class NotchWindow
{
    private bool _eyeBlinking;

    /// <summary>Shows the Eye logo (blinking) in the collapsed pill when no live activity is running.</summary>
    internal void UpdateEyeIdle()
    {
        try
        {
            bool idle = Notch.Hub.Activities.Count == 0;
            EyeIdle.Visibility = idle ? Visibility.Visible : Visibility.Collapsed;
            if (_state == NotchState.Collapsed) RefreshSize(animate: true);
            bool blink = idle && SettingsStore.Current.Appearance.AnimationsEnabled;
            if (EyeIdle.RenderTransform is not ScaleTransform st) return;
            if (blink && !_eyeBlinking)
            {
                var anim = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever };
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.12))));
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(0.1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.2))));
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.28))));
                st.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
                _eyeBlinking = true;
            }
            else if (!blink && _eyeBlinking)
            {
                st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                st.ScaleY = 1.0;
                _eyeBlinking = false;
            }
        }
        catch { }
    }
}
