using UdonSharp;
using VRC.SDKBase;

namespace FoulFoxHacks.Core
{
    /// <summary>
    /// Something that can play a URL. Tools (like the BetterYTS search panel) talk to this,
    /// so they work with any video player that has an adapter:
    /// <see cref="FFHVrcPlayerTarget"/> (VRChat's Unity/AVPro players),
    /// <see cref="FFHUdonEventTarget"/> (any Udon player via variable + event),
    /// or the ProTV adapter in com.foulfoxhacks.betteryts.protv.
    ///
    /// Adapters that know how playback went override <see cref="_GetState"/> (and <see cref="_GetError"/>),
    /// so panels can tell players what happened. Adapters that don't keep working as before.
    /// </summary>
    public abstract class FFHVideoTarget : UdonSharpBehaviour
    {
        /// <summary>The adapter can't tell (the default).</summary>
        public const int StateUnknown = 0;
        public const int StateLoading = 1;
        public const int StatePlaying = 2;
        public const int StateFailed = 3;
        /// <summary>The player didn't accept the video, e.g. a locked TV.</summary>
        public const int StateRefused = 4;

        // VRChat's VideoError values.
        public const int ErrorAccessDenied = 2;
        public const int ErrorPlayer = 3;
        public const int ErrorRateLimited = 4;

        /// <summary>Play <paramref name="url"/>. <paramref name="title"/> is optional display text.</summary>
        public abstract void _PlayUrl(VRCUrl url, string title);

        /// <summary>How the last <see cref="_PlayUrl"/> is going: one of the State constants.</summary>
        public virtual int _GetState() { return StateUnknown; }

        /// <summary>VRChat's VideoError value for <see cref="StateFailed"/>.</summary>
        public virtual int _GetError() { return ErrorPlayer; }

        /// <summary>What to show the player about the last video. Override it to say something else, e.g. "Added to the queue".</summary>
        public virtual string _GetStatusText(string title)
        {
            int state = _GetState();
            if (state == StateLoading) return "Loading: " + title + " (this can take up to a minute)";
            if (state == StateRefused) return "The TV didn't take that video. It may be locked or still starting.";
            if (state != StateFailed) return "Playing: " + title;

            int error = _GetError();
            if (error == ErrorAccessDenied) return "VRChat blocked the video. Turn on Allow Untrusted URLs in Settings > Comfort & Safety, then pick it again.";
            if (error == ErrorRateLimited) return "Too many videos at once. Wait 5 seconds, then pick it again.";
            return "Couldn't play: " + title + ". Pick it again, or try another. If every YouTube video fails, VRChat's YouTube support is down, not this world.";
        }
    }
}
