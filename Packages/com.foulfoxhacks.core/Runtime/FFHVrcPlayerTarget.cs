using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components.Video;
using VRC.SDK3.Video.Components.Base;
using VRC.SDKBase;

namespace FoulFoxHacks.Core
{
    /// <summary>
    /// Plays URLs on one of VRChat's built-in video players (VRC Unity Video Player or VRC AVPro Video Player).
    /// Playback is local to whoever clicked. For synced playback use ProTV (com.foulfoxhacks.betteryts.protv)
    /// or another synced player with <see cref="FFHUdonEventTarget"/>.
    ///
    /// Keeps to VRChat's limit of one video URL per 5 seconds: a pick made too early waits, and the
    /// newest pick wins. Put this on the player's own GameObject: VRChat only sends video events there,
    /// and without them it can't report or retry failures.
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class FFHVrcPlayerTarget : FFHVideoTarget
    {
        private const float UrlGap = 5.5f;
        private const int LoadRetries = 1;
        private const int RateLimitRetries = 3; // Other players in the world share the limit.

        [Tooltip("A VRC Unity Video Player or VRC AVPro Video Player.")]
        public BaseVRCVideoPlayer player;

        private VRCUrl _url;
        private int _state = StateUnknown;
        private int _error = ErrorPlayer;
        private int _tries;
        private float _nextLoad;
        private bool _waiting;

        public override void _PlayUrl(VRCUrl url, string title)
        {
            if (player == null || url == null) return;
            _url = url;
            _tries = 0;
            // Without video events the outcome never arrives, so don't claim to be loading.
            _state = player.gameObject == gameObject ? StateLoading : StateUnknown;
            LoadWhenAllowed();
        }

        public override int _GetState() { return _state; }
        public override int _GetError() { return _error; }

        private void LoadWhenAllowed()
        {
            if (_waiting) return; // _LoadNow is already scheduled and plays the newest _url.
            float wait = _nextLoad - Time.realtimeSinceStartup;
            if (wait <= 0f) { _LoadNow(); return; }
            _waiting = true;
            SendCustomEventDelayedSeconds(nameof(_LoadNow), wait);
        }

        public void _LoadNow()
        {
            _waiting = false;
            if (player == null || _url == null) return;
            _nextLoad = Time.realtimeSinceStartup + UrlGap;
            player.PlayURL(_url);
        }

        public override void OnVideoReady() { Started(); }
        public override void OnVideoStart() { Started(); }

        private void Started()
        {
            // While a newer pick waits its turn, events are still about the previous video.
            if (_state == StateLoading && !_waiting) _state = StatePlaying;
        }

        public override void OnVideoError(VideoError videoError)
        {
            if (_waiting || (_state != StateLoading && _state != StatePlaying)) return;
            _error = (int)videoError;
            int retries = _error == ErrorRateLimited ? RateLimitRetries : _error == ErrorAccessDenied ? 0 : LoadRetries;
            if (_state == StateLoading && _tries < retries)
            {
                _tries++;
                _nextLoad = Time.realtimeSinceStartup + UrlGap;
                LoadWhenAllowed();
                return;
            }
            _state = StateFailed;
        }
    }
}
