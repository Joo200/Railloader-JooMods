#nullable disable

using UI;
using UI.Builder;
using UI.Windows;
using UnityEngine;

namespace NotEnoughRosters.Windows;

// Railroader 2026.1's WindowManager builds a builder window from its identifier and WindowConfig.
public abstract class WindowBase : MonoBehaviour, IBuilderWindow
{
    private UIPanel _panel;
    protected Window Window => GetComponent<Window>();
    public abstract string Title { get; }
    public UIBuilderAssets BuilderAssets { get; set; }
    public abstract string WindowIdentifier { get; }
    public abstract Vector2Int DefaultSize { get; }
    public abstract Window.Position DefaultPosition { get; }
    public abstract Window.Sizing Sizing { get; }
    public abstract void Populate(UIPanelBuilder builder);

    string IBuilderWindow.Identifier => WindowIdentifier;

    public WindowConfig Config => new WindowConfig(DefaultSize, DefaultPosition, Sizing);

    public void Rebuild()
    {
        if (_panel != null) _panel.Dispose();
        Window.Title = Title;
        _panel = UIPanel.Create(Window.contentRectTransform, BuilderAssets, Populate);
    }
}