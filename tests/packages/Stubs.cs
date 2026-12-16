// Just enough of Unity, UdonSharp, the VRChat SDK and ProTV to run the package scripts.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using VRC.SDKBase;

/// <summary>Virtual time: delayed events run when a test advances the clock.</summary>
public static class World
{
    public static float Now;
    private static readonly List<(float at, Action run)> Queue = new();
    public static readonly List<string> Downloads = new();

    public static void Reset() { Now = 1000f; Queue.Clear(); Downloads.Clear(); }
    public static void After(float seconds, Action run) => Queue.Add((Now + seconds, run));

    public static void Advance(float seconds)
    {
        float end = Now + seconds;
        while (true)
        {
            var due = Queue.Where(e => e.at <= end).OrderBy(e => e.at).FirstOrDefault();
            if (due.run == null) break;
            Queue.Remove(due);
            Now = Math.Max(Now, due.at);
            due.run();
        }
        Now = end;
    }
}

namespace UnityEngine
{
    public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    public class GameObject { public void SetActive(bool on) { } }
    public class Component { public GameObject gameObject = new(); }
    public class Texture { }
    public class Texture2D : Texture { }
    public struct Rect { public Rect(float x, float y, float w, float h) { } }
    public static class Time { public static float realtimeSinceStartup => World.Now; }
    public static class Mathf
    {
        public static int Min(int a, int b) => Math.Min(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
    }
}

namespace UnityEngine.UI
{
    public class RawImage { public Texture texture; public Rect uvRect; }
    public class Button { public bool interactable; }
}

namespace TMPro { public class TextMeshProUGUI { public string text = ""; } }

namespace VRC.SDKBase
{
    public class VRCUrl { private readonly string _s; public VRCUrl(string s) { _s = s; } public string Get() => _s; }
    public class VRCPlayerApi { }
    public static class Networking
    {
        public static VRCPlayerApi LocalPlayer = new();
        public static bool IsOwner(UnityEngine.GameObject o) => true;
        public static void SetOwner(VRCPlayerApi p, UnityEngine.GameObject o) { }
    }
}

namespace VRC.Udon
{
    public class UdonBehaviour : UnityEngine.Component
    {
        public void SetProgramVariable(string name, object value) { }
        public void SendCustomEvent(string name) { }
    }
}

namespace VRC.Udon.Common.Interfaces { public interface IUdonEventReceiver { } }

namespace UdonSharp
{
    public enum BehaviourSyncMode { None }
    public class UdonBehaviourSyncModeAttribute : Attribute { public UdonBehaviourSyncModeAttribute(BehaviourSyncMode m) { } }

    public abstract class UdonSharpBehaviour : UnityEngine.Component, VRC.Udon.Common.Interfaces.IUdonEventReceiver
    {
        public void SendCustomEventDelayedSeconds(string name, float seconds) => World.After(seconds, () => GetType().GetMethod(name).Invoke(this, null));
        public virtual void OnStringLoadSuccess(VRC.SDK3.StringLoading.IVRCStringDownload r) { }
        public virtual void OnStringLoadError(VRC.SDK3.StringLoading.IVRCStringDownload r) { }
        public virtual void OnImageLoadSuccess(VRC.SDK3.Image.IVRCImageDownload r) { }
        public virtual void OnImageLoadError(VRC.SDK3.Image.IVRCImageDownload r) { }
        public virtual void OnVideoError(VRC.SDK3.Components.Video.VideoError e) { }
        public virtual void OnVideoReady() { }
        public virtual void OnVideoStart() { }
    }
}

namespace VRC.SDK3.Components
{
    public class VRCUrlInputField { private VRCUrl _url; public void SetUrl(VRCUrl u) => _url = u; public VRCUrl GetUrl() => _url; }
}

namespace VRC.SDK3.Components.Video { public enum VideoError { Unknown, InvalidURL, AccessDenied, PlayerError, RateLimited } }

namespace VRC.SDK3.Video.Components.Base
{
    public class BaseVRCVideoPlayer : UnityEngine.Component
    {
        public readonly List<(float at, string url)> Played = new();
        public void PlayURL(VRCUrl url) => Played.Add((World.Now, url.Get()));
    }
}

namespace VRC.SDK3.StringLoading
{
    public interface IVRCStringDownload { string Result { get; } int ErrorCode { get; } VRCUrl Url { get; } }
    public static class VRCStringDownloader
    {
        public static void LoadUrl(VRCUrl url, VRC.Udon.Common.Interfaces.IUdonEventReceiver to) => World.Downloads.Add(url.Get());
    }
}

namespace VRC.SDK3.Image
{
    public class TextureInfo { public bool GenerateMipMaps; }
    public interface IVRCImageDownload { UnityEngine.Texture2D Result { get; } void Dispose(); }
    public class VRCImageDownloader
    {
        public IVRCImageDownload DownloadImage(VRCUrl u, object material, VRC.Udon.Common.Interfaces.IUdonEventReceiver to, TextureInfo i) => null;
        public void Dispose() { }
    }
}

namespace VRC.SDK3.Data
{
    public enum TokenType { Null, Boolean, Double, String, DataList, DataDictionary }

    public struct DataToken
    {
        private readonly JsonElement _e;
        public DataToken(JsonElement e) { _e = e; }
        public TokenType TokenType => _e.ValueKind switch
        {
            JsonValueKind.True or JsonValueKind.False => TokenType.Boolean,
            JsonValueKind.Number => TokenType.Double,
            JsonValueKind.String => TokenType.String,
            JsonValueKind.Array => TokenType.DataList,
            JsonValueKind.Object => TokenType.DataDictionary,
            _ => TokenType.Null,
        };
        public double Double => _e.GetDouble();
        public bool Boolean => _e.GetBoolean();
        public string String => _e.GetString();
        public DataList DataList => new(_e.EnumerateArray().ToArray());
        public DataDictionary DataDictionary => new(_e);
    }

    public class DataList
    {
        private readonly JsonElement[] _items;
        public DataList() : this(Array.Empty<JsonElement>()) { }
        public DataList(JsonElement[] items) { _items = items; }
        public int Count => _items.Length;
        public bool TryGetValue(int i, TokenType type, out DataToken t)
        {
            t = i >= 0 && i < _items.Length ? new DataToken(_items[i]) : default;
            return i >= 0 && i < _items.Length && t.TokenType == type;
        }
    }

    public class DataDictionary
    {
        private readonly JsonElement _e;
        public DataDictionary(JsonElement e) { _e = e; }
        public bool TryGetValue(string key, TokenType type, out DataToken t)
        {
            bool found = _e.TryGetProperty(key, out var v);
            t = found ? new DataToken(v) : default;
            return found && t.TokenType == type;
        }
    }

    public static class VRCJson
    {
        public static bool TryDeserializeFromJson(string s, out DataToken t)
        {
            t = default;
            try { t = new DataToken(JsonDocument.Parse(s).RootElement); return true; }
            catch (JsonException) { return false; }
        }
    }
}

namespace ArchiTech.ProTV
{
    public enum TVErrorState { NONE, RETRY, BLOCKED, FAILED }
    public class TVManager : UnityEngine.Component
    {
        public VRCUrl urlMain = new("");
        public TVErrorState errorState;
        public bool IsLoadingMedia;
        public bool CanPlayMedia = true;
        public VRCUrl Asked;
        public void _ChangeMedia(VRCUrl main, VRCUrl alt, string title) { Asked = main; IsLoadingMedia = true; }
    }
}
