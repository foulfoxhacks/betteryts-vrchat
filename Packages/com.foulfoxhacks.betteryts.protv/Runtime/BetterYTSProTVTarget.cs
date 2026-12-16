using ArchiTech.ProTV;
using FoulFoxHacks.Core;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace FoulFoxHacks.BetterYTS.ProTV
{
    /// <summary>
    /// Sends URLs from BetterYTS (or any FoulFoxHacks tool) to a ProTV 3 TV.
    /// ProTV handles ownership, sync, retries and its lock/permission rules: if the TV is locked and the
    /// player isn't allowed, ProTV ignores the request and the panel says so.
    ///
    /// Give the TV time to load: YouTube can take 30 to 45 seconds to resolve, and ProTV's default limit is
    /// 20. Tools > FoulFoxHacks > BetterYTS can set it for you.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class BetterYTSProTVTarget : FFHVideoTarget
    {
        [Tooltip("The ProTV TV (the object with the TVManager component).")]
        public TVManager tv;

        [Tooltip("Also send the URL as ProTV's alternate (Quest/Android) URL. YouTube links work on both.")]
        public bool useAsAlternateUrl = true;

        private string _sent = "";
        private bool _accepted;

        public override void _PlayUrl(VRCUrl url, string title)
        {
            if (tv == null || url == null) return;
            _accepted = false;
            _sent = "";
            if (!tv.CanPlayMedia) return;
            _sent = url.Get();
            tv._ChangeMedia(url, useAsAlternateUrl ? url : null, title);
        }

        public override int _GetState()
        {
            if (tv == null) return StateUnknown;
            if (_sent.Length == 0) return StateRefused;
            VRCUrl current = tv.urlMain;
            if (current == null || current.Get() != _sent)
            {
                // Still queued in ProTV, taken over by someone else's pick, or turned down.
                if (_accepted) return StateUnknown;
                return tv.IsLoadingMedia ? StateLoading : StateRefused;
            }
            _accepted = true;
            if (tv.IsLoadingMedia) return StateLoading;
            return tv.errorState == TVErrorState.FAILED ? StateFailed : StatePlaying;
        }
    }
}
