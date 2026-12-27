using System;
using UnityEngine;

namespace ProjectStealth
{
    /// Everything that is remembered outside the scene goes back to the beginning here, every time a mission starts.
    /// Lists that objects add themselves to are left alone: they empty themselves when the old scene goes.
    public static class FreshStart
    {
        public static void Run()
        {
            SentryGun.Forget();
            StealthLight.Forget();
            SecurityCamera.Forget();
            PlayerFocus.Forget();
            PlayerBurn.Forget();
            TimingGame.Clear();
            BombScreen.Forget();
            HackScreen.Forget();
            CctvComputer.Forget();
            BulletCam.Forget();
            Hud.SetMarker(null);
            GuardAI.Anger = 0;
            Time.timeScale = 1f;
        }
    }
}
