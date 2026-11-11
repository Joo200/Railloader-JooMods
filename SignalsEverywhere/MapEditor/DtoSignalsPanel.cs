using System;
using TMPro;
using UI.Builder;
using UnityEngine;
using UnityEngine.UI;

namespace SignalsEverywhere.MapEditor;

public class DtoSignalsPanel
{
  internal const float LabelLineHeight = 24f;
  private const float InspectorFieldSpacing = 4f;
  private const int ListEntryIndent = 12;
  internal const int SectionTopPadding = 8;
  public const string InheritedPlaceholder = "(default)";
  public const string InheritedLabel = "Default";
  private const string AxisFormat = "0.###";

  public static void AddStackedField(
    UIPanelBuilder builder,
    string label,
    string? tooltip,
    Action<UIPanelBuilder> buildControl,
    Action<UIPanelBuilder> buildAccessory = null)
  {
    builder.VStack((Action<UIPanelBuilder>)(stack =>
    {
      stack.ConfigureLayout(new float?(2f));
      RectTransform rectTransform1 = stack.HStack((Action<UIPanelBuilder>)(row =>
      {
        ref UIPanelBuilder local = ref row;
        TextAnchor? nullable = new TextAnchor?(TextAnchor.MiddleLeft);
        float? spacing = new float?();
        TextAnchor? childAlignment = nullable;
        local.ConfigureLayout(spacing, childAlignment: childAlignment);
        row.AddLabel($"<style=FieldLabel>{label}</style>",
          (Action<TMP_Text>)(tmp => tmp.verticalAlignment = VerticalAlignmentOptions.Bottom));
        row.Spacer();
        Action<UIPanelBuilder> action = buildAccessory;
        if (action == null)
          return;
        action(row);
      }));
      rectTransform1.Height(24f);
      if (tooltip != null)
        rectTransform1.Tooltip(label, tooltip);
      foreach (RectTransform rectTransform2 in (Transform)stack.HStack((Action<UIPanelBuilder>)(row =>
               {
                 ref UIPanelBuilder local = ref row;
                 TextAnchor? nullable = new TextAnchor?(TextAnchor.MiddleLeft);
                 float? spacing = new float?();
                 TextAnchor? childAlignment = nullable;
                 local.ConfigureLayout(spacing, childAlignment: childAlignment);
                 buildControl(row);
               })))
      {
        LayoutElement component = rectTransform2.GetComponent<LayoutElement>();
        if ((UnityEngine.Object)component == (UnityEngine.Object)null || (double)component.flexibleWidth < 0.0)
          rectTransform2.EqualFlexibleWidth();
      }
    }));
  }
}