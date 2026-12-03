using System;
using System.Reflection;

namespace MixedWorld.TutorialPortal.Editor
{
    /// <summary>
    /// Connects the portal to the optional package com.mixedworld.tutorialmodels (free Polyfork models that every
    /// participant imports once). Found by name, so the portal works in projects without that package.
    /// The import status is cached; call <see cref="Refresh"/> when it may have changed.
    /// </summary>
    static class TutorialModelsBridge
    {
        const string TypeName = "MixedWorld.TutorialModels.Editor.TutorialModels, MixedWorld.TutorialModels.Editor";
        static readonly Type s_Type = Type.GetType(TypeName);
        static int s_Total = -1, s_Imported;

        public static bool Available => s_Type != null;
        public static bool IsRunning => Get<bool>("IsRunning");

        public static int Total { get { EnsureStatus(); return s_Total; } }
        public static int Imported { get { EnsureStatus(); return s_Imported; } }
        public static bool Missing => Available && Imported < Total;

        public static void Refresh()
        {
            if (!Available) return;
            s_Total = Get<int>("Total");
            s_Imported = Get<int>("Imported");
        }

        public static void ImportAll() => Call("ImportAll");
        public static void OpenWindow() => Call("OpenWindow");

        static void EnsureStatus()
        {
            if (s_Total < 0) Refresh();
        }

        static T Get<T>(string property)
        {
            var p = s_Type?.GetProperty(property, BindingFlags.Public | BindingFlags.Static);
            return p == null ? default : (T)p.GetValue(null);
        }

        static void Call(string method)
        {
            s_Type?.GetMethod(method, BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
        }
    }
}
