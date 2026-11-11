using System;
using System.Reflection;
using UI;
using UI.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SignalsEverywhere.Panel;

internal static class WindowHelper
{
    // Railroader 2026.1 creates the window (closed) with the component on it.
    public static void CreateWindow<TWindow>() where TWindow : Component, UI.Windows.IBuilderWindow
    {
        UI.Windows.WindowManager.Shared.CreateWindowWithComponent<TWindow>();
    }
}
