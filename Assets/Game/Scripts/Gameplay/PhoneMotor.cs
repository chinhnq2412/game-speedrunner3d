using System;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The vibration motor of the phone. Android gets the length and the strength of a pulse, an iPhone its own soft, medium and hard tap.
    /// In the Editor and on a device without a motor there is none.
    /// </summary>
    public static class PhoneMotor
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private const int StrengthSince = 26;

        private static AndroidJavaObject _vibrator;
        private static AndroidJavaClass _effects;
        private static int _version;
#endif

        /// <summary>Finds the motor.</summary>
        /// <returns>What plays a pulse, or null when there is no motor.</returns>
        public static Action<HapticPulse> Find()
        {
            if (!SystemInfo.supportsVibration)
            {
                return null;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                _version = version.GetStatic<int>("SDK_INT");
                _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                _effects = _version >= StrengthSince ? new AndroidJavaClass("android.os.VibrationEffect") : null;
            }

            return PlayAndroid;
#elif UNITY_IOS && !UNITY_EDITOR
            return pulse => SRHapticPlay((int)pulse);
#else
            return null;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void PlayAndroid(HapticPulse pulse)
        {
            // An older phone knows no strength. This call also makes Unity ask for the permission to vibrate, which needs no question.
            if (_effects == null || _vibrator == null)
            {
                Handheld.Vibrate();
                return;
            }

            AndroidJavaObject effect = pulse == HapticPulse.Double
                ? _effects.CallStatic<AndroidJavaObject>("createWaveform", new long[] { 0, 24, 90, 32 }, new[] { 0, 140, 0, 200 }, -1)
                : _effects.CallStatic<AndroidJavaObject>("createOneShot", pulse == HapticPulse.Light ? 14L : pulse == HapticPulse.Medium ? 24L : 46L,
                    pulse == HapticPulse.Light ? 90 : pulse == HapticPulse.Medium ? 160 : 255);
            using (effect)
            {
                _vibrator.Call("vibrate", effect);
            }
        }
#endif

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void SRHapticPlay(int pulse);
#endif
    }
}
