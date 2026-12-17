using System;
using System.Collections.Generic;
using UdonSharp;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FoulFoxHacks.BetterYTS.Editor
{
    /// <summary>
    /// ProTV's loading settings. A YouTube link can take 30 to 45 seconds to resolve in VRChat; ProTV stops
    /// after 20 by default, without a retry, and shows a player error for a video that was about to start.
    /// ProTV is optional, so it's reached by name.
    /// </summary>
    public static class BetterYTSTvSettings
    {
        /// <summary>The most ProTV allows.</summary>
        public const float LoadingTime = 60f;

        private const string TimeField = "maxAllowedLoadingTime"; // 0 = no limit
        private const string RetryField = "defaultRetryCount";

        /// <summary>TVs in the open scenes that stop loading too early or never retry.</summary>
        public static List<UdonSharpBehaviour> FindImpatient()
        {
            var found = new List<UdonSharpBehaviour>();
            Type type = Type.GetType("ArchiTech.ProTV.TVManager, ArchiTech.ProTV.Runtime");
            if (type == null) return found;
            foreach (var tv in UnityEngine.Object.FindObjectsOfType(type, true))
            {
                if (IsImpatient((UdonSharpBehaviour)tv)) found.Add((UdonSharpBehaviour)tv);
            }
            return found;
        }

        public static bool IsImpatient(UdonSharpBehaviour tv)
        {
            var so = new SerializedObject(tv);
            var time = so.FindProperty(TimeField);
            var retries = so.FindProperty(RetryField);
            return time != null && time.floatValue > 0f && time.floatValue < LoadingTime
                || retries != null && retries.intValue < 1;
        }

        /// <summary>
        /// Gives a TV the full loading time and at least one retry. UdonSharp copies the values to Udon when the
        /// world is built; copying the whole TV here made build scripts lose edits they made to it afterwards.
        /// </summary>
        public static void Apply(UdonSharpBehaviour tv)
        {
            var so = new SerializedObject(tv);
            var time = so.FindProperty(TimeField);
            var retries = so.FindProperty(RetryField);
            if (time != null && time.floatValue > 0f) time.floatValue = Mathf.Max(time.floatValue, LoadingTime);
            if (retries != null) retries.intValue = Mathf.Max(retries.intValue, 1);
            so.ApplyModifiedProperties();
            if (tv.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(tv.gameObject.scene);
        }
    }
}
