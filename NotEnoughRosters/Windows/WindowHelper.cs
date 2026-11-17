using System;
using UI.Windows;
using UnityEngine;

namespace NotEnoughRosters.Windows;

internal class WindowHelper
{
    public static void CreateWindow<TWindow>(Action<TWindow> configure) where TWindow : Component, IBuilderWindow
    {
        WindowManager.Shared.CreateWindowWithComponent(configure);
    }
}
