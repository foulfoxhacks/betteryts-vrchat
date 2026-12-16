// One test per playback defect fixed in the packages. Run: dotnet run --project tests/packages
using System;
using System.Collections.Generic;
using System.Linq;
using ArchiTech.ProTV;
using FoulFoxHacks.BetterYTS;
using FoulFoxHacks.BetterYTS.ProTV;
using FoulFoxHacks.Core;
using TMPro;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDK3.Components.Video;
using VRC.SDK3.StringLoading;
using VRC.SDK3.Video.Components.Base;
using VRC.SDKBase;

class Answer : IVRCStringDownload
{
    public string Result { get; set; }
    public int ErrorCode { get; set; }
    public VRCUrl Url { get; set; }
}

/// <summary>An adapter written before _GetState existed (e.g. a world's own).</summary>
class OldTarget : FFHVideoTarget
{
    public string Last;
    public override void _PlayUrl(VRCUrl url, string title) => Last = url.Get();
}

/// <summary>An adapter that queues picks and words the status itself.</summary>
class QueueTarget : OldTarget
{
    public override string _GetStatusText(string title) => "Added to the queue: " + title;
}

/// <summary>A search panel with its field, buttons and a player.</summary>
class Panel
{
    const string Prefix = "https://yts.foulfoxhacks.dev/vrc/search?q=";
    public readonly BetterYTSSearch Search = new();
    public readonly BaseVRCVideoPlayer Player = new();
    public string Status => Search.statusText.text;

    public Panel(FFHVideoTarget target = null)
    {
        World.Reset();
        Search.searchPrefix = new VRCUrl(Prefix);
        Search.pool = new FFHUrlPool { urls = Enumerable.Range(0, 50).Select(i => new VRCUrl(Slot(i))).ToArray() };
        Search.videoTarget = target ?? new FFHVrcPlayerTarget { player = Player, gameObject = Player.gameObject };
        Search.searchInput = new VRCUrlInputField();
        Search.statusText = new TextMeshProUGUI();
        Search.nextButton = new Button();
        Search.backButton = new Button();
        typeof(BetterYTSSearch).GetMethod("Start", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(Search, null);
    }

    public static string Slot(int i) => "https://yts.foulfoxhacks.dev/vrc/p/" + i;
    public static string Query(string q) => Prefix + q;

    public void Type(string q) { Search.searchInput.SetUrl(new VRCUrl(Query(q))); Search._OnSearchSubmit(); }
    public void Fail(string url, int code) => Search.OnStringLoadError(new Answer { Url = new VRCUrl(url), ErrorCode = code });
    public void Page(string url, string query, int slot, int next) => Search.OnStringLoadSuccess(new Answer
    {
        Url = new VRCUrl(url),
        Result = $$"""{"v":1,"ok":true,"query":"{{query}}","next":{{(next < 0 ? "null" : next)}},"sheet":null,"results":[{"slot":{{slot}},"title":"{{query}} video","cell":0}]}""",
    });
}

static class Tests
{
    static void Equal<T>(T want, T got, string why)
    {
        if (!EqualityComparer<T>.Default.Equals(want, got)) throw new Exception($"{why}: expected <{want}>, got <{got}>");
    }
    static void Has(string text, string part) { if (!text.Contains(part)) throw new Exception($"expected \"{part}\" in \"{text}\""); }

    static Panel Searched(FFHVideoTarget target = null)
    {
        var p = new Panel(target);
        p.Type("lofi");
        p.Page(Panel.Query("lofi"), "lofi", 1, 7);
        return p;
    }

    static readonly Dictionary<string, Action> All = new()
    {
        ["a video that fails says so instead of Playing"] = () =>
        {
            var p = Searched();
            p.Search._Cell0();
            Has(p.Status, "Loading: lofi video");
            var target = (FFHVrcPlayerTarget)p.Search.videoTarget;
            target.OnVideoError(VideoError.PlayerError);
            World.Advance(6f);
            Equal(2, p.Player.Played.Count, "one automatic retry");
            target.OnVideoError(VideoError.PlayerError);
            World.Advance(30f);
            Equal(2, p.Player.Played.Count, "no endless retries");
            Has(p.Status, "Couldn't play: lofi video");
        },
        ["a video that starts says Playing"] = () =>
        {
            var p = Searched();
            p.Search._Cell0();
            World.Advance(35f);
            Has(p.Status, "Loading: ");
            ((FFHVrcPlayerTarget)p.Search.videoTarget).OnVideoReady();
            World.Advance(1f);
            Equal("Playing: lofi video", p.Status, "status");
        },
        ["blocked URLs name the setting and aren't retried"] = () =>
        {
            var p = Searched();
            p.Search._Cell0();
            ((FFHVrcPlayerTarget)p.Search.videoTarget).OnVideoError(VideoError.AccessDenied);
            World.Advance(10f);
            Equal(1, p.Player.Played.Count, "loads");
            Has(p.Status, "Allow Untrusted URLs");
        },
        ["quick picks keep to one URL per 5 seconds and the newest wins"] = () =>
        {
            World.Reset();
            var player = new BaseVRCVideoPlayer();
            var t = new FFHVrcPlayerTarget { player = player, gameObject = player.gameObject };
            foreach (var u in new[] { "a", "b", "c" }) { t._PlayUrl(new VRCUrl(u), u); World.Advance(0.5f); }
            t.OnVideoReady(); // "a" got ready while "c" waits its turn
            Equal(FFHVideoTarget.StateLoading, t._GetState(), "state is about the newest pick");
            World.Advance(20f);
            Equal("a,c", string.Join(",", player.Played.Select(x => x.url)), "played");
            if (player.Played[1].at - player.Played[0].at < 5f) throw new Exception("too fast for VRChat's limit");
        },
        ["rate limited loads try again"] = () =>
        {
            World.Reset();
            var player = new BaseVRCVideoPlayer();
            var t = new FFHVrcPlayerTarget { player = player, gameObject = player.gameObject };
            t._PlayUrl(new VRCUrl("a"), "a");
            t.OnVideoError(VideoError.RateLimited);
            World.Advance(6f);
            Equal(2, player.Played.Count, "loads");
            t.OnVideoStart();
            Equal(FFHVideoTarget.StatePlaying, t._GetState(), "state");
        },
        ["a player set up by an older builder still plays, without claiming to load"] = () =>
        {
            World.Reset();
            var player = new BaseVRCVideoPlayer();
            var t = new FFHVrcPlayerTarget { player = player }; // not on the player's GameObject
            t._PlayUrl(new VRCUrl("a"), "a");
            Equal(1, player.Played.Count, "loads");
            Equal("Playing: a", t._GetStatusText("a"), "status");
        },
        ["adapters written for 1.0 keep working"] = () =>
        {
            var old = new OldTarget();
            var p = Searched(old);
            p.Search._Cell0();
            Equal(Panel.Slot(1), old.Last, "url");
            Equal("Playing: lofi video", p.Status, "status");
        },
        ["an adapter can word the status itself"] = () =>
        {
            var p = Searched(new QueueTarget());
            p.Search._Cell0();
            Equal("Added to the queue: lofi video", p.Status, "status");
        },
        ["an older search can't replace a newer one"] = () =>
        {
            var p = new Panel();
            p.Type("old");
            p.Type("new");
            p.Page(Panel.Query("new"), "new", 2, -1);
            p.Page(Panel.Query("old"), "old", 1, -1);
            Has(p.Status, "\"new\"");
            p.Search._Cell0();
            Equal(Panel.Slot(2), p.Player.Played[0].url, "plays the shown result");
        },
        ["an older search's error doesn't end a newer one"] = () =>
        {
            var p = new Panel();
            p.Type("old");
            p.Type("new");
            p.Fail(Panel.Query("old"), 404);
            Equal("Searching…", p.Status, "status");
        },
        ["losing focus doesn't queue the same search twice"] = () =>
        {
            var p = new Panel();
            p.Type("lofi");
            p.Type("lofi");
            Equal(1, World.Downloads.Count, "downloads");
        },
        ["a failed Next keeps the page, and Next and Back still work"] = () =>
        {
            var p = Searched();
            p.Search._Next();
            p.Fail(Panel.Slot(7), 404);
            Has(p.Status, "Search again");
            Equal(true, p.Search.nextButton.interactable, "Next");
            Equal(false, p.Search.backButton.interactable, "still on the first page");
            p.Search._Next();
            p.Page(Panel.Slot(7), "two", 3, -1);
            Has(p.Status, "page 2");
            p.Search._Back();
            p.Fail(Panel.Query("lofi"), 404);
            Equal(true, p.Search.backButton.interactable, "Back can be pressed again");
            p.Search._Back();
            Equal(Panel.Query("lofi"), World.Downloads[^1], "goes back to the first page");
        },
        ["a server restart is retried once, then reported"] = () =>
        {
            var p = new Panel();
            p.Type("lofi");
            p.Fail(Panel.Query("lofi"), 502);
            World.Advance(4f);
            Equal(1, World.Downloads.Count, "waits out VRChat's 5 second limit");
            World.Advance(2f);
            Equal(2, World.Downloads.Count, "retried");
            p.Fail(Panel.Query("lofi"), 502);
            World.Advance(20f);
            Equal(2, World.Downloads.Count, "only once");
            Has(p.Status, "error 502");
        },
        ["a search VRChat never answers frees the buttons, and a late answer still shows"] = () =>
        {
            var p = Searched();
            p.Search._Next();
            World.Advance(60f);
            Has(p.Status, "didn't answer");
            Equal(true, p.Search.nextButton.interactable, "Next");
            p.Page(Panel.Slot(7), "two", 3, -1);
            Has(p.Status, "page 2");
            p.Page(Panel.Slot(7), "two", 3, -1);
            Has(p.Status, "page 2");
        },
        ["blocked searches name the setting"] = () =>
        {
            var p = new Panel();
            p.Type("lofi");
            p.Fail(Panel.Query("lofi"), 401);
            Has(p.Status, "Allow Untrusted URLs");
        },
        ["ProTV: loading, retrying, playing and failed are told apart"] = () =>
        {
            var tv = new TVManager();
            var p = Searched(new BetterYTSProTVTarget { tv = tv });
            p.Search._Cell0();
            Has(p.Status, "Loading: ");
            tv.urlMain = tv.Asked;
            tv.errorState = TVErrorState.RETRY; // ProTV is waiting to try again
            World.Advance(40f);
            Has(p.Status, "Loading: ");
            tv.IsLoadingMedia = false;
            tv.errorState = TVErrorState.FAILED;
            World.Advance(1f);
            Has(p.Status, "Couldn't play: lofi video");

            p.Search._Cell0();
            tv.IsLoadingMedia = false;
            tv.errorState = TVErrorState.NONE;
            World.Advance(1f);
            Equal("Playing: lofi video", p.Status, "status");
        },
        ["ProTV: a locked TV says so"] = () =>
        {
            var tv = new TVManager { CanPlayMedia = false };
            var p = Searched(new BetterYTSProTVTarget { tv = tv });
            p.Search._Cell0();
            Equal(null, tv.Asked, "doesn't reload the current video");
            Has(p.Status, "locked");
        },
        ["a new search ends the video status"] = () =>
        {
            var p = Searched();
            p.Search._Cell0();
            p.Type("jazz");
            World.Advance(3f);
            Equal("Searching…", p.Status, "status");
        },
    };

    static int Main()
    {
        int failed = 0;
        foreach (var (name, run) in All)
        {
            try { run(); Console.WriteLine("ok    " + name); }
            catch (Exception e) { failed++; Console.WriteLine($"FAIL  {name}\n      {(e.InnerException ?? e).Message}"); }
        }
        Console.WriteLine($"{All.Count - failed}/{All.Count} passed");
        return failed == 0 ? 0 : 1;
    }
}
